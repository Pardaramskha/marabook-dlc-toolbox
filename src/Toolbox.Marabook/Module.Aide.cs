using System.IO;
using System.Text;

namespace Toolbox
{
    public sealed partial class Module
    {
        // L'AIDE DES OUTILS (25/12/2026, phase 6) : un sujet par boîte, une étape par outil — F1 sur un outil ouvre
        // le sujet de sa boîte à l'étape qui porte son nom. Le texte (Aide/aide.md) et une image par boîte sont
        // dans la DLL : rien à installer à côté, rien à télécharger.

        public string HelpTopics { get { var bytes = Resource("aide.md"); return bytes == null ? "" : Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'); } }

        public byte[] HelpImage(string file) { return string.IsNullOrEmpty(file) ? null : Resource(Path.GetFileName(file)); }

        private static byte[] Resource(string name)
        {
            using (var stream = typeof(Module).Assembly.GetManifestResourceStream("Toolbox.Aide." + name))
            {
                if (stream == null) return null;
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
        }
    }
}
