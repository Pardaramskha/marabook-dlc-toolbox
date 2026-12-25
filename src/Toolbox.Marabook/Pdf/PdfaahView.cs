using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Marabook.App;

namespace Toolbox.Pdf
{
    /// <summary>PDFAAH — LES OUTILS PDF (déménagés de Marabook le 24/12/2026, à
    /// fonctions égales). Dans Marabook 2.0.0 ils étaient des écrans de la page
    /// Atelier (AtelierView) ; ici, chaque outil ouvert est UN PdfaahView : la
    /// page défilante de l'outil (ou la grille de Chop-Chop), que l'Atelier pose
    /// sous son fil d'Ariane. Les écrans eux-mêmes sont repris tels quels
    /// (PdfaahView.Tools.cs) ; ce fichier ne porte que ce qui change en passant
    /// de l'Atelier au module : la table des outils, l'hôte (IToolHost) à la
    /// place des sélecteurs et de l'historique internes, et le contrat ITool.
    /// Le même PdfaahView, fabriqué avec la clé de la boîte, n'est que le pied
    /// de la boîte : ses composants téléchargeables (PdfPig, PDFium).</summary>
    public sealed partial class PdfaahView : DockPanel, ITool, IToolUndo
    {
        // Les icônes : celles de Marabook 2.0.0, provisoires (voir AVANCEMENT.md).
        public const string IconModeList = "list", IconModeGrid = "grid", IconModeSpreads = "book-open-text-bold";
        public const string IconPdfaah = "document-file", IconPdfPig = "file-arrow-down-bold", IconPdfium = "gear-six-bold",
            IconUnlocker = "lock-open", IconPdfX = "exam-bold", IconPrintCheck = "printer-bold", IconChopChop = "files-bold",
            IconSplit = "text-columns-bold", IconBlank = "file-dashed-bold", IconMerge = "books-bold", IconCompress = "file-arrow-down-bold",
            IconConvert = "image-square-bold", IconLock = "lock", IconRotate = "arrow-counter-clockwise", IconWatermark = "paragraph-bold", IconSign = "pencil-simple-line";

        /// <summary>La boîte.</summary>
        public const string BoxPdfaah = "pdfaah";
        // Les outils : les clés de Marabook 2.0.0, gardées (la palette, l'historique et l'aide les connaissent).
        public const string ToolUnlocker = "unlocker", ToolPdfX = "pdfx", ToolPrint = "print", ToolChop = "chop",
            ToolSplit = "split", ToolBlank = "blank", ToolMerge = "merge", ToolCompress = "compress", ToolConvert = "convert",
            ToolLock = "lock", ToolRotate = "rotate", ToolWatermark = "watermark", ToolSign = "sign";
        private const string PdfFilter = "PDF|*.pdf";

        /// <summary>Un outil de PDFaah : sa clé, son titre, son icône, ce qu'il fait, les moteurs qu'il demande.</summary>
        internal sealed class Screen
        {
            public string Key, Title, Icon, Text;
            public bool NeedsPdfium, NeedsPdfPig, Many;
        }

        internal static readonly Screen[] Screens =
        {
            new Screen { Key = ToolChop, Title = "Chop-Chop", Icon = IconChopChop, Text = "Voir les pages d'un PDF, en retirer, les réordonner, y ajouter un autre PDF.", NeedsPdfium = true },
            new Screen { Key = ToolSplit, Title = "Scinder", Icon = IconSplit, Text = "Couper un PDF en deux, après la page de votre choix : deux fichiers.", NeedsPdfium = true },
            new Screen { Key = ToolMerge, Title = "Fusionner", Icon = IconMerge, Text = "Mettre plusieurs PDF bout à bout, dans l'ordre que vous voulez : un seul fichier.", NeedsPdfium = true, Many = true },
            new Screen { Key = ToolBlank, Title = "Pages blanches", Icon = IconBlank, Text = "Glisser des pages blanches dans un PDF, à sa taille ou à celle que vous donnez.", NeedsPdfium = true },
            new Screen { Key = ToolRotate, Title = "Pivoter", Icon = IconRotate, Text = "Remettre d'aplomb des pages couchées ou à l'envers : toutes, ou certaines.", NeedsPdfium = true },
            new Screen { Key = ToolWatermark, Title = "Filigrane", Icon = IconWatermark, Text = "Écrire « BROUILLON », « Épreuve », votre nom… en travers ou en marge des pages.", NeedsPdfium = true },
            new Screen { Key = ToolSign, Title = "Signer", Icon = IconSign, Text = "Apposer votre signature sur une page : une image, ou tracée à la main.", NeedsPdfium = true },
            new Screen { Key = ToolCompress, Title = "Compresser", Icon = IconCompress, Text = "Alléger un PDF : sans perte, ou en réduisant ses images pour l'écran et l'envoi.", NeedsPdfium = true },
            new Screen { Key = ToolConvert, Title = "Convertir", Icon = IconConvert, Text = "Un PDF en images JPEG (une par page), ou son texte en document Word.", NeedsPdfium = true, NeedsPdfPig = true },
            new Screen { Key = ToolLock, Title = "Verrouiller", Icon = IconLock, Text = "Protéger un PDF par un mot de passe : sans lui, le fichier ne s'ouvre pas.", NeedsPdfium = true },
            new Screen { Key = ToolUnlocker, Title = "Unlocker", Icon = IconUnlocker, Text = "Une copie sans verrou d'un PDF verrouillé : impression, copie et modification redeviennent possibles.", NeedsPdfium = true },
            new Screen { Key = ToolPrint, Title = "Contrôle d'impression", Icon = IconPrintCheck, Text = "Fonds perdus, taille des pages, homogénéité, polices incorporées : ce qu'un imprimeur regarde d'abord." },
            new Screen { Key = ToolPdfX, Title = "Contrôle PDF/X", Icon = IconPdfX, Text = "Le fichier est-il conforme à PDF/X-1a:2003 ? Le contrôle de l'export, sur le fichier de votre choix." }
        };

