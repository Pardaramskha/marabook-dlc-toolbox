using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Toolbox.Tests
{
    /// <summary>Le socle commun (25/12/2026) : l'écriture sûre et les lots.</summary>
    public static class SocleTests
    {
        public static void Run(Harness t)
        {
            t.Suite("Socle — écriture sûre et lots");
            var folder = Path.Combine(Path.GetTempPath(), "toolbox-socle-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                // — Un nom libre : jamais celui d'un fichier présent.
                var first = SafeFile.Free(folder, "nom", ".pdf");
                t.Equal(Path.Combine(folder, "nom.pdf"), first, "un nom libre : le nom lui-même quand il est libre");
                File.WriteAllText(first, "a");
                t.Equal(Path.Combine(folder, "nom (2).pdf"), SafeFile.Free(folder, "nom", ".pdf"), "…sinon « nom (2).pdf »");
                File.WriteAllText(Path.Combine(folder, "nom (2).pdf"), "b");
                t.Equal(Path.Combine(folder, "nom (3).pdf"), SafeFile.Free(folder, "nom", ".pdf"), "…puis « nom (3).pdf »");
                t.Check(SafeFile.Same(first, Path.Combine(folder, "NOM.PDF")) && !SafeFile.Same(first, Path.Combine(folder, "autre.pdf")), "le même fichier se reconnaît, casse ignorée");

                // — L'écriture : le nom définitif ne paraît qu'une fois tout écrit, et le provisoire disparaît.
                var target = Path.Combine(folder, "écrit é 📄.bin");
                SafeFile.Write(target, new byte[] { 1, 2, 3 });
                t.Check(File.Exists(target) && File.ReadAllBytes(target).Length == 3 && !File.Exists(SafeFile.Partial(target)), "écrire : le fichier est là, le provisoire n'y est plus (nom à accents et emoji)");

                // — Une panne au milieu : rien ne reste, et le fichier d'avant n'est pas abîmé.
                var broken = false;
                try { SafeFile.Write(target, delegate(string partial) { File.WriteAllBytes(partial, new byte[] { 9 }); throw new IOException("disque plein"); }); }
                catch (IOException) { broken = true; }
                t.Check(broken && File.ReadAllBytes(target).Length == 3 && !File.Exists(SafeFile.Partial(target)), "une panne pendant l'écriture : ni fichier tronqué, ni provisoire, et l'ancien fichier est intact");

                // — Une annulation pendant l'écriture : même chose.
                var cancel = new CancellationTokenSource();
                var fresh = Path.Combine(folder, "annulé.bin");
                var stopped = false;
                try { SafeFile.Write(fresh, delegate(string partial) { File.WriteAllBytes(partial, new byte[100]); cancel.Cancel(); }, cancel.Token); }
                catch (OperationCanceledException) { stopped = true; }
                t.Check(stopped && !File.Exists(fresh) && !File.Exists(SafeFile.Partial(fresh)), "annuler pendant l'écriture : rien n'est écrit, rien ne traîne");

                // — Le lot : un échec n'arrête pas les autres, le bilan donne les raisons.
                var sources = new List<string> { "a.pdf", "b.pdf", "c.pdf", "d.pdf" };
                var steps = new List<string>();
                var result = Batch.Run(sources, delegate(string source, CancellationToken token)
                {
                    if (source == "b.pdf") throw new BatchRefusal("verrouillé.");
                    if (source == "c.pdf") throw new FileNotFoundException("x");
                    return new[] { source + ".out" };
                }, CancellationToken.None, delegate(int done, string name) { steps.Add(done + ":" + (name ?? "fin")); });
                t.Equal("2 faits, 2 refusés", result.Summary, "le bilan d'un lot : « 2 faits, 2 refusés »");
                t.Check(result.Written.Count == 2 && result.Refused[0].Key == "b.pdf" && result.Refused[0].Value == "verrouillé." && result.Refused[1].Value.Contains("n'est plus là"), "…avec la raison de chaque refus, lisible (" + result.Refused[1].Value + ")");
                t.Equal("0:a.pdf 1:b.pdf 2:c.pdf 3:d.pdf 4:fin", string.Join(" ", steps), "l'avancement nomme chaque fichier, puis la fin");

                // — L'annulation : on s'arrête entre deux fichiers, et le bilan le dit.
                var stop = new CancellationTokenSource();
                var partial2 = Batch.Run(sources, delegate(string source, CancellationToken token)
                {
                    if (source == "b.pdf") stop.Cancel();
                    return new[] { source + ".out" };
                }, stop.Token, null);
                t.Check(partial2.Cancelled && partial2.Done == 2 && partial2.Skipped == 2, "annuler un lot : ce qui est fait reste fait, le reste est laissé (" + partial2.Summary + ")");
                t.Equal("2 faits, 2 laissés de côté (annulé)", partial2.Summary, "…et le bilan le dit");
                var one = Batch.Run(new List<string> { "a" }, delegate(string source, CancellationToken token) { return null; }, CancellationToken.None, null);
                t.Equal("1 fait", one.Summary, "le singulier : « 1 fait »");
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
