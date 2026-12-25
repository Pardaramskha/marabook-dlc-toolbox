using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Marabook.App;
using Marabook.Exchange;

namespace Toolbox.Pdf.Essais
{
    /// <summary>LES PARCOURS DE BOUT EN BOUT DE PDFaah (24/12/2026) : un par
    /// outil, joué DANS Marabook sur le module installé, PAR LES GESTES — un
    /// vrai clic sur la tuile, sur « Choisir un PDF… », la recherche rapide
    /// ouverte par son raccourci, les listes réglées aux flèches, les champs
    /// remplis au clavier, « Enregistrer sous… » atteint par Tab et pressé à la
    /// barre d'espace. Rien n'appelle la méthode qui fait le travail. Seule
    /// triche : les sélecteurs de fichiers du système, auxquels l'essai répond
    /// un chemin (IToolHost.AnswerPickers).
    ///
    /// Les fichiers sont de VRAIS fichiers (tests/fichiers : PDF de LibreOffice,
    /// PDF verrouillés par qpdf), et chaque résultat est relu par UN AUTRE
    /// PROGRAMME que le nôtre — qpdf, pdfinfo, pdftotext, pdfimages, file. Le
    /// fichier d'origine doit garder son empreinte.
    ///
    /// TOOLBOX_FICHIERS : le dossier tests/fichiers du dépôt. MARABOOK_PDFIUM_NUPKG :
    /// l'archive de PDFium. Les programmes de contrôle se cherchent dans
    /// TOOLBOX_ESSAIS_BIN, puis le PATH, puis les dossiers d'usage.
    /// Ce que ces parcours NE prouvent PAS : les événements du système
    /// (sélecteur de fichiers réel, glisser depuis le Finder) — voir ESSAIS.md.</summary>
    internal static class Parcours
    {
        internal static ITrialContext _c;
        private static string _work, _out, _eight, _photo, _restricted, _secret, _signature;
        internal static readonly Dictionary<string, IReadOnlyList<string>> Answers = new Dictionary<string, IReadOnlyList<string>>();
        internal static readonly List<string> Asked = new List<string>();
        internal static readonly KeyModifiers Command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

        private static void Check(bool condition, string label) { _c.Check(condition, label); }
        private static Task Settle() { return _c.Settle(); }
        private static PdfaahView View { get { return _c.CurrentTool as PdfaahView; } }

        // ================================================================ les gestes

        internal static T One<T>(string tag) where T : Control
        {
            return _c.AtelierPage.GetVisualDescendants().OfType<T>().FirstOrDefault(delegate(T c) { return tag.Equals(c.Tag) && c.IsEffectivelyVisible; });
        }

        internal static async Task<bool> ClickTag<T>(string tag) where T : Control
        {
            var control = One<T>(tag);
            return control != null && await _c.Click(control);
        }

        internal static async Task<bool> Wait(Func<bool> until, int tenths = 150)
        {
            for (var i = 0; i < tenths && !until(); i++) await Task.Delay(100);
            await Settle();
            return until();
        }

        /// <summary>Règle une liste AU CLAVIER : le focus, puis les flèches.</summary>
        internal static async Task<bool> Combo(string tag, int index)
        {
            var box = One<ComboBox>(tag);
            if (box == null) return false;
            box.Focus();
            await Settle();
            for (var guard = 0; box.SelectedIndex != index && guard < 24; guard++) await _c.Press(box.SelectedIndex < index ? Key.Down : Key.Up);
            await Settle();
            return box.SelectedIndex == index;
        }

        /// <summary>Remplit un champ : un clic dedans, tout sélectionner, taper.</summary>
        internal static async Task<bool> Fill(string tag, string text)
        {
            var box = One<TextBox>(tag);
            if (box == null || !await _c.Click(box)) return false;
            // « Tout sélectionner », par le raccourci que la plateforme déclare.
            var top = TopLevel.GetTopLevel(box);
            var gestures = top == null || top.PlatformSettings == null ? null : top.PlatformSettings.HotkeyConfiguration.SelectAll;
            if (gestures != null && gestures.Count > 0) await _c.Press(gestures[0].Key, gestures[0].KeyModifiers);
            else await _c.Press(Key.A, Command);
            await _c.Type(text);
            return box.Text == text;
        }

        /// <summary>Tab jusqu'à ce contrôle. Le nombre de pas, ou -1 s'il n'est pas atteint.</summary>
        internal static async Task<int> TabTo(Control target)
        {
            if (target == null) return -1;
            var seen = new List<string>();
            for (var i = 0; i <= 80; i++)
            {
                var focused = _c.Focused();
                if (ReferenceEquals(focused, target)) return i;
                seen.Add(focused == null ? "rien" : focused.GetType().Name + "[" + (focused.Tag ?? "") + "]");
                await _c.Press(Key.Tab);
            }
            _c.Info("Tab n'atteint pas " + target.GetType().Name + "[" + target.Tag + "] ; focus vus : " + string.Join(" → ", seen.Distinct().Take(30).ToArray()));
            return -1;
        }

        /// <summary>« Enregistrer sous… » AU CLAVIER : Tab jusqu'au bouton, puis la barre d'espace.</summary>
        private static async Task<bool> SaveByKeyboard(string tag = "atelier-tool-save")
        {
            var save = One<Button>(tag);
            if (save == null) return false;
            if (await TabTo(save) < 0)
            {
                // Le focus était ailleurs que dans l'outil : on repart du bouton de choix.
                var choose = One<Button>("atelier-choose");
                if (choose != null) { choose.Focus(); await Settle(); }
                if (await TabTo(save) < 0) return false;
            }
            await _c.Press(Key.Space);
            return true;
        }

        internal static void Answer(string title, params string[] paths) { Answers[title] = paths; }

        /// <summary>Une fenêtre ouverte par-dessus la principale (un dialogue), ou null.</summary>
        internal static Window Other()
        {
            var desktop = Avalonia.Application.Current == null ? null : Avalonia.Application.Current.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
            if (desktop == null) return null;
            foreach (var window in desktop.Windows) if (window.IsVisible && !ReferenceEquals(window, _c.Window)) return window;
            return null;
        }

        // ================================================================ les programmes de contrôle

