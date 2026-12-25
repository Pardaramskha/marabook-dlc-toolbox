using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Marabook.App;

namespace Toolbox
{
    /// <summary>LE SOCLE COMMUN À TOUS LES OUTILS, côté écran (25/12/2026, phase 3).
    /// Écrit une fois, utilisé par les trois boîtes : les textes d'un écran, la
    /// carte d'un bilan, la barre « après coup » (Ouvrir, Montrer dans le
    /// dossier, Continuer avec…) et le lot — avancement, annulation, bilan.
    /// L'écriture elle-même (jamais sur l'original, jamais de fichier tronqué)
    /// et la boucle du lot sont dans Toolbox.Core (SafeFile, Batch).</summary>
    internal static class ToolKit
    {
        public const double PageWidth = 860;

        public static TextBlock Heading(string text)
        {
            return new TextBlock { Text = text, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Chrome.Ink, Margin = new Thickness(0, 22, 0, 4) };
        }

        public static TextBlock Paragraph(string text)
        {
            return new TextBlock { Text = text, Foreground = Chrome.SoftText, TextWrapping = TextWrapping.Wrap, MaxWidth = PageWidth, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) };
        }

        public static TextBlock Label(string text)
        {
            return new TextBlock { Text = text, Foreground = Chrome.Ink, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        }

        public static StackPanel Row(double top = 10)
        {
            return new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, top, 0, 0) };
        }

        public static ComboBox Choice(string tag, int selected, params string[] items)
        {
            var box = new ComboBox { MinWidth = 190, VerticalAlignment = VerticalAlignment.Center, Tag = tag };
            foreach (var item in items) box.Items.Add(item);
            box.SelectedIndex = selected;
            return box;
        }

        public static string Megabytes(long bytes)
        {
            var culture = CultureInfo.CurrentCulture;
            if (bytes >= 1024 * 1024) return (bytes / 1048576.0).ToString("0.0", culture) + " Mo";
            return Math.Max(1, bytes / 1024).ToString("N0", culture) + " Ko";
        }

        /// <summary>« 1 fichier », « 12 fichiers » — ou avec un autre nom : Count(12, "image", "images").</summary>
        public static string Count(int count, string one, string many)
        {
            return count + " " + (count > 1 ? many : one);
        }

        /// <summary>La carte d'un bilan : le résumé, puis une ligne par constat. line = { ton ("0" bon, "1" à
        /// regarder, "2" grave), titre, texte }.</summary>
        public static Border ReportCard(string title, string summary, bool clean, List<string[]> lines, Action copy)
        {
            var column = new StackPanel();
            var top = new DockPanel();
            if (copy != null)
            {
                var button = ToolButtons.IconText("copy-simple-bold", "Copier le rapport", "Copie ce rapport, en texte, dans le presse-papiers", Buttons.Compact, Buttons.Look.Outline);
                button.Tag = "atelier-report-copy";
                button.Click += delegate { copy(); };
                DockPanel.SetDock(button, Dock.Right);
                top.Children.Add(button);
            }
            top.Children.Add(new TextBlock { Text = title, FontWeight = FontWeight.SemiBold, Foreground = Chrome.Ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            column.Children.Add(top);
            column.Children.Add(new TextBlock { Text = summary, Foreground = clean ? (IBrush)Chrome.Ok : Chrome.Warn, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 4), Tag = "atelier-report-summary" });
            foreach (var line in lines)
            {
                var row = new DockPanel { Margin = new Thickness(0, 5, 0, 0) };
                var tone = line[0] == "2" ? (IBrush)Chrome.Danger : line[0] == "1" ? Chrome.Warn : Chrome.Ok;
                // Accessibilité (22/11) : pour qui confond les couleurs, un signe à la place du point.
                Control dot = Marabook.Settings.AppSettings.ColorBlindSafe
                    ? (Control)new TextBlock { Text = Chrome.Sign(line[0] == "2" ? 2 : line[0] == "1" ? 1 : 0), Foreground = tone, FontWeight = FontWeight.Bold, Width = 12, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Top, Tag = "report-sign" }
                    : new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 5, 9, 0), VerticalAlignment = VerticalAlignment.Top, Background = tone };
                DockPanel.SetDock(dot, Dock.Left);
                row.Children.Add(dot);
                var text = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Chrome.Ink, Tag = "atelier-report-line" };
                if (line[1].Length > 0) text.Inlines.Add(new Avalonia.Controls.Documents.Run(line[1] + " — ") { FontWeight = FontWeight.SemiBold });
                text.Inlines.Add(new Avalonia.Controls.Documents.Run(line[2]));
                row.Children.Add(text);
                column.Children.Add(row);
            }
            return new Border { Background = Chrome.CardBg, BorderBrush = Chrome.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 14), Margin = new Thickness(0, 12, 0, 0), MaxWidth = PageWidth, HorizontalAlignment = HorizontalAlignment.Left, Child = column, Tag = "atelier-report" };
        }

        // ================================================================ après coup

        /// <summary>LA BARRE « APRÈS COUP » : ce qu'on fait d'un résultat une fois écrit. « Ouvrir » le tend au
        /// programme du système, « Montrer dans le dossier » l'y désigne, « Continuer avec… » le donne à un autre
        /// outil qui accepte ce genre de fichier (celui qui vient de l'écrire excepté).</summary>
        public static Control ResultBar(IToolHost host, IList<string> written, string selfKey)
        {
            var bar = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), Tag = "tb-result" };
            if (written == null || written.Count == 0) return bar;
            var first = written[0];
            var several = written.Count > 1;
            if (!several)
            {
                var open = ToolButtons.IconText("arrow-up-right-bold", "Ouvrir", "Ouvre " + Path.GetFileName(first) + " avec le programme de votre système", Buttons.Bar, Buttons.Look.Outline);
                open.Tag = "tb-result-open";
                open.Margin = new Thickness(0, 0, 8, 4);
                open.Click += delegate { host.OpenWithSystem(first); };
                bar.Children.Add(open);
            }
            var reveal = ToolButtons.IconText("folder-open", several ? "Ouvrir le dossier" : "Montrer dans le dossier", "Ouvre le dossier où " + (several ? "les fichiers ont été écrits" : "le fichier a été écrit"), Buttons.Bar, Buttons.Look.Outline);
            reveal.Tag = "tb-result-reveal";
            reveal.Margin = new Thickness(0, 0, 8, 4);
            reveal.Click += delegate { host.RevealInFolder(first); };
            bar.Children.Add(reveal);

            // Les outils qui prennent ce résultat : ceux qui acceptent son extension — et, pour plusieurs
            // fichiers, ceux qui en acceptent plusieurs.
            var next = new List<ToolInfo>();
            foreach (var tool in host.ToolsFor(first))
                if (tool.Key != selfKey && (!several || tool.Many)) next.Add(tool);
            if (next.Count > 0)
            {
                var go = ToolButtons.IconText("arrow-right-bold", "Continuer avec… ▾", "Donne ce résultat à un autre outil de l'Atelier", Buttons.Bar, Buttons.Look.Outline);
                go.Tag = "tb-result-continue";
                go.Margin = new Thickness(0, 0, 8, 4);
                var files = new List<string>(written);
                go.Click += delegate
                {
                    var menu = new ContextMenu { PlacementTarget = go, Placement = PlacementMode.Bottom };
                    foreach (var tool in next)
                    {
                        var key = tool.Key;
                        var item = new MenuItem { Header = tool.Title, Tag = "tb-continue:" + key };
                        if (tool.Icon != null) item.Icon = Icons.Make(tool.Icon, 14, Chrome.Ink);
                        if (tool.Text != null) ToolTip.SetTip(item, tool.Text);
                        item.Click += delegate { Avalonia.Threading.Dispatcher.UIThread.Post(delegate { var _ = host.OpenTool(key, files); }, Avalonia.Threading.DispatcherPriority.Background); };
                        menu.Items.Add(item);
                    }
                    Ui.ShowMenu(menu, go);
                };
                bar.Children.Add(go);
            }
            return bar;
        }

        /// <summary>Essais : les clés des outils que « Continuer avec… » proposerait pour ce résultat.</summary>
        public static List<string> ContinueKeys(IToolHost host, IList<string> written, string selfKey)
        {
            var keys = new List<string>();
            if (written == null || written.Count == 0) return keys;
            foreach (var tool in host.ToolsFor(written[0]))
                if (tool.Key != selfKey && (written.Count == 1 || tool.Many)) keys.Add(tool.Key);
            return keys;
        }

        // ================================================================ le lot

        /// <summary>Le dernier lot joué (essais).</summary>
        public static BatchResult LastLot;

        /// <summary>JOUE UN LOT dans « into » : une barre d'avancement, le nom du fichier en cours, « Annuler » ;
        /// puis le bilan (« 18 faits, 2 refusés », la raison de chaque refus) et la barre « après coup ». Le
        /// travail part en tâche de fond : l'écran reste vivant. « running » dit à l'outil qu'un lot tourne
        /// (il prévient si on le quitte).</summary>
        public static async Task<BatchResult> RunLot(IToolHost host, Panel into, IList<string> sources, Func<string, CancellationToken, IList<string>> one, string doing, string selfKey, Action<bool> running, Func<List<string[]>> notes = null)
        {
            into.Children.Clear();
            var cancel = new CancellationTokenSource();
            var bar = new ProgressBar { Minimum = 0, Maximum = Math.Max(1, sources.Count), Value = 0, Height = 8, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Tag = "tb-lot-bar" };
            var note = new TextBlock { Text = doing + "…", Foreground = Chrome.SoftText, Margin = new Thickness(0, 6, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = PageWidth, HorizontalAlignment = HorizontalAlignment.Left, Tag = "tb-lot-note" };
            var stop = ToolButtons.Text("Annuler", "Arrête le lot. Ce qui est déjà écrit reste ; rien n'est laissé à moitié écrit.", Buttons.Bar, Buttons.Look.Outline);
            stop.Tag = "tb-lot-cancel";
            stop.HorizontalAlignment = HorizontalAlignment.Left;
            stop.Margin = new Thickness(0, 10, 0, 0);
            stop.Click += delegate { cancel.Cancel(); stop.IsEnabled = false; note.Text = "Annulation : le fichier en cours se termine…"; };
            var box = new StackPanel { Margin = new Thickness(0, 14, 0, 0), Tag = "tb-lot" };
            box.Children.Add(bar);
            box.Children.Add(note);
            box.Children.Add(stop);
            into.Children.Add(box);
            if (running != null) running(true);
            BatchResult result;
            try
            {
                result = await Task.Run(delegate
                {
                    return Batch.Run(sources, one, cancel.Token, delegate(int done, string name)
                    {
                        Avalonia.Threading.Dispatcher.UIThread.Post(delegate
                        {
                            bar.Value = done;
                            if (name != null && !cancel.IsCancellationRequested) note.Text = doing + " : " + (done + 1) + " sur " + sources.Count + " — " + name;
                        });
                    });
                });
            }
            finally { if (running != null) running(false); }
            LastLot = result;
            into.Children.Clear();
            var lines = new List<string[]>();
            foreach (var refusal in result.Refused) lines.Add(new[] { "1", Path.GetFileName(refusal.Key), refusal.Value });
            if (notes != null) { var more = notes(); if (more != null) lines.AddRange(more); }
            if (result.Written.Count > 0) lines.Add(new[] { "0", "", "Écrit dans " + Path.GetDirectoryName(result.Written[0]) + "." });
            into.Children.Add(ReportCard(doing, Capital(result.Summary) + ".", result.Refused.Count == 0 && !result.Cancelled && result.Done > 0, lines, null));
            if (result.Written.Count > 0) into.Children.Add(ResultBar(host, result.Written, selfKey));
            // Le journal ne reçoit que l'INATTENDU : un refus prévu (verrouillé, déjà léger…) est dit à l'écran, c'est tout.
            foreach (var error in result.Errors) host.Log("lot « " + doing + " » : " + Path.GetFileName(error.Key), error.Value);
            return result;
        }

        public static string Capital(string text)
        {
            return string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1);
        }
    }
}
