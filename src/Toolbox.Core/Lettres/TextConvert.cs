using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Marabook.Exchange;
using Marabook.Model;

namespace Toolbox.Lettres
{
    /// <summary>Ce qui n'a pas pu suivre d'un format à l'autre. Le document pivot de Marabook n'a ni tableau ni
    /// lien vers une adresse : l'outil ne fait pas semblant, il COMPTE ce qui se perd et le dit.</summary>
    public sealed class TextLosses
    {
        /// <summary>Tableaux du fichier lu : leur texte suit (une ligne par rangée), pas leur grille.</summary>
        public int Tables;
        /// <summary>Liens vers une adresse : leur texte suit, pas l'adresse.</summary>
        public int Links;
        /// <summary>Images qui ne sont pas écrites (vers le texte brut).</summary>
        public int Images;
        /// <summary>Mises en forme qui ne sont pas écrites (vers le texte brut) : titres, gras, italique…</summary>
        public bool Formatting;

        public bool Any { get { return Tables > 0 || Links > 0 || Images > 0 || Formatting; } }

        public void Add(TextLosses other)
        {
            if (other == null) return;
            Tables += other.Tables; Links += other.Links; Images += other.Images; Formatting |= other.Formatting;
        }

        /// <summary>« 2 tableaux et 5 liens n'ont pas pu suivre. » — ou une chaîne vide.</summary>
        public string Sentence
        {
            get
            {
                var parts = new List<string>();
                if (Tables > 0) parts.Add(Tables + (Tables > 1 ? " tableaux" : " tableau"));
                if (Links > 0) parts.Add(Links + (Links > 1 ? " liens" : " lien"));
                if (Images > 0) parts.Add(Images + (Images > 1 ? " images" : " image"));
                var total = Tables + Links + Images;
                var text = "";
                if (parts.Count > 0)
                {
                    var list = parts.Count == 1 ? parts[0] : string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " et " + parts[parts.Count - 1];
                    text = list + (total > 1 ? " n'ont pas pu suivre" : " n'a pas pu suivre");
                    var notes = new List<string>();
                    if (Tables > 0) notes.Add(Tables > 1 ? "les tableaux gardent leur texte, une ligne par rangée" : "le tableau garde son texte, une ligne par rangée");
                    if (Links > 0) notes.Add(Links > 1 ? "les liens gardent leur texte, sans l'adresse" : "le lien garde son texte, sans l'adresse");
                    text += " (" + string.Join(" ; ", notes.ToArray()) + ").";
                    if (notes.Count == 0) text = text.Replace(" ().", ".");
                }
                if (Formatting) text += (text.Length > 0 ? " " : "") + "Le texte brut ne porte ni titres ni mise en forme : seuls les mots suivent.";
                return text;
            }
        }
    }

    /// <summary>Un texte lu : le document pivot, sa feuille de styles, le projet de travail qui tient ses images.</summary>
    public sealed class LoadedText
    {
        public string Source;
        public TextDocument Document;
        public StyleSheet Styles;
        public Project Project;
        public TextLosses Losses = new TextLosses();
    }

    /// <summary>LIRE ET ÉCRIRE UN TEXTE (25/12/2026, « Lettres et le néant »). Tout passe par le document pivot de
    /// Marabook et par SES lecteurs et écrivains (Docx, Odt, Rtf, MarkdownExchange) : pas de second moteur. Ce
    /// fichier n'ajoute que ce que Marabook n'a pas : le texte brut et le HTML en sortie, et le compte des pertes.</summary>
    public static class TextConvert
    {
        public static readonly string[] Inputs = { ".docx", ".odt", ".rtf", ".md", ".txt" };
        public static readonly string[] Outputs = { ".docx", ".odt", ".md", ".txt", ".html" };

        public static string Label(string extension)
        {
            switch ((extension ?? "").ToLowerInvariant())
            {
                case ".docx": return "Word (.docx)";
                case ".odt": return "OpenDocument (.odt)";
                case ".rtf": return "RTF (.rtf)";
                case ".md": return "Markdown (.md)";
                case ".txt": return "Texte brut (.txt)";
                case ".html": return "Page web (.html)";
                default: return extension;
            }
        }

