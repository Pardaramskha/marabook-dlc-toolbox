using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Marabook.Correction;
using Marabook.Model;

namespace Toolbox.Lettres
{
    /// <summary>Un morceau d'un manuscrit découpé : son titre, et ses paragraphes.</summary>
    public sealed class TextPiece
    {
        public string Title;
        public int First, Count;
        public int Words;
        /// <summary>Le nom du fichier, sans dossier ni extension : « 01 - Le phare ».</summary>
        public string FileStem;
    }

    /// <summary>Un paragraphe que le nettoyage change : avant, après.</summary>
    public sealed class TypoChange
    {
        public int Index;
        public string Before, After;
    }

    public sealed class TypoReport
    {
        public readonly List<TypoChange> Changes = new List<TypoChange>();
        /// <summary>Ce qui a été corrigé, par nature : « Apostrophes », 12.</summary>
        public readonly List<KeyValuePair<string, int>> Counters = new List<KeyValuePair<string, int>>();
        public readonly List<string> Warnings = new List<string>();
        public int Skipped;
        public LoadedText Cleaned;
    }

    /// <summary>FUSIONNER, DÉCOUPER, NETTOYER (25/12/2026) — les trois autres outils de « Lettres et le néant ».
    /// Ils travaillent sur le document pivot ; l'écriture reste celle de TextConvert.</summary>
    public static class TextTools
    {
        // ================================================================ fusionner

        /// <summary>Met ces textes bout à bout, dans cet ordre. « pageBreaks » : chaque fichier après le premier
        /// commence sur une nouvelle page. Les images de tous vivent dans le même projet de travail.</summary>
        public static LoadedText Merge(IList<string> paths, bool pageBreaks, out List<KeyValuePair<string, string>> refused)
        {
            refused = new List<KeyValuePair<string, string>>();
            LoadedText merged = null;
            foreach (var path in paths)
            {
                LoadedText one;
                try { one = TextConvert.Read(path, merged); }
                catch (BatchRefusal refusal) { refused.Add(new KeyValuePair<string, string>(path, refusal.Message)); continue; }
                catch (IOException error) { refused.Add(new KeyValuePair<string, string>(path, Batch.Reason(error))); continue; }
                catch (UnauthorizedAccessException error) { refused.Add(new KeyValuePair<string, string>(path, Batch.Reason(error))); continue; }
                if (merged == null) { merged = one; continue; }
                if (pageBreaks && one.Document.Paragraphs.Count > 0) one.Document.Paragraphs[0].PageBreakBefore = true;
                merged.Document.Paragraphs.AddRange(one.Document.Paragraphs);
                merged.Document.Footnotes.AddRange(one.Document.Footnotes);
                merged.Document.Annotations.AddRange(one.Document.Annotations);
                merged.Losses.Add(one.Losses);
            }
            return merged;
        }

        // ================================================================ découper

        /// <summary>Les morceaux : un par titre de ce niveau. Ce qui précède le premier titre forme un morceau
        /// « Début » s'il porte du texte.</summary>
        public static List<TextPiece> Pieces(LoadedText text, int level = 1)
        {
            var pieces = new List<TextPiece>();
            var paragraphs = text.Document.Paragraphs;
            TextPiece current = null;
            for (var i = 0; i < paragraphs.Count; i++)
            {
                var heading = TextConvert.HeadingLevel(text.Styles, paragraphs[i].StyleId);
                if (heading > 0 && heading <= level && paragraphs[i].ToPlainText().Trim().Length > 0)
                {
                    current = new TextPiece { Title = paragraphs[i].ToPlainText().Trim(), First = i };
                    pieces.Add(current);
                }
                else if (current == null)
                {
                    if (paragraphs[i].ToPlainText().Trim().Length == 0 && !HasImage(paragraphs[i])) continue; // des lignes vides en tête ne font pas un morceau
                    current = new TextPiece { Title = "Début", First = i };
                    pieces.Add(current);
                }
                current.Count = i - current.First + 1;
            }
            var digits = Math.Max(2, pieces.Count.ToString().Length);
            for (var i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                for (var p = piece.First; p < piece.First + piece.Count; p++) piece.Words += WordCount(paragraphs[p].ToPlainText());
                piece.FileStem = (i + 1).ToString(new string('0', digits)) + " - " + SafeName(piece.Title);
            }
            return pieces;
        }

        private static bool HasImage(TextParagraph paragraph)
        {
            foreach (var run in paragraph.Runs) if (run.ImageId != null) return true;
            return false;
        }

        public static int WordCount(string text)
        {
            return text.Split(new[] { ' ', '\n', '\r', '\t', '\u00A0', '\u202F' }, StringSplitOptions.RemoveEmptyEntries).Length;
        }

        /// <summary>Un titre devenu nom de fichier : sans les signes qu'un système refuse, sans point final, court.</summary>
        public static string SafeName(string title)
        {
            var builder = new StringBuilder();
            foreach (var c in title ?? "")
            {
                if (c < 32 || "\\/:*?\"<>|".IndexOf(c) >= 0) builder.Append(' ');
                else builder.Append(c);
            }
            var name = System.Text.RegularExpressions.Regex.Replace(builder.ToString(), @"\s+", " ").Trim().TrimEnd('.', ' ');
            if (name.Length > 80) name = name.Substring(0, 80).TrimEnd();
            return name.Length == 0 ? "Sans titre" : name;
        }

        /// <summary>Le texte d'un morceau : ses paragraphes, et les notes qu'ils appellent.</summary>
        public static LoadedText Piece(LoadedText text, TextPiece piece)
        {
            var document = new TextDocument { LineSpacing = text.Document.LineSpacing };
            document.Paragraphs.Clear();
            var notes = new HashSet<string>();
            for (var i = piece.First; i < piece.First + piece.Count; i++)
            {
                var paragraph = text.Document.Paragraphs[i];
                document.Paragraphs.Add(paragraph);
                foreach (var run in paragraph.Runs) if (run.FootnoteId != null) notes.Add(run.FootnoteId);
            }
            foreach (var note in text.Document.Footnotes) if (notes.Contains(note.Id)) document.Footnotes.Add(note);
            return new LoadedText { Source = text.Source, Document = document, Styles = text.Styles, Project = text.Project };
        }

        // ================================================================ nettoyer la typographie

        /// <summary>Passe ce texte par le nettoyage typographique de Marabook (TypographyPass) : espaces,
        /// apostrophes, guillemets, tirets, points de suspension… Rend ce qui change, paragraphe par paragraphe,
        /// et le texte nettoyé. Le texte lu n'est pas modifié.</summary>
        public static TypoReport Clean(LoadedText text, TypographyOptions options)
        {
            var result = TypographyPass.Run(text.Document, options ?? new TypographyOptions());
            var report = new TypoReport { Skipped = result.Skipped };
            foreach (var change in result.Changes) report.Changes.Add(new TypoChange { Index = change.Index, Before = change.Before, After = change.After });
            if (result.Summary != null)
            {
                report.Counters.AddRange(result.Summary.Counters);
                report.Warnings.AddRange(result.Summary.Warnings);
            }
            var cleaned = new TextDocument { LineSpacing = text.Document.LineSpacing };
            cleaned.Paragraphs.Clear();
            cleaned.Paragraphs.AddRange(result.Paragraphs);
            cleaned.Footnotes.AddRange(text.Document.Footnotes);
            cleaned.Annotations.AddRange(text.Document.Annotations);
            report.Cleaned = new LoadedText { Source = text.Source, Document = cleaned, Styles = text.Styles, Project = text.Project, Losses = text.Losses };
            return report;
        }
    }
}
