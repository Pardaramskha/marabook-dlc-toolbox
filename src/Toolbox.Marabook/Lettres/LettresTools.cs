using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Marabook.App;
using Marabook.Correction;

namespace Toolbox.Lettres
{
    /// <summary>LETTRES ET LE NÉANT — convertir et ranger des textes (25/12/2026, phase 4). Quatre outils simples,
    /// sur le même plan (ToolPage). Tous passent par le document pivot de Marabook et ses lecteurs et écrivains
    /// (Toolbox.Core/Lettres) ; ce fichier ne porte que les écrans.</summary>
    internal static class LettresBox
    {
        public const string Box = "lettres";
        public const string ToolConvert = "txt-convert", ToolMerge = "txt-merge", ToolSplit = "txt-split", ToolClean = "txt-clean";
        // Les icônes : celles de Marabook, provisoires (voir IDEES.md, « Icônes à dessiner »).
        public const string IconBox = "article-bold", IconConvert = "file-text-bold", IconMerge = "list-dashes-bold", IconSplit = "scissors-bold", IconClean = "text-t-bold";

        public static readonly ToolInfo[] Tools =
        {
            new ToolInfo { Key = ToolConvert, Box = Box, Title = "Convertir un texte", Icon = IconConvert, Text = "Changer le format d'un texte : Word, OpenDocument, Markdown, texte brut, page web.", Accepts = TextConvert.Inputs, Produces = TextConvert.Outputs, Many = true },
            new ToolInfo { Key = ToolMerge, Box = Box, Title = "Fusionner des textes", Icon = IconMerge, Text = "Mettre plusieurs textes bout à bout, dans l'ordre que vous voulez : un seul fichier.", Accepts = TextConvert.Inputs, Produces = TextConvert.Outputs, Many = true },
            new ToolInfo { Key = ToolSplit, Box = Box, Title = "Découper un manuscrit", Icon = IconSplit, Text = "Un fichier par chapitre : le texte se coupe à chaque titre de premier niveau.", Accepts = TextConvert.Inputs, Produces = TextConvert.Outputs, Many = false },
            new ToolInfo { Key = ToolClean, Box = Box, Title = "Nettoyer la typographie", Icon = IconClean, Text = "Espaces, apostrophes, guillemets, tirets, points de suspension : remis d'aplomb.", Accepts = TextConvert.Inputs, Produces = new[] { ".docx", ".odt", ".md", ".txt" }, Many = true }
        };

        public static ITool Create(string key, IToolHost host)
        {
            switch (key)
            {
                case ToolConvert: return new ConvertTextTool(host);
                case ToolMerge: return new MergeTextTool(host);
                case ToolSplit: return new SplitTextTool(host);
                case ToolClean: return new CleanTextTool(host);
                default: return null;
            }
        }
    }

    /// <summary>Ce que les quatre outils de textes ont en commun : la liste des formats de sortie, et la LECTURE EN
    /// AVANCE de chaque fichier donné (en tâche de fond) — pour dire, avant d'écrire quoi que ce soit, combien
    /// de mots il porte et ce qui ne pourra pas suivre.</summary>
    internal abstract class TextToolPage : ToolPage
    {
        internal sealed class Probe
        {
            public bool Ready;
            public string Error;
            public LoadedText Text;
            public int Words;
        }

        protected readonly Dictionary<string, Probe> Probes = new Dictionary<string, Probe>();
        protected ComboBox Format;

        protected TextToolPage(string key, IToolHost host) : base(key, host) { }

        protected override string[] Accepts { get { return TextConvert.Inputs; } }
        protected override string Kind { get { return "Textes"; } }

        protected string TargetExtension { get { return Format == null || Format.SelectedIndex < 0 ? ".docx" : TextConvert.Outputs[Format.SelectedIndex]; } }

        /// <summary>« Word », « Markdown »… : le format visé, dans le libellé du bouton principal.</summary>
        protected static string Short(string extension)
        {
            var label = TextConvert.Label(extension);
            var at = label.IndexOf(" (", StringComparison.Ordinal);
            return at > 0 ? label.Substring(0, at) : label;
        }