        internal static Screen ScreenOf(string key)
        {
            foreach (var screen in Screens) if (screen.Key == key) return screen;
            return null;
        }

        private readonly IToolHost _host;
        private readonly StackPanel _page;
        private readonly ScrollViewer _scroll;
        private readonly ChopChopView _chop;
        private readonly string _tool;
        private StackPanel _components;

        /// <summary>« tool » : la clé d'un outil, ou BoxPdfaah pour le pied de la boîte (les composants).</summary>
        public PdfaahView(string tool, IToolHost host)
        {
            _tool = tool;
            _host = host;
            Tag = "pdfaah:" + tool;
            _live.Add(new WeakReference<PdfaahView>(this));
            // Les marges de la page Atelier de Marabook 2.0.0 ; le pied de boîte, lui, est déjà dans la page.
            var footer = tool == BoxPdfaah;
            _page = new StackPanel { Margin = footer ? new Thickness(0) : new Thickness(28, 14, 28, 24) };
            if (footer)
            {
                Children.Add(_page);
                BuildComponents();
                return;
            }
            _chop = new ChopChopView { IsVisible = tool == ToolChop, Margin = new Thickness(28, 12, 28, 16), Host = host };
            _chop.PdfiumNeeded = EnsurePdfium;
            _scroll = new ScrollViewer { Content = _page, [ScrollViewer.HorizontalScrollBarVisibilityProperty] = ScrollBarVisibility.Disabled, [ScrollViewer.VerticalScrollBarVisibilityProperty] = ScrollBarVisibility.Auto, IsVisible = tool != ToolChop };
            var body = new Panel();
            body.Children.Add(_scroll);
            body.Children.Add(_chop);
            Children.Add(body);
            Build();
        }

        /// <summary>Dessine l'écran de l'outil, vide.</summary>
        private void Build()
        {
            _page.Children.Clear();
            if (_tool == ToolUnlocker) BuildUnlocker();
            else if (_tool == ToolPdfX) BuildPdfX();
            else if (_tool == ToolPrint) BuildPrintCheck();
            else if (_tool != ToolChop) BuildTool(_tool);
            if (_scroll != null) _scroll.Offset = new Vector(0, 0);
        }

        /// <summary>Le pied de la boîte : ce que PDFaah télécharge à la demande.</summary>
        private void BuildComponents()
        {
            _page.Children.Add(Heading("Composants"));
            _page.Children.Add(Paragraph("Ce que PDFaah télécharge à la demande. Rien n'est livré d'office : chaque composant s'installe quand un outil en a besoin, ou ici, et se retire quand vous voulez (ici, ou dans Préférences › Dépendances). Marabook vérifie l'empreinte de ce qu'il reçoit."));
            _components = new StackPanel { Tag = "atelier-components", MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };
            _page.Children.Add(_components);
            RebuildComponents(null);
        }

        // ================================================================ ITool

        public Control View { get { return this; } }

