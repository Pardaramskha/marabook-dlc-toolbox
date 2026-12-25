using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Marabook.Correction;
using Marabook.Exchange;
using Marabook.Model;
using Toolbox.Lettres;

namespace Toolbox.Tests
{
    /// <summary>« Lettres et le néant » (25/12/2026, phase 4). Le document de référence (titres, gras, italique,
    /// barré, listes imbriquées, note, citation, image, tableau, lien, dialogues) passe par CHAQUE couple
    /// entrée–sortie. Le test relit ce qui a été écrit et dit ce qui a suivi : ce qui se perd est INSCRIT ici,
    /// pas passé sous silence — et c'est ce que l'écran annonce (TextLosses).</summary>
    public static class LettresTests
    {
        private static readonly string[] Features = { "titre1", "titre2", "gras", "italique", "barré", "puces", "imbriquée", "numéros", "note", "citation", "image", "tableau", "lien", "dialogues" };

        /// <summary>Ce que porte un texte lu, élément par élément.</summary>
        private static HashSet<string> Seen(LoadedText text)
        {
            var seen = new HashSet<string>();
            var all = new StringBuilder();
            foreach (var paragraph in text.Document.Paragraphs)
            {
                var plain = paragraph.ToPlainText();
                all.Append(plain).Append('\n');
                var heading = TextConvert.HeadingLevel(text.Styles, paragraph.StyleId);
                if (heading == 1 && plain.Contains("Le phare de Mànis")) seen.Add("titre1");
                if (heading == 2 && plain.Contains("Ce qu")) seen.Add("titre2");
                if (paragraph.ListKind == "bullet" && plain.Contains("Une lampe")) seen.Add("puces");
                if (paragraph.ListKind == "bullet" && paragraph.ListLevel == 1 && plain.Contains("et ses piles")) seen.Add("imbriquée");
                if (paragraph.ListKind == "number" && plain.Contains("Allumer")) seen.Add("numéros");
                if (paragraph.StyleId == "quote" && plain.Contains("Qui garde la lumière")) seen.Add("citation");
                if (plain.Contains("Haute\t06 h 12")) seen.Add("tableau");
                foreach (var run in paragraph.Runs)
                {
                    if (run.Bold == true && run.Text == "gras") seen.Add("gras");
                    if (run.Italic == true && run.Text == "italique") seen.Add("italique");
                    if (run.Strike == true && run.Text == "barré") seen.Add("barré");
                    if (run.ImageId != null) seen.Add("image");
                    if (run.FootnoteId != null)
                    {
                        var note = text.Document.FindFootnote(run.FootnoteId);
                        if (note != null && note.Text.Contains("La note de bas de page")) seen.Add("note");
                    }
                }
            }
            var whole = all.ToString();
            if (whole.Contains("lien vers une adresse") && !whole.Contains("exemple.test") && !whole.Contains("](")) seen.Add("lien");
            if (whole.Contains("— Tu viens ? demanda-t-il.") && whole.Contains("« Demain, peut-être. »")) seen.Add("dialogues");
            return seen;
        }

