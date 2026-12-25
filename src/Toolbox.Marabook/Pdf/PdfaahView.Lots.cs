using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Marabook.App;

namespace Toolbox.Pdf
{
    // LES LOTS DE PDFAAH (25/12/2026, phase 3). Quatre outils font le même
    // geste sur chaque fichier, sans rien demander de propre à chacun :
    // Pivoter, Filigrane, Compresser, Verrouiller. Quand on leur donne
    // plusieurs PDF, le premier sert à régler et à voir l'aperçu ; le bouton
    // principal devient « Compresser 20 PDF… », demande un dossier, et joue le
    // lot (socle commun : avancement, annulation, bilan, rien de tronqué).
    // Les autres outils demandent un choix par fichier (où couper, où signer,
    // quel mot de passe ouvre) : ils restent à un fichier.
    public sealed partial class PdfaahView
    {
        private IReadOnlyList<string> _pendingLot, _lot;
        private bool _lotRunning;
        /// <summary>Posé par l'écran de l'outil : lit les réglages (fil de l'interface) et rend le travail à faire
        /// sur un PDF — ou null, après avoir dit ce qui manque.</summary>
        private Func<Func<PdfJob, byte[]>> _lotMaker;

        internal static bool Batchable(string tool)
        {
            return tool == ToolRotate || tool == ToolWatermark || tool == ToolCompress || tool == ToolLock;
        }

        private bool InLot { get { return _lot != null && _lot.Count > 1 && Batchable(_tool); } }

        private string LotVerb()
        {
            return _tool == ToolRotate ? "Pivoter" : _tool == ToolWatermark ? "Filigraner" : _tool == ToolLock ? "Verrouiller" : "Compresser";
        }

        private string LotLabel() { return LotVerb() + " " + _lot.Count + " PDF…"; }

        private string LotSuffix()
        {
            return _tool == ToolRotate ? " (pivoté)" : _tool == ToolWatermark ? " (filigrane)" : _tool == ToolLock ? " (verrouillé)" : " (compressé)";
        }

        /// <summary>Donne plusieurs PDF à un outil qui sait les traiter en lot : le premier qui s'ouvre sert de modèle.</summary>
        private async Task OpenLot(IReadOnlyList<string> files)
        {
            foreach (var file in files)
            {
                _pendingLot = files;
                if (await LoadJob(file)) return;
            }
        }

        /// <summary>Joue le lot avec les réglages de l'écran. Rend le bilan (null : rien n'a été lancé).</summary>
        internal async Task<BatchResult> RunLot()
        {
            if (!InLot || _lotRunning || _lotMaker == null) return null;
            var make = _lotMaker();
            if (make == null) return null;
            var folder = await _host.PickFolder("Où écrire les " + _lot.Count + " PDF");
            if (folder == null) return null;
            var sources = new List<string>(_lot);
            var suffix = LotSuffix();
            Say(null, false, false);
            var result = await ToolKit.RunLot(_host, _toolResult, sources, delegate(string source, CancellationToken token)
            {
                var bytes = File.ReadAllBytes(source);
                PdfJob job;
                int code;
                using (var document = Pdfium.Open(bytes, null, out code))
                {
                    if (document == null || document.Encrypted)
                        throw new BatchRefusal(document != null || code == Pdfium.ErrorPassword ? "verrouillé : faites-en d'abord une copie sans verrou avec l'Unlocker." : Pdfium.ErrorText(code) + ".");
                    if (document.PageCount == 0) throw new BatchRefusal("aucune page.");
                    job = new PdfJob { Path = source, Bytes = bytes, Pages = document.PageCount, Sizes = document.Sizes() };
                }
                var made = make(job);
                if (made == null || made.Length == 0) throw new BatchRefusal("le PDF n'a pas pu être préparé.");
                var target = SafeFile.Free(folder, job.Stem + suffix, ".pdf");
                SafeFile.Write(target, made, token);
                return new[] { target };
            }, LotVerb() + " " + sources.Count + " PDF", _tool, delegate(bool on) { _lotRunning = on; });
            if (_job != null) _job.Saved = true;
            LastWritten = new List<string>(result.Written);
            LastToolOk = result.Done > 0;
            LastToolStatus = result.Summary;
            return result;
        }
    }
}
