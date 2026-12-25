using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using Marabook.App;
using Toolbox.Pdf;

namespace Toolbox
{
    /// <summary>LE POINT D'ENTRÉE DU DLC « TOOLBOX » (24/12/2026) : le type que
    /// Marabook instancie (« entry » de module.json). Il n'apporte ni cartes
    /// mentales ni onglet de Préférences : des BOÎTES À OUTILS pour l'Atelier
    /// (IToolProvider, contrat n° 2 de Marabook), le pied de la boîte PDFaah
    /// (IToolBoxExtras), ses moteurs téléchargés pour Préférences › Dépendances
    /// (IDependencyProvider), et ses propres essais (IModuleTrial).</summary>
    public sealed partial class Module : IMarabookModule, IToolProvider, IToolBoxExtras, IDependencyProvider, IModuleTrial, IModuleHelp
    {
        public const string ModuleId = "toolbox";

        public string Id { get { return ModuleId; } }

        internal static IModuleHost Host;

        public void Initialize(IModuleHost host) { Host = host; }

        public IMindMapProvider MindMaps { get { return null; } }
        public string PreferencesTitle { get { return null; } }
        public Control PreferencesTab() { return null; }

        // ------------------------------------------------------------ les boîtes et les outils

        public IReadOnlyList<ToolBoxInfo> Boxes
        {
            get
            {
                return new[]
                {
                    new ToolBoxInfo
                    {
                        Key = PdfaahView.BoxPdfaah, Title = "PDFaah", Subtitle = "Les outils PDF", Icon = PdfaahView.IconPdfaah,
                        Text = "Recomposer un PDF, le retoucher, le convertir, le protéger, le contrôler avant de l'envoyer. Chaque outil travaille sur le fichier que vous choisissez, et en écrit un autre : l'original ne bouge pas."
                    },
                    new ToolBoxInfo
                    {
                        Key = Toolbox.Lettres.LettresBox.Box, Title = "Lettres et le néant", Subtitle = "Convertir et ranger des textes", Icon = Toolbox.Lettres.LettresBox.IconBox,
                        Text = "Changer le format d'un texte, en fusionner plusieurs, découper un manuscrit en chapitres, nettoyer sa typographie. Chaque outil lit les fichiers que vous lui donnez, et en écrit d'autres : les originaux ne bougent pas."
                    },
                    new ToolBoxInfo
                    {
                        Key = Toolbox.Images.ImagesBox.Box, Title = "Imagie-noire", Subtitle = "Convertir et préparer des images", Icon = Toolbox.Images.ImagesBox.IconBox,
                        Text = "Changer le format d'images, les redimensionner, effacer ce qu'elles disent de vous, les réunir dans un PDF. Tout se fait par lots, et chaque outil écrit de nouveaux fichiers : les originaux ne bougent pas."
                    }
                };
            }
        }

        public IReadOnlyList<ToolInfo> Tools
        {
            get
            {
                var list = new List<ToolInfo>();
                foreach (var screen in PdfaahView.Screens)
                    list.Add(new ToolInfo
                    {
                        Key = screen.Key, Box = PdfaahView.BoxPdfaah, Title = screen.Title, Text = screen.Text, Icon = screen.Icon,
                        Note = !screen.NeedsPdfium ? null : screen.NeedsPdfPig ? "Demande PDFium — et PdfPig, vers Word" : "Demande PDFium",
                        Accepts = new[] { ".pdf" },
                        Produces = screen.Key == PdfaahView.ToolPrint || screen.Key == PdfaahView.ToolPdfX ? new string[0]
                            : screen.Key == PdfaahView.ToolConvert ? new[] { ".jpg", ".docx" } : new[] { ".pdf" },
                        Many = screen.Many || PdfaahView.Batchable(screen.Key) || screen.Key == PdfaahView.ToolChop
                    });
                list.AddRange(Toolbox.Lettres.LettresBox.Tools);
                list.AddRange(Toolbox.Images.ImagesBox.Tools);
                return list;
            }
        }

        public ITool Create(string toolKey, IToolHost host)
        {
            var text = Toolbox.Lettres.LettresBox.Create(toolKey, host);
            if (text != null) return text;
            var image = Toolbox.Images.ImagesBox.Create(toolKey, host);
            if (image != null) return image;
            if (PdfaahView.ScreenOf(toolKey) == null) throw new ArgumentException("Outil inconnu de la Toolbox : " + toolKey);
            return new PdfaahView(toolKey, host);
        }

        public Control BoxFooter(string boxKey, IToolHost host)
        {
            return boxKey == PdfaahView.BoxPdfaah ? new PdfaahView(PdfaahView.BoxPdfaah, host) : null;
        }

        // ------------------------------------------------------------ les moteurs téléchargés

        public IReadOnlyList<ModuleDependency> Dependencies
        {
            get
            {
                var list = new List<ModuleDependency>();
                if (Pdfium.Installed)
                    list.Add(new ModuleDependency
                    {
                        Key = "pdfium",
                        Name = "PDFium",
                        Version = PdfiumPackage.Version,
                        Role = "Le moteur PDF de Chromium : il affiche les pages d'un PDF et les réécrit.",
                        Source = "NuGet (" + PdfiumPackage.Host + "), licence " + PdfiumPackage.License,
                        Folder = Pdfium.Folder,
                        Loses = "les outils de PDFaah qui affichent ou réécrivent un PDF : Chop-Chop, l'Unlocker, scinder, fusionner, pages blanches, pivoter, filigrane, signature, compression, verrouillage et conversion",
                        Keeps = "Le contrôle d'impression et le contrôle PDF/X n'en ont pas besoin.",
                        Remove = delegate
                        {
                            PdfaahView.ReleaseAll(); // les fichiers ouverts tiennent la bibliothèque
                            var removed = Pdfium.Remove();
                            return removed && !Pdfium.Installed ? null : "PDFium n'a pas pu être retiré : un PDF est peut-être encore ouvert. Fermez Marabook, rouvrez-le, puis réessayez.";
                        }
                    });
                return list;
            }
        }
    }
}