        /// <summary>Ce que porte une page HTML écrite, lu dans ses balises.</summary>
        private static HashSet<string> SeenHtml(string html)
        {
            var seen = new HashSet<string>();
            if (html.Contains("<h1>Le phare de Mànis</h1>")) seen.Add("titre1");
            if (html.Contains("<h2>Ce qu")) seen.Add("titre2");
            if (html.Contains("<strong>gras</strong>")) seen.Add("gras");
            if (html.Contains("<em>italique</em>")) seen.Add("italique");
            if (html.Contains("<s>barré</s>")) seen.Add("barré");
            var lamp = html.IndexOf("Une lampe", StringComparison.Ordinal);
            var piles = html.IndexOf("et ses piles", StringComparison.Ordinal);
            if (lamp > 0 && html.LastIndexOf("<ul>", lamp, StringComparison.Ordinal) >= 0) seen.Add("puces");
            if (piles > lamp && lamp > 0 && html.IndexOf("<ul>", lamp, piles - lamp, StringComparison.Ordinal) > 0) seen.Add("imbriquée");
            var light = html.IndexOf("Allumer", StringComparison.Ordinal);
            if (light > 0 && html.LastIndexOf("<ol>", light, StringComparison.Ordinal) > html.LastIndexOf("</ol>", light, StringComparison.Ordinal)) seen.Add("numéros");
            if (html.Contains("La note de bas de page") && html.Contains("<sup>")) seen.Add("note");
            var quote = html.IndexOf("Qui garde la lumière", StringComparison.Ordinal);
            if (quote > 0 && html.LastIndexOf("<blockquote>", quote, StringComparison.Ordinal) > html.LastIndexOf("</blockquote>", quote, StringComparison.Ordinal)) seen.Add("citation");
            if (html.Contains("<img ") && html.Contains("data:image/")) seen.Add("image");
            if (html.Contains("Haute\t06 h 12") || html.Contains("Haute&#9;06 h 12")) seen.Add("tableau");
            if (html.Contains("lien vers une adresse") && !html.Contains("exemple.test")) seen.Add("lien");
            if (html.Contains("— Tu viens ? demanda-t-il.") && html.Contains("« Demain, peut-être. »")) seen.Add("dialogues");
            return seen;
        }

        private static string List(IEnumerable<string> features)
        {
            var kept = new List<string>();
            foreach (var feature in Features) foreach (var one in features) if (one == feature) kept.Add(feature);
            return kept.Count == 0 ? "rien" : string.Join(", ", kept.ToArray());
        }

        private static HashSet<string> Set(string list)
        {
            var set = new HashSet<string>();
            foreach (var one in list.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)) set.Add(one);
            return set;
        }