        internal static string Program(string name)
        {
            var folders = new List<string>();
            var given = Environment.GetEnvironmentVariable("TOOLBOX_ESSAIS_BIN");
            if (!string.IsNullOrEmpty(given)) folders.Add(given);
            folders.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator));
            folders.AddRange(new[] { "/opt/homebrew/bin", "/usr/local/bin", "/usr/bin", "/Applications/LibreOffice.app/Contents/MacOS", @"C:\Program Files\LibreOffice\program" });
            foreach (var folder in folders)
            {
                if (string.IsNullOrEmpty(folder)) continue;
                var file = Path.Combine(folder, OperatingSystem.IsWindows() ? name + ".exe" : name);
                if (File.Exists(file)) return file;
            }
            return null;
        }

        internal static string Run(string name, out int code, params string[] arguments)
        {
            code = -1;
            var program = Program(name);
            if (program == null) return null;
            var info = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in arguments) info.ArgumentList.Add(argument);
            using (var process = Process.Start(info))
            {
                var errors = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                code = process.ExitCode;
                return output + errors.Result;
            }
        }

        /// <summary>Ce que pdfinfo dit du fichier ; vide s'il le refuse.</summary>
        private static Dictionary<string, string> Info(string pdf, string password = null, int page = 0)
        {
            var arguments = new List<string>();
            if (password != null) { arguments.Add("-upw"); arguments.Add(password); }
            if (page > 0) { arguments.Add("-f"); arguments.Add(page.ToString()); arguments.Add("-l"); arguments.Add(page.ToString()); }
            arguments.Add(pdf);
            int code;
            var output = Run("pdfinfo", out code, arguments.ToArray());
            var fields = new Dictionary<string, string>();
            if (output == null || code != 0) return fields;
            foreach (var line in output.Split('\n'))
            {
                var colon = line.IndexOf(':');
                if (colon > 0) fields[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
            }
            return fields;
        }

        internal static int Pages(string pdf, string password = null)
        {
            var info = Info(pdf, password);
            int pages;
            return info.ContainsKey("Pages") && int.TryParse(info["Pages"], out pages) ? pages : -1;
        }

        /// <summary>qpdf --check : la structure du fichier est saine.</summary>
        internal static bool Sound(string pdf, string password = null)
        {
            int code;
            var output = password == null ? Run("qpdf", out code, "--check", pdf) : Run("qpdf", out code, "--password=" + password, "--check", pdf);
            // 0 : sans reproche ; 3 : des avertissements, le fichier se lit.
            return output != null && (code == 0 || code == 3) && output.Contains("No syntax or stream encoding errors");
        }

        internal static int Words(string text)
        {
            return text.Split(new[] { ' ', '\n', '\r', '\t', '\u00A0', '\u202F', '\f', '\uFEFF' }, StringSplitOptions.RemoveEmptyEntries).Length;
        }

        internal static string Text(string pdf, int first = 0, int last = 0)
        {
            int code;
            var arguments = new List<string>();
            if (first > 0) { arguments.Add("-f"); arguments.Add(first.ToString()); arguments.Add("-l"); arguments.Add((last > 0 ? last : first).ToString()); }
            arguments.Add(pdf);
            arguments.Add("-");
            return Run("pdftotext", out code, arguments.ToArray()) ?? "";
        }

        internal static string Print(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        // ================================================================ aller à un outil

        private static async Task Release()
        {
            var view = View;
            if (view != null) view.DropWork();
            await Settle();
        }

        /// <summary>Par les tuiles : l'accueil de l'Atelier, la boîte PDFaah, l'outil — trois vrais clics.</summary>
        private static async Task<bool> ByTiles(string tool)
        {
            await Release();
            await _c.OpenAtelier("");
            var box = One<Border>("atelier-box:" + PdfaahView.BoxPdfaah);
            if (box == null || !await _c.Click(box)) return false;
            await Settle();
            if (_c.AtelierScreen != PdfaahView.BoxPdfaah) return false;
            var tile = One<Border>("atelier-tool:" + tool);
            if (tile == null || !await _c.Click(tile)) return false;
            await Settle();
            return _c.AtelierScreen == tool && View != null;
        }

        /// <summary>Par la recherche rapide : son raccourci, le nom tapé, Entrée.</summary>
        private static async Task<bool> ByPalette(string title, string tool)
        {
            await Release();
            await _c.LeaveAtelier();
            var chosen = await _c.OpenFromPalette(title);
            await Settle();
            return chosen == title && _c.AtelierScreen == tool && View != null;
        }

        /// <summary>L'ouverture d'un outil par ses deux portes, puis l'état de départ du parcours.</summary>
        private static async Task<bool> Enter(string tool, string title)
        {
            Check(await ByTiles(tool), title + " : s'ouvre depuis l'accueil de l'Atelier, par les tuiles (trois clics)");
            Check(await ByPalette(title, tool), title + " : s'ouvre depuis la recherche rapide, par son raccourci et son nom");
            Asked.Clear();
            return View != null && _c.AtelierScreen == tool;
        }

        /// <summary>Le fichier donné par le bouton : un clic, le sélecteur répond ce chemin.</summary>
        private static async Task<bool> Give(string file, string button = "atelier-choose", string picker = "Choisir un PDF")
        {
            Answer(picker, file);
            if (!await ClickTag<Button>(button)) return false;
            return await Wait(delegate { return Asked.Contains(picker); }, 50);
        }

        /// <summary>Chaque bouton visible de l'outil a un nom pour les lecteurs d'écran.</summary>
        internal static void Names(string title)
        {
            var nameless = new List<string>();
            var count = 0;
            foreach (var button in _c.AtelierPage.GetVisualDescendants().OfType<Button>())
            {
                // Les boutons internes d'un contrôle (la flèche d'une liste, les crans d'un curseur) ne sont pas annoncés à part.
                if (!button.IsEffectivelyVisible || button.TemplatedParent != null) continue;
                count++;
                var name = AutomationProperties.GetName(button) ?? "";
                if (name.Length == 0 || name.StartsWith("Avalonia.", StringComparison.Ordinal) || name.StartsWith("Marabook.", StringComparison.Ordinal) || name.StartsWith("Toolbox.", StringComparison.Ordinal))
                    nameless.Add((button.Tag ?? button.Content ?? "?").ToString());
            }
            Check(count > 0 && nameless.Count == 0, title + " : ses " + count + " boutons visibles ont un nom pour les lecteurs d'écran" + (nameless.Count == 0 ? "" : " — sans nom : " + string.Join(", ", nameless.ToArray())));
        }

        private static void Untouched(string title, string original, string before)
        {
            Check(File.Exists(original) && Print(original) == before, title + " : le fichier d'origine n'a pas bougé (même empreinte SHA-256)");
        }

        private static string Target(string name)
        {
            var path = Path.Combine(_out, name);
            if (File.Exists(path)) File.Delete(path);
            return path;
        }

        // ================================================================ l'essai

        internal static async Task Run(ITrialContext context)
        {
            _c = context;
            Console.WriteLine("— PDFaah : les parcours de bout en bout, par les gestes" + (context.Visible ? " (fenêtre visible)" : " (sans écran)"));
            var fixtures = Environment.GetEnvironmentVariable("TOOLBOX_FICHIERS");
            var nupkg = Environment.GetEnvironmentVariable("MARABOOK_PDFIUM_NUPKG");
            var ready = !string.IsNullOrEmpty(fixtures) && File.Exists(Path.Combine(fixtures, "libreoffice-8-pages.pdf")) && !string.IsNullOrEmpty(nupkg) && File.Exists(nupkg);
            Check(ready, "les fichiers d'essai (TOOLBOX_FICHIERS) et l'archive de PDFium (MARABOOK_PDFIUM_NUPKG) sont donnés");
            if (!ready) return;
            var missing = new[] { "qpdf", "pdfinfo", "pdftotext", "pdfimages", "file" }.Where(delegate(string name) { return Program(name) == null; }).ToArray();
            Check(missing.Length == 0, "les programmes de contrôle sont sur la machine d'essai : qpdf, pdfinfo, pdftotext, pdfimages, file" + (missing.Length == 0 ? "" : " — manquent : " + string.Join(", ", missing)));
            if (missing.Length > 0) return;

            _work = Path.Combine(Path.GetTempPath(), "toolbox-parcours-" + Guid.NewGuid().ToString("N"));
            _out = Path.Combine(_work, "sorties");
            Directory.CreateDirectory(_out);
            // Un nom qui fâche : accents, espaces, signes, emoji.
            _eight = Path.Combine(_work, "Épreuve nº 1 — été 🌞.pdf");
            _photo = Path.Combine(_work, "photo de vacances.pdf");
            _restricted = Path.Combine(_work, "restreint-qpdf.pdf");
            _secret = Path.Combine(_work, "secret-qpdf.pdf");
            _signature = Path.Combine(_work, "signature.png");
            File.Copy(Path.Combine(fixtures, "libreoffice-8-pages.pdf"), _eight);
            File.Copy(Path.Combine(fixtures, "libreoffice-photo.pdf"), _photo);
            File.Copy(Path.Combine(fixtures, "restreint-qpdf.pdf"), _restricted);
            File.Copy(Path.Combine(fixtures, "secret-qpdf.pdf"), _secret);
            File.Copy(Path.Combine(fixtures, "signature.png"), _signature);

            // Le module installé, l'accueil de l'Atelier montre sa boîte — et plus la tuile « Installer la Toolbox ».
            await _c.OpenAtelier("");
            await Settle();
            Check(One<Border>("atelier-box:" + PdfaahView.BoxPdfaah) != null && One<Control>("atelier-toolbox") == null && One<Control>("atelier-toolbox-install") == null,
                "l'accueil de l'Atelier montre la boîte PDFaah, et ne propose plus d'installer la Toolbox");

            var pdfiumBefore = Pdfium.FolderOverride;
            var pigBefore = PdfPigBridge.FolderOverride;
            Pdfium.FolderOverride = Path.Combine(_work, "pdfium");
            PdfPigBridge.FolderOverride = Path.Combine(_work, "pdfpig");
            _c.Tools.AnswerPickers(delegate(string title)
            {
                Asked.Add(title);
                IReadOnlyList<string> answer;
                return Answers.TryGetValue(title, out answer) ? answer : null;
            });
            try
            {
                var problem = Pdfium.InstallFromFile(nupkg);
                Check(problem == null && Pdfium.Installed, "PDFium installé dans le dossier d'essai (" + (problem ?? "ok") + ")");
                Check(Pages(_eight) == 8 && Sound(_eight), "le fichier d'essai est un vrai PDF de LibreOffice, 8 pages, que qpdf et pdfinfo lisent");

                await Chop();
                await Split();
                await Merge();
                await Blank();
                await Rotate();
                await Watermark();
                await Sign();
                await Compress();
                await Convert();
                await Lock();
                await Unlocker();
                await PrintCheck();
                await PdfX();
            }
            finally
            {
                _c.Tools.AnswerPickers(null);
                await Release();
                await _c.OpenAtelier("");
                Pdfium.Remove();
                Pdfium.FolderOverride = pdfiumBefore;
                PdfPigBridge.FolderOverride = pigBefore;
                await _c.LeaveAtelier();
                var keep = Environment.GetEnvironmentVariable("TOOLBOX_ESSAIS_SORTIES");
                if (!string.IsNullOrEmpty(keep))
                {
                    Directory.CreateDirectory(keep);
                    foreach (var file in Directory.GetFiles(_out, "*", SearchOption.AllDirectories))
                        File.Copy(file, Path.Combine(keep, Path.GetFileName(file)), true);
                }
                try { Directory.Delete(_work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        // ---------------------------------------------------------------- Chop-Chop

        private static async Task Chop()
        {
            const string title = "Chop-Chop";
            if (!await Enter(PdfaahView.ToolChop, title)) return;
            var before = Print(_eight);
            var chop = View.Chop;
            Check(await Give(_eight, "chop-open", "Ouvrir un PDF") && await Wait(delegate { return chop.PageCountForProbe == 8 && chop.PendingForProbe == 0; }), title + " : « Ouvrir un PDF… » cliqué, le fichier au nom accentué s'ouvre — 8 pages, vignettes dessinées");
            // Les trois vues, par leurs boutons.
            var modes = true;
            for (var mode = 2; mode >= 0; mode--) { modes &= await ClickTag<Control>("chop-mode:" + mode) && chop.ModeForProbe == mode; await Settle(); }
            Check(modes, title + " : les trois vues se choisissent au clic (vis-à-vis, aperçu, liste)");
            await ClickTag<Control>("chop-mode:1");
            await Wait(delegate { return chop.PendingForProbe == 0; });
            // Choisir la page 3 (un clic sur sa vignette), la retirer ; puis reculer la première.
            var cells = chop.GetVisualDescendants().OfType<Border>().Where(delegate(Border b) { return b.Tag is int && b.IsEffectivelyVisible; }).OrderBy(delegate(Border b) { return (int)b.Tag; }).ToList();
            Check(cells.Count == 8 && await _c.Click(cells[2]) && await ClickTag<Button>("chop-remove") && chop.PageCountForProbe == 7, title + " : un clic sur la vignette 3, puis « Retirer » : 7 pages restent");
            cells = chop.GetVisualDescendants().OfType<Border>().Where(delegate(Border b) { return b.Tag is int && b.IsEffectivelyVisible; }).OrderBy(delegate(Border b) { return (int)b.Tag; }).ToList();
            Check(cells.Count == 7 && await _c.Click(cells[0]) && await ClickTag<Button>("chop-later"), title + " : la page 1 choisie, « Reculer » la passe en deuxième");
            await Settle();
            Check(View.PendingWork != null, title + " : le travail pas enregistré est connu (on sera prévenu avant de le perdre)");
            Names(title);
            _c.Shot(_c.Window, "parcours-chop-chop.png");
            var target = Target("chop-chop.pdf");
            Answer("Enregistrer le PDF recomposé", target);
            Check(await SaveByKeyboard("chop-save") && await Wait(delegate { return File.Exists(target) && View.PendingWork == null; }), title + " : « Enregistrer sous… » atteint par Tab et pressé à la barre d'espace écrit le fichier");
            var first = Text(target, 1);
            var second = Text(target, 2);
            Check(Pages(target) == 7 && Sound(target), title + " : contrôlé par pdfinfo et qpdf — 7 pages, structure saine");
            Check(first.Contains("TOOLBOX-PAGE-2") && second.Contains("TOOLBOX-PAGE-1") && !Text(target).Contains("TOOLBOX-PAGE-3"), title + " : contrôlé par pdftotext — la page 2 vient d'abord, puis la 1, et la 3 n'y est plus");
            Untouched(title, _eight, before);
        }

        // ---------------------------------------------------------------- Scinder

        private static async Task Split()
        {
            const string title = "Scinder";
            if (!await Enter(PdfaahView.ToolSplit, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier est lu");
            Check(await Fill("atelier-split-at", "3"), title + " : la page de coupe se tape au clavier (3)");
            Names(title);
            _c.Shot(_c.Window, "parcours-scinder.png");
            Answer("Où écrire les deux parties", _out);
            var stem = Path.GetFileNameWithoutExtension(_eight);
            var one = Path.Combine(_out, stem + " (1 sur 2).pdf");
            var two = Path.Combine(_out, stem + " (2 sur 2).pdf");
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(one) && File.Exists(two) && View.LastToolOk; }), title + " : le bouton, atteint au clavier, écrit les deux parties dans le dossier choisi");
            Check(Pages(one) == 3 && Pages(two) == 5 && Sound(one) && Sound(two), title + " : contrôlé par pdfinfo et qpdf — 3 pages et 5 pages, deux fichiers sains");
            Check(Text(one).Contains("TOOLBOX-PAGE-3") && !Text(one).Contains("TOOLBOX-PAGE-4") && Text(two, 1).Contains("TOOLBOX-PAGE-4"), title + " : contrôlé par pdftotext — la coupe tombe après la page 3");
            Untouched(title, _eight, before);
        }

        // ---------------------------------------------------------------- Fusionner

        private static async Task Merge()
        {
            const string title = "Fusionner";
            if (!await Enter(PdfaahView.ToolMerge, title)) return;
            var before = Print(_eight);
            var beforePhoto = Print(_photo);
            Answer("Ajouter des PDF", _eight, _photo);
            Check(await ClickTag<Button>("atelier-choose") && await Wait(delegate { return View.MergeCountForProbe == 2; }), title + " : « Ajouter des PDF… » cliqué, deux fichiers entrent dans la liste");
            // Le second passe devant, par son bouton.
            var rows = _c.AtelierPage.GetVisualDescendants().OfType<Border>().Where(delegate(Border b) { return "atelier-merge-row".Equals(b.Tag); }).ToList();
            var earlier = rows.Count == 2 ? rows[1].GetVisualDescendants().OfType<Button>().FirstOrDefault(delegate(Button b) { return (AutomationProperties.GetName(b) ?? "").StartsWith("Plus tôt", StringComparison.Ordinal); }) : null;
            Check(earlier != null && await _c.Click(earlier) && View.MergeOrderForProbe().StartsWith(Path.GetFileNameWithoutExtension(_photo), StringComparison.Ordinal), title + " : l'ordre se change au clic — la photo passe devant (" + View.MergeOrderForProbe() + ")");
            Names(title);
            _c.Shot(_c.Window, "parcours-fusionner.png");
            var target = Target("fusion.pdf");
            Answer("Enregistrer le PDF fusionné", target);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(target) && View.LastToolOk; }), title + " : « Enregistrer sous… », au clavier, écrit le fichier fusionné");
            Check(Pages(target) == 11 && Sound(target), title + " : contrôlé par pdfinfo et qpdf — 3 + 8 = 11 pages, structure saine");
            Check(Text(target, 4).Contains("TOOLBOX-PAGE-1") && Text(target, 11).Contains("TOOLBOX-PAGE-8"), title + " : contrôlé par pdftotext — les pages du second fichier suivent celles du premier, dans l'ordre");
            Untouched(title, _eight, before);
            Check(Print(_photo) == beforePhoto, title + " : le second fichier d'origine n'a pas bougé non plus");
        }

        // ---------------------------------------------------------------- Pages blanches

        private static async Task Blank()
        {
            const string title = "Pages blanches";
            if (!await Enter(PdfaahView.ToolBlank, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier est lu");
            Check(await Combo("atelier-blank-where", 2) && await Fill("atelier-blank-after", "2") && await Fill("atelier-blank-count", "3"), title + " : l'endroit se règle aux flèches (« Après la page… »), la page et le nombre se tapent (après la 2, trois pages)");
            Check(await ClickTag<RadioButton>("atelier-blank-custom") && await Combo("atelier-blank-format", 0), title + " : « Une autre taille » se coche au clic, le format se choisit aux flèches");
            var format = One<ComboBox>("atelier-blank-format");
            var formatName = format == null || format.SelectedItem == null ? "" : format.SelectedItem.ToString();
            Names(title);
            _c.Shot(_c.Window, "parcours-pages-blanches.png");
            var target = Target("pages-blanches.pdf");
            Answer("Enregistrer sous", target);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(target) && View.LastToolOk; }), title + " : « Enregistrer sous… », au clavier, écrit le fichier");
            var blank = Info(target, null, 3);
            var kept = Info(target, null, 2);
            Check(Pages(target) == 11 && Sound(target), title + " : contrôlé par pdfinfo et qpdf — 8 + 3 = 11 pages, structure saine");
            Check(Text(target, 3, 5).Trim().Length == 0 && Text(target, 2).Contains("TOOLBOX-PAGE-2") && Text(target, 6).Contains("TOOLBOX-PAGE-3"), title + " : contrôlé par pdftotext — les pages 3 à 5 sont vides, entre la 2 et l'ancienne 3");
            Check(blank.ContainsKey("Page    3 size") && kept.ContainsKey("Page    2 size") && blank["Page    3 size"] != kept["Page    2 size"], title + " : contrôlé par pdfinfo — la page blanche a la taille choisie (" + formatName + " : " + (blank.ContainsKey("Page    3 size") ? blank["Page    3 size"] : "?") + "), pas celle du fichier");
            Untouched(title, _eight, before);
        }

        // ---------------------------------------------------------------- Pivoter

        private static async Task Rotate()
        {
            const string title = "Pivoter";
            if (!await Enter(PdfaahView.ToolRotate, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier est lu");
            Check(await Combo("atelier-rotate-turn", 1) && await Combo("atelier-rotate-which", 3) && await Fill("atelier-rotate-list", "2, 5-6"), title + " : le sens et les pages se règlent aux flèches (90° vers la gauche, « Certaines… »), la liste se tape (2, 5-6)");
            Names(title);
            _c.Shot(_c.Window, "parcours-pivoter.png");
            var target = Target("pivote.pdf");
            Answer("Enregistrer sous", target);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(target) && View.LastToolOk; }), title + " : « Enregistrer sous… », au clavier, écrit le fichier");
            var turned = new List<string>();
            for (var page = 1; page <= 8; page++)
            {
                var info = Info(target, null, page);
                var key = info.Keys.FirstOrDefault(delegate(string k) { return k.StartsWith("Page", StringComparison.Ordinal) && k.EndsWith("rot", StringComparison.Ordinal); });
                turned.Add(key == null ? "?" : info[key]);
            }
            Check(Pages(target) == 8 && Sound(target) && string.Join(" ", turned.ToArray()) == "0 270 0 0 270 270 0 0", title + " : contrôlé par pdfinfo et qpdf — seules les pages 2, 5 et 6 sont tournées de 270° (" + string.Join(" ", turned.ToArray()) + ")");
            Untouched(title, _eight, before);
        }

        // ---------------------------------------------------------------- Filigrane

        private static async Task Watermark()
        {
            const string title = "Filigrane";
            if (!await Enter(PdfaahView.ToolWatermark, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier est lu");
            Check(await Fill("atelier-mark-text", "CONFIDENTIEL"), title + " : le texte se tape au clavier");
            Check(await Combo("atelier-mark-layout", 2) && await Combo("atelier-mark-size", 2) && await Combo("atelier-mark-pages", 1), title + " : la disposition, la taille et les pages se règlent aux flèches (en tête, grande, toutes sauf la première)");
            var bold = One<CheckBox>("atelier-mark-bold");
            Check(bold != null && await _c.Click(bold) && bold.IsChecked == false, title + " : « Gras » se décoche au clic");
            var opacity = One<Slider>("atelier-mark-opacity");
            if (opacity != null) { opacity.Focus(); await Settle(); for (var i = 0; i < 6; i++) await _c.Press(Key.Right); }
            Check(opacity != null && opacity.Value > 20, title + " : l'opacité se règle aux flèches (" + (opacity == null ? "-" : Math.Round(opacity.Value) + " %") + ")");
            var swatches = One<WrapPanel>("atelier-mark-colors");
            var swatch = swatches == null ? null : swatches.Children.OfType<Control>().Skip(1).FirstOrDefault();
            Check(swatch != null && await _c.Click(swatch), title + " : la couleur se choisit au clic sur une pastille");
            await Wait(delegate { return View.LastPreviewDrawn; }, 50);
            Names(title);
            _c.Shot(_c.Window, "parcours-filigrane.png");
            var target = Target("filigrane.pdf");
            Answer("Enregistrer sous", target);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(target) && View.LastToolOk; }), title + " : « Enregistrer sous… », au clavier, écrit le fichier");
            Check(Pages(target) == 8 && Sound(target), title + " : contrôlé par pdfinfo et qpdf — 8 pages, structure saine");
            Check(!Text(target, 1).Contains("CONFIDENTIEL") && Text(target, 2).Contains("CONFIDENTIEL") && Text(target, 8).Contains("CONFIDENTIEL") && Text(target, 2).Contains("TOOLBOX-PAGE-2"), title + " : contrôlé par pdftotext — « CONFIDENTIEL » est écrit sur les pages 2 à 8, pas sur la première, et le texte d'origine est toujours là");
            Untouched(title, _eight, before);
        }

        // ---------------------------------------------------------------- Signer

        private static async Task Sign()
        {
            const string title = "Signer";
            if (!await Enter(PdfaahView.ToolSign, title)) return;
            var before = Print(_eight);
            var beforeImage = Print(_signature);
            Check(await Give(_eight) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier est lu");
            Check(await Give(_signature, "atelier-sign-file", "L'image de la signature"), title + " : « Choisir une image… » cliqué, la signature (un PNG transparent) est lue");
            var white = One<CheckBox>("atelier-sign-white");
            Check(white != null && await _c.Click(white) && white.IsChecked == false, title + " : « Rendre le papier blanc transparent » se décoche au clic");
            Check(await Fill("atelier-sign-page", "2") && await Fill("atelier-sign-size", "60"), title + " : la page et la largeur se tapent (page 2, 60 mm)");
            await Task.Delay(600);
            await Settle();
            var canvas = One<Canvas>("atelier-sign-canvas");
            Check(canvas != null && await _c.Click(canvas), title + " : un clic sur la page pose la signature à cet endroit");
            await Settle();
            Names(title);
            _c.Shot(_c.Window, "parcours-signer.png");
            var target = Target("signe.pdf");
            Answer("Enregistrer sous", target);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(target) && View.LastToolOk; }), title + " : « Enregistrer sous… », au clavier, écrit le fichier");
            int code;
            var images = Run("pdfimages", out code, "-list", target) ?? "";
            var onPageTwo = images.Split('\n').Count(delegate(string line) { return line.TrimStart().StartsWith("2 ", StringComparison.Ordinal); });
            var elsewhere = images.Split('\n').Count(delegate(string line) { var t = line.TrimStart(); return t.Length > 0 && char.IsDigit(t[0]) && !t.StartsWith("2 ", StringComparison.Ordinal); });
            Check(Pages(target) == 8 && Sound(target) && onPageTwo >= 1 && elsewhere == 0, title + " : contrôlé par pdfimages, pdfinfo et qpdf — une image sur la page 2 et nulle part ailleurs, 8 pages, structure saine");
            Check(Text(target, 2).Contains("TOOLBOX-PAGE-2"), title + " : contrôlé par pdftotext — le texte de la page signée est toujours là");
            Untouched(title, _eight, before);
            Check(Print(_signature) == beforeImage, title + " : l'image de la signature n'a pas bougé non plus");
        }

        // ---------------------------------------------------------------- Compresser

        private static async Task Compress()
        {
            const string title = "Compresser";
            if (!await Enter(PdfaahView.ToolCompress, title)) return;
            var before = Print(_photo);
            Check(await Give(_photo) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier (trois pages, deux photos à 300 ppp dont une sur deux pages) est lu");
            Check(await Combo("atelier-compress-level", 2), title + " : le niveau se règle aux flèches (« Fort — images à 96 ppp »)");
            Check(await ClickTag<Button>("atelier-compress-go") && await Wait(delegate { return One<Button>("atelier-tool-save") != null; }, 300), title + " : « Compresser » cliqué prépare la version allégée et dit ce qu'on y gagne");
            Names(title);
            _c.Shot(_c.Window, "parcours-compresser.png");
            var target = Target("compresse.pdf");
            Answer("Enregistrer sous", target);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(target); }), title + " : « Enregistrer sous… », au clavier, écrit le fichier");
            var smaller = File.Exists(target) && new FileInfo(target).Length < new FileInfo(_photo).Length;
            Check(Pages(target) == 3 && Sound(target) && smaller, title + " : contrôlé par pdfinfo et qpdf — 3 pages, structure saine, et le fichier est plus léger (" + new FileInfo(_photo).Length / 1024 + " Ko → " + (File.Exists(target) ? new FileInfo(target).Length / 1024 : 0) + " Ko)");
            int code;
            var images = Run("pdfimages", out code, "-list", target) ?? "";
            Check(images.Split('\n').Count(delegate(string line) { var t = line.TrimStart(); return t.Length > 0 && char.IsDigit(t[0]); }) >= 1 && Text(target, 1).Contains("photographie"), title + " : contrôlé par pdfimages et pdftotext — les images et le texte sont toujours là");
            Untouched(title, _photo, before);
        }

        // ---------------------------------------------------------------- Convertir

        private static async Task Convert()
        {
            const string title = "Convertir";
            if (!await Enter(PdfaahView.ToolConvert, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier est lu");
            var jpeg = One<RadioButton>("atelier-convert-jpeg");
            var word = One<RadioButton>("atelier-convert-word");
            Check(jpeg != null && word != null && await _c.Click(word) && word.IsChecked == true && await _c.Click(jpeg) && jpeg.IsChecked == true, title + " : « En document Word » puis « En images JPEG » se cochent au clic");
            Check(await Combo("atelier-convert-dpi", 0) && await Combo("atelier-convert-quality", 2), title + " : la résolution et la qualité se règlent aux flèches (72 ppp, maximale)");
            Names(title);
            _c.Shot(_c.Window, "parcours-convertir.png");
            var folder = Path.Combine(_out, "images");
            Directory.CreateDirectory(folder);
            Answer("Où écrire les images", folder);
            Check(await SaveByKeyboard() && await Wait(delegate { return Directory.GetFiles(folder, "*.jpg").Length == 8 && View.LastToolOk; }, 300), title + " : « Convertir… », au clavier, écrit une image par page (" + Directory.GetFiles(folder).Length + " fichiers)");
            var good = 0;
            var size = "";
            foreach (var file in Directory.GetFiles(folder, "*.jpg"))
            {
                int code;
                var said = Run("file", out code, file) ?? "";
                if (said.Contains("JPEG image data")) good++;
                if (size.Length == 0) { var at = said.LastIndexOf(", ", StringComparison.Ordinal); size = said.Contains("595x842") ? "595x842" : said.Trim(); }
            }
            Check(good == 8 && size == "595x842", title + " : contrôlé par file — huit vrais JPEG, de 595 × 842 points à 72 ppp (" + size + ")");
            Untouched(title, _eight, before);
            // « PDF vers Word » demande PdfPig, qui se télécharge : joué seulement si un dossier installé est donné.
            var pig = Environment.GetEnvironmentVariable("MARABOOK_PDFPIG_FOLDER");
            if (string.IsNullOrEmpty(pig) || !Directory.Exists(pig)) { _c.Info("PdfPig absent (MARABOOK_PDFPIG_FOLDER) : « PDF vers Word » n'est pas joué par les gestes."); return; }
            Directory.CreateDirectory(PdfPigBridge.Folder);
            foreach (var file in Directory.GetFiles(pig)) File.Copy(file, Path.Combine(PdfPigBridge.Folder, Path.GetFileName(file)), true);
            Check(PdfPigBridge.Installed && await _c.Click(word), title + " : PdfPig posé dans le dossier d'essai, « En document Word » coché");
            var docx = Target("converti.docx");
            Answer("Enregistrer le document Word", docx);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(docx) && View.LastToolOk; }, 300), title + " : « Convertir… » écrit le document Word");
            // Relu par un AUTRE programme : pandoc s'il est là, sinon LibreOffice (qui le convertit en texte).
            // On compte les mots : la conversion écarte les lignes qui se répètent de page en page aux chiffres
            // près (les titres courants) — dans ce fichier d'essai, « Chapitre n — page d'essai » et la marque
            // TOOLBOX-PAGE-n. Le corps du texte, lui, doit y être en entier.
            var wanted = Words(Text(_eight));
            string plain = null, reader = null;
            int readerCode = -1;
            if (Program("pandoc") != null) { reader = "pandoc"; plain = Run("pandoc", out readerCode, "-t", "plain", "--wrap=none", docx); }
            else if (Program("soffice") != null)
            {
                reader = "LibreOffice";
                var reread = Path.Combine(Path.GetDirectoryName(docx), "relu-par-libreoffice");
                Directory.CreateDirectory(reread);
                // Un profil à part : LibreOffice refuse de travailler sans écran si une autre session le tient.
                Run("soffice", out readerCode, "-env:UserInstallation=file://" + Path.Combine(reread, "profil").Replace('\\', '/'), "--headless", "--convert-to", "txt:Text (encoded):UTF8", "--outdir", reread, docx);
                var txt = Path.Combine(reread, Path.GetFileNameWithoutExtension(docx) + ".txt");
                plain = File.Exists(txt) ? File.ReadAllText(txt) : "";
            }
            if (reader != null)
            {
                var got = Words(plain ?? "");
                Check(readerCode == 0 && got >= wanted * 0.9 && got <= wanted && plain.Contains("typographiques") && plain.Contains("Le marabout traversait la lagune"),
                    title + " : contrôlé par " + reader + " — le .docx s'ouvre et le corps du texte y est (" + got + " mots sur les " + wanted + " du PDF ; les lignes répétées de page en page sont écartées)");
            }
            else _c.Info("ni pandoc ni LibreOffice : le .docx n'est pas relu par un autre programme (Pas essayé).");
        }

        // ---------------------------------------------------------------- Verrouiller

        private static async Task Lock()
        {
            const string title = "Verrouiller";
            const string password = "Sesame-2026 ouvre";
            if (!await Enter(PdfaahView.ToolLock, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.JobForProbe != null; }), title + " : « Choisir un PDF… » cliqué, le fichier est lu");
            Check(await Fill("atelier-lock-first", password) && await Fill("atelier-lock-second", password), title + " : le mot de passe se tape deux fois au clavier");
            var show = One<CheckBox>("atelier-lock-show");
            var first = One<TextBox>("atelier-lock-first");
            Check(show != null && await _c.Click(show) && first.PasswordChar == '\0' && await _c.Click(show) && first.PasswordChar != '\0', title + " : « Afficher le mot de passe » le montre puis le cache, au clic");
            Names(title);
            _c.Shot(_c.Window, "parcours-verrouiller.png");
            var target = Target("verrouille.pdf");
            Answer("Enregistrer la copie verrouillée", target);
            Check(await SaveByKeyboard() && await Wait(delegate { return File.Exists(target) && View.LastToolOk; }), title + " : « Enregistrer la copie verrouillée… », au clavier, écrit le fichier");
            var locked = Info(target, password);
            Check(Pages(target) == -1 && Pages(target, "pas-le-bon") == -1, title + " : contrôlé par pdfinfo — sans mot de passe, ou avec un mauvais, le fichier ne s'ouvre pas");
            Check(Pages(target, password) == 8 && locked.ContainsKey("Encrypted") && locked["Encrypted"].StartsWith("yes", StringComparison.Ordinal) && locked["Encrypted"].Contains("AES") && Sound(target, password), title + " : contrôlé par pdfinfo et qpdf — avec le bon, 8 pages, chiffrement AES, structure saine (" + (locked.ContainsKey("Encrypted") ? locked["Encrypted"] : "?") + ")");
            Untouched(title, _eight, before);
        }

        // ---------------------------------------------------------------- Unlocker

        private static async Task Unlocker()
        {
            const string title = "Unlocker";
            if (!await Enter(PdfaahView.ToolUnlocker, title)) return;
            var before = Print(_restricted);
            var info = Info(_restricted);
            Check(info.ContainsKey("Encrypted") && info["Encrypted"].Contains("print:no"), title + " : le fichier d'essai est verrouillé par qpdf — impression interdite (" + (info.ContainsKey("Encrypted") ? info["Encrypted"] : "?") + ")");
            Check(await Give(_restricted) && await Wait(delegate { return View.LastUnlockState == "verrouillé"; }), title + " : « Choisir un PDF verrouillé… » cliqué, le verrou est reconnu (" + View.LastUnlockState + ")");
            Names(title);
            _c.Shot(_c.Window, "parcours-unlocker.png");
            var target = Target("deverrouille.pdf");
            Answer("Enregistrer la copie déverrouillée", target);
            Check(await SaveByKeyboard("atelier-unlock-save") && await Wait(delegate { return File.Exists(target) && View.LastUnlockState == "déverrouillé"; }), title + " : « Enregistrer une copie déverrouillée… », au clavier, écrit le fichier");
            var free = Info(target);
            Check(Pages(target) == 8 && free.ContainsKey("Encrypted") && free["Encrypted"] == "no" && Sound(target) && Text(target, 8).Contains("TOOLBOX-PAGE-8"), title + " : contrôlé par pdfinfo, qpdf et pdftotext — la copie n'est plus chiffrée, 8 pages, texte intact");
            Untouched(title, _restricted, before);
            // Un PDF qui demande un mot de passe à l'ouverture : l'Unlocker le demande, il ne devine rien.
            await Release();
            await _c.OpenAtelier(PdfaahView.ToolUnlocker);
            var beforeSecret = Print(_secret);
            Answer("Choisir un PDF", _secret);
            var asking = ClickTag<Button>("atelier-choose");
            var asked = await Wait(delegate { return Other() != null; }, 60);
            var dialog = Other();
            if (asked && dialog != null)
            {
                await _c.Type("sesame", dialog);
                await _c.Press(Key.Enter, KeyModifiers.None, dialog);
            }
            await asking;
            Check(asked && await Wait(delegate { return View.LastUnlockState == "verrouillé"; }), title + " : un PDF à mot de passe d'ouverture — la fenêtre le demande, tapé au clavier puis Entrée, il s'ouvre (" + View.LastUnlockState + ")");
            var open = Target("ouvert.pdf");
            Answer("Enregistrer la copie déverrouillée", open);
            Check(await SaveByKeyboard("atelier-unlock-save") && await Wait(delegate { return File.Exists(open); }) && Pages(open) == 8 && Info(open).ContainsKey("Encrypted") && Info(open)["Encrypted"] == "no", title + " : sa copie s'ouvre sans mot de passe (pdfinfo : 8 pages, non chiffrée)");
            Check(Print(_secret) == beforeSecret, title + " : ce fichier d'origine n'a pas bougé non plus");
        }

        // ---------------------------------------------------------------- Contrôle d'impression

        private static async Task PrintCheck()
        {
            const string title = "Contrôle d'impression";
            if (!await Enter(PdfaahView.ToolPrint, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.LastPrintCheck != null; }), title + " : « Choisir un PDF… » cliqué, le rapport paraît");
            var report = View.LastPrintCheck;
            var info = Info(_eight);
            Check(report.Readable && report.Pages == Pages(_eight) && report.Lines.Any(delegate(PrintCheckLine l) { return l.Check == PdfPrintCheck.CheckSize && l.Text.Contains("210 × 297"); }) && info["Page size"].Contains("A4"), title + " : le rapport dit 8 pages en A4 — ce que dit aussi pdfinfo (" + info["Page size"] + ")");
            Check(report.Lines.Any(delegate(PrintCheckLine l) { return l.Check == PdfPrintCheck.CheckBleed && l.Level == PrintCheckLine.Problem; }), title + " : ce PDF de bureau n'a pas de fonds perdus, et le rapport le dit");
            // Chaque case, au clic ; le fond perdu et la résolution, tapés ; le format, aux flèches.
            var all = true;
            foreach (var tag in new[] { "atelier-print-bleed", "atelier-print-consistency", "atelier-print-fonts", "atelier-print-images" })
            {
                var box = One<CheckBox>(tag);
                all &= box != null && await _c.Click(box) && box.IsChecked == false;
            }
            Check(all, title + " : fonds perdus, homogénéité, polices et images se décochent au clic");
            var again = _c.AtelierPage.GetVisualDescendants().OfType<Button>().FirstOrDefault(delegate(Button b) { return "atelier-print-again".Equals(b.Tag) && b.IsEffectivelyVisible; });
            View.LastPrintCheck = null;
            Check(again != null && await _c.Click(again) && await Wait(delegate { return View.LastPrintCheck != null; }) && View.LastPrintCheck.Lines.All(delegate(PrintCheckLine l) { return l.Check == PdfPrintCheck.CheckSize; }), title + " : « Contrôler de nouveau » cliqué — seule la taille est vérifiée");
            var bleed = One<CheckBox>("atelier-print-bleed");
            var images = One<CheckBox>("atelier-print-images");
            Check(await _c.Click(bleed) && await Fill("atelier-print-bleed-mm", "5") && await _c.Click(images) && await Fill("atelier-print-ppi", "150") && await Combo("atelier-print-format", 1), title + " : le fond perdu (5 mm) et la résolution (150 ppp) se tapent, le format attendu se choisit aux flèches");
            var sizeBefore = string.Join(" | ", View.LastPrintCheck.Lines.Where(delegate(PrintCheckLine l) { return l.Check == PdfPrintCheck.CheckSize; }).Select(delegate(PrintCheckLine l) { return l.Level + " " + l.Text; }).ToArray());
            View.LastPrintCheck = null;
            await _c.Click(again);
            await Wait(delegate { return View.LastPrintCheck != null; });
            var last = View.LastPrintCheck;
            var sizeAfter = last == null ? "" : string.Join(" | ", last.Lines.Where(delegate(PrintCheckLine l) { return l.Check == PdfPrintCheck.CheckSize; }).Select(delegate(PrintCheckLine l) { return l.Level + " " + l.Text; }).ToArray());
            Check(last != null && last.Lines.Any(delegate(PrintCheckLine l) { return l.Check == PdfPrintCheck.CheckBleed; }) && !last.Lines.Any(delegate(PrintCheckLine l) { return l.Check == PdfPrintCheck.CheckFonts || l.Check == PdfPrintCheck.CheckConsistency; }) && sizeAfter != sizeBefore,
                title + " : le nouveau rapport suit les réglages — fonds perdus de retour, polices et homogénéité toujours écartées, taille comparée au format choisi (" + sizeAfter + ")");
            Names(title);
            _c.Shot(_c.Window, "parcours-controle-impression.png");
            var copy = One<Button>("atelier-report-copy");
            Check(copy != null && await _c.Click(copy), title + " : « Copier le rapport » se clique");
            Untouched(title, _eight, before);
        }

        // ---------------------------------------------------------------- Contrôle PDF/X

        private static async Task PdfX()
        {
            const string title = "Contrôle PDF/X";
            if (!await Enter(PdfaahView.ToolPdfX, title)) return;
            var before = Print(_eight);
            Check(await Give(_eight) && await Wait(delegate { return View.LastPdfX != null; }), title + " : « Choisir un PDF… » cliqué, le rapport paraît");
            var report = View.LastPdfX;
            Check(!report.Conforms && report.Problems.Count > 0 && report.Pages == Pages(_eight), title + " : ce PDF de LibreOffice n'est pas un PDF/X-1a, le rapport dit pourquoi (" + report.Problems.Count + " écarts) — et compte 8 pages, comme pdfinfo");
            Names(title);
            _c.Shot(_c.Window, "parcours-controle-pdfx.png");
            Untouched(title, _eight, before);
            // Un vrai PDF/X-1a : celui que donne TOOLBOX_PDFX (un BAT de Marabook), s'il est fourni.
            var pdfx = Environment.GetEnvironmentVariable("TOOLBOX_PDFX");
            if (string.IsNullOrEmpty(pdfx) || !File.Exists(pdfx)) { _c.Info("aucun PDF/X-1a donné (TOOLBOX_PDFX) : le cas « conforme » n'est pas joué par les gestes."); return; }
            View.LastPdfX = null;
            Check(await Give(pdfx) && await Wait(delegate { return View.LastPdfX != null; }) && View.LastPdfX.Conforms && View.LastPdfX.Pages == Pages(pdfx), title + " : un BAT de Marabook est reconnu conforme (" + string.Join(" ", View.LastPdfX.Problems.ToArray()) + ")");
        }
    }
}
