using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Marabook.App;
using Marabook.Exchange;
using Marabook.Model;
using Marabook.Print;

namespace Toolbox.Pdf.Essais
{
    /// <summary>LES VÉRIFICATIONS REPRISES DE MARABOOK (24/12/2026) : ce que les
    /// sondes « atelier » et « lot30 » de Marabook 2.0.0 vérifiaient des outils
    /// PDF, déménagé avec eux — aucune ne disparaît. Le scénario est le même,
    /// constat pour constat ; seul change ce qui le porte : l'essai tourne dans
    /// Marabook (ITrialContext), sur le module INSTALLÉ, et passe par l'Atelier
    /// pour ouvrir chaque outil. Comme à l'origine, beaucoup de ces constats
    /// appellent la méthode « Run… » de l'outil : ils prouvent l'opération et
    /// son écran, pas le geste. Les parcours au clic sont dans Parcours.cs.
    /// MARABOOK_PDFIUM_NUPKG : l'archive NuGet de PDFium (sans elle, seuls les
    /// contrôles et le compacteur sont joués). MARABOOK_PDFPIG_FOLDER : un
    /// dossier où PdfPig est déjà installé, pour « PDF vers Word ».</summary>
    internal static class Reprises
    {
        private static ITrialContext _c;

        private static void Check(bool condition, string label) { _c.Check(condition, label); }
        private static Task Settle() { return _c.Settle(); }
        private static void Shot(Control visual, string name) { _c.Shot(visual, name); }
        private static Task<bool> Answer(Task pending, string button) { return _c.Answer(pending, button); }

        /// <summary>L'outil de PDFaah ouvert dans l'Atelier, ou null.</summary>
        private static PdfaahView View { get { return _c.CurrentTool as PdfaahView; } }
        private static PdfaahView.PdfJob Job { get { var view = View; return view == null ? null : view.JobForProbe; } }
        private static string Pending { get { var view = View; return view == null ? null : view.PendingWork; } }

        /// <summary>Va à cet écran de l'Atelier sans rien demander : l'outil ouvert rend d'abord ses fichiers.</summary>
        private static async Task Go(string screen)
        {
            CloseFiles();
            await _c.OpenAtelier(screen);
        }

        /// <summary>Un clic sur une tuile : on n'attend pas (un avertissement peut s'ouvrir).</summary>
        private static void Start(string screen) { var _ = _c.OpenAtelier(screen); }
        private static void Back() { var _ = _c.GoBack(); }
        private static void Leave() { var _ = _c.LeaveAtelier(); }
        private static void Return() { var _ = _c.ReturnToAtelier(); }
        private static void CloseFiles() { var view = View; if (view != null) view.DropWork(); }

        private static void RefreshFooter()
        {
            foreach (var footer in _c.AtelierPage.GetVisualDescendants().OfType<PdfaahView>())
                if (footer.Tool == PdfaahView.BoxPdfaah) footer.RefreshComponentsForProbe();
        }

        private static T OpenWindow<T>() where T : Window
        {
            var desktop = Application.Current == null ? null : Application.Current.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            if (desktop == null) return null;
            foreach (var window in desktop.Windows)
            {
                var typed = window as T;
                if (typed != null && typed.IsVisible) return typed;
            }
            return null;
        }

        /// <summary>Presse le bouton qui porte ce libellé (un texte, ou un bloc de texte).</summary>
        private static bool Press(Window window, string label)
        {
            if (window == null) return false;
            foreach (var button in window.GetVisualDescendants().OfType<Button>())
            {
                var text = button.Content as string;
                if (text == null) { var block = button.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(); text = block == null ? null : block.Text; }
                if (text != label) continue;
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                return true;
            }
            return false;
        }

        private static long FolderSize(string folder)
        {
            long total = 0;
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) total += new FileInfo(file).Length;
            return total;
        }

        private static List<string> Tagged(string prefix)
        {
            var found = new List<string>();
            foreach (var border in _c.AtelierPage.GetVisualDescendants().OfType<Border>()) { var tag = border.Tag as string; if (tag != null && tag.StartsWith(prefix) && border.IsEffectivelyVisible) found.Add(tag.Substring(prefix.Length)); }
            return found;
        }

