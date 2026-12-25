using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Marabook.App;

namespace Toolbox
{
    /// <summary>LA PAGE D'UN OUTIL (25/12/2026, phase 3) — le même plan pour tous les outils des boîtes « Lettres
    /// et le néant » et « Imagie-noire » : ce que fait l'outil (une phrase), le dépôt des fichiers, leur liste,
    /// les réglages, l'aperçu, UN bouton principal qui dit ce qu'il fait, puis le résultat. Chaque outil ne
    /// décrit que ce qui lui est propre (ses réglages, son aperçu, son travail) ; le reste est ici, une fois :
    /// choisir ou déposer des fichiers, les retirer, les réordonner, l'avancement, l'annulation, le bilan, la
    /// barre « après coup », et prévenir avant de quitter un travail en cours.</summary>
    internal abstract class ToolPage : DockPanel, ITool
    {
        protected readonly IToolHost Host;
        protected readonly string Key;
        protected readonly List<string> Files = new List<string>();
        private readonly StackPanel _page, _files, _mainHolder, _outcome;
        private readonly ScrollViewer _scroll;
        private readonly TextBlock _status;
        private Button _choose;
        protected StackPanel Options, PreviewPanel;
        protected bool Running;
        /// <summary>Un ordre ou un réglage composé ici, pas encore écrit (les outils à un seul résultat).</summary>
        protected bool Unsaved;
        internal string LastStatus = "";
        internal bool LastOk;
        internal List<string> LastWritten = new List<string>();
        internal BatchResult LastLot;

        // — Ce que chaque outil dit de lui.
        protected abstract string Title { get; }
        protected abstract string[] Intro { get; }
        protected abstract string[] Accepts { get; }
        /// <summary>« Textes », « Images » : le nom du filtre du sélecteur de fichiers.</summary>
        protected abstract string Kind { get; }
        protected virtual bool Many { get { return true; } }
        /// <summary>L'ordre de la liste compte : chaque ligne a ses boutons Monter et Descendre.</summary>
        protected virtual bool Ordered { get { return false; } }
        protected abstract void BuildOptions(StackPanel into);
        /// <summary>Le libellé du bouton principal, selon les fichiers donnés : « Convertir 12 images… ».</summary>
        protected abstract string MainLabel();
        protected abstract string MainTip { get; }
        protected abstract Task Run();
        /// <summary>La liste des fichiers ou un réglage a changé : l'outil rafraîchit son aperçu.</summary>
        protected virtual void Refresh() { }
        /// <summary>Une ligne sous le nom du fichier (ce qui se perdra, sa taille…), ou null.</summary>
        protected virtual string Detail(string file) { return null; }

