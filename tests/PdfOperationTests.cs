using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Marabook.Model;
using Marabook.Print;
using Toolbox.Tests;
using Marabook.Settings;

namespace Toolbox.Pdf.Tests
{
    /// <summary>C91 — 2.0.0, lot 30 (22/11) : ce que le lot met dans le cœur —
    /// la palette nommée (couleurs d'origine, couleurs personnalisées, reprise
    /// de celles d'un projet), les listes de pages des outils PDF, le
    /// compacteur de PDF (orphelins, doublons, flux compressés) et le verrou
    /// par mot de passe (AES-128, relu par son propre contrôle).</summary>
    public static class PdfOperationTests
    {
        public static void Run(Harness t)
        {
            t.Suite("T2 — PDFaah : listes de pages, compacteur de PDF, verrou par mot de passe (ex-C91 de Marabook, côté PDF)");
            Pages(t);
            Compact(t);
            Unused(t);
            Lock(t);
        }

        // ------------------------------------------------------------ l'accessibilité (22/11)


        // ------------------------------------------------------------ la palette


        // ------------------------------------------------------------ les listes de pages

        private static void Pages(Harness t)
        {
            string problem;
            var pages = PdfPages.Parse("1-3, 7", 10, out problem);
            t.Check(pages != null && problem == null && string.Join(",", pages) == "0,1,2,6", "« 1-3, 7 » : les pages 1, 2, 3 et 7 (comptées à partir de 0)");
            t.Equal("1-3, 5, 9-10", PdfPages.Describe(PdfPages.Parse("5 ; 3-1,9-", 10, out problem)), "ordre libre, « 3-1 » lu comme « 1-3 », « 9- » jusqu'à la dernière ; rendu trié");
            t.Equal("1-2", PdfPages.Describe(PdfPages.Parse("-2", 10, out problem)), "« -2 » part de la première page");
            t.Equal("4", PdfPages.Describe(PdfPages.Parse("4,4, 4–4", 10, out problem)), "les doublons tombent ; le tiret demi-cadratin est accepté");
            t.Check(PdfPages.Parse("1-3, 12", 10, out problem) == null && problem.Contains("10 pages"), "une page hors du PDF : refusé, avec le nombre de pages");
            t.Check(PdfPages.Parse("0", 10, out problem) == null && PdfPages.Parse("deux", 10, out problem) == null && problem.Contains("deux") && PdfPages.Parse("  ", 10, out problem) == null && PdfPages.Parse("1-a", 10, out problem) == null, "zéro, un mot, rien, une suite bancale : refusés");
        }

        // ------------------------------------------------------------ des PDF d'essai

        private static byte[] Pdf(List<byte[]> objects, string trailerExtra)
        {
            var latin = Encoding.GetEncoding(28591);
            var output = new MemoryStream();
            var offsets = new List<long>();
            Action<string> write = delegate(string text) { var bytes = latin.GetBytes(text); output.Write(bytes, 0, bytes.Length); };
            write("%PDF-1.4\n");
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(output.Position);
                write((i + 1) + " 0 obj\n");
                output.Write(objects[i], 0, objects[i].Length);
                write("\nendobj\n");
            }
            var xref = output.Position;
            write("xref\n0 " + (objects.Count + 1) + "\n0000000000 65535 f \n");
            foreach (var offset in offsets) write(offset.ToString("0000000000") + " 00000 n \n");
            write("trailer\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R" + (trailerExtra ?? "") + " >>\nstartxref\n" + xref + "\n%%EOF\n");
            return output.ToArray();
        }

        private static byte[] Stream(string dict, byte[] data)
        {
            var latin = Encoding.GetEncoding(28591);
            var buffer = new MemoryStream();
            var head = latin.GetBytes("<< " + dict + " /Length " + data.Length + " >>\nstream\n");
            buffer.Write(head, 0, head.Length);
            buffer.Write(data, 0, data.Length);
            var tail = latin.GetBytes("\nendstream");
            buffer.Write(tail, 0, tail.Length);
            return buffer.ToArray();
        }