        internal static async Task Run(ITrialContext context)
        {
            _c = context;
            Console.WriteLine("— PDFaah : les vérifications reprises des sondes « atelier » et « lot30 » de Marabook");
            var folder = Path.Combine(Path.GetTempPath(), "toolbox-essais-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var pdfiumBefore = Pdfium.FolderOverride;
            var pigBefore = PdfPigBridge.FolderOverride;
            Pdfium.FolderOverride = Path.Combine(folder, "pdfium");
            PdfPigBridge.FolderOverride = Path.Combine(folder, "pdfpig");
            try
            {
                // ------------------------------------------------ l'accueil de l'Atelier, la boîte
                await Go("");
                var boxes = Tagged("atelier-box:");
                Check(boxes.Contains(PdfaahView.BoxPdfaah) && Tagged("atelier-tool:").Count == 0, "l'accueil de l'Atelier montre la boîte PDFaah du module, en tuile (" + string.Join(" ", boxes.ToArray()) + ")");
                var card = _c.AtelierPage.GetVisualDescendants().OfType<Border>().FirstOrDefault(delegate(Border b) { return ("atelier-box:" + PdfaahView.BoxPdfaah).Equals(b.Tag); });
                var preview = card == null ? null : card.GetVisualDescendants().OfType<WrapPanel>().FirstOrDefault(delegate(WrapPanel w) { return "atelier-box-preview".Equals(w.Tag); });
                var subtitle = card == null ? null : card.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(delegate(TextBlock t) { return "atelier-box-subtitle".Equals(t.Tag); });
                Check(preview != null && preview.Children.Count == 13, "sa tuile donne l'aperçu de ses outils (13 pour PDFaah)");
                Check(subtitle != null && subtitle.Text == "Les outils PDF", "…et son sous-titre, « Les outils PDF », est écrit à côté du titre");
                Shot(_c.Window, "lot30-atelier-accueil.png");

                Check(await _c.OpenAtelier(PdfaahView.BoxPdfaah) && _c.AtelierScreen == PdfaahView.BoxPdfaah, "une tuile ouvre sa boîte");
                await Settle();
                var tiles = Tagged("atelier-tool:");
                var states = new Dictionary<string, string>();
                foreach (var text in _c.AtelierPage.GetVisualDescendants().OfType<TextBlock>())
                {
                    var textTag = text.Tag as string;
                    if (textTag != null && textTag.StartsWith("atelier-component-state:")) states[textTag.Substring(24)] = text.Text ?? "";
                }
                Check(tiles.Count == 13 && tiles.Contains(PdfaahView.ToolChop) && tiles.Contains(PdfaahView.ToolPrint) && tiles.Contains(PdfaahView.ToolPdfX) && tiles.Contains(PdfaahView.ToolUnlocker), "PDFaah : ses outils en tuiles — dont Chop-Chop, contrôle d'impression, contrôle PDF/X, Unlocker (" + tiles.Count + ")");
                Check(tiles.Contains(PdfaahView.ToolSplit) && tiles.Contains(PdfaahView.ToolMerge) && tiles.Contains(PdfaahView.ToolBlank) && tiles.Contains(PdfaahView.ToolRotate) && tiles.Contains(PdfaahView.ToolWatermark)
                    && tiles.Contains(PdfaahView.ToolSign) && tiles.Contains(PdfaahView.ToolCompress) && tiles.Contains(PdfaahView.ToolConvert) && tiles.Contains(PdfaahView.ToolLock), "PDFaah : treize outils, dont les neuf du lot (scinder, fusionner, pages blanches, pivoter, filigrane, signer, compresser, convertir, verrouiller)");
                Check(states.Count == 2 && states.ContainsKey("pdfpig") && states.ContainsKey("pdfium") && states["pdfium"] == "Non installé" && states["pdfpig"] == "Non installé", "…et deux composants téléchargeables, PdfPig et PDFium, chacun avec son état (ici : non installés)");
                // Les composants : même largeur, état et bouton à la même verticale.
                var components = _c.AtelierPage.GetVisualDescendants().OfType<Border>().Where(delegate(Border b) { var tag = b.Tag as string; return tag != null && tag.StartsWith("atelier-component:"); }).ToList();
                var statePanels = _c.AtelierPage.GetVisualDescendants().OfType<StackPanel>().Where(delegate(StackPanel p) { var tag = p.Tag as string; return tag != null && tag.StartsWith("atelier-component-status:"); }).ToList();
                var actions = _c.AtelierPage.GetVisualDescendants().OfType<Button>().Where(delegate(Button b) { var tag = b.Tag as string; return tag != null && tag.StartsWith("atelier-component-action:"); }).ToList();
                Func<Visual, double> leftOf = delegate(Visual v) { var p = v.TranslatePoint(new Point(0, 0), _c.AtelierPage); return p.HasValue ? Math.Round(p.Value.X) : -1; };
                Check(components.Count == 2 && Math.Abs(components[0].Bounds.Width - components[1].Bounds.Width) < 0.5 && components[0].Bounds.Width > 500
                    && statePanels.Count == 2 && leftOf(statePanels[0]) == leftOf(statePanels[1]) && actions.Count == 2 && leftOf(actions[0]) == leftOf(actions[1]) && Math.Abs(actions[0].Bounds.Width - actions[1].Bounds.Width) < 0.5,
                    "Composants : deux cadres de même largeur (" + (components.Count == 2 ? Math.Round(components[0].Bounds.Width) + " px" : "-") + "), l'état et le bouton à la même verticale de l'un à l'autre");
                Shot(_c.Window, "atelier-1-accueil.png");
                Back();
                await Settle();
                Check(_c.AtelierScreen == "" && _c.AtelierPage.IsVisible, "« Précédent » ramène à l'accueil de l'Atelier");
                await Go(PdfaahView.BoxPdfaah);

                // ------------------------------------------------ des fichiers d'essai
                var six = Path.Combine(folder, "six-pages.pdf");
                File.WriteAllBytes(six, ProbePdf(6, null, false));
                var two = Path.Combine(folder, "deux-pages.pdf");
                File.WriteAllBytes(two, ProbePdf(2, null, false));
                var restricted = Path.Combine(folder, "restreint.pdf");
                File.WriteAllBytes(restricted, ProbePdf(3, "", true));
                var secret = Path.Combine(folder, "secret.pdf");
                File.WriteAllBytes(secret, ProbePdf(2, "sesame", true));

                // ------------------------------------------------ le contrôle d'impression
                Start(PdfaahView.ToolPrint);
                await Settle();
                Check(_c.AtelierScreen == PdfaahView.ToolPrint && View != null, "un clic sur une tuile ouvre l'outil");
                await View.RunPrintCheck(six);
                await Settle();
                var print = View.LastPrintCheck;
                Check(print != null && print.Readable && print.Pages == 6 && print.Lines.Count >= 4, "le contrôle d'impression lit le fichier choisi : 6 pages, un constat par vérification cochée (" + (print == null ? "-" : print.Summary()) + ")");
                var hasBleed = false;
                var hasFonts = false;
                if (print != null) foreach (var line in print.Lines) { if (line.Check == PdfPrintCheck.CheckBleed && line.Level == PrintCheckLine.Problem) hasBleed = true; if (line.Check == PdfPrintCheck.CheckFonts) hasFonts = true; }
                Check(hasBleed && hasFonts, "…ce PDF de lecture n'a pas de zone de coupe : c'est dit ; les polices sont regardées");
                Shot(_c.Window, "atelier-2-controle-impression.png");
                foreach (var box in _c.AtelierPage.GetVisualDescendants().OfType<CheckBox>())
                    if ("atelier-print-bleed".Equals(box.Tag) || "atelier-print-fonts".Equals(box.Tag) || "atelier-print-consistency".Equals(box.Tag) || "atelier-print-images".Equals(box.Tag)) box.IsChecked = false;
                await View.RunPrintCheck(six);
                var onlySize = true;
                foreach (var line in View.LastPrintCheck.Lines) if (line.Check != PdfPrintCheck.CheckSize) onlySize = false;
                Check(onlySize && View.LastPrintCheck.Lines.Count >= 1, "on ne vérifie que ce qui est coché : la taille seule");
                await View.RunPrintCheck(restricted);
                Check(View.LastPrintCheck.Locked && !View.LastPrintCheck.Readable, "un PDF verrouillé ne se contrôle pas : le rapport renvoie à l'Unlocker");

                Back();
                await Settle();
                Check(_c.AtelierScreen == PdfaahView.BoxPdfaah && _c.AtelierPage.IsVisible, "« Précédent » ramène à l'accueil de PDFaah, sans quitter l'Atelier");

                // ------------------------------------------------ le contrôle PDF/X
                Start(PdfaahView.ToolPdfX);
                await Settle();
                await View.RunPdfX(six);
                await Settle();
                Check(View.LastPdfX != null && !View.LastPdfX.Conforms && View.LastPdfX.Problems.Count > 0 && View.LastPdfX.Pages == 6, "le contrôle PDF/X se passe sur le fichier choisi : ce PDF ordinaire n'est pas un PDF/X-1a, et le rapport dit pourquoi (" + (View.LastPdfX == null ? "-" : View.LastPdfX.Problems.Count + " écarts") + ")");
                Shot(_c.Window, "atelier-3-controle-pdfx.png");
                await Go(PdfaahView.BoxPdfaah);

                // ---------------------------------------------- le compacteur et le verrou, sans PDFium
                var bloated = BloatedPdf();
                PdfCompactReport compact;
                var shrunk = PdfCompact.Shrink(bloated, out compact);
                Check(shrunk != null && compact.Orphans >= 1 && compact.Duplicates == 2 && compact.Deflated >= 1 && shrunk.Length < bloated.Length / 3, "le compacteur : objets orphelins écartés (" + compact.Orphans + "), doublons réunis (" + compact.Duplicates + "), flux compressés (" + compact.Deflated + ") — " + bloated.Length + " → " + (shrunk == null ? 0 : shrunk.Length) + " octets");
                string why;
                var sealedPdf = PdfLock.Encrypt(ProbePdf(6, null, false), "sésame ouvre-toi", out why);
                Check(sealedPdf != null && PdfLock.IsLocked(sealedPdf) && PdfLock.Opens(sealedPdf, "sésame ouvre-toi") && !PdfLock.Opens(sealedPdf, "sesame ouvre-toi") && !PdfLock.Opens(sealedPdf, ""), "le verrou : la copie chiffrée reconnaît son mot de passe, et lui seul");
                Check(PdfLock.Encrypt(sealedPdf, "autre", out why) == null && why.Contains("déjà verrouillé") && PdfLock.PasswordProblem("") != null && PdfLock.PasswordProblem("mot€") != null, "…un PDF déjà verrouillé, un mot de passe vide ou à caractère hors du jeu sont refusés, avec la raison");

                // ------------------------------------------------ le vrai moteur
                var nupkg = Environment.GetEnvironmentVariable("MARABOOK_PDFIUM_NUPKG");
                if (string.IsNullOrEmpty(nupkg) || !File.Exists(nupkg))
                {
                    Console.WriteLine("  archive PDFium absente (MARABOOK_PDFIUM_NUPKG) : les outils qui demandent PDFium ne sont pas joués.");
                    return;
                }
                Check(!Pdfium.Installed && Pdfium.Supported, "PDFium n'est pas installé (dossier d'essai) ; il est prévu pour ce système (" + Pdfium.Rid + ")");
                // MARABOOK_PDFIUM_DOWNLOAD=1 : le vrai téléchargement depuis NuGet (jamais dans l'essai ordinaire).
                var problem = Environment.GetEnvironmentVariable("MARABOOK_PDFIUM_DOWNLOAD") == "1" ? await Task.Run(async delegate { return await Pdfium.DownloadAndInstall(); }) : Pdfium.InstallFromFile(nupkg);
                if (Environment.GetEnvironmentVariable("MARABOOK_PDFIUM_DOWNLOAD") == "1") Console.WriteLine("  [pdfaah] PDFium téléchargé depuis NuGet : " + (problem ?? "installé"));
                Check(problem == null && Pdfium.Installed, "PDFium s'installe depuis l'archive de NuGet, empreintes vérifiées (" + (problem ?? "installé") + ")");
                Check(Directory.GetFiles(Pdfium.Folder).Length == 1, "…un seul fichier écrit : la bibliothèque de ce système");
                RefreshFooter();
                await Settle();
                var state = _c.AtelierPage.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(delegate(TextBlock block) { return "atelier-component-state:pdfium".Equals(block.Tag); });
                Check(state != null && state.Text == "Installé", "…et l'accueil de PDFaah le dit installé, avec « Désinstaller »");

                await ProbeChopChop(folder, six, two);
                await ProbeUnlocker(folder, six, restricted, secret);

                // Retirer : les fichiers rendus, la bibliothèque déchargée, le dossier vidé.
                CloseFiles();
                Check(Pdfium.Remove() && !Pdfium.Installed && !Directory.Exists(Pdfium.Folder), "« Désinstaller » rend la bibliothèque au système et retire son dossier");

                // ------------------------------------------------ les neuf outils du lot 30
                problem = Pdfium.InstallFromFile(nupkg);
                Check(problem == null && Pdfium.Installed, "PDFium installé dans le dossier d'essai (" + (problem ?? "ok") + ")");
                await ProbeLot30Tools(folder, six, two, bloated, shrunk, sealedPdf);
            }
            finally
            {
                CloseFiles();
                await _c.OpenAtelier("");
                Pdfium.Remove();
                Pdfium.FolderOverride = pdfiumBefore;
                PdfPigBridge.FolderOverride = pigBefore;
                await _c.LeaveAtelier();
                var late = OpenWindow<MessageDialog>();
                if (late != null) late.Close();
                try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static async Task ProbeChopChop(string folder, string six, string two)
        {
            Start(PdfaahView.ToolChop);
            await Settle();
            var chop = View.Chop;
            Check(chop.IsVisible && chop.PageCountForProbe == 0, "Chop-Chop s'ouvre vide, avec son mode d'emploi");
            Check(await chop.Open(six) && chop.PageCountForProbe == 6 && chop.OrderForProbe() == "A1 A2 A3 A4 A5 A6", "un PDF ouvert : ses six pages, dans l'ordre");
            for (var i = 0; i < 60 && chop.PendingForProbe > 0; i++) await Settle();
            Check(chop.ThumbCountForProbe == 6 && chop.CellCountForProbe == 6 && chop.ModeForProbe == ChopChopView.ModeGrid, "PDFium dessine les six vignettes (vue Aperçu)");
            Check(chop.StatusForProbe.Contains("6 pages") && chop.StatusForProbe.Contains("tel que le fichier"), "l'état dit : « " + chop.StatusForProbe + " »");
            Shot(_c.Window, "atelier-4-chopchop-apercu.png");

            chop.ChooseMode(ChopChopView.ModeSpreads);
            await Settle();
            Check(chop.ModeForProbe == ChopChopView.ModeSpreads && chop.SpreadCountForProbe == 4 && chop.CellCountForProbe == 6, "vis-à-vis : quatre doubles pages pour six pages — la première seule à droite, la dernière seule à gauche");
            Shot(_c.Window, "atelier-5-chopchop-vis-a-vis.png");
            chop.ChooseMode(ChopChopView.ModeList);
            await Settle();
            Check(chop.ModeForProbe == ChopChopView.ModeList && chop.CellCountForProbe == 6, "liste : une ligne par page");
            Back();
            await Settle();
            Check(chop.ModeForProbe == ChopChopView.ModeSpreads && _c.AtelierScreen == PdfaahView.ToolChop, "« Précédent » rend la vue d'avant (vis-à-vis), sans quitter Chop-Chop");
            chop.ChooseMode(ChopChopView.ModeGrid);
            await Settle();

            chop.SelectForProbe(1, 3);
            chop.RemoveSelected();
            await Settle();
            Check(chop.OrderForProbe() == "A1 A3 A5 A6" && chop.StatusForProbe.Contains("modifié"), "retirer les pages 2 et 4 : " + chop.OrderForProbe() + " — « modifié, pas encore enregistré »");
            chop.SelectForProbe(3);
            chop.Nudge(-1);
            await Settle();
            Check(chop.OrderForProbe() == "A1 A3 A6 A5", "« Avancer » la dernière page d'un cran : " + chop.OrderForProbe());
            chop.SelectForProbe(2, 3);
            chop.MoveSelected(0);
            await Settle();
            Check(chop.OrderForProbe() == "A6 A5 A1 A3", "glisser deux pages tout au début : " + chop.OrderForProbe());
            chop.SelectForProbe(1);
            Check(await chop.Add(two) && chop.OrderForProbe() == "A6 A5 B1 B2 A1 A3" && chop.SourceCountForProbe == 2, "ajouter un autre PDF après la page choisie : " + chop.OrderForProbe());
            for (var i = 0; i < 60 && chop.PendingForProbe > 0; i++) await Settle();
            Shot(_c.Window, "atelier-6-chopchop-recompose.png");
            chop.SelectForProbe(0, 1, 2, 3, 4, 5);
            chop.RemoveSelected();
            Check(chop.PageCountForProbe == 6 && chop.StatusForProbe.Contains("au moins une page"), "tout retirer est refusé : un PDF garde au moins une page");

            var output = Path.Combine(folder, "recompose.pdf");
            Check(await chop.Save(output) && File.Exists(output), "« Enregistrer sous… » écrit le PDF recomposé");
            var sourceBefore = File.ReadAllBytes(six).Length;
            int error;
            using (var written = Pdfium.Open(output, null, out error))
            {
                var sizes = written == null ? new List<double[]>() : written.Sizes();
                // Les pages d'essai ont chacune leur largeur : 300 + 10 × rang pour le premier fichier, 500 + 10 × rang pour le second.
                var widths = "";
                foreach (var size in sizes) widths += Math.Round(size[0]) + " ";
                Check(written != null && written.PageCount == 6 && widths.Trim() == "360 350 510 520 310 330", "…relu par PDFium : six pages, dans l'ordre composé (largeurs " + widths.Trim() + ")");
            }
            Check(File.ReadAllBytes(six).Length == sourceBefore, "…le fichier ouvert n'a pas changé d'un octet");
            Check(!await ChopSaveOver(chop, six), "écrire par-dessus un des fichiers ouverts est refusé");
            chop.Reset();
            await Go(PdfaahView.BoxPdfaah);
        }

        /// <summary>Tente d'écrire par-dessus un fichier ouvert : le refus est une boîte de message, que la sonde referme.</summary>
        private static async Task<bool> ChopSaveOver(ChopChopView chop, string path)
        {
            var saving = chop.Save(path);
            for (var i = 0; i < 20 && !saving.IsCompleted; i++)
            {
                await Settle();
                var box = OpenWindow<MessageDialog>();
                if (box != null) box.Close();
            }
            return saving.IsCompleted && await saving;
        }

        private static async Task ProbeUnlocker(string folder, string free, string restricted, string secret)
        {
            Start(PdfaahView.ToolUnlocker);
            await Settle();
            await View.RunUnlocker(free);
            await Settle();
            Check(View.LastUnlockState == "libre", "l'Unlocker devant un PDF libre : « ce PDF n'est pas verrouillé », rien à faire");

            await View.RunUnlocker(restricted);
            await Settle();
            Check(View.LastUnlockState == "verrouillé", "un PDF à restrictions (impression, copie, modification interdites) s'ouvre sans mot de passe et se dit verrouillé");
            Shot(_c.Window, "atelier-7-unlocker.png");
            var before = File.ReadAllBytes(restricted);
            var opened = Path.Combine(folder, "restreint (déverrouillé).pdf");
            Check(await View.SaveUnlocked(restricted, opened) && View.LastUnlockState == "déverrouillé", "« Enregistrer une copie déverrouillée » l'écrit");
            int error;
            using (var copy = Pdfium.Open(opened, null, out error))
                Check(copy != null && !copy.Encrypted && copy.PageCount == 3 && copy.CanPrint && copy.CanCopy && copy.CanModify, "…la copie se rouvre sans verrou : 3 pages, impression, copie et modification permises");
            var after = File.ReadAllBytes(restricted);
            Check(after.Length == before.Length && Encoding.ASCII.GetString(after).Contains("/Encrypt"), "…le fichier d'origine n'a pas bougé : toujours verrouillé");
            var report = PdfPrintCheck.Inspect(File.ReadAllBytes(opened), new PrintCheckOptions());
            Check(report.Readable && !report.Locked && report.Pages == 3, "…et la copie passe maintenant au contrôle d'impression");

            await View.RunUnlocker(secret, "pas-le-bon");
            await Settle();
            Check(View.LastUnlockState == "mot de passe refusé", "un PDF à mot de passe d'ouverture, avec un mauvais mot de passe : refusé — l'Unlocker ne devine rien");
            await View.RunUnlocker(secret, "sesame");
            await Settle();
            Check(View.LastUnlockState == "verrouillé", "…avec le bon mot de passe, il s'ouvre");
            var clear = Path.Combine(folder, "secret (déverrouillé).pdf");
            Check(await View.SaveUnlocked(secret, clear), "…et sa copie déverrouillée s'écrit");
            using (var copy = Pdfium.Open(clear, null, out error))
                Check(copy != null && !copy.Encrypted && copy.PageCount == 2, "…elle se rouvre SANS mot de passe");
            using (var still = Pdfium.Open(secret, null, out error))
                Check(still == null && error == Pdfium.ErrorPassword, "…l'original, lui, demande toujours le sien");
            CloseFiles();
            await Go(PdfaahView.BoxPdfaah);
        }


        // ================================================================ des PDF d'essai

        private static readonly byte[] PdfPadding =
        {
            0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
            0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A
        };

        private static byte[] Rc4(byte[] key, byte[] data)
        {
            var s = new byte[256];
            for (var i = 0; i < 256; i++) s[i] = (byte)i;
            var j = 0;
            for (var i = 0; i < 256; i++) { j = (j + s[i] + key[i % key.Length]) & 255; var swap = s[i]; s[i] = s[j]; s[j] = swap; }
            var output = new byte[data.Length];
            int a = 0, b = 0;
            for (var n = 0; n < data.Length; n++)
            {
                a = (a + 1) & 255;
                b = (b + s[a]) & 255;
                var swap = s[a]; s[a] = s[b]; s[b] = swap;
                output[n] = (byte)(data[n] ^ s[(s[a] + s[b]) & 255]);
            }
            return output;
        }

        private static byte[] Padded(string password)
        {
            var raw = Encoding.GetEncoding(28591).GetBytes(password ?? "");
            var padded = new byte[32];
            var length = Math.Min(32, raw.Length);
            Array.Copy(raw, padded, length);
            Array.Copy(PdfPadding, 0, padded, length, 32 - length);
            return padded;
        }

        private static string Hex(byte[] bytes)
        {
            var sb = new StringBuilder("<");
            foreach (var b in bytes) sb.Append(b.ToString("X2"));
            return sb.Append(">").ToString();
        }

        /// <summary>Un PDF d'essai de « pages » pages (chacune a SA largeur, pour se reconnaître
        /// après recomposition), avec sa table de références. « encrypt » : verrouillé par le
        /// verrou standard de la norme PDF (RC4 40 bits, révision 2), impression, copie et
        /// modification interdites ; userPassword non vide = un mot de passe à l'ouverture.</summary>
        private static byte[] ProbePdf(int pages, string userPassword, bool encrypt)
        {
            var latin = Encoding.GetEncoding(28591);
            var id = new byte[16];
            for (var i = 0; i < 16; i++) id[i] = (byte)(17 * i + pages);
            const int permissions = -3904; // ni impression, ni modification, ni copie, ni annotation
            byte[] fileKey = null, ownerEntry = null, userEntry = null;
            if (encrypt)
            {
                using (var md5 = MD5.Create())
                {
                    var ownerKey = new byte[5];
                    Array.Copy(md5.ComputeHash(Padded("proprietaire")), ownerKey, 5);
                    ownerEntry = Rc4(ownerKey, Padded(userPassword));
                    var seed = new List<byte>();
                    seed.AddRange(Padded(userPassword));
                    seed.AddRange(ownerEntry);
                    seed.AddRange(BitConverter.GetBytes(permissions));
                    seed.AddRange(id);
                    fileKey = new byte[5];
                    Array.Copy(md5.ComputeHash(seed.ToArray()), fileKey, 5);
                    userEntry = Rc4(fileKey, PdfPadding);
                }
            }
            var output = new MemoryStream();
            var offsets = new List<long>();
            Action<string> write = delegate(string text) { var bytes = latin.GetBytes(text); output.Write(bytes, 0, bytes.Length); };
            write("%PDF-1.4\n%âãÏÓ\n");
            var objects = new List<byte[]>();
            var first = pages <= 2 ? 500 : 300;
            var kids = new StringBuilder();
            for (var i = 0; i < pages; i++) kids.Append(3 + 2 * i).Append(" 0 R ");
            objects.Add(latin.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));
            objects.Add(latin.GetBytes("<< /Type /Pages /Count " + pages + " /Kids [" + kids + "] >>"));
            for (var i = 0; i < pages; i++)
            {
                var width = first + 10 * (i + 1);
                var pageNumber = 3 + 2 * i;
                objects.Add(latin.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + width + " 600] /Resources << >> /Contents " + (pageNumber + 1) + " 0 R >>"));
                var content = latin.GetBytes("2 w 40 40 m " + (width - 40) + " 560 l S 40 560 m " + (width - 40) + " 40 l S 0.2 0.3 0.8 rg 60 " + (80 + 60 * i) + " " + (width - 120) + " 30 re f\n");
                if (encrypt)
                {
                    var objectNumber = pageNumber + 1;
                    using (var md5 = MD5.Create())
                    {
                        var seed = new List<byte>(fileKey);
                        seed.Add((byte)objectNumber); seed.Add((byte)(objectNumber >> 8)); seed.Add((byte)(objectNumber >> 16)); seed.Add(0); seed.Add(0);
                        var key = new byte[10];
                        Array.Copy(md5.ComputeHash(seed.ToArray()), key, 10);
                        content = Rc4(key, content);
                    }
                }
                var stream = new MemoryStream();
                var head = latin.GetBytes("<< /Length " + content.Length + " >>\nstream\n");
                stream.Write(head, 0, head.Length);
                stream.Write(content, 0, content.Length);
                var tail = latin.GetBytes("\nendstream");
                stream.Write(tail, 0, tail.Length);
                objects.Add(stream.ToArray());
            }
            var encryptNumber = 0;
            if (encrypt)
            {
                objects.Add(latin.GetBytes("<< /Filter /Standard /V 1 /R 2 /O " + Hex(ownerEntry) + " /U " + Hex(userEntry) + " /P " + permissions + " >>"));
                encryptNumber = objects.Count;
            }
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(output.Position);
                write((i + 1) + " 0 obj\n");
                output.Write(objects[i], 0, objects[i].Length);
                write("\nendobj\n");
            }
            var xref = output.Position;
            write("xref\n0 " + (objects.Count + 1) + "\n0000000000 65535 f \n");
            foreach (var offset in offsets) write(offset.ToString("0000000000") + " 00000 n \n");
            write("trailer\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R /ID [" + Hex(id) + " " + Hex(id) + "]" + (encrypt ? " /Encrypt " + encryptNumber + " 0 R" : "") + " >>\nstartxref\n" + xref + "\n%%EOF\n");
            return output.ToArray();
        }

