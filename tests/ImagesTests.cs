using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Marabook.Model;
using Toolbox.Images;

namespace Toolbox.Tests
{
    /// <summary>« Imagie-noire » (25/12/2026, phase 5) — ce qui se fait sans décoder l'image : effacer les données
    /// cachées (octet pour octet), calculer une taille, écrire un PDF d'images. Le décodage et l'encodage (Skia)
    /// sont essayés à l'écran, dans Marabook (Essais/ParcoursImages.cs).</summary>
    public static class ImagesTests
    {
        /// <summary>Les données compressées d'un JPEG : du premier SOS à la fin.</summary>
        private static byte[] Scan(byte[] jpeg)
        {
            var at = 2;
            while (at + 4 <= jpeg.Length)
            {
                if (jpeg[at + 1] == 0xDA) { var scan = new byte[jpeg.Length - at]; Array.Copy(jpeg, at, scan, 0, scan.Length); return scan; }
                at += 2 + ((jpeg[at + 2] << 8) | jpeg[at + 3]);
            }
            return new byte[0];
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static List<string> PngChunks(byte[] png, out byte[] data)
        {
            var names = new List<string>();
            var pixels = new MemoryStream();
            var at = 8;
            while (at + 12 <= png.Length)
            {
                var length = (png[at] << 24) | (png[at + 1] << 16) | (png[at + 2] << 8) | png[at + 3];
                var type = Encoding.ASCII.GetString(png, at + 4, 4);
                names.Add(type);
                if (type == "IDAT") pixels.Write(png, at + 8, length);
                at += 12 + length;
            }
            data = pixels.ToArray();
            return names;
        }

        public static void Run(Harness t)
        {
            t.Suite("Imagie-noire — données cachées, tailles, images vers PDF");
            var files = Path.Combine(TestFiles.Folder, "images");

            // ---------------------------------------------------------------- JPEG : les 22 photos de téléphone
            int stripped = 0, upright = 0, intact = 0, clean = 0;
            var names = Directory.GetFiles(files, "photo-*.jpg");
            Array.Sort(names, StringComparer.Ordinal);
            foreach (var name in names)
            {
                var bytes = File.ReadAllBytes(name);
                MetaFound found;
                var output = ImageMeta.Strip(bytes, out found);
                if (output == null) continue;
                if (found.Gps && found.Camera != null && found.Date != null && found.Author != null && found.Comments == 1) stripped++;
                var after = ImageMeta.Inspect(output);
                var expected = int.Parse(Path.GetFileNameWithoutExtension(name).Substring("photo-00-orientation-".Length));
                if (after.Orientation == (expected == 1 ? 0 : expected) && found.Orientation == expected) upright++;
                if (Same(Scan(bytes), Scan(output)) && output.Length < bytes.Length) intact++;
                if (!after.Gps && after.Camera == null && after.Date == null && after.Author == null && after.Comments == 0 && Encoding.Latin1.GetString(output).IndexOf("Camille", StringComparison.Ordinal) < 0) clean++;
            }
            t.Equal(22, names.Length, "les 22 photos d'essai sont là");
            t.Equal(22, stripped, "JPEG : position, appareil, date, auteur et commentaire sont trouvés dans chaque photo");
            t.Equal(22, clean, "JPEG : après nettoyage il n'en reste rien — pas même le nom de l'auteur dans les octets");
            t.Equal(22, upright, "JPEG : l'orientation est gardée (seule), la photo ne se couche pas");
            t.Equal(22, intact, "JPEG : les données de l'image sont les mêmes, octet pour octet (aucune recompression)");

            var one = File.ReadAllBytes(names[0]);
            var sentence = ImageMeta.Inspect(one).Sentence;
            t.Check(sentence.StartsWith("position GPS, appareil (Fabrique Telephone d'essai 1), date (2026:07:01 10:00:00), auteur (Camille Essai), 1 commentaire", StringComparison.Ordinal), "la phrase que l'écran affiche : « " + sentence + " »");
            t.Equal("aucune donnée cachée", ImageMeta.Inspect(ImageMeta.Strip(File.ReadAllBytes(Path.Combine(files, "photo-04-orientation-1.jpg")), out _)).Sentence, "une photo nettoyée, droite : « aucune donnée cachée »");
            // Nettoyer deux fois ne change plus rien.
            MetaFound again;
            var once = ImageMeta.Strip(one, out again);
            var twice = ImageMeta.Strip(once, out again);
            t.Check(Same(once, twice) && !again.Any, "nettoyer une image déjà nettoyée : les mêmes octets, rien à retirer");

            // — Le profil de couleur reste (Display P3), sinon les couleurs changeraient.
            var p3 = Path.Combine(files, "display-p3.jpg");
            if (File.Exists(p3))
            {
                MetaFound found;
                var output = ImageMeta.Strip(File.ReadAllBytes(p3), out found);
                t.Check(found.HasProfile && found.Gps && ImageMeta.Inspect(output).HasProfile && Encoding.Latin1.GetString(output).Contains("ICC_PROFILE"), "JPEG au profil Display P3 : le profil de couleur est gardé, la position part");
                t.Equal(6, ImageMeta.Inspect(output).Orientation, "…et son orientation (6) aussi");
            }
            // — Ce qui traîne après la fin de l'image (une vidéo de « photo animée ») part aussi.
            var trailing = new byte[one.Length + 500];
            Array.Copy(one, trailing, one.Length);
            for (var i = one.Length; i < trailing.Length; i++) trailing[i] = (byte)'V';
            MetaFound tail;
            t.Check(Same(ImageMeta.Strip(trailing, out tail), once), "JPEG : des données collées après la fin de l'image sont retirées");
            // — Un nom à accents, espaces et emoji se lit comme les autres.
            t.Check(ImageMeta.Inspect(File.ReadAllBytes(Path.Combine(files, "Été à la mer 🌊 nº 1.jpg"))).Gps, "un nom à accents, espaces et emoji : lu");

            // ---------------------------------------------------------------- PNG
            var png = File.ReadAllBytes(Path.Combine(files, "transparent.png"));
            MetaFound pngFound;
            var pngOut = ImageMeta.Strip(png, out pngFound);
            byte[] before, after2;
            var chunksBefore = PngChunks(png, out before);
            var chunksAfter = PngChunks(pngOut, out after2);
            t.Check(pngFound.Author == "Camille Essai" && pngFound.Software == "Fabrique 1.0" && pngFound.Comments == 1, "PNG : auteur, logiciel et commentaire trouvés (" + pngFound.Sentence + ")");
            t.Check(chunksBefore.Contains("tEXt") && !chunksAfter.Contains("tEXt") && !chunksAfter.Contains("iTXt") && !chunksAfter.Contains("tIME"), "PNG : les blocs de texte et de date sont retirés");
            t.Check(Same(before, after2) && chunksAfter[0] == "IHDR" && chunksAfter[chunksAfter.Count - 1] == "IEND", "PNG : les pixels sont les mêmes, octet pour octet, et le fichier reste bien formé");
            t.Check(!ImageMeta.Inspect(pngOut).Any, "PNG nettoyé : plus rien à retirer");
            t.Check(!ImageMeta.Inspect(File.ReadAllBytes(Path.Combine(files, "opaque.png"))).Any, "un PNG sans données cachées : rien à effacer, et c'est dit");

            // ---------------------------------------------------------------- WebP
            var webp = File.ReadAllBytes(Path.Combine(files, "avec-exif.webp"));
            MetaFound webpFound;
            var webpOut = ImageMeta.Strip(webp, out webpFound);
            t.Check(webpFound.Gps && webpFound.Author == "Camille Essai", "WebP : position et auteur trouvés");
            var webpText = Encoding.Latin1.GetString(webpOut);
            t.Check(!webpText.Contains("EXIF") && !webpText.Contains("Camille") && !ImageMeta.Inspect(webpOut).Any, "WebP : le bloc EXIF est retiré");
            t.Equal(webpOut.Length - 8, webpOut[4] | (webpOut[5] << 8) | (webpOut[6] << 16) | (webpOut[7] << 24), "WebP : la taille inscrite dans l'en-tête est celle du nouveau fichier");

            // ---------------------------------------------------------------- les fichiers qui fâchent
            MetaFound none;
            t.Check(ImageMeta.Strip(File.ReadAllBytes(Path.Combine(files, "abîmée.jpg")), out none) == null, "un JPEG abîmé : refusé (null), sans exception");
            t.Check(ImageMeta.Strip(new byte[0], out none) == null, "un fichier vide : refusé");
            t.Check(ImageMeta.Strip(File.ReadAllBytes(Path.Combine(files, "cmjn.tif")), out none) == null, "un TIFF : pas de ceux qu'on nettoie sans recompresser");
            var cut = new byte[one.Length / 3];
            Array.Copy(one, cut, cut.Length);
            ImageMeta.Strip(cut, out none);
            t.Check(true, "un JPEG tronqué : aucune exception");

            // ---------------------------------------------------------------- tailles
            int w, h; bool enlarges;
            ImageSize.Target(4000, 3000, new ResizeSpec { Mode = ResizeSpec.Pixels, Width = 1600 }, out w, out h, out enlarges);
            t.Check(w == 1600 && h == 1200 && !enlarges, "en pixels, largeur seule : 4000 × 3000 → 1600 × 1200");
            ImageSize.Target(4000, 3000, new ResizeSpec { Mode = ResizeSpec.Pixels, Width = 1600, Height = 600 }, out w, out h, out enlarges);
            t.Check(w == 800 && h == 600, "en pixels, une boîte : l'image y tient, proportions gardées (800 × 600)");
            ImageSize.Target(3000, 4000, new ResizeSpec { Mode = ResizeSpec.Pixels, Height = 1000 }, out w, out h, out enlarges);
            t.Check(w == 750 && h == 1000, "en pixels, hauteur seule : 3000 × 4000 → 750 × 1000");
            ImageSize.Target(4000, 3000, new ResizeSpec { Mode = ResizeSpec.Percent, PercentValue = 25 }, out w, out h, out enlarges);
            t.Check(w == 1000 && h == 750 && !enlarges, "en pourcentage : 25 % → 1000 × 750");
            ImageSize.Target(4000, 3000, new ResizeSpec { Mode = ResizeSpec.Centimeters, Width = 10 }, out w, out h, out enlarges);
            t.Check(w == 1181 && h == 886, "en centimètres : 10 cm à 300 ppp → 1181 px de large");
            ImageSize.Target(640, 480, new ResizeSpec { Mode = ResizeSpec.Pixels, Width = 1600 }, out w, out h, out enlarges);
            t.Check(enlarges && w == 1600, "une demande qui agrandirait l'image est signalée");
            ImageSize.Target(640, 480, new ResizeSpec { Mode = ResizeSpec.Percent, PercentValue = 100 }, out w, out h, out enlarges);
            t.Check(!enlarges && w == 640 && h == 480, "100 % : la même taille, pas un agrandissement");
            ImageSize.Target(3, 2000, new ResizeSpec { Mode = ResizeSpec.Pixels, Height = 100 }, out w, out h, out enlarges);
            t.Check(w == 1 && h == 100, "une image très étroite garde au moins un pixel de large");
            t.Equal("1181 × 886 px (10 × 7,5 cm à 300 ppp)", ImageSize.Label(1181, 886), "la taille dite à l'écran, avec sa mesure imprimée");

            // ---------------------------------------------------------------- images vers PDF
            double pw, ph;
            ImagesPdf.PageSize(ImagesPdf.SizeA4, 480, 640, out pw, out ph);
            t.Check(Math.Abs(pw - 595.276) < 0.01 && Math.Abs(ph - 841.89) < 0.01, "A4 : une image en hauteur → page en portrait");
            ImagesPdf.PageSize(ImagesPdf.SizeA4, 640, 480, out pw, out ph);
            t.Check(Math.Abs(pw - 841.89) < 0.01, "A4 : une image en largeur → page en paysage");
            ImagesPdf.PageSize(ImagesPdf.SizeA5, 480, 640, out pw, out ph);
            t.Check(Math.Abs(pw - 419.528) < 0.01, "A5");
            ImagesPdf.PageSize(ImagesPdf.SizeImage, 600, 300, out pw, out ph);
            t.Check(Math.Abs(pw - 144) < 0.01 && Math.Abs(ph - 72) < 0.01, "à la taille de l'image : 600 × 300 px à 300 ppp → 2 × 1 pouces");

            var stream = new MemoryStream();
            var pdf = new ImagesPdf(stream);
            for (var i = 0; i < 3; i++)
            {
                var jpeg = File.ReadAllBytes(names[i]);
                int width, height;
                ImageHeader.TryReadSize(jpeg, out width, out height);
                ImagesPdf.PageSize(i == 2 ? ImagesPdf.SizeImage : ImagesPdf.SizeA4, width, height, out pw, out ph);
                pdf.Add(new PdfImagePage { Jpeg = jpeg, Width = width, Height = height, PageWidth = pw, PageHeight = ph });
            }
            pdf.Finish();
            var written = stream.ToArray();
            var text = Encoding.Latin1.GetString(written);
            t.Check(text.StartsWith("%PDF-1.4", StringComparison.Ordinal) && text.TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal), "le PDF commence et finit comme un PDF");
            t.Equal(3, pdf.PageCount, "trois images : trois pages");
            t.Check(text.Contains("/Count 3"), "l'arbre des pages en compte trois");
            // La table des objets : chaque adresse tombe bien sur « n 0 obj ».
            var xref = int.Parse(text.Substring(text.LastIndexOf("startxref", StringComparison.Ordinal) + 9).Trim().Split('\n')[0]);
            var lines = text.Substring(xref).Split('\n');
            var count = int.Parse(lines[1].Split(' ')[1]);
            var good = 0;
            for (var i = 1; i < count; i++)
            {
                var offset = int.Parse(lines[2 + i].Substring(0, 10));
                if (text.Substring(offset, 12).StartsWith(i + " 0 obj", StringComparison.Ordinal)) good++;
            }
            t.Equal(count - 1, good, "la table des objets pointe sur chaque objet (" + (count - 1) + ")");
            // Et Marabook lui-même le relit (PdfPig, son lecteur de PDF).
            var reader = Environment.GetEnvironmentVariable("TOOLBOX_PDF_SORTIE");
            if (!string.IsNullOrEmpty(reader)) File.WriteAllBytes(reader, written);
        }
    }
}