        protected void AddFormat(StackPanel into, string label, string tag)
        {
            var row = ToolKit.Row();
            row.Children.Add(ToolKit.Label(label));
            var labels = new List<string>();
            foreach (var extension in TextConvert.Outputs) labels.Add(TextConvert.Label(extension));
            Format = ToolKit.Choice(tag, 0, labels.ToArray());
            Format.MinWidth = 230;
            Format.SelectionChanged += delegate { Say(null, false, false); RebuildFiles(); };
            row.Children.Add(Format);
            into.Children.Add(row);
        }

        protected Probe ProbeOf(string file)
        {
            Probe probe;
            return Probes.TryGetValue(file, out probe) ? probe : null;
        }

        /// <summary>Lit en avance les fichiers qui ne l'ont pas encore été.</summary>
        protected override void Refresh()
        {
            foreach (var file in Files)
            {
                if (Probes.ContainsKey(file)) continue;
                var probe = new Probe();
                Probes[file] = probe;
                var path = file;
                Task.Run(delegate
                {
                    try
                    {
                        var text = TextConvert.Read(path);
                        probe.Text = text;
                        foreach (var paragraph in text.Document.Paragraphs) probe.Words += TextTools.WordCount(paragraph.ToPlainText());
                    }
                    catch (BatchRefusal refusal) { probe.Error = refusal.Message; }
                    catch (Exception error) { probe.Error = Batch.Reason(error); }
                    probe.Ready = true;
                    Avalonia.Threading.Dispatcher.UIThread.Post(delegate { if (Files.Contains(path)) RebuildFiles(); });
                });
            }
        }

        protected override string Detail(string file)
        {
            var probe = ProbeOf(file);
            if (probe == null || !probe.Ready) return "Lecture…";
            if (probe.Error != null) return "Illisible : " + probe.Error;
            var text = ToolKit.Count(probe.Words, "mot", "mots");
            var losses = LossesFor(probe);
            return losses.Length == 0 ? text : text + " — " + losses;
        }

        /// <summary>Ce qui ne suivra pas, pour ce fichier et le format visé.</summary>
        protected virtual string LossesFor(Probe probe)
        {
            var losses = new TextLosses();
            losses.Add(probe.Text.Losses);
            losses.Add(TextConvert.LossesTo(probe.Text, TargetExtension));
            return losses.Sentence;
        }

        /// <summary>Tous les fichiers donnés sont lus (ou refusés).</summary>
        internal bool ProbesReady
        {
            get
            {
                foreach (var file in Files) { var probe = ProbeOf(file); if (probe == null || !probe.Ready) return false; }
                return true;
            }
        }

        protected static string Losses(LoadedText text, string extension)
        {
            var losses = new TextLosses();
            losses.Add(text.Losses);
            losses.Add(TextConvert.LossesTo(text, extension));
            return losses.Sentence;
        }
    }

    // ==================================================================== convertir

    internal sealed class ConvertTextTool : TextToolPage
    {
        public ConvertTextTool(IToolHost host) : base(LettresBox.ToolConvert, host) { Compose(); }

        protected override string Title { get { return "Convertir un texte"; } }
        protected override string[] Intro
        {
            get
            {
                return new[]
                {
                    "Change le format d'un texte. En entrée : Word, OpenDocument, RTF, Markdown ou texte brut. En sortie : Word, OpenDocument, Markdown, texte brut ou page web. Chaque fichier converti s'écrit sous un nouveau nom, dans le dossier que vous choisissez ; les originaux ne bougent pas.",
                    "Le texte, ses titres, ses listes, ses notes et ses images suivent. Les tableaux et les liens ne suivent pas tels quels : chaque fichier vous dit, avant d'écrire, ce qui ne pourra pas suivre."
                };
            }
        }

        protected override void BuildOptions(StackPanel into) { AddFormat(into, "Convertir en :", "txt-format"); }

        protected override string MainLabel()
        {
            return Files.Count == 0 ? "Convertir…" : "Convertir " + ToolKit.Count(Files.Count, "texte", "textes") + " en " + Short(TargetExtension) + "…";
        }

        protected override string MainTip { get { return "Écrit chaque texte au format choisi, dans le dossier que vous indiquez. Les originaux ne bougent pas."; } }