        private static string Widths(string path, out int pages)
        {
            int error;
            using (var document = Pdfium.Open(path, null, out error))
            {
                pages = document == null ? -1 : document.PageCount;
                if (document == null) return "?";
                var text = "";
                foreach (var size in document.Sizes()) text += Math.Round(size[0]) + "x" + Math.Round(size[1]) + " ";
                return text.Trim();
            }
        }

        private static byte[] Pixels(byte[] pdf, string password, int page, int longest, out int width, out int height)
        {
            int error;
            width = 0;
            height = 0;
            using (var document = Pdfium.Open(pdf, password, out error))
                return document == null ? null : document.Render(page, longest, out width, out height);
        }

        private static int Differences(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return -1;
            var count = 0;
            for (var i = 0; i + 3 < a.Length; i += 4)
                if (Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 24) count++;
            return count;
        }

        private static async Task ProbeLot30Tools(string folder, string six, string two, byte[] bloated, byte[] shrunk, byte[] sealedPdf)
        {
            int pages, w, h, w2, h2;
            var sixBytes = File.ReadAllBytes(six);

            // Le compacteur et le verrou, relus par PDFium.
            Check(Differences(Pixels(bloated, null, 0, 400, out w, out h), Pixels(shrunk, null, 0, 400, out w2, out h2)) == 0 && w == w2 && Pixels(shrunk, null, 2, 400, out w, out h) != null, "le PDF compacté se rouvre : trois pages, la première dessinée au point près comme avant");
            int error;
            using (var closed = Pdfium.Open(sealedPdf, null, out error)) Check(closed == null && error == Pdfium.ErrorPassword, "le PDF verrouillé par Marabook : PDFium refuse de l'ouvrir sans mot de passe");
            Check(Differences(Pixels(sealedPdf, "sésame ouvre-toi", 3, 400, out w, out h), Pixels(sixBytes, null, 3, 400, out w2, out h2)) == 0 && w > 0, "…et l'ouvre avec le bon (accents compris) : la page se dessine comme celle d'origine");

            // ---------------------------------------------- scinder
            await _c.OpenAtelier(PdfaahView.BoxPdfaah);
            await _c.OpenAtelier(PdfaahView.ToolSplit);
            await Settle();
            Check(await View.LoadJob(six) && Job != null && Job.Pages == 6 && Pending == null, "Scinder : un PDF choisi, 6 pages ; rien n'est encore à perdre");
            await Settle();
            Shot(_c.Window, "lot30-scinder.png");
            var partA = Path.Combine(folder, "a.pdf");
            var partB = Path.Combine(folder, "b.pdf");
            Check(await View.RunSplit(2, partA, partB) && View.LastToolOk, "…coupé après la page 2 : deux fichiers (" + View.LastToolStatus + ")");
            var widthsA = Widths(partA, out pages);
            var pagesA = pages;
            var widthsB = Widths(partB, out pages);
            Check(pagesA == 2 && widthsA == "310x600 320x600" && pages == 4 && widthsB.StartsWith("330x600") && widthsB.EndsWith("360x600"), "…relus : 2 pages (" + widthsA + ") et 4 pages (" + widthsB + ")");
            Check(File.ReadAllBytes(six).Length == sixBytes.Length, "…le PDF d'origine n'a pas changé");

            // ---------------------------------------------- pages blanches
            await _c.OpenAtelier(PdfaahView.BoxPdfaah);
            Check(Job == null, "quitter un outil retire son PDF");
            await _c.OpenAtelier(PdfaahView.ToolBlank);
            await View.LoadJob(six);
            await Settle();
            int at;
            double bw, bh;
            View.BlankForProbe(out at, out bw, out bh);
            Check(at == 6 && Math.Round(bw) == 360 && Math.Round(bh) == 600, "Pages blanches : d'office à la fin, à la taille de la page voisine (" + Math.Round(bw) + " × " + Math.Round(bh) + " pt)");
            View.ChooseForProbe("atelier-blank-where", 2);
            View.SetForProbe("atelier-blank-after", "2");
            View.BlankForProbe(out at, out bw, out bh);
            Check(at == 2 && Math.Round(bw) == 320, "« après la page 2 » : la page blanche prend la taille de la page 2");
            View.CustomBlankForProbe();
            View.ChooseForProbe("atelier-blank-format", 0);
            View.BlankForProbe(out at, out bw, out bh);
            Check(Math.Abs(bw - Number0(PdfPrintCheck.Formats[0][1]) * 72 / 25.4) < 0.5, "« une autre taille » : le format choisi (" + PdfPrintCheck.Formats[0][0] + ")");
            Shot(_c.Window, "lot30-pages-blanches.png");
            var blank = Path.Combine(folder, "blanches.pdf");
            Check(await View.RunBlank(2, 2, 200, 300, blank), "…deux pages blanches glissées après la page 2");
            var widths = Widths(blank, out pages);
            Check(pages == 8 && widths.StartsWith("310x600 320x600 200x300 200x300 330x600"), "…relu : 8 pages, les blanches à leur place et à leur taille (" + widths + ")");

            // ---------------------------------------------- fusionner
            await _c.OpenAtelier(PdfaahView.BoxPdfaah);
            await _c.OpenAtelier(PdfaahView.ToolMerge);
            Check(await View.AddToMerge(six) && await View.AddToMerge(two) && View.MergeCountForProbe == 2 && View.MergeOrderForProbe() == "six-pages deux-pages", "Fusionner : deux PDF dans la liste");
            View.MoveInMerge(1, -1);
            await Settle();
            Check(View.MergeOrderForProbe() == "deux-pages six-pages" && Pending != null, "…réordonnés ; il y a maintenant du travail à perdre");
            Shot(_c.Window, "lot30-fusionner.png");
            var merged = Path.Combine(folder, "fusion.pdf");
            Check(await View.RunMerge(merged) && Pending == null, "…fusionnés (" + View.LastToolStatus + ")");
            widths = Widths(merged, out pages);
            Check(pages == 8 && widths.StartsWith("510x600 520x600 310x600"), "…relu : 8 pages, dans l'ordre de la liste (" + widths + ")");

            // ---------------------------------------------- pivoter
            await _c.OpenAtelier(PdfaahView.BoxPdfaah);
            await _c.OpenAtelier(PdfaahView.ToolRotate);
            await View.LoadJob(six);
            for (var i = 0; i < 30 && !View.LastPreviewDrawn; i++) await Settle();
            Check(View.LastPreviewDrawn, "Pivoter : l'aperçu montre la première page tournée");
            Shot(_c.Window, "lot30-pivoter.png");
            var rotated = Path.Combine(folder, "pivote.pdf");
            Check(await View.RunRotate(1, new List<int> { 0, 2 }, rotated), "…les pages 1 et 3 tournées d'un quart de tour");
            widths = Widths(rotated, out pages);
            Check(pages == 6 && widths.StartsWith("600x310 320x600 600x330 340x600"), "…relu : elles sont couchées, les autres non (" + widths + ")");
            string problem;
            Check(PdfPages.Parse("1-3, 7", 6, out problem) == null && problem.Contains("6 pages") && PdfPages.Describe(PdfPages.Parse("5, 1-3,3", 6, out problem)) == "1-3, 5", "une liste de pages se lit (« 5, 1-3 ») et dit quand elle sort du PDF");

            // ---------------------------------------------- quitter avec du travail
            View.ChooseForProbe("atelier-rotate-turn", 2);
            await Settle();
            Check(Pending == "« Pivoter »", "un réglage changé après l'enregistrement : il y a de nouveau du travail à perdre");
            var leaving = _c.OpenAtelier(PdfaahView.BoxPdfaah);
            Check(await Answer(leaving, "Non") && !leaving.Result && _c.AtelierScreen == PdfaahView.ToolRotate && Job != null, "quitter l'outil prévient que le travail sera perdu ; « Non » : on reste, le PDF est toujours là");
            leaving = _c.OpenAtelier(PdfaahView.BoxPdfaah);
            Check(await Answer(leaving, "Oui") && leaving.Result && _c.AtelierScreen == PdfaahView.BoxPdfaah && Job == null, "…« Oui » : on quitte, le PDF est retiré");
            // Quitter l'Atelier par la Pile.
            await _c.OpenAtelier(PdfaahView.ToolRotate);
            await View.LoadJob(six);
            View.ChooseForProbe("atelier-rotate-turn", 1);
            await Settle();
            Leave();
            MessageDialog asked = null;
            for (var i = 0; i < 30 && asked == null; i++) { await Settle(); asked = OpenWindow<MessageDialog>(); }
            Check(asked != null && !_c.AtelierPage.IsVisible && Job != null, "quitter l'Atelier par la Pile avec du travail en cours : un avertissement, et tout est encore là");
            Press(asked, "Oui");
            for (var i = 0; i < 20 && !_c.AtelierPage.IsVisible; i++) await Settle();
            Check(_c.AtelierPage.IsVisible && _c.AtelierScreen == PdfaahView.ToolRotate && Job != null, "…« Oui » y ramène, le PDF et ses réglages intacts");
            Leave();
            asked = null;
            for (var i = 0; i < 30 && asked == null; i++) { await Settle(); asked = OpenWindow<MessageDialog>(); }
            Press(asked, "Non");
            for (var i = 0; i < 20 && Job != null; i++) await Settle();
            Check(!_c.AtelierPage.IsVisible && Job == null, "…« Non » : le PDF est retiré");
            Return();
            await Settle();
            await Settle();

            // ---------------------------------------------- filigrane
            await Go(PdfaahView.ToolWatermark);
            await View.LoadJob(six);
            for (var i = 0; i < 40 && !View.LastPreviewDrawn; i++) await Settle();
            Check(View.LastPreviewDrawn, "Filigrane : l'aperçu montre la page avec « BROUILLON » en travers");
            View.SetForProbe("atelier-mark-text", "ÉPREUVE non corrigée");
            for (var i = 0; i < 8; i++) await Settle();
            Shot(_c.Window, "lot30-filigrane.png");
            var mark = View.WatermarkForProbe();
            mark.Opacity = 0.5;
            var marked = Path.Combine(folder, "filigrane.pdf");
            Check(await View.RunWatermark(mark, marked), "…posé sur toutes les pages (" + View.LastToolStatus + ")");
            var markedBytes = File.ReadAllBytes(marked);
            var plain = Pixels(sixBytes, null, 4, 500, out w, out h);
            var withMark = Pixels(markedBytes, null, 4, 500, out w2, out h2);
            var changed = Differences(plain, withMark);
            Check(Widths(marked, out pages).StartsWith("310x600") && pages == 6 && changed > 400, "…relu : 6 pages aux mêmes tailles ; la page 5 porte bien le texte (" + changed + " points changés)");
            // En travers : du texte dans le quart bas-gauche ET dans le quart haut-droit, rien dans les deux autres coins.
            Func<int, int, int> zone = delegate(int qx, int qy)
            {
                var n = 0;
                for (var y = qy * h / 4; y < (qy + 1) * h / 4; y++)
                    for (var x = qx * w / 4; x < (qx + 1) * w / 4; x++)
                    {
                        var i = (y * w + x) * 4;
                        if (Math.Abs(plain[i] - withMark[i]) + Math.Abs(plain[i + 1] - withMark[i + 1]) + Math.Abs(plain[i + 2] - withMark[i + 2]) > 24) n++;
                    }
                return n;
            };
            Check(zone(0, 3) + zone(1, 2) > 40 && zone(3, 0) + zone(2, 1) > 40 && zone(0, 0) == 0 && zone(3, 3) == 0, "…il monte du bas-gauche vers le haut-droit, et laisse les deux autres coins vides");
            mark = View.WatermarkForProbe();
            mark.Layout = Pdfium.Watermark.Head;
            mark.Pages = delegate(int index, int count) { return index == 0; };
            var headed = Path.Combine(folder, "filigrane-tete.pdf");
            await View.RunWatermark(mark, headed);
            var headedBytes = File.ReadAllBytes(headed);
            var top = Differences(Pixels(sixBytes, null, 0, 500, out w, out h), Pixels(headedBytes, null, 0, 500, out w2, out h2));
            Check(top > 20 && Differences(Pixels(sixBytes, null, 1, 500, out w, out h), Pixels(headedBytes, null, 1, 500, out w2, out h2)) == 0, "« en tête, la première page seulement » : la page 1 change, la page 2 pas d'un point");
            // Une page déjà tournée : le filigrane se lit toujours dans le sens de la page.
            var turned = Pdfium.Rotate(sixBytes, delegate(int index) { return 1; });
            var turnedMark = Pdfium.AddWatermark(turned, new Pdfium.Watermark { Text = "SENS", Layout = Pdfium.Watermark.Head, Size = 0.9, Opacity = 1 });
            var tp = Pixels(turned, null, 0, 600, out w, out h);
            var tm = Pixels(turnedMark, null, 0, 600, out w2, out h2);
            int upper = 0, lower = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var i = (y * w + x) * 4;
                    if (Math.Abs(tp[i] - tm[i]) + Math.Abs(tp[i + 1] - tm[i + 1]) + Math.Abs(tp[i + 2] - tm[i + 2]) > 24) { if (y < h / 4) upper++; else lower++; }
                }
            Check(w > h && upper > 30 && lower == 0, "sur une page couchée, « en tête » reste en haut de ce qu'on voit (" + upper + " points en haut, " + lower + " ailleurs)");