        public static bool Reads(string path) { return Array.IndexOf(Inputs, (Path.GetExtension(path) ?? "").ToLowerInvariant()) >= 0; }

        // ================================================================ lire

        /// <summary>Lit ce fichier. « shared » : un texte déjà lu, dont on reprend le projet et les styles (les
        /// images de plusieurs fichiers fusionnés vivent alors dans le même magasin).</summary>
        public static LoadedText Read(string path, LoadedText shared = null)
        {
            var extension = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            if (Array.IndexOf(Inputs, extension) < 0) throw new BatchRefusal("ce format n'est pas lu (" + (extension.Length == 0 ? "sans extension" : extension) + ").");
            var info = new FileInfo(path);
            if (!info.Exists) throw new FileNotFoundException(path);
            if (info.Length == 0) throw new BatchRefusal("le fichier est vide.");
            var project = shared != null ? shared.Project : Project.CreateNew();
            var styles = shared != null ? shared.Styles : project.Styles;
            var text = new LoadedText { Source = path, Project = project, Styles = styles };
            try
            {
                switch (extension)
                {
                    case ".docx":
                        text.Losses = ZipLosses(path, "word/document.xml", "<w:tbl>", "<w:hyperlink ");
                        text.Document = Docx.Import(path, styles, project);
                        break;
                    case ".odt":
                        text.Losses = ZipLosses(path, "content.xml", "<table:table ", "<text:a ");
                        text.Document = Odt.Import(path, styles, project);
                        break;
                    case ".rtf":
                        text.Losses = RtfLosses(File.ReadAllText(path, Encoding.Latin1));
                        text.Document = Rtf.Import(path, styles, project);
                        break;
                    case ".md":
                        var markdown = ReadText(path);
                        text.Losses = MarkdownLosses(markdown);
                        text.Document = MarkdownExchange.Import(PlainMarkdown(markdown), Path.GetDirectoryName(Path.GetFullPath(path)), project);
                        break;
                    default:
                        text.Document = TextDocument.FromPlainText(ReadText(path).Replace("\r\n", "\n").Replace('\r', '\n'));
                        break;
                }
            }
            catch (BatchRefusal) { throw; }
            catch (IOException) { throw; }
            catch (UnauthorizedAccessException) { throw; }
            catch (Exception error)
            {
                // Une archive abîmée, un XML tronqué, un RTF qui n'en est pas un : le lecteur de Marabook lève ce
                // qu'il trouve. Pour l'auteur, c'est une seule et même chose.
                throw new BatchRefusal("le fichier est abîmé, ou n'est pas vraiment un " + Label(extension) + " (" + error.Message.Trim().TrimEnd('.') + ").");
            }
            if (text.Document == null) throw new BatchRefusal("le fichier n'a pas pu être lu.");
            return text;
        }

        /// <summary>Un fichier texte, quel que soit son encodage : UTF-8 (avec ou sans marque), UTF-16 marqué,
        /// sinon Latin-1 — le repli des vieux fichiers Windows, où « é » n'est pas de l'UTF-8 valide.</summary>
        public static string ReadText(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { return Encoding.Latin1.GetString(bytes); }
        }

        private static int CountOf(string text, string needle)
        {
            var count = 0;
            for (var at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal)) count++;
            return count;
        }

        private static TextLosses ZipLosses(string path, string entryName, string table, string link)
        {
            var losses = new TextLosses();
            using (var zip = ZipFile.OpenRead(path))
            {
                var entry = zip.GetEntry(entryName);
                if (entry == null) return losses;
                using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
                {
                    var xml = reader.ReadToEnd();
                    losses.Tables = CountOf(xml, table);
                    // Word écrit aussi <w:tbl > avec des attributs ; LibreOffice, <table:table table:name=…>.
                    if (table == "<w:tbl>") losses.Tables += CountOf(xml, "<w:tbl ");
                    losses.Links = CountOf(xml, link);
                }
            }
            return losses;
        }