        public static void Run(Harness t)
        {
            t.Suite("Lettres et le néant — convertir, fusionner, découper, nettoyer");
            var files = TestFiles.Folder;
            var folder = Path.Combine(Path.GetTempPath(), "toolbox-lettres-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                // ---------------------------------------------------------------- ce que chaque lecteur rend
                // Le texte brut n'a que ses mots ; les quatre autres portent tout — le tableau en rangées, le lien en texte.
                var everything = "titre1 titre2 gras italique barré puces imbriquée numéros note citation image tableau lien dialogues";
                var readers = new Dictionary<string, string>
                {
                    { ".docx", everything }, { ".odt", everything }, { ".md", everything },
                    { ".rtf", everything },
                    // Le texte brut : les mots. (LibreOffice y a écrit le tableau une cellule par ligne : ses rangées
                    // ne se retrouvent pas — c'est le fichier, pas le lecteur.)
                    { ".txt", "lien dialogues" }
                };
                var loaded = new Dictionary<string, LoadedText>();
                foreach (var input in TextConvert.Inputs)
                {
                    var text = TextConvert.Read(Path.Combine(files, "reference" + input));
                    loaded[input] = text;
                    var seen = Seen(text);
                    t.Equal(List(Set(readers[input])), List(seen), "lire reference" + input + " : ce que le lecteur rend");
                }
                foreach (var input in new[] { ".docx", ".odt", ".rtf", ".md" })
                {
                    t.Equal(1, loaded[input].Losses.Tables, "reference" + input + " : un tableau compté");
                    t.Equal(1, loaded[input].Losses.Links, "reference" + input + " : un lien compté");
                    t.Check(loaded[input].Losses.Sentence.StartsWith("1 tableau et 1 lien n'ont pas pu suivre", StringComparison.Ordinal), "reference" + input + " : la phrase que l'écran affiche le dit");
                }
                t.Check(!loaded[".txt"].Losses.Any, "reference.txt : rien à perdre, rien d'annoncé");

                // ---------------------------------------------------------------- chaque couple entrée → sortie
                // Ce que chaque ÉCRIVAIN porte, à condition que le lecteur l'ait rendu.
                var writers = new Dictionary<string, string>
                {
                    { ".docx", everything }, { ".odt", everything }, { ".md", everything }, { ".html", everything },
                    { ".txt", "lien dialogues" }
                };
                var table = new StringBuilder();
                foreach (var input in TextConvert.Inputs)
                    foreach (var output in TextConvert.Outputs)
                    {
                        var text = TextConvert.Read(Path.Combine(files, "reference" + input));
                        var target = Path.Combine(folder, "depuis" + input.Substring(1) + output);
                        TextConvert.Write(text, target);
                        t.Check(File.Exists(target) && new FileInfo(target).Length > 0, input + " → " + output + " : un fichier est écrit");
                        HashSet<string> seen;
                        if (output == ".html") seen = SeenHtml(File.ReadAllText(target));
                        else seen = Seen(TextConvert.Read(target));
                        var expected = Set(readers[input]);
                        expected.IntersectWith(Set(writers[output]));
                        // Le texte brut porte ses rangées de tableau (tabulations) quand le lecteur les a rendues.
                        if (output == ".txt" && readers[input].Contains("tableau")) expected.Add("tableau");
                        // Un « 1. Monter » écrit en toutes lettres dans un .txt est, en Markdown, une liste numérotée :
                        // la relecture du .md la voit — un gain de la notation, pas une invention.
                        if (input == ".txt" && output == ".md") expected.Add("numéros");
                        t.Equal(List(expected), List(seen), input + " → " + output + " : ce qui a suivi");
                        var lost = new List<string>();
                        foreach (var feature in Features) if (!seen.Contains(feature)) lost.Add(feature);
                        table.AppendLine(input + " → " + output + " | perdu : " + (lost.Count == 0 ? "rien" : string.Join(", ", lost.ToArray())));
                        // Ce que l'écran annonce pour ce couple : les pertes de la lecture, plus celles de l'écriture.
                        var losses = new TextLosses();
                        losses.Add(text.Losses);
                        losses.Add(TextConvert.LossesTo(text, output));
                        if (output == ".txt" && input != ".txt") t.Check(losses.Formatting && losses.Sentence.Contains("ni titres ni mise en forme"), input + " → .txt : l'écran annonce la perte de la mise en forme");
                        if (output == ".txt" && (input == ".docx" || input == ".odt" || input == ".md")) t.Equal(1, losses.Images, input + " → .txt : l'image perdue est comptée");
                    }
                var report = Environment.GetEnvironmentVariable("TOOLBOX_TABLEAU_PERTES");
                if (!string.IsNullOrEmpty(report)) File.WriteAllText(report, table.ToString());

                // — Le Markdown écrit sort ses images dans un dossier à côté.
                t.Check(Directory.Exists(Path.Combine(folder, "depuisdocx_images")) && Directory.GetFiles(Path.Combine(folder, "depuisdocx_images")).Length == 1, ".docx → .md : l'image est écrite dans « depuisdocx_images », à côté du fichier");
                // — Les originaux n'ont pas bougé (la lecture ne les ouvre qu'en lecture).
                t.Check(File.Exists(Path.Combine(files, "reference.docx")), "les fichiers de référence sont toujours là");

                // ---------------------------------------------------------------- le Markdown aplati pour le pivot
                var plain = TextConvert.PlainMarkdown("Un [lien](https://a.test/x) et ![une image](img.png).\n\n| A | B |\n| --- | :-: |\n| 1 | 2 |\n\n```\n| brut | [x](y) |\n```\n");
                t.Check(plain.Contains("Un lien et ![une image](img.png)."), "Markdown : un lien devient son texte, une image reste une image");
                t.Check(plain.Contains("A\tB") && plain.Contains("1\t2") && !plain.Contains("---"), "Markdown : un tableau devient ses rangées, cellules séparées par une tabulation");
                t.Check(plain.Contains("| brut | [x](y) |"), "Markdown : un bloc de code n'est pas touché");
                t.Check(!plain.Contains("\n\n"), "Markdown : les lignes vides, simples séparateurs, ne deviennent pas des paragraphes vides");
                t.Equal("— Tu viens ?\n— Non.\n", TextConvert.PlainMarkdown("— Tu viens ?\n— Non.\n"), "Markdown : deux répliques qui se suivent ne sont pas recollées");

                // ---------------------------------------------------------------- les fichiers qui fâchent
                var empty = Path.Combine(folder, "vide.docx");
                File.WriteAllBytes(empty, new byte[0]);
                t.Throws<BatchRefusal>(delegate { TextConvert.Read(empty); }, "un .docx vide : refusé avec une phrase, pas une exception brute");
                var broken = Path.Combine(folder, "abîmé.odt");
                File.WriteAllText(broken, "ceci n'est pas une archive");
                t.Throws<BatchRefusal>(delegate { TextConvert.Read(broken); }, "un .odt abîmé : refusé avec une phrase");
                t.Throws<FileNotFoundException>(delegate { TextConvert.Read(Path.Combine(folder, "absent.md")); }, "un fichier disparu : l'erreur du système, que le lot traduit en phrase");
                t.Check(Batch.Reason(new FileNotFoundException("x")).Length > 10 && !Batch.Reason(new FileNotFoundException("x")).Contains("Exception"), "…« " + Batch.Reason(new FileNotFoundException("x")) + " »");
                var emptyText = Path.Combine(folder, "vide.txt");
                File.WriteAllText(emptyText, "");
                t.Throws<BatchRefusal>(delegate { TextConvert.Read(emptyText); }, "un .txt vide : refusé (rien à convertir)");
                t.Throws<BatchRefusal>(delegate { TextConvert.Read(Path.Combine(files, "libreoffice-8-pages.pdf")); }, "un format qui n'est pas un texte : refusé");

                // ---------------------------------------------------------------- fusionner
                List<KeyValuePair<string, string>> refused;
                var merged = TextTools.Merge(new[] { Path.Combine(files, "reference.md"), broken, Path.Combine(files, "reference.docx") }, true, out refused);
                t.Equal(1, refused.Count, "fusionner : le fichier abîmé est refusé, les autres suivent");
                var single = loaded[".md"].Document.Paragraphs.Count;
                t.Equal(single + loaded[".docx"].Document.Paragraphs.Count, merged.Document.Paragraphs.Count, "fusionner : tous les paragraphes des deux textes, à la suite");
                t.Check(merged.Document.Paragraphs[single].PageBreakBefore, "fusionner : le second texte commence sur une nouvelle page");
                t.Equal(2, merged.Document.Footnotes.Count, "fusionner : les notes des deux textes");
                t.Equal(2, merged.Losses.Tables, "fusionner : les pertes s'additionnent (2 tableaux)");
                var mergedFile = Path.Combine(folder, "fusion.docx");
                TextConvert.Write(merged, mergedFile);
                var back = TextConvert.Read(mergedFile);
                var titles = 0; var images = 0; var notes = 0;
                foreach (var paragraph in back.Document.Paragraphs)
                {
                    if (TextConvert.HeadingLevel(back.Styles, paragraph.StyleId) == 1) titles++;
                    foreach (var run in paragraph.Runs) { if (run.ImageId != null) images++; if (run.FootnoteId != null) notes++; }
                }
                t.Equal(4, titles, "fusionner → .docx : les quatre titres de niveau 1 relus");
                t.Equal(2, images, "fusionner → .docx : les deux images relues");
                t.Equal(2, notes, "fusionner → .docx : les deux appels de note relus");
                var noBreaks = TextTools.Merge(new[] { Path.Combine(files, "reference.md"), Path.Combine(files, "reference.txt") }, false, out refused);
                t.Check(!noBreaks.Document.Paragraphs[single].PageBreakBefore, "fusionner sans saut de page : le second texte suit sans saut");

                // ---------------------------------------------------------------- découper
                var pieces = TextTools.Pieces(loaded[".docx"]);
                t.Equal(2, pieces.Count, "découper : un morceau par titre de niveau 1");
                t.Equal("01 - Le phare de Mànis", pieces[0].FileStem, "découper : le nom du premier morceau");
                t.Equal("02 - La nuit du gardien", pieces[1].FileStem, "découper : le nom du second");
                t.Check(pieces[0].Words > pieces[1].Words && pieces[1].Words > 10, "découper : les mots de chaque morceau sont comptés");
                var first = TextTools.Piece(loaded[".docx"], pieces[0]);
                t.Equal(1, first.Document.Footnotes.Count, "découper : la note suit le morceau qui l'appelle");
                t.Equal(0, TextTools.Piece(loaded[".docx"], pieces[1]).Document.Footnotes.Count, "…et pas l'autre");
                var pieceFile = Path.Combine(folder, pieces[0].FileStem + ".odt");
                TextConvert.Write(first, pieceFile);
                var pieceSeen = Seen(TextConvert.Read(pieceFile));
                t.Check(pieceSeen.Contains("titre1") && pieceSeen.Contains("image") && pieceSeen.Contains("note") && !pieceSeen.Contains("dialogues"), "découper → .odt : le morceau porte son titre, son image, sa note — et pas le chapitre suivant");
                t.Equal(3, TextTools.Pieces(loaded[".docx"], 2).Count, "découper au niveau 2 : trois morceaux");
                var prologue = TextConvert.Read(WriteText(folder, "prologue.md", "Un mot avant.\n\n# Un\n\nTexte.\n\n# Deux : la suite ?\n\nFin.\n"));
                var parts = TextTools.Pieces(prologue);
                t.Equal(3, parts.Count, "découper : le texte d'avant le premier titre forme un morceau");
                t.Equal("01 - Début", parts[0].FileStem, "…nommé « Début »");
                t.Equal("03 - Deux la suite", parts[2].FileStem, "un titre devient un nom de fichier que tous les systèmes acceptent");
                t.Equal(0, TextTools.Pieces(loaded[".txt"]).Count == 1 ? 0 : 1, "découper un texte sans titre : un seul morceau (l'écran dit qu'il n'y a rien à découper)");

                // ---------------------------------------------------------------- nettoyer la typographie
                var dirty = TextConvert.Read(WriteText(folder, "sale.md", "# Titre\n\nIl dit : \"Viens!\" -- et c'est l'heure...\n\nUn  double espace , et une virgule.\n\nRien à redire ici.\n"));
                var typo = TextTools.Clean(dirty, new TypographyOptions());
                t.Check(typo.Changes.Count >= 2, "nettoyer : les paragraphes fautifs sont relevés (" + typo.Changes.Count + ")");
                var cleaned = TextConvert.PlainText(typo.Cleaned);
                t.Check(cleaned.Contains("«") && cleaned.Contains("…") && cleaned.Contains("l’heure") && !cleaned.Contains("  "), "nettoyer : guillemets français, points de suspension, apostrophe courbe, espaces doubles");
                t.Check(cleaned.Contains("Rien à redire ici."), "nettoyer : un paragraphe propre ne change pas");
                t.Check(TextConvert.PlainText(dirty).Contains("\"Viens!\""), "nettoyer : le texte lu n'est pas modifié");
                t.Check(typo.Counters.Count > 0, "nettoyer : le bilan compte ce qui a été corrigé, par nature");
                var cleanFile = Path.Combine(folder, "propre.docx");
                TextConvert.Write(typo.Cleaned, cleanFile);
                t.Check(TextConvert.PlainText(TextConvert.Read(cleanFile)).Contains("«"), "nettoyer → .docx : le texte nettoyé se relit");
                t.Equal(0, TextTools.Clean(TextConvert.Read(WriteText(folder, "net.md", "Un texte net.\n")), new TypographyOptions()).Changes.Count, "nettoyer un texte propre : aucun changement");
            }
            finally
            {
                try { Directory.Delete(folder, true); } catch (IOException) { }
            }
        }

        private static string WriteText(string folder, string name, string content)
        {
            var path = Path.Combine(folder, name);
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return path;
        }
    }
}