            // ---------------------------------------------- signer
            await Go(PdfaahView.ToolSign);
            await View.LoadJob(six);
            for (var i = 0; i < 30 && !View.LastPreviewDrawn; i++) await Settle();
            var pad = SignaturePadDialog.ForProbe(_c.Window);
            var drawn = pad.DrawForProbe(new Point(60, 150), new Point(120, 60), new Point(180, 150), new Point(240, 70), new Point(330, 140));
            pad.Close();
            Check(drawn != null && drawn.Width > 200 && drawn.Width < 1100 && drawn.Height < 400 && drawn.Pixels.Length == drawn.Width * drawn.Height * 4, "le pavé de signature rend le tracé en image, rognée à ce qui est tracé (" + (drawn == null ? "-" : drawn.Width + " × " + drawn.Height) + ")");
            var inked = 0;
            var clear = 0;
            if (drawn != null) for (var i = 0; i + 3 < drawn.Pixels.Length; i += 4) { if (drawn.Pixels[i + 3] > 200) inked++; else if (drawn.Pixels[i + 3] == 0) clear++; }
            Check(inked > 300 && clear > inked * 3, "…à fond transparent : " + inked + " points d'encre, " + clear + " points vides");
            var stamp = new byte[80 * 40 * 4];
            for (var i = 0; i < stamp.Length; i += 4) { stamp[i] = 200; stamp[i + 1] = 30; stamp[i + 2] = 20; stamp[i + 3] = 255; } // BGRA : bleu
            View.SetSignatureForProbe(stamp, 80, 40);
            View.SetForProbe("atelier-sign-page", "2");
            for (var i = 0; i < 6; i++) await Settle();
            View.SetForProbe("atelier-sign-size", "40");
            View.PlaceSignature(100, 150);
            await Settle();
            Shot(_c.Window, "lot30-signer.png");
            var signed = Path.Combine(folder, "signe.pdf");
            Check(await View.RunSign(signed), "Signer : la signature posée sur la page 2 (" + View.LastToolStatus + ")");
            var signedBytes = File.ReadAllBytes(signed);
            var page2 = Pixels(signedBytes, null, 1, 600, out w, out h); // 320 × 600 pt : 1 point = 1 pixel
            var centre = page2 == null ? -1 : (150 * w + 100) * 4;
            var outside = page2 == null ? -1 : (150 * w + 200) * 4;
            var original2 = Pixels(sixBytes, null, 1, 600, out w2, out h2);
            Check(page2 != null && page2[centre] > 150 && page2[centre + 2] < 90 && original2[outside] == page2[outside] && original2[outside + 1] == page2[outside + 1], "…relu : l'image est là où on l'a placée (son centre à 100 × 150 pt du coin haut-gauche), et pas à côté");
            Check(Differences(Pixels(sixBytes, null, 0, 400, out w, out h), Pixels(signedBytes, null, 0, 400, out w2, out h2)) == 0, "…les autres pages n'ont pas bougé");