        private static TextLosses RtfLosses(string rtf)
        {
            var losses = new TextLosses { Links = Regex.Matches(rtf, @"\\fldinst[^}]*HYPERLINK").Count };
            // Un tableau RTF est une suite de rangées (\trowd … \row) ; une rangée séparée de la précédente par
            // un paragraphe ordinaire (\par hors tableau) ouvre un autre tableau.
            var inTable = false;
            foreach (Match match in Regex.Matches(rtf, @"\\(trowd|row|pard)(?![a-z])"))
            {
                var word = match.Groups[1].Value;
                if (word == "trowd") { if (!inTable) losses.Tables++; inTable = true; }
                else if (word == "pard")
                {
                    // \pard suivi de \intbl reste dans le tableau.
                    var after = rtf.Substring(match.Index, Math.Min(200, rtf.Length - match.Index));
                    if (!after.Contains("\\intbl") && !after.Contains("\\trowd")) inTable = false;
                }
            }
            return losses;
        }

        private static TextLosses MarkdownLosses(string markdown)
        {
            var losses = new TextLosses();
            var inTable = false;
            foreach (var raw in markdown.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim();
                var separator = Regex.IsMatch(line, @"^\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)+\|?$");
                if (separator && !inTable) { losses.Tables++; inTable = true; }
                else if (!line.Contains("|")) inTable = false;
                losses.Links += Regex.Matches(line, @"(?<!\!)\[[^\]]+\]\((?!#)[^)\s]+[^)]*\)").Count;
            }
            return losses;
        }

        /// <summary>Le Markdown tel que le lecteur de Marabook l'attend. Trois écarts avec le Markdown courant :
        /// — pour Marabook une ligne est un paragraphe, et une ligne vide un paragraphe VIDE : les lignes vides, qui
        ///   ne font que séparer les paragraphes, sont retirées (sinon le document Word sortirait à double interligne) ;
        /// — un lien « [texte](adresse) » devient son texte, le pivot n'ayant pas de lien ;
        /// — un tableau devient ses rangées, une par ligne, les cellules séparées par une tabulation.
        /// Sans les deux derniers, la notation brute (crochets, barres, tirets) partirait telle quelle dans le
        /// document écrit. Une ligne reste une ligne : deux répliques qui se suivent ne sont jamais recollées.</summary>
        internal static string PlainMarkdown(string markdown)
        {
            var lines = markdown.Replace("\r\n", "\n").Split('\n');
            var output = new StringBuilder();
            var fenced = false;
            foreach (var raw in lines)
            {
                var line = raw;
                var trimmed = line.Trim();
                if (trimmed.StartsWith("```", StringComparison.Ordinal)) fenced = !fenced;
                else if (!fenced)
                {
                    if (trimmed.Length == 0) continue;
                    if (Regex.IsMatch(trimmed, @"^\|?\s*:?-+:?\s*(\|\s*:?-+:?\s*)+\|?$")) continue; // « | --- | --- | » n'est que la grille
                    if (trimmed.Length > 1 && trimmed[0] == '|' && trimmed[trimmed.Length - 1] == '|')
                    {
                        var cells = trimmed.Substring(1, trimmed.Length - 2).Split('|');
                        for (var c = 0; c < cells.Length; c++) cells[c] = cells[c].Trim();
                        line = string.Join("\t", cells);
                    }
                    line = Regex.Replace(line, @"(?<!\!)\[([^\]]+)\]\((?!#)[^)\s]+[^)]*\)", "$1");
                }
                output.Append(line).Append('\n');
            }
            return output.ToString();
        }

        // ================================================================ écrire

        /// <summary>Ce que l'écriture dans ce format laisserait en route, en plus de ce que la lecture a perdu.</summary>
        public static TextLosses LossesTo(LoadedText text, string extension)
        {
            var losses = new TextLosses();
            if ((extension ?? "").ToLowerInvariant() != ".txt") return losses;
            foreach (var paragraph in text.Document.Paragraphs)
            {
                if (HeadingLevel(text.Styles, paragraph.StyleId) > 0) losses.Formatting = true;
                foreach (var run in paragraph.Runs)
                {
                    if (ImageExport.IsPicture(run)) losses.Images++;
                    if (run.Bold == true || run.Italic == true || run.Underline == true || run.Strike == true) losses.Formatting = true;
                }
            }
            return losses;
        }

