using System;
using System.IO;
using System.Threading;

namespace Toolbox
{
    /// <summary>L'ÉCRITURE SÛRE (25/12/2026, le socle commun de la phase 3).
    /// Deux règles valent pour tous les outils, et se tiennent ici, une fois :
    ///   1. aucun outil n'écrit par-dessus un fichier qu'on lui a donné ;
    ///   2. un fichier à moitié écrit ne reste jamais : on écrit à côté, sous un
    ///      nom provisoire, et le nom définitif n'apparaît qu'une fois tout
    ///      écrit. Une annulation, une panne ou un disque plein ne laissent
    ///      donc ni fichier tronqué ni fichier provisoire.</summary>
    public static class SafeFile
    {
        /// <summary>Les deux chemins désignent-ils le même fichier ? (Sans tenir compte de la casse : sur un
        /// disque qui la distingue, on refuse un nom trop proche plutôt que de risquer l'original.)</summary>
        public static bool Same(string a, string b)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Le nom provisoire d'un fichier en cours d'écriture, dans le même dossier (le renommage reste
        /// alors un simple changement de nom, jamais une copie).</summary>
        public static string Partial(string target)
        {
            return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(target)) ?? "", "." + Path.GetFileName(target) + ".partiel");
        }

        public static void Write(string target, byte[] bytes, CancellationToken token = default(CancellationToken))
        {
            Write(target, delegate(string partial) { File.WriteAllBytes(partial, bytes); }, token);
        }

        /// <summary>« write » écrit dans le fichier provisoire qu'on lui tend ; le nom définitif ne paraît qu'après,
        /// si rien n'a été annulé entre-temps.</summary>
        public static void Write(string target, Action<string> write, CancellationToken token = default(CancellationToken))
        {
            var partial = Partial(target);
            try
            {
                token.ThrowIfCancellationRequested();
                write(partial);
                token.ThrowIfCancellationRequested();
                File.Move(partial, target, true);
            }
            finally
            {
                try { if (File.Exists(partial)) File.Delete(partial); }
                catch (IOException) { /* rien à rattraper : le provisoire porte un nom qui dit ce qu'il est */ }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Un nom libre dans ce dossier : « nom.pdf », sinon « nom (2).pdf », « nom (3).pdf »…</summary>
        public static string Free(string folder, string stem, string extension)
        {
            var path = Path.Combine(folder, stem + extension);
            for (var n = 2; (File.Exists(path) || Directory.Exists(path)) && n < 10000; n++) path = Path.Combine(folder, stem + " (" + n + ")" + extension);
            return path;
        }
    }
}