            // ---------------------------------------------- compresser
            var heavy = Path.Combine(folder, "lourd.pdf");
            File.WriteAllBytes(heavy, ImagePdf());
            await Go(PdfaahView.ToolCompress);
            await View.LoadJob(heavy);
            var lossless = await View.RunCompress(0);
            Check(lossless != null && lossless.Problem == null && lossless.After < lossless.Before && lossless.Deflated >= 1, "Compresser, sans perte : " + (lossless == null ? "-" : lossless.Before + " → " + lossless.After + " octets (" + lossless.Deflated + " flux compressé)"));
            var strong = await View.RunCompress(2);
            Check(strong != null && strong.Problem == null && View.LastDiet != null && View.LastDiet.Seen == 1 && View.LastDiet.Replaced == 1 && strong.After < strong.Before / 8, "…fort : l'image de 600 × 600 points, posée sur 100 × 100 pt, est réduite — " + (strong == null ? "-" : strong.Before + " → " + strong.After + " octets"));
            await Settle();
            Shot(_c.Window, "lot30-compresser.png");
            var light = Path.Combine(folder, "leger.pdf");
            Check(await View.SaveCompressed(light) && Pending == null, "…et s'enregistre");
            var lightBytes = File.ReadAllBytes(light);
            var heavyPixels = Pixels(File.ReadAllBytes(heavy), null, 0, 400, out w, out h);
            var lightPixels = Pixels(lightBytes, null, 0, 400, out w2, out h2);
            var far = 0;
            if (heavyPixels != null && lightPixels != null && heavyPixels.Length == lightPixels.Length)
                for (var i = 0; i + 3 < heavyPixels.Length; i += 4) if (Math.Abs(heavyPixels[i] - lightPixels[i]) + Math.Abs(heavyPixels[i + 1] - lightPixels[i + 1]) + Math.Abs(heavyPixels[i + 2] - lightPixels[i + 2]) > 90) far++;
            Check(lightPixels != null && w == w2 && far < w * h / 200, "…relu : même page, même image à l'œil (" + far + " points nettement différents sur " + (w * h) + ")");
            await View.LoadJob(six);
            var nothing = await View.RunCompress(0);
            Check(nothing != null && Pending == null && nothing.After >= nothing.Before - Math.Max(2048, nothing.Before / 100), "un PDF déjà léger : c'est dit, et rien n'est proposé à l'enregistrement");