        /// <summary>Écrit ce texte, au format que dit l'extension de « target ». Le fichier s'écrit là où on le
        /// dit : c'est à l'appelant de passer par SafeFile pour ne rien laisser de tronqué.</summary>
        public static void Write(LoadedText text, string target)
        {
            var extension = (Path.GetExtension(target) ?? "").ToLowerInvariant();
            // Le nom provisoire de SafeFile finit par « .partiel » : le format est celui du nom définitif.
            if (extension == ".partiel") extension = (Path.GetExtension(Path.GetFileNameWithoutExtension(target)) ?? "").ToLowerInvariant();
            switch (extension)
            {
                case ".docx": Docx.Export(text.Document, text.Styles, target, null, null, text.Project); break;
                case ".odt": Odt.Export(Compiler.FlattenRules(text.Document), text.Styles, target, text.Project, new PageSetup()); break;
                case ".md":
                    var images = new MarkdownExchange.Images { Project = text.Project, Folder = ImagesFolderName(target) };
                    File.WriteAllText(target, MarkdownExchange.Export(text.Document, images), new UTF8Encoding(false));
                    WriteBeside(images, target);
                    break;
                case ".txt": File.WriteAllText(target, PlainText(text), new UTF8Encoding(false)); break;
                case ".html": File.WriteAllText(target, HtmlWriter.Export(text, Path.GetFileNameWithoutExtension(FinalName(target))), new UTF8Encoding(false)); break;
                default: throw new BatchRefusal("ce format n'est pas écrit (" + extension + ").");
            }
        }

        private static string FinalName(string target)
        {
            var name = Path.GetFileName(target);
            if (name.EndsWith(".partiel", StringComparison.Ordinal)) name = name.Substring(0, name.Length - ".partiel".Length).TrimStart('.');
            return name;
        }

        /// <summary>Le dossier des images d'un .md : « nom_images », à côté de lui.</summary>
        private static string ImagesFolderName(string target)
        {
            return Path.GetFileNameWithoutExtension(FinalName(target)) + "_images";
        }

        private static void WriteBeside(MarkdownExchange.Images images, string target)
        {
            if (images.Files.Count == 0) return;
            var folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(target)) ?? "", images.Folder);
            Directory.CreateDirectory(folder);
            foreach (var file in images.Files) SafeFile.Write(Path.Combine(folder, file.Key), file.Value);
        }

        /// <summary>Le texte brut : un paragraphe par ligne, les listes avec leur marque, les notes rappelées par
        /// leur numéro entre crochets et recopiées à la fin.</summary>
        public static string PlainText(LoadedText text)
        {
            var flat = Compiler.FlattenLists(text.Document);
            var order = new List<string>();
            var builder = new StringBuilder();
            for (var i = 0; i < flat.Paragraphs.Count; i++)
            {
                if (i > 0) builder.Append('\n');
                foreach (var run in flat.Paragraphs[i].Runs)
                {
                    if (run.FootnoteId != null)
                    {
                        var at = order.IndexOf(run.FootnoteId);
                        if (at < 0) { order.Add(run.FootnoteId); at = order.Count - 1; }
                        builder.Append('[').Append(at + 1).Append(']');
                    }
                    else if (run.IsLineBreak) builder.Append('\n');
                    else if (run.ImageId == null && !run.IsRule) builder.Append(run.Text);
                }
            }
            if (order.Count > 0)
            {
                builder.Append("\n");
                for (var i = 0; i < order.Count; i++)
                {
                    var note = text.Document.FindFootnote(order[i]);
                    builder.Append("\n[").Append(i + 1).Append("] ").Append(note == null ? "" : note.Text);
                }
            }
            builder.Append('\n');
            return builder.ToString();
        }

        /// <summary>Le niveau de titre d'un style (1, 2…), ou 0 : « title1 », « title2 », ou un style nommé
        /// « Titre N » / « Heading N » (ce que les lecteurs de Marabook fabriquent pour les niveaux suivants).</summary>
        public static int HeadingLevel(StyleSheet styles, string styleId)
        {
            if (styleId == "title1") return 1;
            if (styleId == "title2") return 2;
            var style = styles == null ? null : styles.Find(styleId);
            var name = style == null ? styleId ?? "" : style.Name ?? "";
            var match = Regex.Match(name.Trim(), @"^(?:titre|heading|title)\s*([1-9])$", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value[0] - '0' : 0;
        }
    }
}