        /// <summary>Des fichiers donnés à l'outil : chacun les prend à sa façon.</summary>
        public async void Open(IReadOnlyList<string> given)
        {
            if (given == null || given.Count == 0) return;
            // Un dépôt arrive entier (25/12) : ce qui n'est pas un PDF est écarté ici, et dit une fois l'outil chargé.
            var files = new List<string>();
            foreach (var file in given) if (string.Equals(Path.GetExtension(file), ".pdf", StringComparison.OrdinalIgnoreCase)) files.Add(file);
            var aside = given.Count - files.Count;
            if (files.Count == 0) return;
            try
            {
                if (_tool == ToolChop)
                {
                    if (await _chop.Open(files[0]))
                        for (var i = 1; i < files.Count; i++) await _chop.Add(files[i]);
                }
                else if (_tool == ToolMerge) { foreach (var file in files) await AddToMerge(file); }
                else if (_tool == ToolUnlocker) await RunUnlocker(files[0]);
                else if (_tool == ToolPdfX) await RunPdfX(files[0]);
                else if (_tool == ToolPrint) await RunPrintCheck(files[0]);
                else if (Batchable(_tool) && files.Count > 1) await OpenLot(files);
                else await LoadJob(files[0]);
                if (aside > 0) await _host.Message((aside == 1 ? "1 fichier n'est pas un PDF : il a été laissé de côté." : aside + " fichiers ne sont pas des PDF : ils ont été laissés de côté."), "PDFaah", MessageButtons.OK, MessageIcon.Information);
            }
            catch (Exception error)
            {
                _host.Log("PDFaah : l'ouverture de " + files[0], error);
                await _host.Message("Ce fichier n'a pas pu être ouvert.\n\n" + error.Message, "PDFaah", MessageButtons.OK, MessageIcon.Warning);
            }
        }

        // — Annuler et rétablir (25/12) : seuls les gestes de Chop-Chop s'annulent. « Annuler » est un raccourci de
        // fenêtre de Marabook : c'est lui qui nous le tend (IToolUndo), la touche n'arrive pas jusqu'à l'outil.
        public bool CanUndo { get { return _tool == ToolChop && _chop.CanUndo; } }
        public bool CanRedo { get { return _tool == ToolChop && _chop.CanRedo; } }
        public void Undo() { if (CanUndo) _chop.Undo(); }
        public void Redo() { if (CanRedo) _chop.Redo(); }

        /// <summary>Le nom de l'outil qui tient du travail PAS ENCORE ENREGISTRÉ, ou null.</summary>
        public string PendingWork
        {
            get
            {
                if (_lotRunning) return "le lot en cours";
                if (_tool == ToolChop) return _chop.HasUnsavedWork ? "Chop-Chop" : null;
                if (_tool == ToolUnlocker) return _unlockDocument != null && LastUnlockState == "verrouillé" ? "l'Unlocker" : null;
                var screen = ScreenOf(_tool);
                if (screen == null) return null;
                return ToolHasUnsavedWork() ? "« " + screen.Title + " »" : null;
            }
        }

        /// <summary>Rend tout PDF tenu, et vide l'écran.</summary>
        public void Release()
        {
            var held = HoldsFiles();
            DropWork();
            if (held && _tool != ToolChop) Build();
        }

        internal bool HoldsFiles()
        {
            return _unlockDocument != null || (_chop != null && _chop.HasFile) || ToolHoldsFile();
        }

        /// <summary>Retire tout PDF tenu par l'outil : les fichiers sont rendus.</summary>
        internal void DropWork()
        {
            CloseUnlockDocument();
            LastUnlockState = "";
            if (_chop != null) _chop.Reset();
            DropToolWork();
        }

        /// <summary>« Ouvrir l'Unlocker » depuis un outil qui a reçu un PDF verrouillé.</summary>
        private void Choose(string tool)
        {
            var _ = _host.OpenTool(tool, new string[0]);
        }

        // Les écrans vivants (références faibles) : retirer PDFium demande que TOUS rendent leurs fichiers.
        private static readonly List<WeakReference<PdfaahView>> _live = new List<WeakReference<PdfaahView>>();

        /// <summary>Fait rendre leurs fichiers à tous les outils ouverts (avant de retirer PDFium).</summary>
        internal static void ReleaseAll()
        {
            for (var i = _live.Count - 1; i >= 0; i--)
            {
                PdfaahView view;
                if (_live[i].TryGetTarget(out view)) view.Release(); else _live.RemoveAt(i);
            }
        }

        // — Essais.
        internal ChopChopView Chop { get { return _chop; } }
        internal string Tool { get { return _tool; } }
        internal void RefreshComponentsForProbe() { RebuildComponents(null); }
    }
}