            // ---------------------------------------------- convertir
            await Go(PdfaahView.ToolConvert);
            await View.LoadJob(six);
            await Settle();
            Shot(_c.Window, "lot30-convertir.png");
            var images = Path.Combine(folder, "images");
            Directory.CreateDirectory(images);
            var count = await View.RunJpeg(images, 72, 85);
            await Settle();
            var files = Directory.GetFiles(images, "*.jpg");
            Array.Sort(files, StringComparer.Ordinal);
            byte[] jp;
            int jw = 0, jh = 0;
            var decoded = files.Length > 0 && PdfImages.Decode(File.ReadAllBytes(files[0]), out jp, out jw, out jh);
            Check(count == 6 && files.Length == 6 && Path.GetFileName(files[0]) == "six-pages-01.jpg" && decoded && jw == 310 && jh == 600, "Convertir en JPEG : six images, une par page, à 72 ppp (" + (files.Length > 0 ? Path.GetFileName(files[0]) + ", " + jw + " × " + jh : "-") + ")");
            var pig = Environment.GetEnvironmentVariable("MARABOOK_PDFPIG_FOLDER");
            if (!string.IsNullOrEmpty(pig) && Directory.Exists(pig))
            {
                Directory.CreateDirectory(PdfPigBridge.Folder);
                foreach (var file in Directory.GetFiles(pig)) File.Copy(file, Path.Combine(PdfPigBridge.Folder, Path.GetFileName(file)), true);
                Check(PdfPigBridge.Installed, "PdfPig posé dans le dossier d'essai, empreintes vérifiées");
                var docx = Path.Combine(folder, "vide.docx");
                Check(!await View.RunWord(docx) && !File.Exists(docx) && View.LastToolStatus.Contains("pas de texte"), "Convertir en Word un PDF sans texte : refusé, et c'est dit");
                var texted = Path.Combine(folder, "texte.pdf");
                File.WriteAllBytes(texted, TextPdf());
                await View.LoadJob(texted);
                docx = Path.Combine(folder, "texte.docx");
                var done = await View.RunWord(docx);
                var body = "";
                if (done && File.Exists(docx))
                    using (var zip = ZipFile.OpenRead(docx))
                    using (var reader = new StreamReader(zip.GetEntry("word/document.xml").Open(), Encoding.UTF8)) body = reader.ReadToEnd();
                Check(done && body.Contains("Bonjour") && body.Contains("Marabook"), "…un PDF de texte : le document Word porte son texte (" + View.LastToolStatus + ")");
            }
            else Console.WriteLine("  PdfPig absent (MARABOOK_PDFPIG_FOLDER) : « PDF vers Word » n'est pas joué.");

