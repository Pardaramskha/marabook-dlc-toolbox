using System;

namespace Toolbox.Images
{
    /// <summary>La taille demandée à « Redimensionner » : en pixels, en pourcentage, ou en centimètres à 300 ppp.</summary>
    public sealed class ResizeSpec
    {
        public const string Pixels = "pixels", Percent = "percent", Centimeters = "cm";
        public string Mode = Pixels;
        /// <summary>La boîte où l'image doit tenir (pixels ou centimètres) ; 0 = côté libre.</summary>
        public double Width, Height;
        public double PercentValue = 50;
        public bool AllowEnlarge;
        public const double PrintDpi = 300;
    }

    /// <summary>LE CALCUL D'UNE NOUVELLE TAILLE (25/12/2026). Les proportions sont toujours gardées : l'image tient
    /// dans la boîte demandée, elle n'est jamais déformée. Un agrandissement ne se fait pas sans qu'on l'ait
    /// demandé : une image agrandie ne gagne aucun détail.</summary>
    public static class ImageSize
    {
        /// <summary>La taille visée, en pixels. « enlarges » : la demande agrandirait l'image.</summary>
        public static void Target(int width, int height, ResizeSpec spec, out int newWidth, out int newHeight, out bool enlarges)
        {
            double scale;
            if (spec.Mode == ResizeSpec.Percent) scale = spec.PercentValue / 100.0;
            else
            {
                var unit = spec.Mode == ResizeSpec.Centimeters ? ResizeSpec.PrintDpi / 2.54 : 1.0;
                var boxWidth = spec.Width * unit;
                var boxHeight = spec.Height * unit;
                var byWidth = boxWidth > 0 ? boxWidth / width : double.PositiveInfinity;
                var byHeight = boxHeight > 0 ? boxHeight / height : double.PositiveInfinity;
                scale = Math.Min(byWidth, byHeight);
                if (double.IsInfinity(scale)) scale = 1;
            }
            if (scale <= 0 || double.IsNaN(scale)) scale = 1;
            enlarges = scale > 1.0005;
            newWidth = Math.Max(1, (int)Math.Round(width * scale));
            newHeight = Math.Max(1, (int)Math.Round(height * scale));
        }

        /// <summary>« 1 200 × 800 px » — et sa taille imprimée à 300 ppp.</summary>
        public static string Label(int width, int height)
        {
            var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            return width + " × " + height + " px (" + (width / ResizeSpec.PrintDpi * 2.54).ToString("0.#", fr) + " × " + (height / ResizeSpec.PrintDpi * 2.54).ToString("0.#", fr) + " cm à 300 ppp)";
        }
    }
}