        protected ToolPage(string key, IToolHost host)
        {
            Key = key;
            Host = host;
            Tag = "toolpage:" + key;
            _page = new StackPanel { Margin = new Thickness(28, 14, 28, 24) };
            _scroll = new ScrollViewer { Content = _page, [ScrollViewer.HorizontalScrollBarVisibilityProperty] = ScrollBarVisibility.Disabled, [ScrollViewer.VerticalScrollBarVisibilityProperty] = ScrollBarVisibility.Auto };
            Children.Add(_scroll);
            _files = new StackPanel { Margin = new Thickness(0, 10, 0, 0), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left, Tag = "tb-files" };
            Options = new StackPanel { MaxWidth = ToolKit.PageWidth, HorizontalAlignment = HorizontalAlignment.Left, Tag = "tb-options" };
            PreviewPanel = new StackPanel { MaxWidth = ToolKit.PageWidth, HorizontalAlignment = HorizontalAlignment.Left, Tag = "tb-preview" };
            _mainHolder = new StackPanel { Margin = new Thickness(0, 16, 0, 0), Tag = "tb-main-holder" };
            _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0), MaxWidth = ToolKit.PageWidth, HorizontalAlignment = HorizontalAlignment.Left, IsVisible = false, Tag = "tb-status" };
            _outcome = new StackPanel { Tag = "tb-outcome" };
        }

        /// <summary>À appeler à la fin du constructeur de l'outil : la page se compose (ses réglages lisent les champs de l'outil).</summary>
        protected void Compose()
        {
            foreach (var paragraph in Intro) _page.Children.Add(ToolKit.Paragraph(paragraph));
            var what = Many ? "des " + Kind.ToLowerInvariant() : "un fichier";
            _choose = ToolButtons.IconText(Many ? "plus-bold" : "folder-open", Many ? "Ajouter " + what + "…" : "Choisir un fichier…", "Choisir " + what + " sur le disque — ou déposez-les ici. Ils ne sont jamais modifiés.", Buttons.Bar, Buttons.Look.Primary);
            _choose.Tag = "tb-choose";
            _choose.HorizontalAlignment = HorizontalAlignment.Left;
            _choose.Margin = new Thickness(0, 4, 0, 0);
            _choose.Click += async delegate
            {
                if (Running) return;
                if (Many)
                {
                    var paths = await Host.PickOpenMany("Ajouter " + what, Filter());
                    if (paths != null && paths.Count > 0) Open(paths);
                }
                else
                {
                    var path = await Host.PickOpen("Choisir un fichier", Filter());
                    if (path != null) Open(new[] { path });
                }
            };
            _page.Children.Add(_choose);
            // Une longue liste défile dans son cadre : les réglages et le bouton principal restent à portée de vue.
            _page.Children.Add(new ScrollViewer { Content = _files, MaxHeight = 236, HorizontalAlignment = HorizontalAlignment.Left, [ScrollViewer.HorizontalScrollBarVisibilityProperty] = ScrollBarVisibility.Disabled, [ScrollViewer.VerticalScrollBarVisibilityProperty] = ScrollBarVisibility.Auto, Tag = "tb-files-scroll" });
            _page.Children.Add(Options);
            BuildOptions(Options);
            _page.Children.Add(PreviewPanel);
            _page.Children.Add(_mainHolder);
            _page.Children.Add(_status);
            _page.Children.Add(_outcome);
            RebuildFiles();
        }

        private string Filter()
        {
            var patterns = new List<string>();
            foreach (var extension in Accepts) patterns.Add("*" + extension);
            return Kind + "|" + string.Join(";", patterns.ToArray());
        }

        protected bool Accepted(string path)
        {
            var extension = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            return Array.IndexOf(Accepts, extension) >= 0;
        }

        // ================================================================ ITool

        public Control View { get { return this; } }

        /// <summary>Des fichiers donnés à l'outil : le sélecteur, un dépôt, « Continuer avec… ».</summary>
        public void Open(IReadOnlyList<string> files)
        {
            if (files == null || Running) return;
            var refused = 0;
            if (!Many) Files.Clear();
            foreach (var file in files)
            {
                if (!Accepted(file)) { refused++; continue; }
                if (Files.Exists(delegate(string known) { return SafeFile.Same(known, file); })) continue;
                Files.Add(file);
                if (!Many) break;
            }
            Unsaved = Ordered && Files.Count > 1;
            Say(refused == 0 ? null : (refused == 1 ? "1 fichier n'est pas d'un format que cet outil lit : il a été laissé de côté." : refused + " fichiers ne sont pas d'un format que cet outil lit : ils ont été laissés de côté."), false, refused > 0);
            RebuildFiles();
        }

        public virtual string PendingWork
        {
            get
            {
                if (Running) return "le travail en cours de « " + Title + " »";
                return Unsaved ? "« " + Title + " »" : null;
            }
        }

        public void Release()
        {
            if (Running) return;
            Files.Clear();
            Unsaved = false;
            Say(null, false, false);
            RebuildFiles();
        }

        // ================================================================ la liste des fichiers

        protected void RebuildFiles()
        {
            _files.Children.Clear();
            for (var i = 0; i < Files.Count; i++)
            {
                var index = i;
                var file = Files[i];
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4), Tag = "tb-file:" + i };
                var remove = ToolButtons.Icon("x-bold", "Retirer " + Path.GetFileName(file) + " de la liste (le fichier reste sur le disque)", Buttons.Compact, Buttons.Look.Calm);
                remove.Tag = "tb-file-remove:" + i;
                remove.Click += delegate { if (Running) return; Files.RemoveAt(index); Unsaved = Ordered && Files.Count > 1; Say(null, false, false); RebuildFiles(); };
                SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                if (Ordered)
                {
                    var down = ToolButtons.Icon("caret-down-bold", "Descendre " + Path.GetFileName(file) + " d'un rang", Buttons.Compact, Buttons.Look.Calm);
                    down.Tag = "tb-file-down:" + i;
                    down.IsEnabled = i < Files.Count - 1;
                    down.Click += delegate { Move(index, 1); };
                    SetDock(down, Dock.Right);
                    row.Children.Add(down);
                    var up = ToolButtons.Icon("caret-up-bold", "Monter " + Path.GetFileName(file) + " d'un rang", Buttons.Compact, Buttons.Look.Calm);
                    up.Tag = "tb-file-up:" + i;
                    up.IsEnabled = i > 0;
                    up.Click += delegate { Move(index, -1); };
                    SetDock(up, Dock.Right);
                    row.Children.Add(up);
                }
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var name = (Ordered ? (i + 1) + ". " : "") + Path.GetFileName(file);
                text.Children.Add(new TextBlock { Text = name, Foreground = Chrome.Ink, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, Tag = "tb-file-name" });
                var detail = Detail(file);
                if (!string.IsNullOrEmpty(detail)) text.Children.Add(new TextBlock { Text = detail, Foreground = Chrome.SoftText, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Tag = "tb-file-detail" });
                row.Children.Add(text);
                _files.Children.Add(new Border { Background = Chrome.CardBg, BorderBrush = Chrome.Border, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 6, 6, 6), Margin = new Thickness(0, 0, 0, 4), Child = row });
            }
            if (Files.Count == 0)
                _files.Children.Add(new TextBlock { Text = Many ? "Ajoutez " + "des " + Kind.ToLowerInvariant() + ", ou déposez-les ici." : "Choisissez un fichier, ou déposez-le ici.", Foreground = Chrome.SoftText, Tag = "tb-files-empty" });
            RebuildMain();
            Refresh();
        }

        private void Move(int index, int step)
        {
            if (Running || index + step < 0 || index + step >= Files.Count) return;
            var file = Files[index];
            Files.RemoveAt(index);
            Files.Insert(index + step, file);
            Unsaved = Files.Count > 1;
            Say(null, false, false);
            RebuildFiles();
        }

        /// <summary>Le bouton principal se refait à chaque changement : son libellé dit ce qu'il va faire.</summary>
        protected void RebuildMain()
        {
            _mainHolder.Children.Clear();
            var main = ToolButtons.IconText("file-arrow-down-bold", MainLabel(), MainTip, Buttons.Bar, Buttons.Look.Primary);
            main.Tag = "tb-main";
            main.HorizontalAlignment = HorizontalAlignment.Left;
            main.IsEnabled = Files.Count > 0 && !Running && CanRun();
            main.Click += async delegate
            {
                if (Running || Files.Count == 0) return;
                try { await Run(); }
                catch (Exception error)
                {
                    // Rien d'attendu n'arrive jusqu'ici : au journal, et une phrase claire à l'écran.
                    Host.Log("outil « " + Title + " »", error);
                    Running = false;
                    Say("Le travail n'a pas pu se faire : " + Batch.Reason(error), false, true);
                    RebuildMain();
                }
            };
            _mainHolder.Children.Add(main);
        }

        protected virtual bool CanRun() { return true; }

        // ================================================================ dire, écrire, jouer un lot

        protected void Say(string text, bool ok, bool problem)
        {
            LastStatus = text ?? "";
            LastOk = ok;
            _status.Text = text ?? "";
            _status.Foreground = problem ? (IBrush)Chrome.Danger : ok ? Chrome.Ok : Chrome.SoftText;
            _status.IsVisible = !string.IsNullOrEmpty(text);
            if (!Running) _outcome.Children.Clear();
        }

        /// <summary>Le résultat est écrit : le statut le dit, la barre « après coup » le propose.</summary>
        protected void Done(string text, IList<string> written, List<string[]> lines = null)
        {
            Say(text, true, false);
            LastWritten = new List<string>(written);
            Unsaved = false;
            if (lines != null && lines.Count > 0) _outcome.Children.Add(ToolKit.ReportCard(Title, text, false, lines, null));
            if (written.Count > 0) _outcome.Children.Add(ToolKit.ResultBar(Host, written, Key));
            ShowOutcome();
        }

        /// <summary>Le résultat vient sous les yeux : la page défile jusqu'à lui (il s'écrit sous le bouton, parfois hors de vue).</summary>
        private void ShowOutcome()
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(delegate { if (_outcome.Children.Count > 0) _scroll.ScrollToEnd(); }, Avalonia.Threading.DispatcherPriority.Background);
        }

        /// <summary>Joue un lot (un travail par élément de « sources »), avec avancement, annulation et bilan.
        /// « notes » : des lignes à ajouter au bilan une fois le lot fini (ce qui s'est perdu en route…).</summary>
        protected async Task<BatchResult> Lot(IList<string> sources, Func<string, CancellationToken, IList<string>> one, string doing, Func<List<string[]>> notes = null)
        {
            Say(null, false, false);
            Running = true;
            RebuildMain();
            BatchResult result;
            try { result = await ToolKit.RunLot(Host, _outcome, sources, one, doing, Key, null, notes); }
            finally { Running = false; }
            LastLot = result;
            LastWritten = new List<string>(result.Written);
            LastOk = result.Done > 0 && result.Refused.Count == 0 && !result.Cancelled;
            LastStatus = result.Summary;
            if (result.Done > 0) Unsaved = false;
            RebuildMain();
            ShowOutcome();
            return result;
        }

        /// <summary>Un seul travail long, hors lot (une fusion, un PDF) : l'écran reste vivant, le bouton se grise.</summary>
        protected async Task<T> Work<T>(string doing, Func<T> work)
        {
            Say(doing + "…", false, false);
            Running = true;
            RebuildMain();
            try { return await Task.Run(work); }
            finally { Running = false; RebuildMain(); }
        }

        // — Essais.
        internal IReadOnlyList<string> FilesForProbe { get { return Files; } }
    }
}