            // ---------------------------------------------- verrouiller, puis déverrouiller
            await Go(PdfaahView.ToolLock);
            await View.LoadJob(six);
            await Settle();
            Shot(_c.Window, "lot30-verrouiller.png");
            var locked = Path.Combine(folder, "verrouille.pdf");
            Check(!await View.RunLock("", locked) && !File.Exists(locked), "Verrouiller sans mot de passe : refusé");
            Check(await View.RunLock("Une phrase à moi, 2026", locked) && File.Exists(locked), "…avec un mot de passe : la copie s'écrit, après vérification (" + View.LastToolStatus + ")");
            using (var closed = Pdfium.Open(locked, null, out error)) Check(closed == null && error == Pdfium.ErrorPassword, "…elle ne s'ouvre pas sans lui");
            using (var open = Pdfium.Open(locked, "Une phrase à moi, 2026", out error)) Check(open != null && open.PageCount == 6 && open.Encrypted, "…et s'ouvre avec, sur ses 6 pages");
            await Go(PdfaahView.ToolRotate);
            Check(!await View.LoadJob(locked) && Job == null && View.LastToolStatus.Contains("verrouillé"), "un PDF verrouillé donné à un autre outil : refusé, renvoi à l'Unlocker");
            await Go(PdfaahView.ToolUnlocker);
            await View.RunUnlocker(locked, "Une phrase à moi, 2026");
            var free = Path.Combine(folder, "libre.pdf");
            Check(View.LastUnlockState == "verrouillé" && await View.SaveUnlocked(locked, free), "l'Unlocker rouvre la copie verrouillée par Marabook, avec son mot de passe");
            using (var open = Pdfium.Open(free, null, out error)) Check(open != null && !open.Encrypted && open.PageCount == 6, "…et en écrit une copie libre : la boucle est bouclée");
            CloseFiles();