        protected override async Task Run()
        {
            var folder = await Host.PickFolder("Où écrire les textes convertis");
            if (folder == null) return;
            var extension = TargetExtension;
            var notes = new List<string[]>();
            await Lot(new List<string>(Files), delegate(string source, CancellationToken token)
            {
                if (string.Equals(Path.GetExtension(source), extension, StringComparison.OrdinalIgnoreCase))
                    throw new BatchRefusal("déjà au format " + Short(extension) + ".");
                var text = TextConvert.Read(source);
                var target = SafeFile.Free(folder, Path.GetFileNameWithoutExtension(source), extension);
                SafeFile.Write(target, delegate(string partial) { TextConvert.Write(text, partial); }, token);
                var lost = Losses(text, extension);
                if (lost.Length > 0) lock (notes) notes.Add(new[] { "1", Path.GetFileName(source), lost });
                return new[] { target };
            }, "Convertir " + ToolKit.Count(Files.Count, "texte", "textes") + " en " + Short(extension), delegate { return notes; });
        }
    }

    // ==================================================================== fusionner

    internal sealed class MergeTextTool : TextToolPage
    {
        private CheckBox _breaks;

        public MergeTextTool(IToolHost host) : base(LettresBox.ToolMerge, host) { Compose(); }

        protected override string Title { get { return "Fusionner des textes"; } }
        protected override bool Ordered { get { return true; } }
        protected override string[] Intro
        {
            get { return new[] { "Met plusieurs textes bout à bout, dans l'ordre de la liste : un seul fichier s'écrit, les originaux ne bougent pas. Les formats peuvent être mêlés — un chapitre en Word, un autre en Markdown." }; }
        }

        protected override void BuildOptions(StackPanel into)
        {
            AddFormat(into, "Écrire en :", "txt-format");
            _breaks = new CheckBox { Content = "Commencer chaque fichier sur une nouvelle page", IsChecked = true, Margin = new Thickness(0, 10, 0, 0), Tag = "txt-merge-breaks" };
            _breaks.IsCheckedChanged += delegate { if (Files.Count > 1) Unsaved = true; Say(null, false, false); };
            into.Children.Add(_breaks);
        }

        protected override bool CanRun() { return Files.Count > 1; }

        protected override string MainLabel()
        {
            return Files.Count < 2 ? "Fusionner… (ajoutez au moins deux textes)" : "Fusionner " + Files.Count + " textes en " + Short(TargetExtension) + "…";
        }

        protected override string MainTip { get { return "Écrit les textes de la liste, dans cet ordre, dans un seul nouveau fichier"; } }

        protected override async Task Run()
        {
            var extension = TargetExtension;
            var target = await Host.PickSave("Enregistrer le texte fusionné", TextConvert.Label(extension) + "|*" + extension, Path.GetFileNameWithoutExtension(Files[0]) + " (fusionné)" + extension);
            if (target == null) return;
            if (!string.Equals(Path.GetExtension(target), extension, StringComparison.OrdinalIgnoreCase)) target += extension;
            foreach (var file in Files)
                if (SafeFile.Same(file, target)) { Say("Le texte fusionné ne peut pas remplacer un des fichiers de la liste : choisissez un autre nom.", false, true); return; }
            var sources = new List<string>(Files);
            var breaks = _breaks.IsChecked == true;
            List<KeyValuePair<string, string>> refused = null;
            LoadedText merged = null;
            string problem = null;
            await Work("Fusion de " + sources.Count + " textes", delegate
            {
                try
                {
                    merged = TextTools.Merge(sources, breaks, out refused);
                    if (merged != null && sources.Count - refused.Count >= 1) SafeFile.Write(target, delegate(string partial) { TextConvert.Write(merged, partial); });
                }
                catch (BatchRefusal refusal) { problem = refusal.Message; }
                catch (IOException error) { problem = Batch.Reason(error); }
                catch (UnauthorizedAccessException error) { problem = Batch.Reason(error); }
                return true;
            });
            if (problem != null || merged == null) { Say("Les textes n'ont pas pu être fusionnés : " + (problem ?? "aucun n'a pu être lu."), false, true); return; }
            var lines = new List<string[]>();
            foreach (var refusal in refused) lines.Add(new[] { "1", Path.GetFileName(refusal.Key), refusal.Value });
            var lost = Losses(merged, extension);
            if (lost.Length > 0) lines.Add(new[] { "1", "", lost });
            var done = sources.Count - refused.Count;
            Done(ToolKit.Count(done, "texte fusionné", "textes fusionnés") + (refused.Count > 0 ? ", " + ToolKit.Count(refused.Count, "refusé", "refusés") : "") + " : " + target + ".", new[] { target }, lines);
        }
    }

