using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Toolbox
{
    /// <summary>Un refus ATTENDU d'un fichier du lot : son message est écrit pour l'auteur, tel quel.</summary>
    public sealed class BatchRefusal : Exception
    {
        public BatchRefusal(string message) : base(message) { }
    }

    /// <summary>Le bilan d'un lot : « 18 faits, 2 refusés », avec la raison de chaque refus.</summary>
    public sealed class BatchResult
    {
        public int Total;
        /// <summary>Les fichiers d'entrée traités jusqu'au bout.</summary>
        public int Done;
        /// <summary>Tout ce qui a été écrit (un fichier d'entrée peut en écrire plusieurs).</summary>
        public readonly List<string> Written = new List<string>();
        /// <summary>Fichier d'entrée → raison du refus.</summary>
        public readonly List<KeyValuePair<string, string>> Refused = new List<KeyValuePair<string, string>>();
        /// <summary>Les refus qu'on n'attendait pas (une erreur du système) : à écrire au journal.</summary>
        public readonly List<KeyValuePair<string, Exception>> Errors = new List<KeyValuePair<string, Exception>>();
        public bool Cancelled;
        /// <summary>Le temps que le lot a pris (mesures des essais).</summary>
        public long Milliseconds;

        public int Skipped { get { return Total - Done - Refused.Count; } }

        public string Summary
        {
            get
            {
                var text = Done + (Done > 1 ? " faits" : " fait");
                if (Refused.Count > 0) text += ", " + Refused.Count + (Refused.Count > 1 ? " refusés" : " refusé");
                if (Cancelled && Skipped > 0) text += ", " + Skipped + (Skipped > 1 ? " laissés de côté (annulé)" : " laissé de côté (annulé)");
                return text;
            }
        }
    }

    /// <summary>LE LOT (25/12/2026) : le même travail sur plusieurs fichiers, un à la fois — un seul en mémoire.
    /// Un échec n'arrête pas les autres ; une annulation arrête tout, entre deux fichiers, sans rien laisser de
    /// tronqué (l'écriture passe par SafeFile).</summary>
    public static class Batch
    {
        /// <summary>« one » traite un fichier et rend ce qu'il a écrit ; il lève BatchRefusal pour un refus attendu.
        /// « progress » reçoit le nombre de fichiers finis et le nom de celui qui commence (null à la fin).</summary>
        public static BatchResult Run(IList<string> sources, Func<string, CancellationToken, IList<string>> one, CancellationToken token, Action<int, string> progress)
        {
            var result = new BatchResult { Total = sources.Count };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (var i = 0; i < sources.Count; i++)
            {
                if (token.IsCancellationRequested) { result.Cancelled = true; break; }
                var source = sources[i];
                if (progress != null) progress(i, Path.GetFileName(source));
                try
                {
                    var written = one(source, token);
                    if (written != null) result.Written.AddRange(written);
                    result.Done++;
                }
                catch (OperationCanceledException) { result.Cancelled = true; break; }
                catch (BatchRefusal refusal) { result.Refused.Add(new KeyValuePair<string, string>(source, refusal.Message)); }
                catch (Exception error)
                {
                    // Un fichier qui fâche (illisible, verrouillé, disque plein…) ne fait pas tomber le lot :
                    // il est refusé, avec ce que le système en dit.
                    result.Refused.Add(new KeyValuePair<string, string>(source, Reason(error)));
                    // Le journal ne reçoit que l'inattendu : un accès refusé, un fichier disparu, un disque plein
                    // sont des refus ordinaires, dits à l'écran avec leur raison.
                    if (!(error is IOException) && !(error is UnauthorizedAccessException)) result.Errors.Add(new KeyValuePair<string, Exception>(source, error));
                }
            }
            if (progress != null) progress(result.Done + result.Refused.Count, null);
            result.Milliseconds = clock.ElapsedMilliseconds;
            return result;
        }

        /// <summary>Une raison lisible pour une erreur qu'on n'attendait pas.</summary>
        public static string Reason(Exception error)
        {
            if (error is FileNotFoundException || error is DirectoryNotFoundException) return "le fichier n'est plus là (déplacé ou supprimé pendant le travail).";
            if (error is UnauthorizedAccessException) return "l'accès est refusé (fichier ou dossier en lecture seule).";
            if (error is OutOfMemoryException) return "le fichier est trop gros pour la mémoire disponible.";
            var text = (error.Message ?? "").Trim();
            return text.Length == 0 ? "erreur inattendue (" + error.GetType().Name + ")." : text;
        }
    }
}
