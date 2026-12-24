using System;
using System.Collections.Generic;

namespace Toolbox.Tests
{
    /// <summary>Le harnais maison : trois assertions, une liste de suites, un
    /// code de sortie. Rien de plus — ce n'est pas un framework, c'est un
    /// filet. Règle du projet : TOUT correctif de bug arrive avec le test qui
    /// l'aurait attrapé (voir PLAN.md, batch 24).</summary>
    public sealed class Harness
    {
        public int Total;
        public int Failed;
        private string _suite = "";

        public void Suite(string name)
        {
            _suite = name;
            Console.WriteLine();
            Console.WriteLine("== " + name);
        }

        public void Check(bool condition, string label)
        {
            Total++;
            if (condition) return;
            Failed++;
            Console.WriteLine("  ÉCHEC  [" + _suite + "] " + label);
        }

        public void Equal<T>(T expected, T actual, string label)
        {
            Total++;
            if (EqualityComparer<T>.Default.Equals(expected, actual)) return;
            Failed++;
            Console.WriteLine("  ÉCHEC  [" + _suite + "] " + label
                + " — attendu « " + Text(expected) + " », obtenu « " + Text(actual) + " »");
        }

        public void Throws<TException>(Action action, string label)
            where TException : Exception
        {
            Total++;
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }
            catch (Exception error)
            {
                Failed++;
                Console.WriteLine("  ÉCHEC  [" + _suite + "] " + label
                    + " — attendu " + typeof(TException).Name
                    + ", obtenu " + error.GetType().Name + " (" + error.Message + ")");
                return;
            }
            Failed++;
            Console.WriteLine("  ÉCHEC  [" + _suite + "] " + label
                + " — attendu " + typeof(TException).Name + ", rien n'a été levé");
        }

        /// <summary>Un budget de temps (ms) : tel quel sur un poste, SEXTUPLÉ
        /// sur un runner CI (variable CI posée par GitHub) — un runner Windows
        /// partagé a tenu le chargement du dictionnaire en 300 ms trois fois,
        /// puis l'a raté une fois (01/10) ; le runner macOS Intel a mis 2 004 ms
        /// sur les 50 000 mots, pour 2 000 de budget quadruplé (05/10) : le
        /// test mesure la régression, pas la machine.</summary>
        public static int Budget(int localMs)
        {
            return string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI")) ? localMs : localMs * 6;
        }

        public void Info(string message)
        {
            Console.WriteLine("  " + message);
        }

        private static string Text(object value)
        {
            return value == null ? "null" : value.ToString();
        }
    }

    public static class TestMain
    {
        public static int Main(string[] args)
        {
            // Les encodages de Windows (le PDF se lit en Latin-1) : comme Marabook les enregistre au démarrage.
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            var harness = new Harness();
            var suites = new List<Action<Harness>>
            {
                Toolbox.Pdf.Tests.PdfPackageTests.Run,   // T1 — le paquet PDFium, le contrôle d'impression, la recomposition (ex-C90 de Marabook)
                Toolbox.Pdf.Tests.PdfOperationTests.Run, // T2 — listes de pages, compacteur, verrou par mot de passe (ex-C91 de Marabook, côté PDF)
            };
            foreach (var suite in suites)
            {
                try { suite(harness); }
                catch (Exception error)
                {
                    harness.Failed++;
                    harness.Total++;
                    Console.WriteLine("  ÉCHEC  une suite s'est arrêtée : " + error);
                }
            }
            Console.WriteLine();
            Console.WriteLine(harness.Total + " tests, " + harness.Failed + " échec" + (harness.Failed > 1 ? "s" : "") + ".");
            return harness.Failed == 0 ? 0 : 1;
        }
    }
}