    // ==================================================================== découper

    internal sealed class SplitTextTool : TextToolPage
    {
        private List<TextPiece> _pieces = new List<TextPiece>();
        private string _formatFor;

        public SplitTextTool(IToolHost host) : base(LettresBox.ToolSplit, host) { Compose(); }

        protected override string Title { get { return "Découper un manuscrit"; } }
        protected override bool Many { get { return false; } }
        protected override string[] Intro
        {
            get { return new[] { "Coupe un texte à chaque titre de premier niveau : un fichier par chapitre, numéroté dans l'ordre. Ce qui précède le premier titre forme un fichier « Début ». Le manuscrit d'origine reste entier." }; }
        }

        protected override void BuildOptions(StackPanel into) { AddFormat(into, "Écrire les morceaux en :", "txt-format"); }

        internal IReadOnlyList<TextPiece> PiecesForProbe { get { return _pieces; } }

        protected override void Refresh()
        {
            base.Refresh();
            PreviewPanel.Children.Clear();
            _pieces = new List<TextPiece>();
            if (Files.Count == 0) return;
            var probe = ProbeOf(Files[0]);
            if (probe == null || !probe.Ready || probe.Error != null) return;
            // Par défaut, les morceaux gardent le format du manuscrit quand on sait l'écrire.
            if (_formatFor != Files[0])
            {
                _formatFor = Files[0];
                var at = Array.IndexOf(TextConvert.Outputs, (Path.GetExtension(Files[0]) ?? "").ToLowerInvariant());
                if (at >= 0 && Format.SelectedIndex != at) { Format.SelectedIndex = at; return; } // le changement rappelle Refresh
            }
            _pieces = TextTools.Pieces(probe.Text);
            PreviewPanel.Children.Add(ToolKit.Heading("Aperçu"));
            if (_pieces.Count < 2)
            {
                PreviewPanel.Children.Add(new TextBlock { Text = _pieces.Count == 0 ? "Ce texte est vide." : "Ce texte n'a pas de titre de premier niveau (ou un seul) : il n'y a rien à découper. Dans Word ou LibreOffice, donnez à vos titres de chapitre le style « Titre 1 ».", Foreground = Chrome.Warn, TextWrapping = TextWrapping.Wrap, MaxWidth = ToolKit.PageWidth, Tag = "txt-split-none" });
                RebuildMain();
                return;
            }
            var extension = TargetExtension;
            var shown = Math.Min(_pieces.Count, 40);
            for (var i = 0; i < shown; i++)
                PreviewPanel.Children.Add(new TextBlock { Text = _pieces[i].FileStem + extension + "  —  " + ToolKit.Count(_pieces[i].Words, "mot", "mots"), Foreground = Chrome.Ink, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0), Tag = "txt-split-piece" });
            if (_pieces.Count > shown) PreviewPanel.Children.Add(new TextBlock { Text = "… et " + (_pieces.Count - shown) + " autres.", Foreground = Chrome.SoftText, Margin = new Thickness(0, 2, 0, 0) });
            RebuildMain();
        }

        protected override bool CanRun() { return _pieces.Count > 1; }

        protected override string MainLabel()
        {
            return _pieces.Count < 2 ? "Découper…" : "Découper en " + _pieces.Count + " fichiers " + Short(TargetExtension) + "…";
        }

        protected override string MainTip { get { return "Écrit un fichier par chapitre, dans le dossier que vous indiquez. Le manuscrit d'origine reste entier."; } }

