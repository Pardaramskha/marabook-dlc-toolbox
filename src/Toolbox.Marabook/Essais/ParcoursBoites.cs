using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Marabook.App;
using Toolbox.Images;
using Toolbox.Lettres;
using Toolbox.Pdf;
using P = Toolbox.Pdf.Essais.Parcours;

namespace Toolbox.Essais
{
    /// <summary>LES PARCOURS DU SOCLE ET DES DEUX NOUVELLES BOÎTES (25/12/2026, phases 3 à 5) — joués DANS Marabook
    /// sur le module installé, PAR LES GESTES, comme ceux de PDFaah (Parcours.cs, dont ils reprennent les gestes) :
    /// vrais clics, frappe, Tab, dépôt de fichiers. Seule triche : les sélecteurs de fichiers du système
    /// (IToolHost.AnswerPickers) ; « Ouvrir » et « Montrer dans le dossier » ne lancent rien pendant un essai,
    /// l'hôte dit seulement ce qu'il aurait tendu au système.
    ///
    /// Chaque résultat est relu par UN AUTRE PROGRAMME : qpdf et Poppler pour les PDF, LibreOffice pour les
    /// textes, Pillow (essais/controle-image.py) pour les images. Un contrôleur absent donne « Pas essayé », pas
    /// un succès. TOOLBOX_ESSAIS_OUTILS : le dossier « essais » du dépôt (le script de contrôle).</summary>
    internal static class ParcoursBoites
    {
        private static ITrialContext _c;
        private static string _work, _out, _files;
        private static readonly Stopwatch Clock = new Stopwatch();

        private static void Check(bool condition, string label) { _c.Check(condition, label); }
        private static Task Settle() { return _c.Settle(); }
        private static ToolPage Page { get { return _c.CurrentTool as ToolPage; } }
        private static PdfaahView Pdf { get { return _c.CurrentTool as PdfaahView; } }

        // ================================================================ gestes communs

        private static async Task Leave()
        {
            var pdf = Pdf;
            if (pdf != null) pdf.DropWork();
            var page = Page;
            if (page != null) page.Release();
            await Settle();
        }

        private static async Task<bool> ByTiles(string box, string tool)
        {
            await Leave();
            await _c.OpenAtelier("");
            var tile = P.One<Border>("atelier-box:" + box);
            if (tile == null || !await _c.Click(tile)) return false;
            await Settle();
            if (_c.AtelierScreen != box) return false;
            var one = P.One<Border>("atelier-tool:" + tool);
            if (one == null || !await _c.Click(one)) return false;
            await Settle();
            return _c.AtelierScreen == tool && _c.CurrentTool != null;
        }

        private static async Task<bool> ByPalette(string title, string tool)
        {
            await Leave();
            await _c.LeaveAtelier();
            var chosen = await _c.OpenFromPalette(title);
            await Settle();
            return chosen == title && _c.AtelierScreen == tool && _c.CurrentTool != null;
        }

        private static async Task<bool> Enter(string box, string tool, string title)
        {
            Check(await ByTiles(box, tool), title + " : s'ouvre depuis l'accueil de l'Atelier, par les tuiles (trois clics)");
            Check(await ByPalette(title, tool), title + " : s'ouvre depuis la recherche rapide, par son raccourci et son nom");
            P.Asked.Clear();
            return _c.CurrentTool != null && _c.AtelierScreen == tool;
        }

        /// <summary>Des fichiers donnés par le bouton : un clic, le sélecteur répond ces chemins.</summary>
        private static async Task<bool> Give(string picker, params string[] files)
        {
            P.Answer(picker, files);
            P.Asked.Remove(picker);
            if (!await P.ClickTag<Button>("tb-choose")) return false;
            return await P.Wait(delegate { return P.Asked.Contains(picker); }, 50);
        }

        /// <summary>Le bouton principal AU CLAVIER : Tab jusqu'à lui, puis la barre d'espace.</summary>
        private static async Task<bool> MainByKeyboard()
        {
            var main = P.One<Button>("tb-main");
            if (main == null || !main.IsEnabled) return false;
            var choose = P.One<Button>("tb-choose");
            if (choose != null) { choose.Focus(); await Settle(); }
            if (await P.TabTo(main) < 0) return false;
            await _c.Press(Key.Space);
            return true;
        }

        private static async Task<bool> MainByClick()
        {
            var main = P.One<Button>("tb-main");
            return main != null && main.IsEnabled && await _c.Click(main);
        }

        /// <summary>Attend la fin d'un lot lancé par l'outil ouvert ; rend son bilan.</summary>
        private static async Task<BatchResult> LotDone(ToolPage page, int tenths = 1200)
        {
            await P.Wait(delegate { return page.LastLot != null && page.PendingWork == null; }, tenths);
            return page.LastLot;
        }

        private static string Folder(string name)
        {
            var path = Path.Combine(_out, name);
            if (Directory.Exists(path)) Directory.Delete(path, true);
            Directory.CreateDirectory(path);
            return path;
        }

        private static bool NoPartial(string folder)
        {
            return Directory.GetFiles(folder, "*", SearchOption.AllDirectories).All(delegate(string file) { return !file.EndsWith(".partiel", StringComparison.Ordinal); });
        }

        private static string Shown(Control root)
        {
            return string.Join("\n", root.GetVisualDescendants().OfType<TextBlock>().Where(delegate(TextBlock t) { return t.IsEffectivelyVisible; }).Select(delegate(TextBlock t) { return t.Inlines != null && t.Inlines.Count > 0 ? t.Inlines.Text : t.Text ?? ""; }).ToArray());
        }

        private static Dictionary<string, string> Prints(IEnumerable<string> files)
        {
            var prints = new Dictionary<string, string>();
            foreach (var file in files) if (File.Exists(file) && new FileInfo(file).Length >= 0) { try { prints[file] = P.Print(file); } catch (UnauthorizedAccessException) { } catch (IOException) { } }
            return prints;
        }

        private static bool Same(Dictionary<string, string> before)
        {
            foreach (var pair in before) if (!File.Exists(pair.Key) || P.Print(pair.Key) != pair.Value) return false;
            return true;
        }

        // ================================================================ contrôleurs extérieurs

