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
using Marabook.Exchange;

namespace Toolbox.Images
{
    /// <summary>IMAGIE-NOIRE — convertir et préparer des images (25/12/2026, phase 5). Quatre outils simples, tous
    /// par lots, sur le même plan (ToolPage). Les opérations qui ne décodent pas l'image sont dans Toolbox.Core
    /// (ImageMeta, ImageSize, ImagesPdf) ; le décodage et l'encodage, dans ImageCodec.</summary>
    internal static class ImagesBox
    {
        public const string Box = "images";
        public const string ToolConvert = "img-convert", ToolResize = "img-resize", ToolStrip = "img-strip", ToolPdf = "img-pdf";
        // Les icônes : celles de Marabook, provisoires (voir IDEES.md, « Icônes à dessiner »).
        public const string IconBox = "image-square-bold", IconConvert = "image-wrap", IconResize = "margins", IconStrip = "image-exclude", IconPdf = "document-file";

        public static readonly ToolInfo[] Tools =
        {
            new ToolInfo { Key = ToolConvert, Box = Box, Title = "Convertir une image", Icon = IconConvert, Text = "Changer le format d'images : JPEG, PNG ou WebP, à la qualité voulue.", Accepts = ImportedImages.Supported, Produces = ImageCodec.Outputs, Many = true },
            new ToolInfo { Key = ToolResize, Box = Box, Title = "Redimensionner", Icon = IconResize, Text = "Réduire des images : en pixels, en pourcentage, ou en centimètres à 300 ppp.", Accepts = ImportedImages.Supported, Produces = ImageCodec.Outputs, Many = true },
            new ToolInfo { Key = ToolStrip, Box = Box, Title = "Effacer les données cachées", Icon = IconStrip, Text = "Retirer d'une photo le lieu, l'appareil, la date et l'auteur, sans toucher à l'image.", Accepts = ImageMeta.Strippable, Produces = new[] { ".jpg", ".png", ".webp" }, Many = true },
            new ToolInfo { Key = ToolPdf, Box = Box, Title = "Images vers PDF", Icon = IconPdf, Text = "Réunir des images dans un PDF, une par page, dans l'ordre que vous voulez.", Accepts = ImportedImages.Supported, Produces = new[] { ".pdf" }, Many = true }
        };

        public static ITool Create(string key, IToolHost host)
        {
            switch (key)
            {
                case ToolConvert: return new ConvertImageTool(host);
                case ToolResize: return new ResizeImageTool(host);
                case ToolStrip: return new StripImageTool(host);
                case ToolPdf: return new ImagesToPdfTool(host);
                default: return null;
            }
        }
    }

    /// <summary>Ce que les outils d'images ont en commun : l'aperçu de la première image (une vignette, sa taille)
    /// lu en tâche de fond.</summary>
    internal abstract class ImageToolPage : ToolPage
    {
        protected sealed class Seen
        {
            public bool Ready;
            public string Error;
            public int Width, Height;
            public bool Transparent, Straightened, ProfileConverted;
            public byte[] Thumbnail;
        }

        protected readonly Dictionary<string, Seen> Seens = new Dictionary<string, Seen>();

        protected ImageToolPage(string key, IToolHost host) : base(key, host) { }

        protected override string[] Accepts { get { return ImportedImages.Supported; } }
        protected override string Kind { get { return "Images"; } }

        protected Seen SeenOf(string file)
        {
            Seen seen;
            return Seens.TryGetValue(file, out seen) ? seen : null;
        }

        /// <summary>Lit en avance la PREMIÈRE image (une vignette suffit à l'aperçu ; les autres seront lues une à une, au travail).</summary>
        protected override void Refresh()
        {
            if (Files.Count > 0 && !Seens.ContainsKey(Files[0]))
            {
                var seen = new Seen();
                var path = Files[0];
                Seens[path] = seen;
                Task.Run(delegate
                {
                    try
                    {
                        using (var image = ImageCodec.Load(path))
                        {
                            seen.Width = image.Bitmap.Width; seen.Height = image.Bitmap.Height;
                            seen.Transparent = image.Transparent; seen.Straightened = image.Straightened; seen.ProfileConverted = image.ProfileConverted;
                            seen.Thumbnail = ImageCodec.Thumbnail(image.Bitmap, 220);
                        }
                    }
                    catch (BatchRefusal refusal) { seen.Error = refusal.Message; }
                    catch (Exception error) { seen.Error = Batch.Reason(error); }
                    seen.Ready = true;
                    Avalonia.Threading.Dispatcher.UIThread.Post(delegate { if (Files.Count > 0 && Files[0] == path) Preview(); });
                });
            }
            Preview();
        }