        /// <summary>Trois pages au même contenu (écrit trois fois, sans compression), un titre, et un gros objet que rien ne cite.</summary>
        private static byte[] Sample()
        {
            var latin = Encoding.GetEncoding(28591);
            var content = new StringBuilder();
            for (var i = 0; i < 300; i++) content.Append("0.2 0.3 0.6 rg ").Append(20 + i % 37 * 6).Append(" ").Append(20 + i % 53 * 9).Append(" 14 9 re f\n");
            var bytes = latin.GetBytes(content.ToString());
            var objects = new List<byte[]>();
            objects.Add(latin.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));
            objects.Add(latin.GetBytes("<< /Type /Pages /Count 3 /Kids [3 0 R 5 0 R 7 0 R] >>"));
            for (var i = 0; i < 3; i++)
            {
                objects.Add(latin.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 520] /Resources << >> /Contents " + (4 + 2 * i) + " 0 R >>"));
                objects.Add(Stream("", bytes));
            }
            objects.Add(latin.GetBytes("<< /Title (Le marabout \\(et la mer\\)) /Author <FEFF005200E9006D0069> /Producer /Marabook#20Tests >>"));
            var junk = new byte[20000];
            for (var i = 0; i < junk.Length; i++) junk[i] = (byte)('A' + i % 23);
            objects.Add(Stream("/Marabook /Lest", junk));
            return Pdf(objects, " /Info 9 0 R");
        }

        // ------------------------------------------------------------ le compacteur

        private static void Compact(Harness t)
        {
            var sample = Sample();
            PdfCompactReport report;
            var shrunk = PdfCompact.Shrink(sample, out report);
            t.Check(shrunk != null && report.Problem == null && report.Before == sample.Length && report.After == shrunk.Length, "le compacteur rend le PDF réécrit, et dit les deux poids");
            t.Check(report.Orphans == 1 && report.Duplicates == 2 && report.Deflated == 1, "un objet que rien ne citait écarté, deux contenus identiques ramenés au premier, un flux compressé (" + report.Orphans + ", " + report.Duplicates + ", " + report.Deflated + ")");
            t.Check(shrunk.Length < sample.Length / 5 && report.Percent >= 80, "le PDF d'essai perd plus de 80 % de son poids (" + sample.Length + " → " + shrunk.Length + " octets)");
            var read = PdfLite.Read(shrunk);
            var root = read == null ? null : read.Dict(read.Trailer["Root"]);
            var pagesNode = read == null ? null : read.Dict(read.Get(root, "Pages") == null ? null : root["Pages"]);
            var kids = read == null ? null : read.Get(pagesNode, "Kids") as List<object>;
            t.Check(read != null && kids != null && kids.Count == 3 && read.Objects.Count == 7, "il se relit : un catalogue, trois pages, un seul contenu, sa fiche d'informations — sept objets au lieu de dix");
            var contents = new HashSet<int>();
            byte[] decoded = null;
            if (kids != null)
                foreach (var kid in kids)
                {
                    var page = read.Dict(kid);
                    var reference = page == null ? null : page["Contents"] as PdfRef;
                    if (reference == null) continue;
                    contents.Add(reference.Number);
                    decoded = read.Decode(read.Objects[reference.Number] as PdfStream);
                }
            t.Check(contents.Count == 1 && decoded != null && decoded.Length > 5000 && Encoding.ASCII.GetString(decoded).StartsWith("0.2 0.3 0.6 rg 20 20 14 9 re f"), "les trois pages citent le même contenu, qui se décompresse à l'identique");
            var info = read == null ? null : read.Dict(read.Trailer.ContainsKey("Info") ? read.Trailer["Info"] : null);
            var title = info == null ? null : info["Title"] as PdfText;
            var author = info == null ? null : info["Author"] as PdfText;
            var producer = info == null ? null : info["Producer"] as PdfName;
            t.Check(title != null && Encoding.ASCII.GetString(title.Bytes) == "Le marabout (et la mer)" && author != null && author.Bytes.Length == 10 && author.Bytes[0] == 0xFE && producer != null && producer.Value == "Marabook Tests",
                "les chaînes passent intactes : parenthèses échappées, texte en UTF-16, nom à espace");
            PdfCompactReport again;
            var twice = PdfCompact.Shrink(shrunk, out again);
            t.Check(twice != null && again.Orphans == 0 && again.Duplicates == 0 && again.Deflated == 0 && Math.Abs(twice.Length - shrunk.Length) < 16, "le repasser n'y trouve plus rien à faire");
            t.Check(PdfCompact.Shrink(new byte[] { 1, 2, 3 }, out report) == null && report.Problem != null && PdfCompact.Shrink(Encoding.ASCII.GetBytes("%PDF-1.4\nrien du tout, pas de catalogue\n%%EOF\n"), out report) == null && report.Problem.Contains("catalogue"), "ce qui n'est pas un PDF, ou n'a pas de catalogue, est refusé avec la raison");
        }

        // ------------------------------------------------------------ les images qu'une page ne dessine plus

        /// <summary>Deux pages : la première hérite ses ressources du nœud parent (comme les PDF de
        /// LibreOffice), la seconde a les siennes. Chacune garde, à côté de l'image qu'elle dessine,
        /// une image qu'elle ne dessine plus — ce que PDFium laisse derrière lui en réduisant une image.</summary>
        private static byte[] Leftovers(string firstContent, string formDict)
        {
            var latin = Encoding.GetEncoding(28591);
            var objects = new List<byte[]>();
            objects.Add(latin.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));
            objects.Add(latin.GetBytes("<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /Resources 5 0 R /MediaBox [0 0 200 200] >>"));
            objects.Add(latin.GetBytes("<< /Type /Page /Parent 2 0 R /Contents 6 0 R >>"));
            objects.Add(latin.GetBytes("<< /Type /Page /Parent 2 0 R /Contents 7 0 R /Resources << /XObject << /A 8 0 R /B 9 0 R >> >> >>"));
            objects.Add(latin.GetBytes("<< /XObject << /Im1 8 0 R /Old 9 0 R" + (formDict == null ? "" : " /Fm 10 0 R") + " >> >>"));
            objects.Add(Stream("/Filter /ASCIIHexDecode", latin.GetBytes(Hex(firstContent) + ">")));
            objects.Add(Stream("", latin.GetBytes("q 100 0 0 100 0 0 cm /A Do Q")));
            var kept = new byte[6000];
            var old = new byte[30000];
            for (var i = 0; i < kept.Length; i++) kept[i] = (byte)(i * 7 % 251);
            for (var i = 0; i < old.Length; i++) old[i] = (byte)(i * 13 % 241);
            const string image = "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8 /Filter /DCTDecode";
            objects.Add(Stream(image, kept));
            objects.Add(Stream(image, old));
            if (formDict != null) objects.Add(Stream(formDict, latin.GetBytes("/Old Do")));
            return Pdf(objects, null);
        }

        private static string Hex(string text)
        {
            var builder = new StringBuilder();
            foreach (var c in text) builder.Append(((int)c).ToString("X2"));
            return builder.ToString();
        }

        private static void Unused(Harness t)
        {
            // 24/12 — trouvé par l'essai de « Compresser » sur un vrai PDF de LibreOffice : l'image
            // d'origine restait dans les ressources, et le fichier « allégé » pesait plus que l'original.
            var sample = Leftovers("q 100 0 0 100 0 0 cm /Im1 Do Q", null);
            PdfCompactReport report;
            var shrunk = PdfCompact.Shrink(sample, out report);
            t.Check(shrunk != null && report.Unused == 2 && report.Orphans == 1, "l'image que plus aucune page ne dessine sort des ressources (héritées comme propres) et tombe avec les objets inutiles (" + report.Unused + " entrées, " + report.Orphans + " objet)");
            t.Check(shrunk != null && shrunk.Length < sample.Length - 29000, "le fichier perd le poids de cette image (" + sample.Length + " → " + (shrunk == null ? 0 : shrunk.Length) + " octets)");
            var text = shrunk == null ? "" : Encoding.GetEncoding(28591).GetString(shrunk);
            t.Check(text.Contains("/Im1") && text.Contains("/A ") && !text.Contains("/Old") && !text.Contains("/B "), "les images dessinées gardent leur nom ; les deux autres n'y sont plus");
            var read = shrunk == null ? null : PdfLite.Read(shrunk);
            t.Check(read != null && read.Objects.Count == 8, "il se relit : catalogue, arbre, deux pages, ressources, deux contenus, une image");

            // La prudence : un nom encore écrit dans le contenu reste, même si la page est lue en hexadécimal.
            shrunk = PdfCompact.Shrink(Leftovers("/Im1 Do /Old Do", null), out report);
            t.Check(shrunk != null && report.Unused == 1 && report.Orphans == 0, "une image encore dessinée par une page qui en hérite reste : seule celle de l'autre page sort");
            // Un formulaire sans ressources propres compte sur celles de la page : on ne touche à rien de ce côté.
            shrunk = PdfCompact.Shrink(Leftovers("/Fm Do", "/Type /XObject /Subtype /Form /BBox [0 0 10 10]"), out report);
            var kept = shrunk == null ? "" : Encoding.GetEncoding(28591).GetString(shrunk);
            t.Check(shrunk != null && report.Unused == 1 && kept.Contains("/Old") && kept.Contains("/Im1"), "un formulaire qui emprunte les ressources de sa page : elles restent entières");
            // Un contenu qui ne se décode pas : rien ne sort.
            var odd = Leftovers("/Im1 Do", null);
            var oddText = Encoding.GetEncoding(28591).GetString(odd).Replace("/Filter /ASCIIHexDecode", "/Filter /JBIG2Decode   ");
            shrunk = PdfCompact.Shrink(Encoding.GetEncoding(28591).GetBytes(oddText), out report);
            t.Check(shrunk != null && report.Unused == 1, "un contenu qu'on ne sait pas lire : les ressources dont il dépend ne bougent pas");
        }

        // ------------------------------------------------------------ le verrou

        private static void Lock(Harness t)
        {
            var sample = Sample();
            string problem;
            var locked = PdfLock.Encrypt(sample, "Un mot de passe à moi", out problem);
            t.Check(locked != null && problem == null && PdfLock.IsLocked(locked) && !PdfLock.IsLocked(sample), "la copie verrouillée porte un verrou ; l'original, non");
            t.Check(PdfLock.Opens(locked, "Un mot de passe à moi") && !PdfLock.Opens(locked, "Un mot de passe a moi") && !PdfLock.Opens(locked, "") && !PdfLock.Opens(locked, null) && !PdfLock.Opens(sample, "x"), "elle reconnaît son mot de passe — accents compris —, et lui seul");
            var text = Encoding.GetEncoding(28591).GetString(locked);
            t.Check(text.StartsWith("%PDF-1.6") && text.Contains("/Filter /Standard") && text.Contains("/V 4") && text.Contains("/CFM /AESV2") && text.Contains("/Length 128") && text.Contains("/Encrypt "), "c'est le verrou standard de PDF 1.6 : AES 128 bits (AESV2)");
            t.Check(!text.Contains("marabout") && !text.Contains("0.2 0.3 0.6 rg") && !text.Contains("AAAA") && !text.Contains("BCDEFGHIJ"), "ni les chaînes ni les contenus ne se lisent plus en clair");
            var read = PdfLite.Read(locked);
            t.Check(read != null && read.Objects.Count == 11 && read.Trailer.ContainsKey("ID") && read.Trailer.ContainsKey("Info"), "tous les objets y sont (les dix d'origine et le verrou), avec un identifiant de fichier");
            var other = PdfLock.Encrypt(sample, "Un mot de passe à moi", out problem);
            t.Check(other != null && Convert.ToBase64String(other) != Convert.ToBase64String(locked), "deux copies du même fichier sous le même mot de passe ne sont pas les mêmes octets (sel et vecteurs tirés au hasard)");
            t.Check(PdfLock.Encrypt(locked, "encore", out problem) == null && problem.Contains("déjà verrouillé"), "un PDF déjà verrouillé n'est pas reverrouillé : on renvoie à l'Unlocker");
            t.Check(PdfLock.Encrypt(sample, "", out problem) == null && problem != null && PdfLock.Encrypt(sample, "mot€", out problem) == null && problem.Contains("€") && PdfLock.Encrypt(sample, new string('a', 33), out problem) == null && problem.Contains("32"), "un mot de passe vide, à caractère hors du jeu, ou de plus de 32 caractères est refusé, avec la raison");
            t.Check(PdfLock.Encrypt(new byte[] { 1, 2, 3 }, "x", out problem) == null && problem != null, "ce qui n'est pas un PDF n'est pas verrouillé");
            t.Check(PdfLock.PasswordProblem("Une phrase longue, c'est mieux !") == null, "une phrase de 32 caractères convient");
            // Un PDF verrouillé ne se compacte pas : son contenu est chiffré.
            PdfCompactReport report;
            t.Check(PdfCompact.Shrink(locked, out report) == null && report.Problem.Contains("verrouillé"), "le compacteur refuse un PDF verrouillé, et renvoie à l'Unlocker");
        }
    }
}