        protected override async Task Run()
        {
            var probe = ProbeOf(Files[0]);
            if (probe == null || probe.Text == null || _pieces.Count < 2) return;
            var folder = await Host.PickFolder("Où écrire les morceaux");
            if (folder == null) return;
            var extension = TargetExtension;
            var text = probe.Text;
            var pieces = new Dictionary<string, TextPiece>();
            var names = new List<string>();
            foreach (var piece in _pieces) { pieces[piece.FileStem] = piece; names.Add(piece.FileStem); }
            var lost = Losses(text, extension);
            await Lot(names, delegate(string name, CancellationToken token)
            {
                var part = TextTools.Piece(text, pieces[name]);
                var target = SafeFile.Free(folder, name, extension);
                SafeFile.Write(target, delegate(string partial) { TextConvert.Write(part, partial); }, token);
                return new[] { target };
            }, "Découper " + Path.GetFileName(Files[0]) + " en " + names.Count + " fichiers", delegate { return lost.Length == 0 ? null : new List<string[]> { new[] { "1", "", lost } }; });
        }
    }

    // ==================================================================== nettoyer la typographie

    internal sealed class CleanTextTool : TextToolPage
    {
        private ComboBox _preset;
        private int _generation;
        internal TypoReport LastReport;

        public CleanTextTool(IToolHost host) : base(LettresBox.ToolClean, host) { Compose(); }

        protected override string Title { get { return "Nettoyer la typographie"; } }
        protected override string[] Intro
        {
            get
            {
                return new[]
                {
                    "Remet d'aplomb la typographie d'un texte, avec les règles de Marabook : espaces en trop, apostrophes droites, guillemets, tirets de dialogue, points de suspension, espaces insécables devant la ponctuation haute. Chaque texte nettoyé s'écrit sous un nouveau nom ; l'original ne bouge pas.",
                    "L'aperçu montre ce qui changerait dans le premier fichier, avant d'écrire quoi que ce soit."
                };
            }
        }

        protected override void BuildOptions(StackPanel into)
        {
            var row = ToolKit.Row();
            row.Children.Add(ToolKit.Label("Règles :"));
            _preset = ToolKit.Choice("txt-clean-preset", 0, "Typographie française soignée", "Souple — espaces fines partout", "Minimale — espaces, apostrophes, points de suspension");
            _preset.MinWidth = 330;
            _preset.SelectionChanged += delegate { Say(null, false, false); Refresh(); };
            row.Children.Add(_preset);
            into.Children.Add(row);
        }

        private TypographyOptions OptionsNow()
        {
            return new TypographyOptions { Preset = _preset.SelectedIndex == 1 ? "souple" : _preset.SelectedIndex == 2 ? "minimal" : "in" };
        }

        /// <summary>Le format de sortie : celui du fichier quand on sait l'écrire, sinon Word.</summary>
        private static string OutputOf(string source)
        {
            var extension = (Path.GetExtension(source) ?? "").ToLowerInvariant();
            return extension == ".docx" || extension == ".odt" || extension == ".md" || extension == ".txt" ? extension : ".docx";
        }

        protected override string LossesFor(Probe probe)
        {
            var losses = new TextLosses();
            losses.Add(probe.Text.Losses);
            return losses.Sentence;
        }

        protected override void Refresh()
        {
            base.Refresh();
            if (_preset == null) return;
            var generation = ++_generation;
            PreviewPanel.Children.Clear();
            LastReport = null;
            if (Files.Count == 0) return;
            var probe = ProbeOf(Files[0]);
            if (probe == null || !probe.Ready || probe.Error != null) return;
            var options = OptionsNow();
            var text = probe.Text;
            var name = Path.GetFileName(Files[0]);
            Task.Run(delegate
            {
                TypoReport report;
                try { report = TextTools.Clean(text, options); }
                catch (Exception error) { Host.Log("aperçu du nettoyage typographique de " + name, error); return; }
                Avalonia.Threading.Dispatcher.UIThread.Post(delegate
                {
                    if (generation != _generation) return;
                    LastReport = report;
                    PreviewPanel.Children.Clear();
                    PreviewPanel.Children.Add(ToolKit.Heading("Aperçu — " + name));
                    if (report.Changes.Count == 0)
                    {
                        PreviewPanel.Children.Add(new TextBlock { Text = "Rien à corriger : la typographie de ce texte est déjà propre.", Foreground = Chrome.Ok, Tag = "txt-clean-none" });
                        return;
                    }
                    var counts = new List<string>();
                    foreach (var counter in report.Counters) if (counter.Value > 0) counts.Add(counter.Key + " : " + counter.Value);
                    PreviewPanel.Children.Add(new TextBlock { Text = ToolKit.Count(report.Changes.Count, "paragraphe changerait", "paragraphes changeraient") + (counts.Count > 0 ? " — " + string.Join(", ", counts.ToArray()) : "") + ".", Foreground = Chrome.Ink, TextWrapping = TextWrapping.Wrap, MaxWidth = ToolKit.PageWidth, Tag = "txt-clean-summary" });
                    var shown = Math.Min(report.Changes.Count, 8);
                    for (var i = 0; i < shown; i++)
                    {
                        string before, after;
                        Around(report.Changes[i].Before, report.Changes[i].After, out before, out after);
                        var card = new StackPanel();
                        card.Children.Add(new TextBlock { Text = "Avant : " + Visible(before), Foreground = Chrome.SoftText, TextWrapping = TextWrapping.Wrap, Tag = "txt-clean-before" });
                        card.Children.Add(new TextBlock { Text = "Après : " + Visible(after), Foreground = Chrome.Ink, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), Tag = "txt-clean-after" });
                        PreviewPanel.Children.Add(new Border { Background = Chrome.CardBg, BorderBrush = Chrome.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 6, 0, 0), Child = card });
                    }
                    if (report.Changes.Count > shown) PreviewPanel.Children.Add(new TextBlock { Text = "… et " + (report.Changes.Count - shown) + " autres paragraphes.", Foreground = Chrome.SoftText, Margin = new Thickness(0, 6, 0, 0) });
                    PreviewPanel.Children.Add(new TextBlock { Text = "Dans l'aperçu, ⎵ marque une espace insécable et ˽ une espace fine insécable.", Foreground = Chrome.FaintText, FontSize = 12, Margin = new Thickness(0, 6, 0, 0) });
                });
            });
        }

        /// <summary>Une fenêtre de texte autour du premier écart : un long paragraphe ne noie pas la correction.</summary>
        private static void Around(string before, string after, out string shownBefore, out string shownAfter)
        {
            var at = 0;
            while (at < before.Length && at < after.Length && before[at] == after[at]) at++;
            var start = Math.Max(0, at - 50);
            shownBefore = (start > 0 ? "…" : "") + Cut(before, start, 150);
            shownAfter = (start > 0 ? "…" : "") + Cut(after, start, 150);
        }

        private static string Cut(string text, int start, int length)
        {
            if (start >= text.Length) return "";
            return text.Length - start <= length ? text.Substring(start) : text.Substring(start, length) + "…";
        }

        /// <summary>Rend visibles les espaces qu'on ne distingue pas à l'œil.</summary>
        private static string Visible(string text) { return text.Replace('\u00A0', '⎵').Replace('\u202F', '˽'); }

        protected override string MainLabel()
        {
            return Files.Count == 0 ? "Nettoyer…" : "Nettoyer " + ToolKit.Count(Files.Count, "texte", "textes") + "…";
        }

        protected override string MainTip { get { return "Écrit une copie nettoyée de chaque texte, dans le dossier que vous indiquez. Les originaux ne bougent pas."; } }

        protected override async Task Run()
        {
            var folder = await Host.PickFolder("Où écrire les textes nettoyés");
            if (folder == null) return;
            var options = OptionsNow();
            var notes = new List<string[]>();
            await Lot(new List<string>(Files), delegate(string source, CancellationToken token)
            {
                var text = TextConvert.Read(source);
                var report = TextTools.Clean(text, options);
                if (report.Changes.Count == 0) throw new BatchRefusal("rien à corriger : sa typographie est déjà propre.");
                var extension = OutputOf(source);
                var target = SafeFile.Free(folder, Path.GetFileNameWithoutExtension(source) + " (nettoyé)", extension);
                SafeFile.Write(target, delegate(string partial) { TextConvert.Write(report.Cleaned, partial); }, token);
                var note = ToolKit.Count(report.Changes.Count, "paragraphe corrigé", "paragraphes corrigés") + ".";
                var lost = Losses(text, extension);
                if (lost.Length > 0) note += " " + lost;
                if (!string.Equals(Path.GetExtension(source), extension, StringComparison.OrdinalIgnoreCase)) note += " Écrit en " + Short(extension) + " (le RTF ne s'écrit pas).";
                lock (notes) notes.Add(new[] { lost.Length > 0 ? "1" : "0", Path.GetFileName(source), note });
                return new[] { target };
            }, "Nettoyer " + ToolKit.Count(Files.Count, "texte", "textes"), delegate { return notes; });
        }
    }
}