        /// <summary>Ce que l'outil dit de la première image, sous sa vignette (une ligne par élément).</summary>
        protected abstract List<string> Describe(string file, Seen seen);

        internal bool PreviewReady { get { if (Files.Count == 0) return true; var seen = SeenOf(Files[0]); return seen != null && seen.Ready; } }

        protected void Preview()
        {
            PreviewPanel.Children.Clear();
            if (Files.Count == 0) return;
            var seen = SeenOf(Files[0]);
            if (seen == null || !seen.Ready) return;
            PreviewPanel.Children.Add(ToolKit.Heading("Aperçu — " + Path.GetFileName(Files[0])));
            if (seen.Error != null)
            {
                PreviewPanel.Children.Add(new TextBlock { Text = ToolKit.Capital(seen.Error), Foreground = Chrome.Warn, TextWrapping = TextWrapping.Wrap, MaxWidth = ToolKit.PageWidth, Tag = "img-preview-error" });
                return;
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            if (seen.Thumbnail != null)
            {
                try
                {
                    using (var stream = new MemoryStream(seen.Thumbnail))
                    {
                        var picture = new Image { Source = new Avalonia.Media.Imaging.Bitmap(stream), MaxWidth = 220, MaxHeight = 220, Stretch = Stretch.Uniform, Tag = "img-preview-picture" };
                        row.Children.Add(new Border { Background = Chrome.FieldBg, BorderBrush = Chrome.Border, BorderThickness = new Thickness(1), Padding = new Thickness(4), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top, Child = picture });
                    }
                }
                catch (Exception error) { Host.Log("vignette de " + Path.GetFileName(Files[0]), error); }
            }
            var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 560 };
            foreach (var line in Describe(Files[0], seen))
                lines.Children.Add(new TextBlock { Text = line, Foreground = Chrome.Ink, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), Tag = "img-preview-line" });
            row.Children.Add(lines);
            PreviewPanel.Children.Add(row);
        }

        protected static string Pixels(int width, int height) { return width + " × " + height + " px"; }