            // ---------------------------------------------- Préférences › Dépendances
            var prefs = await _c.OpenPreferences("Dépendances");
            var pdfium = new Module().Dependencies.FirstOrDefault(delegate(ModuleDependency d) { return d.Key == "pdfium"; });
            var card = prefs.GetVisualDescendants().OfType<Border>().FirstOrDefault(delegate(Border b) { return "dependency:pdfium".Equals(b.Tag); });
            var folderShown = card == null ? null : card.GetVisualDescendants().OfType<SelectableTextBlock>().FirstOrDefault(delegate(SelectableTextBlock t) { return "dependency-folder".Equals(t.Tag); });
            var loses = card == null ? null : card.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault(delegate(TextBlock t) { return "dependency-loses".Equals(t.Tag); });
            Check(pdfium != null && card != null && FolderSize(pdfium.Folder) > 1024 * 1024 && folderShown != null && folderShown.Text == Pdfium.Folder && loses != null && loses.Inlines.Count == 2 && pdfium.Loses.Contains("Chop-Chop") && pdfium.Loses.Contains("filigrane"),
                "Préférences › Dépendances : PDFium, déclaré par le module, avec son dossier et ce qu'on perd à le retirer");
            Shot(prefs, "lot30-preferences-dependances.png");
            // Un PDF resté ouvert dans l'Atelier ne bloque pas la désinstallation : il est rendu d'abord.
            await Go(PdfaahView.ToolChop);
            await View.Chop.Open(six);
            var remove = prefs.GetVisualDescendants().OfType<Button>().FirstOrDefault(delegate(Button b) { return "dependency-remove:pdfium".Equals(b.Tag); });
            if (remove != null) remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(remove != null && await _c.PressInDialog("Oui"), "« Désinstaller » demande d'abord, en disant ce qu'on perd");
            await Settle();
            Check(!Pdfium.Installed && prefs.GetVisualDescendants().OfType<TextBlock>().Any(delegate(TextBlock t) { return t.Text == "PDFium est désinstallé."; }) && View.Chop.PageCountForProbe == 0 && new Module().Dependencies.Count == 0
                && !prefs.GetVisualDescendants().OfType<Border>().Any(delegate(Border b) { return "dependency:pdfium".Equals(b.Tag); }), "« Désinstaller » le retire (le PDF ouvert dans Chop-Chop est rendu d'abord) ; la liste ne le montre plus");
            prefs.Close();
            await Settle();
        }

        private static double Number0(string text)
        {
            double value;
            return double.TryParse((text ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        // ================================================================ des PDF d'essai

        /// <summary>Écrit un PDF à partir de ses objets (le n° 1 est le catalogue) ; « extra » : du lest que rien ne cite.</summary>
        private static byte[] RawPdf(List<byte[]> objects)
        {
            var latin = Encoding.GetEncoding(28591);
            var output = new MemoryStream();
            var offsets = new List<long>();
            Action<string> write = delegate(string text) { var bytes = latin.GetBytes(text); output.Write(bytes, 0, bytes.Length); };
            write("%PDF-1.4\n%âãÏÓ\n");
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(output.Position);
                write((i + 1) + " 0 obj\n");
                output.Write(objects[i], 0, objects[i].Length);
                write("\nendobj\n");
            }
            var xref = output.Position;
            write("xref\n0 " + (objects.Count + 1) + "\n0000000000 65535 f \n");
            foreach (var offset in offsets) write(offset.ToString("0000000000") + " 00000 n \n");
            write("trailer\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            return output.ToArray();
        }

        private static byte[] StreamObject(string dict, byte[] data)
        {
            var latin = Encoding.GetEncoding(28591);
            var buffer = new MemoryStream();
            var head = latin.GetBytes("<< " + dict + " /Length " + data.Length + " >>\nstream\n");
            buffer.Write(head, 0, head.Length);
            buffer.Write(data, 0, data.Length);
            var tail = latin.GetBytes("\nendstream");
            buffer.Write(tail, 0, tail.Length);
            return buffer.ToArray();
        }

        /// <summary>Trois pages au MÊME contenu, écrit trois fois sans compression, plus un gros objet que rien ne cite.</summary>
        private static byte[] BloatedPdf()
        {
            var latin = Encoding.GetEncoding(28591);
            var content = new StringBuilder();
            for (var i = 0; i < 400; i++) content.Append("0.").Append(i % 9 + 1).Append(" 0.3 0.6 rg ").Append(20 + i % 37 * 6).Append(" ").Append(20 + i % 53 * 9).Append(" 14 9 re f\n");
            var bytes = latin.GetBytes(content.ToString());
            var objects = new List<byte[]>();
            objects.Add(latin.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));
            objects.Add(latin.GetBytes("<< /Type /Pages /Count 3 /Kids [3 0 R 5 0 R 7 0 R] >>"));
            for (var i = 0; i < 3; i++)
            {
                objects.Add(latin.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 520] /Resources << >> /Contents " + (4 + 2 * i) + " 0 R >>"));
                objects.Add(StreamObject("", bytes));
            }
            var junk = new byte[24000];
            for (var i = 0; i < junk.Length; i++) junk[i] = (byte)('A' + i % 23);
            objects.Add(StreamObject("/Marabook /Lest", junk));
            return RawPdf(objects);
        }

        /// <summary>Une page portant une image RVB de 600 × 600 points, non compressée, posée sur 100 × 100 pt.</summary>
        private static byte[] ImagePdf()
        {
            var latin = Encoding.GetEncoding(28591);
            const int side = 600;
            var pixels = new byte[side * side * 3];
            for (var y = 0; y < side; y++)
                for (var x = 0; x < side; x++)
                {
                    var i = (y * side + x) * 3;
                    pixels[i] = (byte)(40 + x * 200 / side + (x * 7 + y * 13) % 11);
                    pixels[i + 1] = (byte)(60 + y * 150 / side + (x * 5 + y * 3) % 9);
                    pixels[i + 2] = (byte)(200 - x * 120 / side + (x + y) % 7);
                }
            var objects = new List<byte[]>();
            objects.Add(latin.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));
            objects.Add(latin.GetBytes("<< /Type /Pages /Count 1 /Kids [3 0 R] >>"));
            objects.Add(latin.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 300] /Resources << /XObject << /Im1 5 0 R >> >> /Contents 4 0 R >>"));
            objects.Add(StreamObject("", latin.GetBytes("q 100 0 0 100 100 100 cm /Im1 Do Q\n0.8 0.1 0.1 rg 20 20 60 20 re f\n")));
            objects.Add(StreamObject("/Type /XObject /Subtype /Image /Width " + side + " /Height " + side + " /ColorSpace /DeviceRGB /BitsPerComponent 8", pixels));
            return RawPdf(objects);
        }

        /// <summary>Une page de vrai texte (Helvetica), pour la conversion vers Word.</summary>
        private static byte[] TextPdf()
        {
            var latin = Encoding.GetEncoding(28591);
            var objects = new List<byte[]>();
            objects.Add(latin.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));
            objects.Add(latin.GetBytes("<< /Type /Pages /Count 1 /Kids [3 0 R] >>"));
            objects.Add(latin.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 420 595] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>"));
            objects.Add(StreamObject("", latin.GetBytes("BT /F1 12 Tf 60 520 Td (Bonjour le monde, ceci est un texte de sonde.) Tj 0 -16 Td (Il tient sur deux lignes, pour Marabook.) Tj 0 -40 Td (Un second paragraphe vient ensuite, plus bas.) Tj ET\n")));
            objects.Add(latin.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
            return RawPdf(objects);
        }
    }
}
