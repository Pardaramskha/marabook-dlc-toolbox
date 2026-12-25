using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Toolbox.Images
{
    /// <summary>Ce qu'une image raconte sans qu'on le voie : où, avec quoi, quand, par qui.</summary>
    public sealed class MetaFound
    {
        public bool Gps;
        public string Camera, Date, Author, Software;
        public int Comments;
        /// <summary>L'orientation EXIF (1 à 8) ; 1 = droite, 0 = non dite.</summary>
        public int Orientation;
        public bool HasProfile;
        /// <summary>Blocs retirés, et leur poids.</summary>
        public int Blocks;
        public long Bytes;

        public bool Any { get { return Gps || Camera != null || Date != null || Author != null || Software != null || Comments > 0 || Blocks > 0; } }

        /// <summary>« position GPS, appareil (Apple iPhone 12), date, auteur » — ou « aucune donnée cachée ».</summary>
        public string Sentence
        {
            get
            {
                var parts = new List<string>();
                if (Gps) parts.Add("position GPS");
                if (Camera != null) parts.Add("appareil (" + Camera + ")");
                if (Date != null) parts.Add("date (" + Date + ")");
                if (Author != null) parts.Add("auteur (" + Author + ")");
                if (Software != null) parts.Add("logiciel (" + Software + ")");
                if (Comments > 0) parts.Add(Comments > 1 ? Comments + " commentaires" : "1 commentaire");
                if (parts.Count == 0) return Blocks > 0 ? "des blocs de données annexes" : "aucune donnée cachée";
                return string.Join(", ", parts.ToArray());
            }
        }
    }

    /// <summary>EFFACER LES DONNÉES CACHÉES D'UNE IMAGE (25/12/2026, « Imagie-noire »). Les blocs de métadonnées
    /// sont RETIRÉS DU FICHIER, octet pour octet : l'image elle-même n'est ni décodée ni recompressée, elle
    /// reste exactement la même. Deux choses sont gardées exprès : le profil de couleur (sans lui les couleurs
    /// changent) et l'ORIENTATION (sans elle une photo de téléphone se couche) — celle-ci est réécrite seule,
    /// dans un bloc EXIF réduit à ce seul renseignement. Formats : JPEG, PNG, WebP.</summary>
    public static class ImageMeta
    {
        public static readonly string[] Strippable = { ".jpg", ".jpeg", ".png", ".webp" };

        public static bool IsJpeg(byte[] b) { return b != null && b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8; }
        public static bool IsPng(byte[] b) { return b != null && b.Length > 8 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G'; }
        public static bool IsWebp(byte[] b) { return b != null && b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P'; }

        /// <summary>Ce que l'image porte, sans rien changer.</summary>
        public static MetaFound Inspect(byte[] bytes)
        {
            MetaFound found;
            Strip(bytes, out found);
            return found;
        }

        /// <summary>Les octets de l'image sans ses données cachées, et ce qui a été trouvé. Null : ce format n'est
        /// pas de ceux qu'on sait nettoyer sans recompresser, ou le fichier est abîmé.</summary>
        public static byte[] Strip(byte[] bytes, out MetaFound found)
        {
            found = new MetaFound();
            try
            {
                if (IsJpeg(bytes)) return StripJpeg(bytes, found);
                if (IsPng(bytes)) return StripPng(bytes, found);
                if (IsWebp(bytes)) return StripWebp(bytes, found);
            }
            catch (IndexOutOfRangeException) { }
            catch (ArgumentException) { }
            catch (EndOfStreamException) { }
            return null;
        }

        // ================================================================ EXIF

        /// <summary>Lit un bloc TIFF/EXIF (à partir de l'en-tête « II » ou « MM ») : appareil, date, auteur, GPS, orientation.</summary>
        internal static void ReadExif(byte[] b, int start, int length, MetaFound found)
        {
            if (length < 8 || start + length > b.Length) return;
            var little = b[start] == 'I' && b[start + 1] == 'I';
            if (!little && !(b[start] == 'M' && b[start + 1] == 'M')) return;
            Func<int, int> u16 = delegate(int at) { return little ? b[start + at] | (b[start + at + 1] << 8) : (b[start + at] << 8) | b[start + at + 1]; };
            Func<int, long> u32 = delegate(int at)
            {
                return little ? (uint)(b[start + at] | (b[start + at + 1] << 8) | (b[start + at + 2] << 16) | (b[start + at + 3] << 24))
                              : (uint)((b[start + at] << 24) | (b[start + at + 1] << 16) | (b[start + at + 2] << 8) | b[start + at + 3]);
            };
            Func<int, string> ascii = delegate(int entry)
            {
                var count = (int)u32(entry + 4);
                var at = count <= 4 ? entry + 8 : (int)u32(entry + 8);
                if (count <= 0 || at < 0 || at + count > length) return null;
                // L'EXIF dit « ASCII » ; les appareils y écrivent de l'UTF-8 ou du Latin-1 : on prend l'UTF-8 s'il est valide.
                string text;
                try { text = new UTF8Encoding(false, true).GetString(b, start + at, count); }
                catch (ArgumentException) { text = Encoding.Latin1.GetString(b, start + at, count); }
                text = text.TrimEnd('\0', ' ').Trim();
                return text.Length == 0 ? null : text;
            };
            var ifd = (int)u32(4);
            if (ifd < 8 || ifd + 2 > length) return;
            var entries = u16(ifd);
            string make = null, model = null;
            int exifIfd = 0, gpsIfd = 0;
            for (var i = 0; i < entries; i++)
            {
                var entry = ifd + 2 + i * 12;
                if (entry + 12 > length) break;
                switch (u16(entry))
                {
                    case 0x010F: make = ascii(entry); break;
                    case 0x0110: model = ascii(entry); break;
                    case 0x0112: found.Orientation = u16(entry + 8); break;
                    case 0x0131: found.Software = ascii(entry); break;
                    case 0x0132: if (found.Date == null) found.Date = ascii(entry); break;
                    case 0x013B: found.Author = ascii(entry); break;
                    case 0x8298: if (found.Author == null) found.Author = ascii(entry); break;
                    case 0x8769: exifIfd = (int)u32(entry + 8); break;
                    case 0x8825: gpsIfd = (int)u32(entry + 8); break;
                }
            }
            if (make != null || model != null)
                found.Camera = make != null && model != null && !model.StartsWith(make, StringComparison.OrdinalIgnoreCase) ? make + " " + model : model ?? make;
            if (exifIfd >= 8 && exifIfd + 2 <= length)
            {
                var count = u16(exifIfd);
                for (var i = 0; i < count; i++)
                {
                    var entry = exifIfd + 2 + i * 12;
                    if (entry + 12 > length) break;
                    if (u16(entry) == 0x9003) { var taken = ascii(entry); if (taken != null) found.Date = taken; }
                }
            }
            if (gpsIfd >= 8 && gpsIfd + 2 <= length)
            {
                // Le bloc GPS existe parfois vide (sa seule version) : une position, c'est une latitude ou une longitude.
                var count = u16(gpsIfd);
                for (var i = 0; i < count; i++)
                {
                    var entry = gpsIfd + 2 + i * 12;
                    if (entry + 12 > length) break;
                    var tag = u16(entry);
                    if (tag == 2 || tag == 4) found.Gps = true;
                }
            }
        }

        /// <summary>Ce bloc EXIF est-il déjà celui que nous écrivons (la seule orientation) ? Il reste alors tel
        /// quel : nettoyer une image déjà nettoyée ne change rien, et n'annonce rien à retirer.</summary>
        internal static bool IsMinimal(byte[] b, int start, int length, int orientation)
        {
            if (orientation < 2 || orientation > 8) return false;
            var minimal = OrientationTiff(orientation);
            if (length != minimal.Length) return false;
            for (var i = 0; i < length; i++) if (b[start + i] != minimal[i]) return false;
            return true;
        }

        /// <summary>Un bloc TIFF réduit à la seule orientation : ce qu'il faut pour qu'une photo reste droite.</summary>
        internal static byte[] OrientationTiff(int orientation)
        {
            return new byte[]
            {
                (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0,          // en-tête, IFD à l'octet 8
                1, 0,                                             // une entrée
                0x12, 0x01, 3, 0, 1, 0, 0, 0, (byte)orientation, 0, 0, 0, // 0x0112 Orientation, SHORT, 1 valeur
                0, 0, 0, 0                                        // pas d'autre IFD
            };
        }

        // ================================================================ JPEG

        private static byte[] StripJpeg(byte[] b, MetaFound found)
        {
            var output = new MemoryStream(b.Length);
            output.WriteByte(0xFF); output.WriteByte(0xD8);
            var kept = new List<KeyValuePair<int, int>>(); // segments gardés (début, longueur), dans l'ordre
            var at = 2;
            var sos = -1;
            var minimal = false; // le bloc d'orientation est déjà le nôtre : il reste où il est
            while (at + 4 <= b.Length)
            {
                if (b[at] != 0xFF) return null;
                var marker = b[at + 1];
                if (marker == 0xFF) { at++; continue; } // remplissage
                if (marker == 0xDA) { sos = at; break; }
                var length = (b[at + 2] << 8) | b[at + 3];
                if (length < 2 || at + 2 + length > b.Length) return null;
                var data = at + 4;
                var size = length - 2;
                var drop = false;
                if (marker == 0xE1)
                {
                    drop = true;
                    if (size > 6 && b[data] == 'E' && b[data + 1] == 'x' && b[data + 2] == 'i' && b[data + 3] == 'f')
                    {
                        ReadExif(b, data + 6, size - 6, found);
                        if (IsMinimal(b, data + 6, size - 6, found.Orientation)) { drop = false; minimal = true; }
                    }
                }
                else if (marker == 0xFE) { drop = true; found.Comments++; }
                else if (marker == 0xE2) drop = !(size > 12 && Encoding.ASCII.GetString(b, data, 11) == "ICC_PROFILE"); // seul le profil de couleur reste
                else if (marker == 0xE0 || marker == 0xEE) drop = false; // JFIF ; Adobe (le sens des couleurs d'un JPEG CMJN)
                else if (marker >= 0xE3 && marker <= 0xEF) drop = true;  // IPTC/Photoshop (APP13), notes de fabricants…
                if (marker == 0xE2 && !drop) found.HasProfile = true;
                if (drop) { found.Blocks++; found.Bytes += length + 2; }
                else kept.Add(new KeyValuePair<int, int>(at, length + 2));
                at += 2 + length;
            }
            if (sos < 0) return null;
            // L'orientation, seule, juste après l'en-tête JFIF (ou en tête) : la photo reste droite.
            var orientation = !minimal && found.Orientation > 1 && found.Orientation <= 8 ? OrientationApp1(found.Orientation) : null;
            var placed = orientation == null;
            foreach (var segment in kept)
            {
                if (!placed && b[segment.Key + 1] != 0xE0) { output.Write(orientation, 0, orientation.Length); placed = true; }
                output.Write(b, segment.Key, segment.Value);
            }
            if (!placed) output.Write(orientation, 0, orientation.Length);
            // Les données de l'image, intactes, jusqu'à la fin de l'image (EOI) : ce qui traîne APRÈS (une vidéo
            // de « photo animée », une seconde image) n'est pas l'image, et part.
            var end = JpegEnd(b, sos);
            output.Write(b, sos, end - sos);
            if (end < b.Length) { found.Blocks++; found.Bytes += b.Length - end; }
            return output.ToArray();
        }

        private static byte[] OrientationApp1(int orientation)
        {
            var tiff = OrientationTiff(orientation);
            var length = 2 + 6 + tiff.Length;
            var block = new byte[2 + length];
            block[0] = 0xFF; block[1] = 0xE1; block[2] = (byte)(length >> 8); block[3] = (byte)length;
            block[4] = (byte)'E'; block[5] = (byte)'x'; block[6] = (byte)'i'; block[7] = (byte)'f';
            Array.Copy(tiff, 0, block, 10, tiff.Length);
            return block;
        }

        /// <summary>La fin de l'image (juste après EOI), en suivant les données compressées depuis le premier SOS.</summary>
        private static int JpegEnd(byte[] b, int sos)
        {
            var at = sos;
            while (at + 4 <= b.Length)
            {
                // Un segment à longueur (SOS, DHT, DQT, DRI…) : on saute son en-tête.
                if (b[at] != 0xFF) return b.Length;
                var marker = b[at + 1];
                if (marker == 0xD9) return at + 2;
                var length = (b[at + 2] << 8) | b[at + 3];
                at += 2 + length;
                if (marker != 0xDA) continue;
                // Après SOS : les données compressées, jusqu'au prochain vrai marqueur.
                while (at + 1 < b.Length)
                {
                    if (b[at] != 0xFF) { at++; continue; }
                    var next = b[at + 1];
                    if (next == 0x00 || (next >= 0xD0 && next <= 0xD7) || next == 0xFF) { at += next == 0xFF ? 1 : 2; continue; }
                    break;
                }
            }
            return b.Length;
        }

        // ================================================================ PNG

        private static readonly uint[] CrcTable = MakeCrcTable();

        private static uint[] MakeCrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                var c = n;
                for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                table[n] = c;
            }
            return table;
        }

        private static uint Crc(byte[] data, int start, int length, uint crc = 0xFFFFFFFFu)
        {
            for (var i = 0; i < length; i++) crc = CrcTable[(crc ^ data[start + i]) & 0xFF] ^ (crc >> 8);
            return crc;
        }

        private static byte[] StripPng(byte[] b, MetaFound found)
        {
            var output = new MemoryStream(b.Length);
            output.Write(b, 0, 8);
            var at = 8;
            byte[] orientation = null;
            var wroteHeader = false;
            while (at + 12 <= b.Length)
            {
                var length = (b[at] << 24) | (b[at + 1] << 16) | (b[at + 2] << 8) | b[at + 3];
                if (length < 0 || at + 12 + length > b.Length) return null;
                var type = Encoding.ASCII.GetString(b, at + 4, 4);
                var data = at + 8;
                var drop = false;
                if (type == "tEXt" || type == "zTXt" || type == "iTXt")
                {
                    drop = true;
                    var end = Array.IndexOf(b, (byte)0, data, Math.Min(length, 80));
                    var key = end > data ? Encoding.Latin1.GetString(b, data, end - data) : "";
                    var value = type == "tEXt" && end > 0 ? Encoding.Latin1.GetString(b, end + 1, Math.Max(0, length - (end - data) - 1)).Trim() : null;
                    if (value != null && value.Length > 60) value = value.Substring(0, 60) + "…";
                    if (key == "Author" || key == "Artist" || key == "Copyright") found.Author = found.Author ?? value ?? key;
                    else if (key == "Software") found.Software = found.Software ?? value ?? key;
                    else if (key == "Creation Time" || key == "date:create") found.Date = found.Date ?? value ?? key;
                    else found.Comments++;
                }
                else if (type == "tIME") { drop = true; if (found.Date == null && length == 7) found.Date = ((b[data] << 8) | b[data + 1]) + "-" + b[data + 2].ToString("00") + "-" + b[data + 3].ToString("00"); }
                else if (type == "eXIf")
                {
                    drop = true;
                    ReadExif(b, data, length, found);
                    if (IsMinimal(b, data, length, found.Orientation)) drop = false;
                    else if (found.Orientation > 1 && found.Orientation <= 8) orientation = OrientationTiff(found.Orientation);
                }
                else if (type == "iCCP") found.HasProfile = true;
                if (drop) { found.Blocks++; found.Bytes += 12 + length; }
                else
                {
                    // Le bloc d'orientation doit précéder les données de l'image : on le pose avant le premier IDAT.
                    if (type == "IDAT" && orientation != null && !wroteHeader) { WritePngChunk(output, "eXIf", orientation); wroteHeader = true; }
                    output.Write(b, at, 12 + length);
                }
                at += 12 + length;
                if (type == "IEND") break;
            }
            return output.ToArray();
        }

        private static void WritePngChunk(Stream output, string type, byte[] data)
        {
            var head = new byte[8];
            head[0] = (byte)(data.Length >> 24); head[1] = (byte)(data.Length >> 16); head[2] = (byte)(data.Length >> 8); head[3] = (byte)data.Length;
            Encoding.ASCII.GetBytes(type, 0, 4, head, 4);
            output.Write(head, 0, 8);
            output.Write(data, 0, data.Length);
            var crc = Crc(head, 4, 4);
            crc = Crc(data, 0, data.Length, crc) ^ 0xFFFFFFFFu;
            output.Write(new[] { (byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc }, 0, 4);
        }

        // ================================================================ WebP

        private static byte[] StripWebp(byte[] b, MetaFound found)
        {
            var output = new MemoryStream(b.Length);
            output.Write(b, 0, 12);
            var at = 12;
            var vp8x = -1; // où tombe l'octet des drapeaux de VP8X dans la sortie
            byte[] orientation = null;
            var keptExif = false;
            while (at + 8 <= b.Length)
            {
                var type = Encoding.ASCII.GetString(b, at, 4);
                var size = b[at + 4] | (b[at + 5] << 8) | (b[at + 6] << 16) | (b[at + 7] << 24);
                var padded = size + (size & 1);
                if (size < 0 || at + 8 + size > b.Length) return null;
                var data = at + 8;
                if (type == "EXIF")
                {
                    var start = data;
                    var length = size;
                    if (length > 6 && b[start] == 'E' && b[start + 1] == 'x') { start += 6; length -= 6; }
                    ReadExif(b, start, length, found);
                    if (IsMinimal(b, start, length, found.Orientation)) { keptExif = true; output.Write(b, at, Math.Min(8 + padded, b.Length - at)); }
                    else
                    {
                        if (found.Orientation > 1 && found.Orientation <= 8) orientation = OrientationTiff(found.Orientation);
                        found.Blocks++; found.Bytes += 8 + padded;
                    }
                }
                else if (type == "XMP ") { found.Blocks++; found.Bytes += 8 + padded; }
                else
                {
                    if (type == "VP8X") vp8x = (int)output.Position + 8;
                    if (type == "ICCP") found.HasProfile = true;
                    output.Write(b, at, Math.Min(8 + padded, b.Length - at));
                }
                at += 8 + padded;
            }
            if (orientation != null && vp8x >= 0)
            {
                var head = new byte[8];
                Encoding.ASCII.GetBytes("EXIF", 0, 4, head, 0);
                head[4] = (byte)orientation.Length; head[5] = (byte)(orientation.Length >> 8);
                output.Write(head, 0, 8);
                output.Write(orientation, 0, orientation.Length);
                if ((orientation.Length & 1) == 1) output.WriteByte(0);
            }
            var result = output.ToArray();
            if (vp8x >= 0) result[vp8x] = (byte)((result[vp8x] & ~0x0C) | (orientation != null || keptExif ? 0x08 : 0)); // drapeaux EXIF (0x08) et XMP (0x04)
            var riff = result.Length - 8;
            result[4] = (byte)riff; result[5] = (byte)(riff >> 8); result[6] = (byte)(riff >> 16); result[7] = (byte)(riff >> 24);
            return result;
        }
    }
}