        /// <summary>Le format dans lequel réécrire une image qu'on ne convertit pas : le sien quand on sait l'écrire, sinon PNG (sans perte).</summary>
        protected static string SameOrPng(string source)
        {
            var extension = (Path.GetExtension(source) ?? "").ToLowerInvariant();
            if (extension == ".jpeg") return ".jpg";
            return extension == ".jpg" || extension == ".png" || extension == ".webp" ? extension : ".png";
        }
    }

    // ==================================================================== convertir

    internal sealed class ConvertImageTool : ImageToolPage
    {
        private ComboBox _format, _quality;

        public ConvertImageTool(IToolHost host) : base(ImagesBox.ToolConvert, host) { Compose(); }

        protected override string Title { get { return "Convertir une image"; } }
        protected override string[] Intro
        {
            get
            {
                return new[]
                {
                    "Change le format d'images : JPEG (photos), PNG (sans perte, transparence) ou WebP (léger, pour le web). En entrée : JPEG, PNG, GIF, BMP, TIFF, WebP, HEIC, AVIF, SVG. Chaque image convertie s'écrit sous un nouveau nom, dans le dossier que vous choisissez.",
                    "Une photo de téléphone ressort droite, et ses couleurs sont converties en sRVB, l'espace que tous les écrans comprennent. Le JPEG ne connaît pas la transparence : une image transparente y est posée sur un fond blanc."
                };
            }
        }

        protected override void BuildOptions(StackPanel into)
        {
            var row = ToolKit.Row();
            row.Children.Add(ToolKit.Label("Convertir en :"));
            _format = ToolKit.Choice("img-format", 0, "JPEG (.jpg)", "PNG (.png)", "WebP (.webp)");
            row.Children.Add(_format);
            into.Children.Add(row);
            var second = ToolKit.Row();
            second.Children.Add(ToolKit.Label("Qualité :"));
            _quality = ToolKit.Choice("img-quality", 1, "Maximale (95) — fichiers lourds", "Haute (85) — le bon compromis", "Moyenne (70) — pour le web", "Légère (50) — pour un envoi rapide");
            _quality.MinWidth = 290;
            second.Children.Add(_quality);
            into.Children.Add(second);
            _format.SelectionChanged += delegate { _quality.IsEnabled = _format.SelectedIndex != 1; Say(null, false, false); RebuildMain(); Preview(); };
            _quality.SelectionChanged += delegate { Say(null, false, false); };
        }

        private string Extension { get { return ImageCodec.Outputs[Math.Max(0, _format.SelectedIndex)]; } }
        private int Quality { get { return _quality.SelectedIndex == 0 ? 95 : _quality.SelectedIndex == 2 ? 70 : _quality.SelectedIndex == 3 ? 50 : 85; } }

        protected override List<string> Describe(string file, Seen seen)
        {
            var lines = new List<string> { Pixels(seen.Width, seen.Height) + " → " + Path.GetFileNameWithoutExtension(file) + Extension };
            if (seen.Straightened) lines.Add("Photo couchée par son appareil : elle ressort droite.");
            if (seen.ProfileConverted) lines.Add("Profil de couleur large : ses couleurs sont converties en sRVB.");
            if (seen.Transparent && Extension == ".jpg") lines.Add("Image transparente : en JPEG, elle sera posée sur un fond blanc.");
            return lines;
        }

        protected override string MainLabel()
        {
            return Files.Count == 0 ? "Convertir…" : "Convertir " + ToolKit.Count(Files.Count, "image", "images") + " en " + ImageCodec.Label(Extension) + "…";
        }

        protected override string MainTip { get { return "Écrit chaque image au format choisi, dans le dossier que vous indiquez. Les originaux ne bougent pas."; } }

        protected override async Task Run()
        {
            var folder = await Host.PickFolder("Où écrire les images converties");
            if (folder == null) return;
            var extension = Extension;
            var quality = Quality;
            int flattened = 0, straightened = 0, converted = 0;
            await Lot(new List<string>(Files), delegate(string source, CancellationToken token)
            {
                using (var image = ImageCodec.Load(source))
                {
                    bool white;
                    var bytes = ImageCodec.Encode(image.Bitmap, image.Transparent, extension, quality, out white);
                    var target = SafeFile.Free(folder, Path.GetFileNameWithoutExtension(source), extension);
                    SafeFile.Write(target, bytes, token);
                    if (white) Interlocked.Increment(ref flattened);
                    if (image.Straightened) Interlocked.Increment(ref straightened);
                    if (image.ProfileConverted) Interlocked.Increment(ref converted);
                    return new[] { target };
                }
            }, "Convertir " + ToolKit.Count(Files.Count, "image", "images") + " en " + ImageCodec.Label(extension), delegate
            {
                var notes = new List<string[]>();
                if (flattened > 0) notes.Add(new[] { "1", "Transparence", ToolKit.Count(flattened, "image transparente posée", "images transparentes posées") + " sur un fond blanc : le JPEG ne connaît pas la transparence." });
                if (straightened > 0) notes.Add(new[] { "0", "Orientation", ToolKit.Count(straightened, "photo redressée", "photos redressées") + "." });
                if (converted > 0) notes.Add(new[] { "0", "Couleurs", ToolKit.Count(converted, "profil de couleur converti", "profils de couleur convertis") + " en sRVB." });
                return notes;
            });
        }
    }

    // ==================================================================== redimensionner

    internal sealed class ResizeImageTool : ImageToolPage
    {
        private ComboBox _mode;
        private TextBox _width, _height, _percent;
        private StackPanel _box, _percentRow;
        private TextBlock _unitWidth, _unitHeight;
        private CheckBox _enlarge;

        public ResizeImageTool(IToolHost host) : base(ImagesBox.ToolResize, host) { Compose(); }

        protected override string Title { get { return "Redimensionner"; } }
        protected override string[] Intro
        {
            get
            {
                return new[]
                {
                    "Change la taille d'images, en gardant leurs proportions : l'image tient dans la boîte que vous donnez, elle n'est jamais déformée. Laissez une des deux cotes vide pour ne fixer que l'autre.",
                    "Une image réduite s'écrit sous un nouveau nom, dans son format (JPEG, PNG, WebP) — en PNG pour les autres formats. Une image agrandie ne gagne aucun détail : l'outil ne le fait que si vous le demandez."
                };
            }
        }

        protected override void BuildOptions(StackPanel into)
        {
            var row = ToolKit.Row();
            row.Children.Add(ToolKit.Label("Taille :"));
            _mode = ToolKit.Choice("img-resize-mode", 0, "En pixels", "En pourcentage", "En centimètres, à 300 ppp");
            row.Children.Add(_mode);
            into.Children.Add(row);
            _box = ToolKit.Row();
            _box.Children.Add(ToolKit.Label("Largeur :"));
            _width = new TextBox { Text = "1600", Width = 76, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Tag = "img-resize-width" };
            _box.Children.Add(_width);
            _unitWidth = new TextBlock { Text = "px", Foreground = Chrome.SoftText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 18, 0) };
            _box.Children.Add(_unitWidth);
            _box.Children.Add(ToolKit.Label("Hauteur :"));
            _height = new TextBox { Text = "", Watermark = "libre", Width = 76, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Tag = "img-resize-height" };
            _box.Children.Add(_height);
            _unitHeight = new TextBlock { Text = "px", Foreground = Chrome.SoftText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            _box.Children.Add(_unitHeight);
            into.Children.Add(_box);
            _percentRow = ToolKit.Row();
            _percentRow.Children.Add(ToolKit.Label("Pourcentage :"));
            _percent = new TextBox { Text = "50", Width = 64, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Tag = "img-resize-percent" };
            _percentRow.Children.Add(_percent);
            _percentRow.Children.Add(new TextBlock { Text = "%", Foreground = Chrome.SoftText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
            _percentRow.IsVisible = false;
            into.Children.Add(_percentRow);
            _enlarge = new CheckBox { Content = "Autoriser l'agrandissement (l'image ne gagne aucun détail)", Margin = new Thickness(0, 10, 0, 0), Tag = "img-resize-enlarge" };
            into.Children.Add(_enlarge);
            _mode.SelectionChanged += delegate
            {
                var cm = _mode.SelectedIndex == 2;
                _box.IsVisible = _mode.SelectedIndex != 1;
                _percentRow.IsVisible = _mode.SelectedIndex == 1;
                _unitWidth.Text = cm ? "cm" : "px";
                _unitHeight.Text = cm ? "cm" : "px";
                // Les cotes d'une unité n'ont pas de sens dans l'autre : on repart d'une valeur d'usage.
                _width.Text = cm ? "10" : "1600";
                _height.Text = "";
                Changed();
            };
            _width.TextChanged += delegate { Changed(); };
            _height.TextChanged += delegate { Changed(); };
            _percent.TextChanged += delegate { Changed(); };
            _enlarge.IsCheckedChanged += delegate { Changed(); };
        }

        private void Changed() { Say(null, false, false); RebuildMain(); Preview(); }

        private static double Number(string text)
        {
            double value;
            var cleaned = (text ?? "").Trim().Replace(',', '.');
            return double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0 ? value : 0;
        }

        /// <summary>La demande lue dans les champs — ou null, et « problem » dit ce qui manque.</summary>
        private ResizeSpec Spec(out string problem)
        {
            problem = null;
            var spec = new ResizeSpec { AllowEnlarge = _enlarge.IsChecked == true };
            if (_mode.SelectedIndex == 1)
            {
                spec.Mode = ResizeSpec.Percent;
                spec.PercentValue = Number(_percent.Text);
                if (spec.PercentValue <= 0) problem = "Donnez un pourcentage : 50 réduit l'image de moitié.";
                else if (spec.PercentValue > 1000) problem = "Un pourcentage au-delà de 1 000 n'a pas de sens ici.";
            }
            else
            {
                spec.Mode = _mode.SelectedIndex == 2 ? ResizeSpec.Centimeters : ResizeSpec.Pixels;
                spec.Width = Number(_width.Text);
                spec.Height = Number(_height.Text);
                if (spec.Width <= 0 && spec.Height <= 0) problem = "Donnez une largeur, une hauteur, ou les deux.";
            }
            return problem == null ? spec : null;
        }

        protected override bool CanRun() { string problem; return Spec(out problem) != null; }

        protected override List<string> Describe(string file, Seen seen)
        {
            string problem;
            var spec = Spec(out problem);
            if (spec == null) return new List<string> { Pixels(seen.Width, seen.Height), problem };
            int width, height;
            bool enlarges;
            ImageSize.Target(seen.Width, seen.Height, spec, out width, out height, out enlarges);
            var lines = new List<string> { Pixels(seen.Width, seen.Height) + " → " + ImageSize.Label(width, height) };
            if (enlarges && !spec.AllowEnlarge) lines.Add("Cette image serait AGRANDIE : elle sera laissée de côté, à moins de cocher « Autoriser l'agrandissement ».");
            else if (enlarges) lines.Add("Cette image sera agrandie : elle ne gagnera aucun détail.");
            if (seen.Straightened) lines.Add("Photo couchée par son appareil : elle ressort droite.");
            return lines;
        }

        protected override string MainLabel()
        {
            return Files.Count == 0 ? "Redimensionner…" : "Redimensionner " + ToolKit.Count(Files.Count, "image", "images") + "…";
        }

        protected override string MainTip { get { return "Écrit chaque image à la nouvelle taille, dans le dossier que vous indiquez. Les originaux ne bougent pas."; } }

        protected override async Task Run()
        {
            string problem;
            var spec = Spec(out problem);
            if (spec == null) { Say(problem, false, true); return; }
            var folder = await Host.PickFolder("Où écrire les images redimensionnées");
            if (folder == null) return;
            var enlarged = 0;
            await Lot(new List<string>(Files), delegate(string source, CancellationToken token)
            {
                using (var image = ImageCodec.Load(source))
                {
                    int width, height;
                    bool enlarges;
                    ImageSize.Target(image.Bitmap.Width, image.Bitmap.Height, spec, out width, out height, out enlarges);
                    if (width == image.Bitmap.Width && height == image.Bitmap.Height) throw new BatchRefusal("déjà à cette taille (" + Pixels(width, height) + ").");
                    if (enlarges && !spec.AllowEnlarge) throw new BatchRefusal("serait agrandie (" + Pixels(image.Bitmap.Width, image.Bitmap.Height) + " → " + Pixels(width, height) + ") : cochez « Autoriser l'agrandissement » si c'est voulu.");
                    var extension = SameOrPng(source);
                    using (var resized = ImageCodec.Resize(image.Bitmap, width, height))
                    {
                        bool white;
                        var bytes = ImageCodec.Encode(resized, image.Transparent, extension, 90, out white);
                        var target = SafeFile.Free(folder, Path.GetFileNameWithoutExtension(source) + " (" + width + "×" + height + ")", extension);
                        SafeFile.Write(target, bytes, token);
                        if (enlarges) Interlocked.Increment(ref enlarged);
                        return new[] { target };
                    }
                }
            }, "Redimensionner " + ToolKit.Count(Files.Count, "image", "images"), delegate
            {
                return enlarged == 0 ? null : new List<string[]> { new[] { "1", "Agrandissement", ToolKit.Count(enlarged, "image agrandie", "images agrandies") + " : elles n'ont gagné aucun détail." } };
            });
        }
    }

    // ==================================================================== effacer les données cachées

    internal sealed class StripImageTool : ToolPage
    {
        private readonly Dictionary<string, string> _found = new Dictionary<string, string>();

        public StripImageTool(IToolHost host) : base(ImagesBox.ToolStrip, host) { Compose(); }

        protected override string Title { get { return "Effacer les données cachées"; } }
        protected override string Kind { get { return "Images"; } }
        protected override string[] Accepts { get { return ImageMeta.Strippable; } }
        protected override string[] Intro
        {
            get
            {
                return new[]
                {
                    "Une photo raconte plus qu'elle ne montre : l'endroit où elle a été prise, l'appareil, la date, parfois votre nom. Cet outil retire ces données d'une copie de l'image, avant un envoi ou une mise en ligne. JPEG, PNG et WebP.",
                    "L'image elle-même n'est pas recompressée : elle reste exactement la même, au pixel près. Deux choses sont gardées exprès — son profil de couleur, et son orientation, pour qu'une photo de téléphone ne se couche pas."
                };
            }
        }

        protected override void BuildOptions(StackPanel into) { }

        /// <summary>Ce que chaque fichier porte, lu à l'ajout (quelques kilo-octets d'en-tête : c'est immédiat).</summary>
        protected override string Detail(string file)
        {
            string text;
            if (_found.TryGetValue(file, out text)) return text;
            try
            {
                var bytes = File.ReadAllBytes(file);
                MetaFound found;
                var stripped = ImageMeta.Strip(bytes, out found);
                text = stripped == null ? "Illisible : ce fichier n'est pas un JPEG, un PNG ou un WebP en bon état." : found.Any ? "À effacer : " + found.Sentence + "." : "Aucune donnée cachée.";
            }
            catch (IOException error) { text = "Illisible : " + Batch.Reason(error); }
            catch (UnauthorizedAccessException error) { text = "Illisible : " + Batch.Reason(error); }
            _found[file] = text;
            return text;
        }

        protected override string MainLabel()
        {
            return Files.Count == 0 ? "Effacer les données…" : "Effacer les données de " + ToolKit.Count(Files.Count, "image", "images") + "…";
        }

        protected override string MainTip { get { return "Écrit une copie de chaque image sans ses données cachées, dans le dossier que vous indiquez. Les originaux ne bougent pas."; } }

        protected override async Task Run()
        {
            var folder = await Host.PickFolder("Où écrire les images sans leurs données");
            if (folder == null) return;
            long saved = 0;
            await Lot(new List<string>(Files), delegate(string source, CancellationToken token)
            {
                var bytes = File.ReadAllBytes(source);
                if (bytes.Length == 0) throw new BatchRefusal("le fichier est vide.");
                MetaFound found;
                var stripped = ImageMeta.Strip(bytes, out found);
                if (stripped == null) throw new BatchRefusal("ce fichier n'est pas un JPEG, un PNG ou un WebP en bon état.");
                if (!found.Any) throw new BatchRefusal("aucune donnée cachée à effacer.");
                var target = SafeFile.Free(folder, Path.GetFileNameWithoutExtension(source) + " (sans données)", (Path.GetExtension(source) ?? "").ToLowerInvariant());
                SafeFile.Write(target, stripped, token);
                Interlocked.Add(ref saved, bytes.Length - stripped.Length);
                return new[] { target };
            }, "Effacer les données de " + ToolKit.Count(Files.Count, "image", "images"), delegate
            {
                return new List<string[]> { new[] { "0", "", "Les images n'ont pas été recompressées ; leur profil de couleur et leur orientation sont gardés." + (saved > 0 ? " " + ToolKit.Megabytes(saved) + " de données retirées." : "") } };
            });
        }
    }

    // ==================================================================== images vers PDF

    internal sealed class ImagesToPdfTool : ImageToolPage
    {
        private ComboBox _size;

        public ImagesToPdfTool(IToolHost host) : base(ImagesBox.ToolPdf, host) { Compose(); }

        protected override string Title { get { return "Images vers PDF"; } }
        protected override bool Ordered { get { return true; } }
        protected override string[] Intro
        {
            get { return new[] { "Réunit des images dans un seul PDF, une par page, dans l'ordre de la liste : des pages scannées, des planches, un carnet de croquis. Chaque image est posée entière dans sa page, centrée, sans être déformée ; en A4 ou en A5, la page se met en paysage pour une image en largeur." }; }
        }

        protected override void BuildOptions(StackPanel into)
        {
            var row = ToolKit.Row();
            row.Children.Add(ToolKit.Label("Pages :"));
            _size = ToolKit.Choice("img-pdf-size", 0, "A4", "A5", "À la taille de chaque image (300 ppp)");
            _size.MinWidth = 280;
            _size.SelectionChanged += delegate { if (Files.Count > 0) Unsaved = true; Say(null, false, false); Preview(); };
            row.Children.Add(_size);
            into.Children.Add(row);
        }

        private string Size { get { return _size.SelectedIndex == 1 ? ImagesPdf.SizeA5 : _size.SelectedIndex == 2 ? ImagesPdf.SizeImage : ImagesPdf.SizeA4; } }

        protected override List<string> Describe(string file, Seen seen)
        {
            double width, height;
            ImagesPdf.PageSize(Size, seen.Width, seen.Height, out width, out height);
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            return new List<string>
            {
                Pixels(seen.Width, seen.Height) + " → une page de " + (width / 72 * 25.4).ToString("0", fr) + " × " + (height / 72 * 25.4).ToString("0", fr) + " mm" + (Size != ImagesPdf.SizeImage && seen.Width > seen.Height ? " (paysage)" : ""),
                "Les images entrent dans le PDF en JPEG de haute qualité ; une image transparente y est posée sur un fond blanc."
            };
        }

        protected override string MainLabel()
        {
            return Files.Count == 0 ? "Écrire un PDF…" : "Écrire un PDF de " + ToolKit.Count(Files.Count, "page", "pages") + "…";
        }

        protected override string MainTip { get { return "Écrit un PDF portant une image par page, dans l'ordre de la liste"; } }

        protected override async Task Run()
        {
            var target = await Host.PickSave("Enregistrer le PDF", "PDF|*.pdf", Path.GetFileNameWithoutExtension(Files[0]) + " (images).pdf");
            if (target == null) return;
            if (!string.Equals(Path.GetExtension(target), ".pdf", StringComparison.OrdinalIgnoreCase)) target += ".pdf";
            var size = Size;
            var partial = SafeFile.Partial(target);
            FileStream stream = null;
            ImagesPdf pdf = null;
            BatchResult result = null;
            var written = false;
            try
            {
                stream = new FileStream(partial, FileMode.Create, FileAccess.Write);
                pdf = new ImagesPdf(stream);
                // Une image après l'autre : une seule en mémoire, et une image illisible n'arrête pas les suivantes.
                result = await Lot(new List<string>(Files), delegate(string source, CancellationToken token)
                {
                    using (var image = ImageCodec.Load(source))
                    {
                        bool white;
                        var jpeg = ImageCodec.Encode(image.Bitmap, image.Transparent, ".jpg", 92, out white);
                        double width, height;
                        ImagesPdf.PageSize(size, image.Bitmap.Width, image.Bitmap.Height, out width, out height);
                        pdf.Add(new PdfImagePage { Jpeg = jpeg, Width = image.Bitmap.Width, Height = image.Bitmap.Height, PageWidth = width, PageHeight = height });
                        return null;
                    }
                }, "Écrire un PDF de " + ToolKit.Count(Files.Count, "page", "pages"));
                if (!result.Cancelled && pdf.PageCount > 0)
                {
                    pdf.Finish();
                    stream.Dispose();
                    stream = null;
                    File.Move(partial, target, true);
                    written = true;
                }
            }
            catch (IOException error) { Say("Le PDF n'a pas pu être écrit : " + Batch.Reason(error), false, true); return; }
            catch (UnauthorizedAccessException error) { Say("Le PDF n'a pas pu être écrit : " + Batch.Reason(error), false, true); return; }
            finally
            {
                if (stream != null) stream.Dispose();
                // Annulé, ou aucune page : rien ne reste, pas même le fichier provisoire.
                try { if (File.Exists(partial)) File.Delete(partial); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            if (!written)
            {
                Say(result != null && result.Cancelled ? "Annulé : aucun PDF n'a été écrit." : "Aucune image n'a pu être lue : aucun PDF n'a été écrit.", false, true);
                return;
            }
            var lines = new List<string[]>();
            foreach (var refusal in result.Refused) lines.Add(new[] { "1", Path.GetFileName(refusal.Key), refusal.Value });
            Done("PDF de " + ToolKit.Count(pdf.PageCount, "page", "pages") + " écrit : " + target + (result.Refused.Count > 0 ? " — " + ToolKit.Count(result.Refused.Count, "image refusée", "images refusées") + "." : "."), new[] { target }, lines);
        }
    }
}
