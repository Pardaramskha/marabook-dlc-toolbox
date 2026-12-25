using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using Marabook.Exchange;
using Marabook.Model;

namespace Toolbox.Lettres
{
    /// <summary>LE HTML EN SORTIE (25/12/2026). Une page seule, lisible partout : les titres, les paragraphes, les
    /// listes imbriquées, la citation, le gras, l'italique, le souligné, le barré, les notes (appel en exposant,
    /// texte en fin de page), les images incorporées à la page (pas de dossier à promener avec elle). Un peu de
    /// style pour que ce soit lisible ; rien qui dépende d'un site.</summary>
    public static class HtmlWriter
    {
        private static readonly string[] WebFormats = { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp" };

        public static string Export(LoadedText text, string title)
        {
            var document = text.Document;
            var html = new StringBuilder();
            html.Append("<!DOCTYPE html>\n<html lang=\"fr\">\n<head>\n<meta charset=\"utf-8\">\n<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<title>")
                .Append(E(title)).Append("</title>\n<style>\nbody { max-width: 42em; margin: 2em auto; padding: 0 1em; font-family: Georgia, 'Times New Roman', serif; line-height: 1.55; }\nblockquote { margin: 1em 2em; font-style: italic; }\nimg { max-width: 100%; height: auto; }\nfigure { margin: 1em 0; }\nfigcaption { font-size: .9em; }\nhr { border: 0; border-top: 1px solid #999; margin: 2em 0; }\n.notes { font-size: .9em; }\n</style>\n</head>\n<body>\n");
            var notes = new List<string>();
            var figures = ImageExport.Figures(document);
            var numbers = TextParagraph.ListNumbers(document.Paragraphs);
            var open = new List<string>(); // les listes ouvertes, du niveau 0 au niveau courant : "ul" ou "ol"
            for (var i = 0; i < document.Paragraphs.Count; i++)
            {
                var paragraph = document.Paragraphs[i];
                var kind = paragraph.ListKind == "bullet" ? "ul" : paragraph.ListKind == "number" ? "ol" : null;
                var level = kind == null ? -1 : Math.Max(0, paragraph.ListLevel);
                // Fermer ce qui est plus profond, ou d'une autre nature au même niveau.
                while (open.Count > level + 1) { html.Append("</li>\n</").Append(open[open.Count - 1]).Append(">\n"); open.RemoveAt(open.Count - 1); }
                if (kind != null && open.Count == level + 1 && open[level] != kind) { html.Append("</li>\n</").Append(open[level]).Append(">\n"); open.RemoveAt(level); }
                if (kind != null)
                {
                    if (open.Count == level + 1) html.Append("</li>\n");
                    while (open.Count < level + 1) { html.Append('<').Append(kind).Append(">\n"); open.Add(kind); if (open.Count < level + 1) html.Append("<li>"); }
                    html.Append("<li>").Append(Inline(text, paragraph, notes, figures));
                    continue;
                }
                var heading = TextConvert.HeadingLevel(text.Styles, paragraph.StyleId);
                var rule = paragraph.Runs.Count == 1 && paragraph.Runs[0].IsRule;
                var style = text.Styles == null ? null : text.Styles.Find(paragraph.StyleId);
                if (rule || (style != null && style.IsSeparator)) { html.Append("<hr>\n"); continue; }
                var tag = heading > 0 ? "h" + Math.Min(6, heading) : paragraph.StyleId == "quote" ? "blockquote" : "p";
                var align = paragraph.AlignOverride == "center" || paragraph.AlignOverride == "right" || paragraph.AlignOverride == "justify" ? " style=\"text-align: " + paragraph.AlignOverride + "\"" : "";
                html.Append('<').Append(tag).Append(align).Append('>').Append(Inline(text, paragraph, notes, figures)).Append("</").Append(tag).Append(">\n");
            }
            while (open.Count > 0) { html.Append("</li>\n</").Append(open[open.Count - 1]).Append(">\n"); open.RemoveAt(open.Count - 1); }
            if (notes.Count > 0)
            {
                html.Append("<hr>\n<ol class=\"notes\">\n");
                for (var i = 0; i < notes.Count; i++)
                {
                    var note = document.FindFootnote(notes[i]);
                    html.Append("<li id=\"note").Append(i + 1).Append("\">").Append(note == null ? "" : Runs(text, note.Runs, null, null)).Append(" <a href=\"#appel").Append(i + 1).Append("\">↩</a></li>\n");
                }
                html.Append("</ol>\n");
            }
            html.Append("</body>\n</html>\n");
            return html.ToString();
        }

        /// <summary>Le fichier est en UTF-8 : seuls les signes que HTML réserve sont échappés, les lettres
        /// accentuées et les guillemets restent lisibles dans la source.</summary>
        private static string E(string text) { return (text ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;"); }

        private static string Inline(LoadedText text, TextParagraph paragraph, List<string> notes, Dictionary<TextRun, int> figures)
        {
            return Runs(text, paragraph.Runs, notes, figures);
        }

        private static string Runs(LoadedText text, List<TextRun> runs, List<string> notes, Dictionary<TextRun, int> figures)
        {
            var html = new StringBuilder();
            foreach (var run in runs)
            {
                if (run.FootnoteId != null)
                {
                    if (notes == null) continue;
                    var at = notes.IndexOf(run.FootnoteId);
                    if (at < 0) { notes.Add(run.FootnoteId); at = notes.Count - 1; }
                    html.Append("<sup><a id=\"appel").Append(at + 1).Append("\" href=\"#note").Append(at + 1).Append("\">").Append(at + 1).Append("</a></sup>");
                    continue;
                }
                if (run.IsLineBreak) { html.Append("<br>\n"); continue; }
                if (run.IsRule) continue;
                if (run.ImageId != null)
                {
                    if (!ImageExport.IsPicture(run)) continue;
                    var image = ImageExport.For(run, text.Project, new PageSetup().ContentWidthPx, WebFormats);
                    if (image == null) continue;
                    var alt = run.Image == null ? "" : run.Image.Alt ?? "";
                    var caption = figures == null ? "" : ImageExport.CaptionOf(run, figures) ?? "";
                    var source = "data:" + Mime(image.Extension) + ";base64," + Convert.ToBase64String(image.Bytes);
                    var img = "<img src=\"" + source + "\" alt=\"" + E(alt) + "\" width=\"" + Math.Round(image.Width) + "\" height=\"" + Math.Round(image.Height) + "\">";
                    html.Append(caption.Length > 0 ? "<figure>" + img + "<figcaption>" + E(caption) + "</figcaption></figure>" : img);
                    continue;
                }
                var piece = E(run.Text);
                if (run.SmallCaps == true) piece = "<span style=\"font-variant: small-caps\">" + piece + "</span>";
                if (run.Strike == true) piece = "<s>" + piece + "</s>";
                if (run.Underline == true) piece = "<u>" + piece + "</u>";
                if (run.Italic == true) piece = "<em>" + piece + "</em>";
                if (run.Bold == true) piece = "<strong>" + piece + "</strong>";
                html.Append(piece);
            }
            return html.ToString();
        }

        private static string Mime(string extension)
        {
            switch ((extension ?? "").ToLowerInvariant())
            {
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".gif": return "image/gif";
                case ".svg": return "image/svg+xml";
                case ".webp": return "image/webp";
                default: return "image/png";
            }
        }
    }
}
