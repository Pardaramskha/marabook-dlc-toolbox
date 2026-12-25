using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Marabook.App;
using Toolbox.Images;
using Toolbox.Lettres;
using Toolbox.Pdf;

namespace Toolbox.Essais
{
    /// <summary>LES ÉCRANS SOUS CHAQUE SKIN (25/12/2026, phase 6) : l'accueil de l'Atelier, les trois boîtes
    /// et un outil garni par boîte, sous les neuf skins de Marabook, en clair puis en sombre. L'essai ne juge
    /// pas un rendu : il écrit les captures (« skin-&lt;skin&gt;-&lt;clair|sombre&gt;-&lt;écran&gt;.png »), qu'on regarde.
    /// Il ne se joue qu'à la demande (TOOLBOX_ESSAIS=skins), pas avec les autres.</summary>
    internal static class ParcoursSkins
    {
        internal static async Task Run(ITrialContext context)
        {
            Console.WriteLine("— Les écrans de la Toolbox sous chaque skin, en clair et en sombre");
            var fixtures = Environment.GetEnvironmentVariable("TOOLBOX_FICHIERS");
            var ready = !string.IsNullOrEmpty(fixtures) && Directory.Exists(Path.Combine(fixtures, "images"));
            context.Check(ready, "les fichiers d'essai (TOOLBOX_FICHIERS) sont donnés");
            if (!ready) return;
            var pdf = new[] { Path.Combine(fixtures, "libreoffice-photo.pdf") };
            var texts = new[] { Path.Combine(fixtures, "reference.docx"), Path.Combine(fixtures, "reference.odt"), Path.Combine(fixtures, "reference.rtf") };
            var photos = new List<string>();
            foreach (var file in Directory.GetFiles(Path.Combine(fixtures, "images"), "photo-0*.jpg")) photos.Add(file);
            photos.Sort(StringComparer.Ordinal);
            var screens = new[]
            {
                new KeyValuePair<string, string[]>("", null),
                new KeyValuePair<string, string[]>(PdfaahView.BoxPdfaah, null),
                new KeyValuePair<string, string[]>(LettresBox.Box, null),
                new KeyValuePair<string, string[]>(ImagesBox.Box, null),
                new KeyValuePair<string, string[]>(PdfaahView.ToolCompress, pdf),
                new KeyValuePair<string, string[]>(LettresBox.ToolConvert, texts),
                new KeyValuePair<string, string[]>(ImagesBox.ToolStrip, photos.ToArray())
            };
            var shots = 0;
            try
            {
                foreach (var skin in context.Skins)
                    foreach (var dark in new[] { false, true })
                    {
                        await context.SetLook(skin, dark);
                        foreach (var screen in screens)
                        {
                            await context.OpenAtelier(screen.Key);
                            await context.Settle();
                            if (screen.Value != null) { await context.Drop(screen.Value); await context.Settle(); }
                            context.Shot(context.Window, "skin-" + skin + "-" + (dark ? "sombre" : "clair") + "-" + (screen.Key == "" ? "accueil" : screen.Key) + ".png");
                            shots++;
                            var tool = context.CurrentTool as ITool;
                            if (tool != null) tool.Release();
                        }
                    }
            }
            finally { await context.SetLook(null, false); await context.OpenAtelier(""); }
            context.Check(shots == context.Skins.Count * 2 * screens.Length, shots + " captures écrites : " + screens.Length + " écrans sous " + context.Skins.Count + " skins, en clair et en sombre");
        }
    }
}