        /// <summary>Le texte d'un document, lu par LibreOffice (converti en texte brut) ; null s'il n'est pas là ou échoue.</summary>
        private static string Office(string file, string filter = "txt:Text (encoded):UTF8", string extension = ".txt")
        {
            if (P.Program("soffice") == null) return null;
            var folder = Path.Combine(_work, "office-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            int code;
            P.Run("soffice", out code, "-env:UserInstallation=file://" + Path.Combine(_work, "profil-office").Replace(" ", "%20"), "--headless", "--convert-to", filter, "--outdir", folder, file);
            var made = Path.Combine(folder, Path.GetFileNameWithoutExtension(file) + extension);
            return File.Exists(made) ? File.ReadAllText(made) : null;
        }

        private static string _checker;

        /// <summary>Ce que Pillow dit de ces images : une ligne de champs par fichier (vide : illisible) ; null : Pillow n'est pas là.</summary>
        private static List<Dictionary<string, string>> Pillow(IList<string> files)
        {
            if (_checker == null || P.Program("python3") == null) return null;
            var all = new List<Dictionary<string, string>>();
            for (var start = 0; start < files.Count; start += 40)
            {
                var arguments = new List<string> { _checker };
                arguments.AddRange(files.Skip(start).Take(40));
                int code;
                var output = P.Run("python3", out code, arguments.ToArray());
                if (output == null || code != 0) return null;
                foreach (var line in output.Split('\n'))
                {
                    if (line.Trim().Length == 0) continue;
                    var fields = new Dictionary<string, string>();
                    if (line.StartsWith("ok ", StringComparison.Ordinal))
                        foreach (var part in line.Substring(3).Split(' ')) { var eq = part.IndexOf('='); if (eq > 0) fields[part.Substring(0, eq)] = part.Substring(eq + 1); }
                    all.Add(fields);
                }
            }
            return all.Count == files.Count ? all : null;
        }

        private static bool Upright(Dictionary<string, string> image) { return image.ContainsKey("hg") && image["hg"] == "rouge" && image["bd"] == "bleu"; }
        private static bool Bare(Dictionary<string, string> image) { return image.ContainsKey("gps") && image["gps"] == "0" && image["exif"] == "0" && image["texte"] == "0" && image["commentaire"] == "0"; }

        // ================================================================ l'essai

        internal static async Task Run(ITrialContext context)
        {
            _c = context;
            P._c = context;
            Console.WriteLine("— Le socle, Lettres et le néant, Imagie-noire : les parcours par les gestes" + (context.Visible ? " (fenêtre visible)" : " (sans écran)"));
            var fixtures = Environment.GetEnvironmentVariable("TOOLBOX_FICHIERS");
            var ready = !string.IsNullOrEmpty(fixtures) && File.Exists(Path.Combine(fixtures, "reference.docx")) && Directory.Exists(Path.Combine(fixtures, "images"));
            Check(ready, "les fichiers d'essai (TOOLBOX_FICHIERS) sont donnés : textes de référence et images");
            if (!ready) return;
            var tools = Environment.GetEnvironmentVariable("TOOLBOX_ESSAIS_OUTILS");
            _checker = !string.IsNullOrEmpty(tools) && File.Exists(Path.Combine(tools, "controle-image.py")) ? Path.Combine(tools, "controle-image.py") : null;

            _work = Path.Combine(Path.GetTempPath(), "toolbox-boites-" + Guid.NewGuid().ToString("N"));
            _out = Path.Combine(_work, "sorties");
            _files = Path.Combine(_work, "fichiers à lire");
            Directory.CreateDirectory(_out);
            Directory.CreateDirectory(_files);
            foreach (var file in Directory.GetFiles(fixtures)) File.Copy(file, Path.Combine(_files, Path.GetFileName(file)));
            Directory.CreateDirectory(Path.Combine(_files, "images"));
            foreach (var file in Directory.GetFiles(Path.Combine(fixtures, "images"))) File.Copy(file, Path.Combine(_files, "images", Path.GetFileName(file)));

            _c.Tools.AnswerPickers(delegate(string title)
            {
                P.Asked.Add(title);
                IReadOnlyList<string> answer;
                return P.Answers.TryGetValue(title, out answer) ? answer : null;
            });
            var pdfiumBefore = Pdfium.FolderOverride;
            try
            {
                await _c.OpenAtelier("");
                await Settle();
                Check(P.One<Border>("atelier-box:" + LettresBox.Box) != null && P.One<Border>("atelier-box:" + ImagesBox.Box) != null, "l'accueil de l'Atelier montre les boîtes « Lettres et le néant » et « Imagie-noire »");
                var home = Shown(_c.AtelierPage);
                Check(home.Contains("Convertir et ranger des textes") && home.Contains("Convertir et préparer des images") && home.Contains("Les outils PDF"), "chaque boîte affiche son sous-titre à côté de son nom");
                _c.Shot(_c.Window, "boites-accueil.png");
                await Help();

                var nupkg = Environment.GetEnvironmentVariable("MARABOOK_PDFIUM_NUPKG");
                if (!string.IsNullOrEmpty(nupkg) && File.Exists(nupkg) && P.Program("qpdf") != null)
                {
                    Pdfium.FolderOverride = Path.Combine(_work, "pdfium");
                    var problem = Pdfium.InstallFromFile(nupkg);
                    Check(problem == null && Pdfium.Installed, "PDFium installé dans le dossier d'essai (" + (problem ?? "ok") + ")");
                    if (Pdfium.Installed) await Socle();
                }
                else _c.Info("Pas essayé : le socle sur les PDF (dépôt, lot de 20, annulation) — il faut MARABOOK_PDFIUM_NUPKG et qpdf.");

                await ConvertText();
                await MergeText();
                await SplitText();
                await CleanText();
                await ConvertImage();
                await ResizeImage();
                await StripImage();
                await ImagesToPdf();
            }
            finally
            {
                _c.Tools.AnswerPickers(null);
                await Leave();
                await _c.OpenAtelier("");
                if (Pdfium.FolderOverride != pdfiumBefore) { Pdfium.Remove(); Pdfium.FolderOverride = pdfiumBefore; }
                await _c.LeaveAtelier();
                var keep = Environment.GetEnvironmentVariable("TOOLBOX_ESSAIS_SORTIES");
                if (!string.IsNullOrEmpty(keep))
                {
                    foreach (var file in Directory.GetFiles(_out, "*", SearchOption.AllDirectories))
                    {
                        var target = Path.Combine(keep, "boites", Path.GetRelativePath(_out, file));
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        try { File.Copy(file, target, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    }
                }
                try
                {
                    foreach (var folder in Directory.GetDirectories(_work, "*", SearchOption.AllDirectories)) Unlock(folder);
                    Directory.Delete(_work, true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>L'aide : F1 sur une boîte ouvre son sujet, F1 sur un outil l'ouvre à l'étape de cet outil.</summary>
        private static async Task Help()
        {
            var cases = new[]
            {
                new[] { PdfaahView.BoxPdfaah, "PDFaah", "Les outils PDF" },
                new[] { PdfaahView.ToolCompress, "PDFaah", "Compresser" },
                new[] { PdfaahView.ToolChop, "PDFaah", "Chop-Chop" },
                new[] { LettresBox.Box, "Lettres et le néant", "Convertir et ranger des textes" },
                new[] { LettresBox.ToolSplit, "Lettres et le néant", "Découper un manuscrit" },
                new[] { ImagesBox.Box, "Imagie-noire", "Convertir et préparer des images" },
                new[] { ImagesBox.ToolStrip, "Imagie-noire", "Effacer les données cachées" }
            };
            var wrong = new List<string>();
            foreach (var one in cases)
            {
                await Leave();
                await _c.OpenAtelier(one[0]);
                await Settle();
                // L'image de chaque boîte, pour son sujet d'aide (Aide/tb-*.jpg est tirée de ces captures).
                if (one[0] == PdfaahView.BoxPdfaah || one[0] == LettresBox.Box || one[0] == ImagesBox.Box) _c.Shot(_c.AtelierPage, "aide-boite-" + one[0] + ".png");
                await _c.Press(Key.F1);
                await P.Wait(delegate { return _c.HelpShown != null; }, 30);
                var shown = _c.HelpShown;
                if (shown != one[1] + " | " + one[2]) wrong.Add(one[0] + " → " + (shown ?? "rien"));
                await _c.CloseHelp();
            }
            Check(wrong.Count == 0, "Aide : F1 sur une boîte ouvre son sujet ; F1 sur un outil ouvre ce sujet à l'étape de l'outil (sept écrans essayés)" + (wrong.Count == 0 ? "" : " — en défaut : " + string.Join(" ; ", wrong.ToArray())));
            // Chaque outil des trois boîtes a son étape, à son nom exact.
            var topics = new Toolbox.Module().HelpTopics;
            var missing = new List<string>();
            foreach (var tool in new Toolbox.Module().Tools)
                if (!topics.Contains("\n* " + tool.Title + "\n") || !topics.Contains("atelier:" + tool.Key)) missing.Add(tool.Title);
            Check(missing.Count == 0, "Aide : chacun des " + new Toolbox.Module().Tools.Count + " outils a son étape d'aide, à son nom" + (missing.Count == 0 ? "" : " — manquent : " + string.Join(", ", missing.ToArray())));
            await Leave();
            await _c.OpenAtelier("");
        }

        private static void Unlock(string path)
        {
            if (OperatingSystem.IsWindows()) return;
            try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        // ================================================================ le socle (phase 3), sur les PDF

        private static async Task Socle()
        {
            const string title = "Socle";
            // Vingt PDF à compresser : dix avec une photo (de quoi maigrir), dix sans (déjà légers).
            var lot = new List<string>();
            for (var i = 1; i <= 20; i++)
            {
                var copy = Path.Combine(_files, (i % 2 == 1 ? "Épreuve à alléger nº " : "texte seul ") + i.ToString("00") + ".pdf");
                File.Copy(Path.Combine(_files, i % 2 == 1 ? "libreoffice-photo.pdf" : "libreoffice-8-pages.pdf"), copy);
                lot.Add(copy);
            }
            var before = Prints(lot);

            // — Un fichier qu'aucun outil ne prend, déposé sur l'accueil : on le dit.
            await Leave();
            await _c.OpenAtelier("");
            var stray = Path.Combine(_files, "inconnu.xyz");
            File.WriteAllText(stray, "?");
            var dropping = _c.Drop(new[] { stray });
            Check(await _c.PressInDialog(null), title + " : un fichier d'un genre inconnu, déposé sur l'accueil — un message le dit (« Aucun outil… »)");
            await dropping;

            // — Un PDF déposé sur l'accueil : l'Atelier propose les outils qui le prennent.
            await _c.Drop(new[] { lot[0] });
            await Settle();
            var offered = (_c.LastDrop ?? "").Split(' ');
            Check(offered.Contains(PdfaahView.ToolCompress) && offered.Contains(PdfaahView.ToolChop) && offered.Contains(ImagesBox.ToolPdf) == false && !offered.Contains(LettresBox.ToolConvert),
                title + " : un PDF déposé sur l'accueil — l'Atelier propose les outils qui prennent un PDF, et eux seuls (" + offered.Length + ")");
            Check(await _c.PickInMenu("atelier-drop:" + PdfaahView.ToolCompress) && await P.Wait(delegate { return _c.AtelierScreen == PdfaahView.ToolCompress && Pdf != null && Pdf.JobForProbe != null; }, 100),
                title + " : « Compresser » choisi dans ce menu — l'outil s'ouvre avec le fichier déposé");

            // — Vingt PDF déposés sur l'outil ouvert : un lot.
            await _c.Drop(lot);
            await P.Wait(delegate { var go = P.One<Button>("atelier-compress-go"); return go != null && Shown(go).Contains("20 PDF"); }, 100);
            Check(_c.LastDrop == "donné:" + PdfaahView.ToolCompress && Shown(_c.AtelierPage).Contains("Lot de 20 PDF"), title + " : 20 PDF déposés sur l'outil ouvert — il les prend en lot, et le bouton dit « Compresser 20 PDF… »");
            Check(await P.Combo("atelier-compress-level", 2), title + " : le niveau réglé au clavier (« Fort »)");
            _c.Shot(_c.Window, "boites-socle-lot.png");

            // — On lance, et on ANNULE au milieu.
            var first = Folder("lot annulé");
            P.Answer("Où écrire les 20 PDF", first);
            ToolKit.LastLot = null;
            Check(await P.ClickTag<Button>("atelier-compress-go"), title + " : « Compresser 20 PDF… » cliqué");
            var cancelled = false;
            for (var i = 0; i < 3000 && ToolKit.LastLot == null; i++)
            {
                var bar = P.One<ProgressBar>("tb-lot-bar");
                var stop = P.One<Button>("tb-lot-cancel");
                if (!cancelled && bar != null && stop != null && bar.Value >= 3) { cancelled = await _c.Click(stop); _c.Shot(_c.Window, "boites-socle-annulation.png"); }
                await Task.Delay(10);
            }
            await P.Wait(delegate { return ToolKit.LastLot != null && Pdf.PendingWork == null; }, 600);
            var result = ToolKit.LastLot;
            Check(cancelled && result != null && result.Cancelled && result.Done + result.Refused.Count < 20, title + " : « Annuler » cliqué au milieu — le lot s'arrête (" + (result == null ? "?" : result.Summary) + ")");
            var written = Directory.GetFiles(first, "*.pdf");
            Check(result != null && NoPartial(first) && written.Length == result.Written.Count && written.All(delegate(string file) { return P.Sound(file); }),
                title + " : après l'annulation, aucun fichier tronqué ne reste — " + written.Length + " PDF écrits, tous sains pour qpdf, aucun provisoire");
            Check(Shown(_c.AtelierPage).Contains("laissés de côté (annulé)") || Shown(_c.AtelierPage).Contains("laissé de côté (annulé)"), title + " : le bilan dit ce qui a été fait et ce qui a été laissé de côté");
            Check(await P.ClickTag<Button>("tb-result-reveal") && _c.LastShell == "montrer:" + result.Written[0], title + " : « Ouvrir le dossier » cliqué — le dossier du résultat est tendu au système");

            // — On relance, jusqu'au bout : « 10 faits, 10 refusés », et des noms libres.
            var taken = Path.GetFileName(result.Written[0]);
            P.Answer("Où écrire les 20 PDF", first);
            ToolKit.LastLot = null;
            Clock.Restart();
            await P.ClickTag<Button>("atelier-compress-go");
            await P.Wait(delegate { return ToolKit.LastLot != null && Pdf.PendingWork == null; }, 1800);
            Clock.Stop();
            result = ToolKit.LastLot;
            Check(result != null && result.Done == 10 && result.Refused.Count == 10 && result.Summary == "10 faits, 10 refusés", title + " : le lot entier — " + (result == null ? "?" : result.Summary) + " (les dix PDF sans image sont déjà légers : refusés, avec la raison) en " + (result == null ? 0 : result.Milliseconds) + " ms");
            Check(result != null && result.Refused.All(delegate(KeyValuePair<string, string> r) { return r.Value.Contains("déjà aussi léger"); }) && Shown(_c.AtelierPage).Contains("déjà aussi léger"), title + " : chaque refus porte sa raison, à l'écran");
            Check(File.Exists(Path.Combine(first, Path.GetFileNameWithoutExtension(taken) + " (2).pdf")), title + " : un nom déjà pris n'est pas écrasé — « " + Path.GetFileNameWithoutExtension(taken) + " (2).pdf »");
            Check(result != null && result.Written.All(delegate(string file) { return P.Sound(file) && P.Pages(file) == P.Pages(lot[0]) && new FileInfo(file).Length < new FileInfo(lot[0]).Length; }), title + " : chaque PDF compressé est sain (qpdf), garde ses pages (pdfinfo) et pèse moins");
            Check(Same(before), title + " : les vingt originaux n'ont pas bougé (mêmes empreintes SHA-256)");
            P.Names(title);

            // — « Continuer avec… » : le résultat part vers un autre outil.
            Check(await P.ClickTag<Button>("tb-result-continue") && await _c.PickInMenu("tb-continue:" + PdfaahView.ToolRotate) && await P.Wait(delegate { return _c.AtelierScreen == PdfaahView.ToolRotate && Pdf != null && Shown(_c.AtelierPage).Contains("Lot de 10 PDF"); }, 100),
                title + " : « Continuer avec… » → « Pivoter » — l'outil s'ouvre avec les dix PDF qui viennent d'être écrits");

            // — Chop-Chop : annuler et rétablir, au clavier.
            await Leave();
            await _c.OpenAtelier(PdfaahView.ToolChop);
            var chop = Pdf == null ? null : Pdf.Chop;
            if (chop == null) { Check(false, title + " : Chop-Chop s'ouvre"); return; }
            P.Answer("Ouvrir un PDF", Path.Combine(_files, "libreoffice-8-pages.pdf"));
            await P.ClickTag<Button>("chop-open");
            await P.Wait(delegate { return chop.PageCountForProbe == 8 && chop.PendingForProbe == 0; });
            var cells = chop.GetVisualDescendants().OfType<Border>().Where(delegate(Border b) { return b.Tag is int && b.IsEffectivelyVisible; }).OrderBy(delegate(Border b) { return (int)b.Tag; }).ToList();
            var order = chop.OrderForProbe();
            Check(cells.Count == 8 && await _c.Click(cells[2]) && await P.ClickTag<Button>("chop-remove") && chop.PageCountForProbe == 7, title + " : Chop-Chop — la page 3 retirée, 7 pages restent");
            var removed = chop.OrderForProbe();
            await Settle();
            var focused = _c.Focused();
            Check(focused != null && (ReferenceEquals(focused, chop) || chop.IsKeyboardFocusWithin), title + " : Chop-Chop — après le clic sur « Retirer », le clavier reste dans l'outil (focus : " + (focused == null ? "rien" : focused.GetType().Name) + ")");
            await _c.Press(Key.Z, P.Command);
            await Settle();
            Check(chop.PageCountForProbe == 8 && chop.OrderForProbe() == order, title + " : Chop-Chop — " + (OperatingSystem.IsMacOS() ? "⌘Z" : "Ctrl+Z") + " au clavier rend la page retirée");
            Check(!Pdf.CanUndo && Pdf.CanRedo, title + " : Chop-Chop — Marabook sait qu'il reste un geste à rétablir, plus rien à annuler (son menu Édition suit)");
            Check(Pdf.PendingWork == null, title + " : Chop-Chop — revenu à l'ordre d'origine, il n'y a plus rien à perdre");
            if (OperatingSystem.IsMacOS()) await _c.Press(Key.Z, KeyModifiers.Meta | KeyModifiers.Shift); else await _c.Press(Key.Y, KeyModifiers.Control);
            await Settle();
            Check(chop.PageCountForProbe == 7 && chop.OrderForProbe() == removed, title + " : Chop-Chop — " + (OperatingSystem.IsMacOS() ? "⇧⌘Z" : "Ctrl+Y") + " refait le retrait");
            Check(Pdf.PendingWork != null, title + " : Chop-Chop — le travail pas enregistré est de nouveau connu");

            // — Le gros PDF (mesure) : 500 pages, s'il est donné.
            var big = Environment.GetEnvironmentVariable("TOOLBOX_PDF_500");
            if (!string.IsNullOrEmpty(big) && File.Exists(big))
            {
                await Leave();
                await _c.OpenAtelier(PdfaahView.ToolRotate);
                Clock.Restart();
                P.Answer("Choisir un PDF", big);
                await P.ClickTag<Button>("atelier-choose");
                await P.Wait(delegate { return Pdf != null && Pdf.JobForProbe != null && Pdf.JobForProbe.Pages >= 500; }, 600);
                var opened = Clock.ElapsedMilliseconds;
                var target = Path.Combine(_out, "500 pages (pivoté).pdf");
                P.Answer("Enregistrer sous", target);
                Clock.Restart();
                await P.ClickTag<Button>("atelier-tool-save");
                await P.Wait(delegate { return File.Exists(target) && Pdf.PendingWork == null; }, 1200);
                Clock.Stop();
                Check(File.Exists(target) && P.Pages(target) == P.Pages(big), "Mesure : un PDF de " + P.Pages(big) + " pages s'ouvre en " + opened + " ms et se pivote en " + Clock.ElapsedMilliseconds + " ms (pdfinfo : même nombre de pages)");
            }
            else _c.Info("Pas essayé : la mesure sur un PDF de 500 pages (TOOLBOX_PDF_500 n'est pas donné).");
        }

        // ================================================================ Lettres et le néant

        private static string Reference(string extension) { return Path.Combine(_files, "reference" + extension); }

        private static async Task ConvertText()
        {
            const string title = "Convertir un texte";
            if (!await Enter(LettresBox.Box, LettresBox.ToolConvert, title)) return;
            var page = Page;
            // Un nom qui fâche, un fichier vide, un fichier abîmé.
            var named = Path.Combine(_files, "Récit d'été nº 1 — « brouillon » 🌞.md");
            File.Copy(Reference(".md"), named);
            var empty = Path.Combine(_files, "vide.docx");
            File.WriteAllBytes(empty, new byte[0]);
            var broken = Path.Combine(_files, "abîmé.odt");
            File.WriteAllText(broken, "ceci n'est pas une archive");
            var sources = new[] { Reference(".docx"), named, Reference(".odt"), Reference(".rtf"), Reference(".txt"), empty, broken };
            var before = Prints(sources);

            Check(await Give("Ajouter des textes", Reference(".docx"), named) && page.FilesForProbe.Count == 2, title + " : « Ajouter des textes… » cliqué — deux fichiers dans la liste, dont un au nom à accents, guillemets et emoji");
            await _c.Drop(new[] { Reference(".odt"), Reference(".rtf"), Reference(".txt"), empty, broken, Path.Combine(_files, "signature.png") });
            await Settle();
            Check(_c.LastDrop == "donné:" + LettresBox.ToolConvert && page.FilesForProbe.Count == 7 && page.LastStatus.Contains("1 fichier n'est pas d'un format"), title + " : six fichiers déposés sur l'outil — cinq textes entrent, l'image est laissée de côté et c'est dit");
            await P.Wait(delegate { return Shown(page).Contains("1 tableau et 1 lien"); }, 100);
            Check(Shown(page).Contains("1 tableau et 1 lien n'ont pas pu suivre"), title + " : avant même de convertir, la liste dit ce qui ne pourra pas suivre (« 1 tableau et 1 lien… »)");

            // → .odt, lancé au clavier.
            Check(await P.Combo("txt-format", 1) && Shown(P.One<Button>("tb-main")).Contains("7 textes"), title + " : le format réglé au clavier (OpenDocument) — le bouton dit « Convertir 7 textes… »");
            var folder = Folder("textes convertis");
            P.Answer("Où écrire les textes convertis", folder);
            Check(await MainByKeyboard(), title + " : le bouton principal atteint par Tab et pressé à la barre d'espace");
            var result = await LotDone(page);
            Check(result != null && result.Done == 4 && result.Refused.Count == 3 && NoPartial(folder), title + " : " + (result == null ? "?" : result.Summary) + " — le .odt déjà au bon format, le fichier vide et le fichier abîmé sont refusés, les autres suivent");
            var shown = Shown(page);
            Check(shown.Contains("déjà au format") && shown.Contains("vide") && shown.Contains("n'ont pas pu suivre"), title + " : le bilan donne la raison de chaque refus, et ce qui s'est perdu en route");
            _c.Shot(_c.Window, "boites-convertir-texte.png");
            var office = Office(Path.Combine(folder, "reference.odt"));
            if (office == null) _c.Info("Pas essayé : le contrôle des textes par LibreOffice (soffice n'est pas sur la machine d'essai).");
            else
            {
                var all = true;
                foreach (var file in Directory.GetFiles(folder, "*.odt"))
                {
                    var text = Office(file) ?? "";
                    all &= text.Contains("Le phare de Mànis") && text.Contains("06 h 12") && text.Contains("lien vers une adresse") && text.Contains("— Tu viens ? demanda-t-il.");
                }
                Check(all && Directory.GetFiles(folder, "*.odt").Length == 4, title + " : LibreOffice relit les quatre .odt écrits — titres, rangées du tableau, texte du lien, dialogues");
                var html = Office(Path.Combine(folder, "reference.odt"), "html:XHTML Writer File:UTF8", ".html") ?? "";
                Check(html.Contains("<h1") && html.Contains("<h2") && html.Contains("La note de bas de page") && html.Contains("<img"), title + " : pour LibreOffice, le .odt venu du .docx a de vrais titres (h1, h2), sa note et son image");
            }
            Check(Same(before), title + " : les sept originaux n'ont pas bougé (mêmes empreintes SHA-256)");
            P.Names(title);

            // → les quatre autres formats, au clic.
            foreach (var index in new[] { 0, 2, 3, 4 })
            {
                Check(await P.Combo("txt-format", index), title + " : format « " + TextConvert.Outputs[index] + " » choisi");
                P.Answer("Où écrire les textes convertis", folder);
                page.LastLot = null;
                await MainByClick();
                result = await LotDone(page);
                var extension = TextConvert.Outputs[index];
                var made = Directory.GetFiles(folder, "*" + extension);
                // Le fichier déjà à ce format est refusé ; le vide et l'abîmé aussi.
                var expected = extension == ".html" ? 5 : 4;
                Check(result != null && result.Done == expected && made.Length == expected && NoPartial(folder), title + " : → " + extension + " — " + (result == null ? "?" : result.Summary));
                if (extension == ".docx" && office != null)
                {
                    var html = Office(Path.Combine(folder, "reference.docx"), "html:XHTML Writer File:UTF8", ".html") ?? "";
                    Check(html.Contains("<h1") && html.Contains("Qui garde la lumière") && html.Contains("Haute"), title + " : pour LibreOffice, le .docx venu du .odt a de vrais titres, sa citation et son tableau en lignes");
                }
                if (extension == ".txt") Check(page.LastLot != null && Shown(page).Contains("ni titres ni mise en forme"), title + " : vers le texte brut, le bilan annonce la perte de la mise en forme");
                if (extension == ".html") Check(File.ReadAllText(Path.Combine(folder, "reference.html")).Contains("<h1>Le phare de Mànis</h1>"), title + " : la page web porte ses titres");
                if (extension == ".md") Check(Directory.Exists(Path.Combine(folder, "reference_images")), title + " : en Markdown, les images sortent dans un dossier à côté");
            }
            // Relancé vers le même dossier : rien n'est écrasé.
            P.Answer("Où écrire les textes convertis", folder);
            page.LastLot = null;
            await MainByClick();
            result = await LotDone(page);
            Check(result != null && File.Exists(Path.Combine(folder, "reference (2).html")), title + " : relancé dans le même dossier, rien n'est écrasé — « reference (2).html »");
            Check(await P.ClickTag<Button>("tb-result-reveal") && (_c.LastShell ?? "").StartsWith("montrer:" + folder, StringComparison.Ordinal), title + " : « Ouvrir le dossier » tend le dossier du résultat au système");

            // Un dossier en lecture seule : tout est refusé, avec la raison, rien ne plante.
            if (!OperatingSystem.IsWindows())
            {
                var locked = Folder("lecture seule");
                File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                P.Answer("Où écrire les textes convertis", locked);
                page.LastLot = null;
                await MainByClick();
                result = await LotDone(page);
                Check(result != null && result.Done == 0 && result.Refused.Count == 7 && Shown(page).Contains("accès est refusé"), title + " : un dossier en lecture seule — rien n'est écrit, chaque refus dit « l'accès est refusé »");
                Unlock(locked);
            }
        }

        private static async Task MergeText()
        {
            const string title = "Fusionner des textes";
            if (!await Enter(LettresBox.Box, LettresBox.ToolMerge, title)) return;
            var page = Page;
            var sources = new[] { Reference(".md"), Reference(".docx"), Reference(".rtf") };
            var before = Prints(sources);
            Check(await Give("Ajouter des textes", Reference(".md"), Reference(".docx")) && page.FilesForProbe.Count == 2, title + " : deux textes donnés par le bouton");
            await _c.Drop(new[] { Reference(".rtf") });
            await Settle();
            Check(page.FilesForProbe.Count == 3 && page.PendingWork != null, title + " : un troisième déposé — et quitter l'outil maintenant préviendrait (un ordre à perdre)");
            Check(await P.ClickTag<Button>("tb-file-up:2") && Path.GetExtension(page.FilesForProbe[1]) == ".rtf", title + " : « Monter » cliqué — le .rtf passe en deuxième");
            var breaks = P.One<CheckBox>("txt-merge-breaks");
            Check(breaks != null && await _c.Click(breaks) && breaks.IsChecked == false && await _c.Click(breaks) && breaks.IsChecked == true, title + " : la case « nouvelle page » décochée puis recochée au clic");
            Check(await P.Combo("txt-format", 0), title + " : format Word choisi au clavier");
            var target = Path.Combine(_out, "fusion.docx");
            P.Answer("Enregistrer le texte fusionné", target);
            Check(await MainByKeyboard() && await P.Wait(delegate { return page.LastWritten.Count == 1 && page.PendingWork == null; }, 300), title + " : lancé au clavier — « " + page.LastStatus + " »");
            Check(File.Exists(target) && !File.Exists(SafeFile.Partial(target)), title + " : le fichier est écrit, aucun provisoire ne reste");
            var text = Office(target);
            if (text != null)
            {
                var titles = text.Split(new[] { "Le phare de Mànis" }, StringSplitOptions.None).Length - 1;
                var nights = text.Split(new[] { "La nuit du gardien" }, StringSplitOptions.None).Length - 1;
                Check(titles == 3 && nights == 3, title + " : LibreOffice relit le .docx fusionné — les trois textes y sont, à la suite");
                var pdf = Office(target, "pdf", ".pdf");
                var made = Directory.GetFiles(_work, "fusion.pdf", SearchOption.AllDirectories).FirstOrDefault();
                if (made != null && P.Program("pdftotext") != null)
                {
                    // « Nouvelle page » : le deuxième « Le phare de Mànis » commence une page.
                    var pages = P.Text(made).Split('\f');
                    var starts = pages.Count(delegate(string one) { return one.TrimStart().StartsWith("Le phare de Mànis", StringComparison.Ordinal); });
                    Check(starts == 3, title + " : mis en pages par LibreOffice, chaque texte commence bien sur une nouvelle page (" + starts + " sur 3)");
                }
            }
            Check(Shown(page).Contains("n'ont pas pu suivre"), title + " : le bilan dit ce qui n'a pas pu suivre (tableaux, liens)");
            Check(Same(before), title + " : les originaux n'ont pas bougé");
            Check(await P.ClickTag<Button>("tb-result-open") && _c.LastShell == "ouvrir:" + target, title + " : « Ouvrir » tend le fichier au programme du système");
            P.Names(title);
            _c.Shot(_c.Window, "boites-fusionner.png");
            // Le résultat ne peut pas remplacer un des fichiers de la liste.
            P.Answer("Enregistrer le texte fusionné", Reference(".docx"));
            await MainByClick();
            await Settle();
            Check(page.LastStatus.Contains("ne peut pas remplacer") && Same(before), title + " : choisir pour résultat un des fichiers de la liste est refusé — l'original n'est jamais écrasé");
        }

        private static async Task SplitText()
        {
            const string title = "Découper un manuscrit";
            if (!await Enter(LettresBox.Box, LettresBox.ToolSplit, title)) return;
            var page = Page;
            var before = Prints(new[] { Reference(".docx"), Reference(".txt") });
            Check(await Give("Choisir un fichier", Reference(".txt")) && await P.Wait(delegate { return P.One<TextBlock>("txt-split-none") != null; }, 100), title + " : un texte sans titre — l'aperçu dit qu'il n'y a rien à découper");
            var main = P.One<Button>("tb-main");
            Check(main != null && !main.IsEnabled, title + " : …et le bouton principal reste grisé");
            await _c.Drop(new[] { Reference(".docx") });
            await P.Wait(delegate { return page.GetVisualDescendants().OfType<TextBlock>().Count(delegate(TextBlock t) { return "txt-split-piece".Equals(t.Tag); }) == 2; }, 100);
            var preview = Shown(page);
            Check(page.FilesForProbe.Count == 1 && preview.Contains("01 - Le phare de Mànis") && preview.Contains("02 - La nuit du gardien"), title + " : le .docx déposé remplace le premier fichier — l'aperçu montre les deux morceaux, avec leurs noms et leurs mots");
            Check(await P.Combo("txt-format", 2), title + " : format Markdown choisi au clavier");
            var folder = Folder("morceaux");
            P.Answer("Où écrire les morceaux", folder);
            Check(await MainByKeyboard(), title + " : lancé au clavier");
            var result = await LotDone(page);
            var first = Path.Combine(folder, "01 - Le phare de Mànis.md");
            var second = Path.Combine(folder, "02 - La nuit du gardien.md");
            Check(result != null && result.Done == 2 && File.Exists(first) && File.Exists(second) && NoPartial(folder), title + " : deux fichiers écrits, un par chapitre");
            var one = File.Exists(first) ? File.ReadAllText(first) : "";
            var two = File.Exists(second) ? File.ReadAllText(second) : "";
            Check(one.StartsWith("# Le phare de Mànis", StringComparison.Ordinal) && one.Contains("[^1]") && !one.Contains("La nuit du gardien") && two.StartsWith("# La nuit du gardien", StringComparison.Ordinal) && !two.Contains("[^1]"),
                title + " : chaque morceau commence par son titre ; la note suit le chapitre qui l'appelle, pas l'autre");
            // → .docx, relu par LibreOffice.
            await P.Combo("txt-format", 0);
            P.Answer("Où écrire les morceaux", folder);
            page.LastLot = null;
            await MainByClick();
            await LotDone(page);
            var text = Office(Path.Combine(folder, "02 - La nuit du gardien.docx"));
            if (text != null) Check(text.Contains("La nuit du gardien") && text.Contains("écouter la mer") && !text.Contains("Ce qu’il faut emporter"), title + " : LibreOffice relit le second morceau en .docx — son chapitre, et lui seul");
            Check(Same(before), title + " : les originaux n'ont pas bougé");
            P.Names(title);
            _c.Shot(_c.Window, "boites-decouper.png");
        }

        private static async Task CleanText()
        {
            const string title = "Nettoyer la typographie";
            if (!await Enter(LettresBox.Box, LettresBox.ToolClean, title)) return;
            var page = Page;
            var dirty = Path.Combine(_files, "à nettoyer.md");
            File.WriteAllText(dirty, "# Titre\n\nIl dit : \"Viens!\" -- et c'est l'heure...\n\nUn  double espace , et une virgule.\n\nRien à redire ici.\n");
            var net = Path.Combine(_files, "déjà net.md");
            File.WriteAllText(net, "Un texte net.\n");
            var before = Prints(new[] { dirty, net, Reference(".rtf") });
            Check(await Give("Ajouter des textes", dirty) && await P.Wait(delegate { return P.One<TextBlock>("txt-clean-before") != null; }, 100), title + " : un texte donné par le bouton — l'aperçu montre l'avant et l'après");
            var preview = Shown(page);
            Check(preview.Contains("\"Viens!\"") && preview.Contains("«"), title + " : l'aperçu montre les guillemets droits devenir des guillemets français");
            Check(await P.Combo("txt-clean-preset", 2) && await P.Combo("txt-clean-preset", 0), title + " : le réglage changé au clavier, puis remis");
            await _c.Drop(new[] { net, Reference(".rtf") });
            await Settle();
            Check(page.FilesForProbe.Count == 3, title + " : deux autres textes déposés");
            var folder = Folder("textes nettoyés");
            P.Answer("Où écrire les textes nettoyés", folder);
            Check(await MainByKeyboard(), title + " : lancé au clavier");
            var result = await LotDone(page);
            var made = Path.Combine(folder, "à nettoyer (nettoyé).md");
            Check(result != null && result.Refused.Count == 1 && result.Refused[0].Value.Contains("déjà propre") && File.Exists(made), title + " : " + (result == null ? "?" : result.Summary) + " — le texte déjà net est refusé (« rien à corriger »), les autres sont écrits à côté, sous un nouveau nom");
            var cleaned = File.Exists(made) ? File.ReadAllText(made) : "";
            Check(cleaned.Contains("«") && cleaned.Contains("…") && cleaned.Contains("l’heure") && cleaned.Contains("Rien à redire ici.") && !cleaned.Contains("\"Viens!\""), title + " : le fichier écrit porte les guillemets français, les points de suspension, l'apostrophe courbe");
            Check(Directory.GetFiles(folder, "reference (nettoyé).docx").Length == 1 && Shown(page).Contains("le RTF ne s'écrit pas"), title + " : le .rtf nettoyé sort en .docx, et le bilan dit pourquoi");
            Check(Same(before), title + " : les originaux n'ont pas bougé");
            P.Names(title);
            _c.Shot(_c.Window, "boites-nettoyer.png");
        }

        // ================================================================ Imagie-noire

        private static List<string> AllImages()
        {
            var files = Directory.GetFiles(Path.Combine(_files, "images")).ToList();
            files.Sort(StringComparer.Ordinal);
            return files;
        }

        private static async Task ConvertImage()
        {
            const string title = "Convertir une image";
            if (!await Enter(ImagesBox.Box, ImagesBox.ToolConvert, title)) return;
            var page = Page;
            var images = AllImages();
            // Un fichier qu'on ne peut pas lire (droits retirés), au milieu du lot.
            var forbidden = Path.Combine(_files, "images", "interdite.jpg");
            if (!OperatingSystem.IsWindows())
            {
                File.Copy(images.First(delegate(string f) { return f.Contains("photo-01"); }), forbidden);
                File.SetUnixFileMode(forbidden, UnixFileMode.None);
                images = AllImages();
            }
            var before = Prints(images);
            var heic = images.FirstOrDefault(delegate(string f) { return f.EndsWith(".heic", StringComparison.Ordinal); });
            var heicReadable = heic != null && HeifImage.CanDecode(File.ReadAllBytes(heic));
            if (heic != null && !heicReadable) _c.Info("Sur cette machine, le HEIC ne se décode pas : il doit être refusé avec le conseil de Marabook.");

            Check(await Give("Ajouter des images", images[0], images[1]) && page.FilesForProbe.Count == 2, title + " : deux images données par le bouton");
            await _c.Drop(images.Skip(2).ToList());
            await Settle();
            Check(_c.LastDrop == "donné:" + ImagesBox.ToolConvert && page.FilesForProbe.Count == images.Count, title + " : " + (images.Count - 2) + " autres déposées — " + images.Count + " images de onze formats (JPEG tournés, PNG, WebP, GIF, BMP, TIFF RVB et CMJN, SVG, HEIC, un fichier abîmé, un vide, un interdit)");
            await P.Wait(delegate { return (page as ImageToolPage).PreviewReady; }, 100);

            // → JPEG, qualité changée, lancé au clavier ; mesuré.
            Check(await P.Combo("img-quality", 0) && await P.Combo("img-quality", 1) && await P.Combo("img-format", 0), title + " : format et qualité réglés au clavier (JPEG, haute)");
            var folder = Folder("images converties");
            P.Answer("Où écrire les images converties", folder);
            Clock.Restart();
            Check(await MainByKeyboard(), title + " : le bouton principal atteint par Tab et pressé à la barre d'espace");
            var result = await LotDone(page);
            Clock.Stop();
            var unreadable = 2 + (OperatingSystem.IsWindows() ? 0 : 1) + (heic != null && !heicReadable ? 1 : 0);
            Check(result != null && result.Refused.Count == unreadable && result.Done == images.Count - unreadable && NoPartial(folder),
                title + " : " + (result == null ? "?" : result.Summary) + " en " + (result == null ? 0 : result.Milliseconds) + " ms — le fichier abîmé, le vide" + (OperatingSystem.IsWindows() ? "" : ", l'interdit") + " sont refusés au milieu du lot, sans l'arrêter");
            var shown = Shown(page);
            Check(shown.Contains("le fichier est vide") && shown.Contains("n'est pas une image lisible") && (OperatingSystem.IsWindows() || shown.Contains("accès est refusé")), title + " : chaque refus a sa raison, en clair");
            Check(shown.Contains("fond blanc") && shown.Contains("redressée") && shown.Contains("sRVB"), title + " : le bilan dit ce qui a changé : transparence posée sur du blanc, photos redressées, couleurs converties en sRVB");
            _c.Shot(_c.Window, "boites-convertir-image.png");
            var written = result == null ? new List<string>() : result.Written;
            var seen = Pillow(written);
            if (seen == null) _c.Info("Pas essayé : le contrôle des images par Pillow (python3 avec Pillow, et TOOLBOX_ESSAIS_OUTILS).");
            else
            {
                var wrong = new List<string>();
                for (var i = 0; i < written.Count; i++)
                    if (!seen[i].ContainsKey("format") || seen[i]["format"] != "JPEG" || !Upright(seen[i]) || !Bare(seen[i])) wrong.Add(Path.GetFileName(written[i]));
                Check(wrong.Count == 0, title + " : Pillow relit les " + written.Count + " JPEG — tous DROITS (carré rouge en haut à gauche, bleu en bas à droite), sans position ni aucune donnée cachée" + (wrong.Count == 0 ? "" : " — en défaut : " + string.Join(", ", wrong.ToArray())));
                var transparent = written.IndexOf(Path.Combine(folder, "transparent.jpg"));
                Check(transparent >= 0 && seen[transparent]["centre"] == "blanc", title + " : le PNG transparent, en JPEG, est posé sur un fond blanc (son trou est blanc)");
                var p3 = written.IndexOf(Path.Combine(folder, "display-p3.jpg"));
                if (p3 >= 0) Check(seen[p3]["profil"].Contains("sRGB") && Upright(seen[p3]), title + " : la photo au profil Display P3 sort en sRVB (Pillow lit « " + seen[p3]["profil"] + " »), droite, ses couleurs reconnaissables");
                Check(seen.All(delegate(Dictionary<string, string> one) { return one.ContainsKey("profil") && (one["profil"] == "aucun" || one["profil"].Contains("sRGB")); }), title + " : aucune image ne sort avec un autre profil que sRVB");
                var tall = written.IndexOf(Path.Combine(folder, "photo-01-orientation-6.jpg"));
                Check(tall >= 0 && seen[tall]["largeur"] == "480" && seen[tall]["hauteur"] == "640", title + " : une photo couchée par son appareil (orientation 6) ressort en hauteur, 480 × 640");
            }
            Check(Same(before), title + " : les " + before.Count + " originaux lisibles n'ont pas bougé (mêmes empreintes SHA-256)");
            P.Names(title);

            // → WebP puis PNG : la transparence suit.
            foreach (var index in new[] { 2, 1 })
            {
                await P.Combo("img-format", index);
                var extension = ImageCodec.Outputs[index];
                P.Answer("Où écrire les images converties", folder);
                page.LastLot = null;
                await MainByClick();
                result = await LotDone(page);
                var made = Directory.GetFiles(folder, "*" + extension);
                Check(result != null && result.Done == images.Count - unreadable && made.Length == result.Done, title + " : → " + ImageCodec.Label(extension) + " — " + (result == null ? "?" : result.Summary));
                var check = Pillow(new[] { Path.Combine(folder, "transparent" + extension), Path.Combine(folder, "photo-02-orientation-8" + extension) });
                if (check != null) Check(check[0].ContainsKey("centre") && check[0]["centre"] == "transparent" && Upright(check[0]) && Upright(check[1]) && Bare(check[1]) && check[1]["format"] == (extension == ".png" ? "PNG" : "WEBP"),
                    title + " : en " + ImageCodec.Label(extension) + ", Pillow retrouve la transparence du PNG, et la photo tournée droite, sans données");
                if (extension == ".png") Check(!P.One<ComboBox>("img-quality").IsEnabled, title + " : en PNG (sans perte), le réglage de qualité est grisé");
            }

            // On annule au milieu : rien de tronqué.
            var cancelFolder = Folder("images annulées");
            P.Answer("Où écrire les images converties", cancelFolder);
            page.LastLot = null;
            await MainByClick();
            var cancelled = false;
            for (var i = 0; i < 3000 && page.LastLot == null; i++)
            {
                var bar = P.One<ProgressBar>("tb-lot-bar");
                var stop = P.One<Button>("tb-lot-cancel");
                if (!cancelled && bar != null && stop != null && bar.Value >= 4) cancelled = await _c.Click(stop);
                await Task.Delay(5);
            }
            result = await LotDone(page);
            var left = Directory.GetFiles(cancelFolder);
            var sound = Pillow(left);
            Check(cancelled && result != null && result.Cancelled && left.Length == result.Written.Count && left.Length < images.Count - unreadable && NoPartial(cancelFolder) && (sound == null || sound.All(delegate(Dictionary<string, string> one) { return one.ContainsKey("format"); })),
                title + " : annulé au milieu — " + (result == null ? "?" : result.Summary) + " ; les " + left.Length + " images déjà écrites sont entières" + (sound == null ? "" : " (Pillow les relit toutes)") + ", aucun provisoire ne reste");
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(forbidden, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Delete(forbidden);
        }

        private static async Task ResizeImage()
        {
            const string title = "Redimensionner";
            if (!await Enter(ImagesBox.Box, ImagesBox.ToolResize, title)) return;
            var page = Page;
            var folderIn = Path.Combine(_files, "images");
            var sources = new[] { Path.Combine(folderIn, "photo-01-orientation-6.jpg"), Path.Combine(folderIn, "photo-02-orientation-8.jpg"), Path.Combine(folderIn, "transparent.png"), Path.Combine(folderIn, "rvb-lzw.tif") };
            var before = Prints(sources);
            Check(await Give("Ajouter des images", sources[0], sources[1]) && page.FilesForProbe.Count == 2, title + " : deux images données par le bouton (une photo en hauteur, une en largeur, toutes deux couchées par leur appareil)");
            await _c.Drop(new[] { sources[2], sources[3] });
            await P.Wait(delegate { return (page as ImageToolPage).PreviewReady; }, 100);
            Check(page.FilesForProbe.Count == 4, title + " : deux autres déposées");

            // En pixels : largeur 200.
            Check(await P.Fill("img-resize-width", "200") && Shown(page).Contains("480 × 640 px → 200 × 267 px"), title + " : la largeur tapée au clavier (200) — l'aperçu annonce « 480 × 640 px → 200 × 267 px », avec la taille imprimée");
            var folder = Folder("images redimensionnées");
            P.Answer("Où écrire les images redimensionnées", folder);
            Check(await MainByKeyboard(), title + " : lancé au clavier");
            var result = await LotDone(page);
            Check(result != null && result.Done == 4 && NoPartial(folder), title + " : en pixels — " + (result == null ? "?" : result.Summary));
            var names = new[] { "photo-01-orientation-6 (200×267).jpg", "photo-02-orientation-8 (200×150).jpg", "transparent (200×152).png", "rvb-lzw (200×143).png" };
            Check(names.All(delegate(string name) { return File.Exists(Path.Combine(folder, name)); }), title + " : chaque image garde son format (le TIFF sort en PNG, sans perte) et son nom dit sa nouvelle taille");
            var seen = Pillow(names.Select(delegate(string name) { return Path.Combine(folder, name); }).ToList());
            if (seen != null && seen.All(delegate(Dictionary<string, string> one) { return one.ContainsKey("largeur"); }))
            {
                Check(seen[0]["largeur"] == "200" && seen[0]["hauteur"] == "267" && seen[1]["hauteur"] == "150" && seen.All(Upright), title + " : Pillow mesure les tailles annoncées, proportions gardées, et les quatre images sont droites");
                Check(seen[2]["centre"] == "transparent" && seen[0]["gps"] == "0", title + " : le PNG réduit garde sa transparence ; la photo réduite n'emporte pas sa position");
            }
            // En pourcentage.
            Check(await P.Combo("img-resize-mode", 1) && await P.Fill("img-resize-percent", "25"), title + " : mode « pourcentage » choisi au clavier, 25 % tapé");
            P.Answer("Où écrire les images redimensionnées", folder);
            page.LastLot = null;
            await MainByClick();
            result = await LotDone(page);
            Check(result != null && result.Done == 4 && File.Exists(Path.Combine(folder, "photo-02-orientation-8 (160×120).jpg")), title + " : 25 % — 640 × 480 devient 160 × 120");
            // En centimètres à 300 ppp : 2 cm de large = 236 px.
            Check(await P.Combo("img-resize-mode", 2) && await P.Fill("img-resize-width", "2"), title + " : mode « centimètres à 300 ppp », 2 cm tapés");
            P.Answer("Où écrire les images redimensionnées", folder);
            page.LastLot = null;
            await MainByClick();
            result = await LotDone(page);
            Check(result != null && result.Done == 4 && File.Exists(Path.Combine(folder, "photo-02-orientation-8 (236×177).jpg")), title + " : 2 cm à 300 ppp — 236 px de large");
            // Un agrandissement : refusé tant qu'on ne l'a pas demandé.
            await P.Combo("img-resize-mode", 0);
            await P.Fill("img-resize-width", "2000");
            Check(Shown(page).Contains("AGRANDIE"), title + " : une taille plus grande que l'image — l'aperçu prévient qu'elle serait agrandie");
            P.Answer("Où écrire les images redimensionnées", folder);
            page.LastLot = null;
            await MainByClick();
            result = await LotDone(page);
            Check(result != null && result.Done == 0 && result.Refused.Count == 4 && result.Refused[0].Value.Contains("serait agrandie"), title + " : sans la case, aucune image n'est agrandie — quatre refus, avec la raison");
            var enlarge = P.One<CheckBox>("img-resize-enlarge");
            Check(enlarge != null && await _c.Click(enlarge) && enlarge.IsChecked == true, title + " : « Autoriser l'agrandissement » cochée au clic");
            P.Answer("Où écrire les images redimensionnées", folder);
            page.LastLot = null;
            await MainByClick();
            result = await LotDone(page);
            Check(result != null && result.Done == 4 && Shown(page).Contains("aucun détail"), title + " : la case cochée, les images sont agrandies — et le bilan rappelle qu'elles n'y gagnent aucun détail");
            // Un champ vide : le bouton se grise.
            await P.Fill("img-resize-width", "0");
            var main = P.One<Button>("tb-main");
            Check(main != null && !main.IsEnabled && Shown(page).Contains("Donnez une largeur"), title + " : sans taille valable, le bouton se grise et l'aperçu dit quoi donner");
            Check(Same(before), title + " : les originaux n'ont pas bougé");
            P.Names(title);
            _c.Shot(_c.Window, "boites-redimensionner.png");
        }

        private static async Task StripImage()
        {
            const string title = "Effacer les données cachées";
            if (!await Enter(ImagesBox.Box, ImagesBox.ToolStrip, title)) return;
            var page = Page;
            var images = AllImages();
            var accepted = images.Where(delegate(string f) { var e = Path.GetExtension(f).ToLowerInvariant(); return e == ".jpg" || e == ".png" || e == ".webp"; }).ToList();
            var before = Prints(images);
            Check(await Give("Ajouter des images", Path.Combine(_files, "images", "photo-01-orientation-6.jpg")) && page.FilesForProbe.Count == 1, title + " : une photo donnée par le bouton");
            Check(Shown(page).Contains("À effacer : position GPS"), title + " : la liste dit tout de suite ce que la photo cache (« À effacer : position GPS, appareil… »)");
            await _c.Drop(images);
            await Settle();
            Check(page.FilesForProbe.Count == accepted.Count && page.LastStatus.Contains("laissés de côté"), title + " : tout le dossier déposé — les " + accepted.Count + " JPEG, PNG et WebP entrent, les autres formats sont laissés de côté et c'est dit");
            var folder = Folder("images sans données");
            P.Answer("Où écrire les images sans leurs données", folder);
            Clock.Restart();
            Check(await MainByKeyboard(), title + " : lancé au clavier");
            var result = await LotDone(page);
            Clock.Stop();
            // Refusés : l'abîmé, le vide, et le PNG qui ne cachait rien.
            Check(result != null && result.Refused.Count == 3 && result.Done == accepted.Count - 3 && NoPartial(folder), title + " : " + (result == null ? "?" : result.Summary) + " en " + (result == null ? 0 : result.Milliseconds) + " ms — l'abîmé, le vide, et l'image qui ne cachait rien sont refusés, avec la raison");
            Check(Shown(page).Contains("aucune donnée cachée à effacer") && Shown(page).Contains("n'ont pas été recompressées"), title + " : le bilan dit que les images n'ont pas été recompressées, et pourquoi trois sont refusées");
            _c.Shot(_c.Window, "boites-effacer.png");
            var written = result == null ? new List<string>() : result.Written;
            var after = Pillow(written);
            var origins = written.Select(delegate(string file) { return Path.Combine(_files, "images", Path.GetFileName(file).Replace(" (sans données)", "")); }).ToList();
            var originals = Pillow(origins);
            if (after == null || originals == null) _c.Info("Pas essayé : le contrôle des images par Pillow.");
            else
            {
                var wrong = new List<string>();
                var withGps = 0;
                for (var i = 0; i < written.Count; i++)
                {
                    if (originals[i].ContainsKey("gps") && originals[i]["gps"] == "1") withGps++;
                    if (!Bare(after[i]) || !Upright(after[i]) || after[i]["pixels"] != originals[i]["pixels"] || after[i]["icc"] != originals[i]["icc"]) wrong.Add(Path.GetFileName(written[i]));
                }
                Check(wrong.Count == 0 && withGps >= 24, title + " : Pillow relit les " + written.Count + " images — plus AUCUNE position (" + withGps + " en portaient une), ni appareil, ni date, ni auteur, ni commentaire" + (wrong.Count == 0 ? "" : " — en défaut : " + string.Join(", ", wrong.ToArray())));
                Check(wrong.Count == 0, title + " : …et chaque image est la même AU PIXEL PRÈS, toujours droite, son profil de couleur gardé");
            }
            Check(Same(before), title + " : les originaux n'ont pas bougé (ils portent toujours leurs données)");
            P.Names(title);
        }

        private static async Task ImagesToPdf()
        {
            const string title = "Images vers PDF";
            if (!await Enter(ImagesBox.Box, ImagesBox.ToolPdf, title)) return;
            var page = Page;
            var folderIn = Path.Combine(_files, "images");
            var sources = new List<string> { Path.Combine(folderIn, "photo-01-orientation-6.jpg"), Path.Combine(folderIn, "transparent.png"), Path.Combine(folderIn, "dessin.svg"), Path.Combine(folderIn, "abîmée.jpg"), Path.Combine(folderIn, "cmjn.tif") };
            var before = Prints(sources);
            Check(await Give("Ajouter des images", sources[0], sources[1]) && page.FilesForProbe.Count == 2, title + " : deux images données par le bouton");
            await _c.Drop(sources.Skip(2).ToList());
            await P.Wait(delegate { return (page as ImageToolPage).PreviewReady; }, 100);
            Check(page.FilesForProbe.Count == 5 && page.PendingWork != null, title + " : trois autres déposées (dont une abîmée) — et quitter maintenant préviendrait");
            Check(await P.ClickTag<Button>("tb-file-down:0") && page.FilesForProbe[1] == sources[0], title + " : « Descendre » cliqué — la photo passe en deuxième page");
            Check(await P.Combo("img-pdf-size", 1) && await P.Combo("img-pdf-size", 2), title + " : la taille des pages réglée au clavier (A5, puis « taille de l'image »)");
            var target = Path.Combine(_out, "album — été 🌞.pdf");
            if (File.Exists(target)) File.Delete(target);
            P.Answer("Enregistrer le PDF", target);
            Check(await MainByKeyboard() && await P.Wait(delegate { return page.LastWritten.Count == 1 && page.PendingWork == null; }, 300), title + " : lancé au clavier — « " + page.LastStatus + " »");
            Check(File.Exists(target) && !File.Exists(SafeFile.Partial(target)) && page.LastStatus.Contains("4 pages") && page.LastStatus.Contains("1 image refusée"), title + " : quatre pages écrites ; l'image abîmée est refusée sans arrêter les autres, et aucun provisoire ne reste");
            if (P.Program("qpdf") != null && P.Program("pdfinfo") != null)
            {
                Check(P.Sound(target) && P.Pages(target) == 4, title + " : qpdf trouve le PDF sain, pdfinfo y compte quatre pages (nom à accents et emoji)");
                int code;
                var list = P.Run("pdfimages", out code, "-list", target) ?? "";
                Check(list.Split('\n').Count(delegate(string line) { return line.Contains(" image "); }) == 4, title + " : pdfimages y trouve quatre images, une par page");
                // La page 2 (la photo couchée) rendue par Poppler, puis relue par Pillow : elle est droite.
                if (P.Program("pdftoppm") != null)
                {
                    var stem = Path.Combine(_work, "page");
                    P.Run("pdftoppm", out code, "-f", "2", "-l", "2", "-r", "150", "-png", "-singlefile", target, stem);
                    var seen = File.Exists(stem + ".png") ? Pillow(new[] { stem + ".png" }) : null;
                    if (seen != null) Check(Upright(seen[0]) && int.Parse(seen[0]["hauteur"]) > int.Parse(seen[0]["largeur"]), title + " : la page 2, rendue par Poppler puis relue par Pillow — la photo couchée par son appareil est DROITE dans le PDF, en hauteur");
                    P.Run("pdftoppm", out code, "-f", "1", "-l", "1", "-r", "150", "-png", "-singlefile", target, stem + "1");
                    seen = File.Exists(stem + "1.png") ? Pillow(new[] { stem + "1.png" }) : null;
                    if (seen != null) Check(seen[0]["centre"] == "blanc" && Upright(seen[0]), title + " : la page 1 — le PNG transparent est posé sur du blanc");
                }
            }
            else _c.Info("Pas essayé : le contrôle du PDF d'images par qpdf et Poppler.");
            Check(Same(before), title + " : les originaux n'ont pas bougé");
            // En A4 : la page prend la taille du papier.
            await P.Combo("img-pdf-size", 0);
            var a4 = Path.Combine(_out, "album A4.pdf");
            if (File.Exists(a4)) File.Delete(a4);
            P.Answer("Enregistrer le PDF", a4);
            page.LastWritten.Clear();
            await MainByClick();
            await P.Wait(delegate { return page.LastWritten.Count == 1 && page.PendingWork == null; }, 300);
            if (P.Program("pdfinfo") != null)
            {
                int code;
                var info = System.Text.RegularExpressions.Regex.Replace(P.Run("pdfinfo", out code, "-f", "1", "-l", "4", a4) ?? "", " +", " ");
                Check(info.Contains("Page 1 size: 841.89 x 595.276") && info.Contains("Page 2 size: 595.276 x 841.89"), title + " : en A4, pdfinfo mesure une page en paysage pour l'image en largeur, en portrait pour l'image en hauteur");
            }
            Check(await P.ClickTag<Button>("tb-result-continue") && await _c.PickInMenu("tb-continue:" + PdfaahView.ToolChop) && await P.Wait(delegate { return _c.AtelierScreen == PdfaahView.ToolChop; }, 100), title + " : « Continuer avec… » → Chop-Chop — le PDF écrit part vers un outil de PDFaah");
            P.Names(title);
            _c.Shot(_c.Window, "boites-images-pdf.png");
        }
    }
}
