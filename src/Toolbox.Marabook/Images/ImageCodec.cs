using System;
using System.IO;
using Marabook.App;
using SkiaSharp;

namespace Toolbox.Images
{
    /// <summary>Une image lue pour un outil : DROITE (l'orientation EXIF est appliquée) et en sRVB (le profil de
    /// couleur de l'image est converti) — ce qu'on voit est ce qu'on écrira.</summary>
    internal sealed class LoadedImage : IDisposable
    {
        public SKBitmap Bitmap;
        public bool Transparent;
        /// <summary>L'image avait une orientation EXIF autre que « droite » : elle a été redressée.</summary>
        public bool Straightened;
        /// <summary>L'image portait un profil de couleur autre que sRVB : ses couleurs ont été converties.</summary>
        public bool ProfileConverted;
        public string SourceExtension;
        public void Dispose() { if (Bitmap != null) Bitmap.Dispose(); Bitmap = null; }
    }

    /// <summary>LIRE ET ÉCRIRE UNE IMAGE (25/12/2026, « Imagie-noire »). Le décodage est celui de Marabook
    /// (ImageImport.DecodeAny : Skia, le décodeur TIFF du cœur, le décodeur HEIC/AVIF du système, le rendu SVG) ;
    /// SkiaSharp est celui qu'Avalonia a déjà chargé. Ce fichier ajoute les quatre pièges du cahier : l'image
    /// sort DROITE, en sRVB, la transparence vers JPEG devient un fond blanc, et un HEIC sans décodeur donne le
    /// conseil de Marabook au lieu d'un plantage.</summary>
    internal static class ImageCodec
    {
        public static readonly string[] Outputs = { ".jpg", ".png", ".webp" };

        public static string Label(string extension)
        {
            return extension == ".jpg" ? "JPEG" : extension == ".png" ? "PNG" : extension == ".webp" ? "WebP" : extension;
        }

        /// <summary>Lit cette image. Lève BatchRefusal, avec une phrase pour l'auteur, quand elle ne se lit pas.</summary>
        public static LoadedImage Load(string path)
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length == 0) throw new BatchRefusal("le fichier est vide.");
            string advice = null;
            try { advice = ImageImport.UnreadableAdvice(bytes); }
            catch (Exception) { advice = null; } // le conseil est un plus : sans lui, le décodage dira ce qu'il en est
            if (advice != null) throw new BatchRefusal(advice);
            SKBitmap decoded;
            try { decoded = ImageImport.DecodeAny(bytes); }
            catch (Exception error) { throw new BatchRefusal("cette image ne se lit pas (" + error.Message.Trim().TrimEnd('.') + ")."); }
            if (decoded == null || decoded.Width <= 0 || decoded.Height <= 0)
                throw new BatchRefusal("ce fichier n'est pas une image lisible : il est abîmé, ou d'un format que Marabook ne connaît pas.");
            using (decoded)
            {
                var found = ImageMeta.Inspect(bytes);
                var orientation = found.Orientation >= 2 && found.Orientation <= 8 ? found.Orientation : 1;
                var swap = orientation >= 5;
                var width = swap ? decoded.Height : decoded.Width;
                var height = swap ? decoded.Width : decoded.Height;
                var transparent = ImageImport.HasTransparency(decoded);
                var space = decoded.ColorSpace;
                var straight = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, transparent ? SKAlphaType.Premul : SKAlphaType.Opaque, SKColorSpace.CreateSrgb()));
                using (var canvas = new SKCanvas(straight))
                {
                    canvas.Clear(transparent ? SKColors.Transparent : SKColors.White);
                    float w = decoded.Width, h = decoded.Height;
                    // Les huit orientations EXIF : où va le pixel (x, y) de l'image couchée dans l'image droite.
                    switch (orientation)
                    {
                        case 2: canvas.SetMatrix(new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1)); break;
                        case 3: canvas.SetMatrix(new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1)); break;
                        case 4: canvas.SetMatrix(new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1)); break;
                        case 5: canvas.SetMatrix(new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1)); break;
                        case 6: canvas.SetMatrix(new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1)); break;
                        case 7: canvas.SetMatrix(new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1)); break;
                        case 8: canvas.SetMatrix(new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1)); break;
                    }
                    using (var paint = new SKPaint { BlendMode = SKBlendMode.Src })
                        canvas.DrawBitmap(decoded, 0, 0, paint);
                }
                return new LoadedImage
                {
                    Bitmap = straight, Transparent = transparent, Straightened = orientation != 1,
                    ProfileConverted = space != null && !space.IsSrgb,
                    SourceExtension = (Path.GetExtension(path) ?? "").ToLowerInvariant()
                };
            }
        }

        /// <summary>L'image redimensionnée (un nouvel objet), au meilleur filtre.</summary>
        public static SKBitmap Resize(SKBitmap bitmap, int width, int height)
        {
            var info = new SKImageInfo(width, height, bitmap.ColorType, bitmap.AlphaType, bitmap.ColorSpace);
            var resized = bitmap.Resize(info, SKFilterQuality.High);
            if (resized == null) throw new BatchRefusal("l'image n'a pas pu être redimensionnée.");
            return resized;
        }

        /// <summary>Les octets de l'image dans ce format. « flattened » : elle avait de la transparence et le JPEG
        /// n'en porte pas — elle est posée sur un fond blanc.</summary>
        public static byte[] Encode(SKBitmap bitmap, bool transparent, string extension, int quality, out bool flattened)
        {
            flattened = false;
            var source = bitmap;
            SKBitmap white = null;
            try
            {
                if (extension == ".jpg" && transparent)
                {
                    white = new SKBitmap(new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Rgba8888, SKAlphaType.Opaque, bitmap.ColorSpace));
                    using (var canvas = new SKCanvas(white))
                    {
                        canvas.Clear(SKColors.White);
                        canvas.DrawBitmap(bitmap, 0, 0);
                    }
                    source = white;
                    flattened = true;
                }
                var format = extension == ".jpg" ? SKEncodedImageFormat.Jpeg : extension == ".webp" ? SKEncodedImageFormat.Webp : SKEncodedImageFormat.Png;
                using (var image = SKImage.FromBitmap(source))
                using (var data = image.Encode(format, extension == ".png" ? 100 : quality))
                {
                    if (data == null) throw new BatchRefusal("l'image n'a pas pu être écrite en " + Label(extension) + ".");
                    return data.ToArray();
                }
            }
            finally { if (white != null) white.Dispose(); }
        }

        /// <summary>Une vignette PNG (côté le plus long ≤ max), pour l'aperçu.</summary>
        public static byte[] Thumbnail(SKBitmap bitmap, int max)
        {
            var scale = Math.Min(1.0, (double)max / Math.Max(bitmap.Width, bitmap.Height));
            var width = Math.Max(1, (int)Math.Round(bitmap.Width * scale));
            var height = Math.Max(1, (int)Math.Round(bitmap.Height * scale));
            using (var small = scale < 1 ? Resize(bitmap, width, height) : bitmap.Copy())
            using (var image = SKImage.FromBitmap(small))
            using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
                return data == null ? null : data.ToArray();
        }
    }
}
