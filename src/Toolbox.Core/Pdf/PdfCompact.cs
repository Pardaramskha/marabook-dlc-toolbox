using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

using Marabook.Exchange;
using Marabook.Print;

namespace Toolbox.Pdf
{
    /// <summary>Ce que le compacteur a fait d'un PDF.</summary>
    public sealed class PdfCompactReport
    {
        public long Before, After;
        /// <summary>Objets que plus rien ne citait (d'anciennes versions, des restes d'édition).</summary>
        public int Orphans;
        /// <summary>Flux identiques ramenés à un seul (polices ou images répétées).</summary>
        public int Duplicates;
        /// <summary>Flux qui n'étaient pas compressés et le sont.</summary>
        public int Deflated;
        /// <summary>Images et formulaires qu'une page gardait dans ses ressources sans plus les dessiner (24/12).</summary>
        public int Unused;
        public string Problem;

        public long Saved { get { return Math.Max(0, Before - After); } }
        public int Percent { get { return Before <= 0 ? 0 : (int)Math.Round(Saved * 100.0 / Before); } }
    }

    /// <summary>LE COMPACTEUR DE PDF (2.0.0, 22/11/2026, Rémi — l'Atelier,
    /// PDFaah › Compresser). Sans rien changer à ce que le PDF montre, il le
    /// RÉÉCRIT en ne gardant que ce qui sert :
    ///  - les objets que plus rien ne cite tombent (les versions empilées par
    ///    des enregistrements successifs, les restes d'une édition) ;
    ///  - les flux strictement identiques — une police ou une image répétée,
    ///    fréquent après une fusion — ne sont gardés qu'une fois ;
    ///  - les flux laissés sans compression sont compressés (Flate).
    /// Le texte, les polices, les signets, les formulaires restent tels quels :
    /// c'est une compression SANS PERTE. La réduction des images (avec perte)
    /// est l'affaire de PDFium, avant ce passage — qui ramasse alors les
    /// images d'origine devenues orphelines.
    /// Un PDF verrouillé n'est pas lu (son contenu est chiffré) : il passe
    /// d'abord par l'Unlocker.</summary>
    public static class PdfCompact
    {
        public static byte[] Shrink(byte[] pdf, out PdfCompactReport report)
        {
            report = new PdfCompactReport { Before = pdf == null ? 0 : pdf.LongLength };
            var read = PdfLite.Read(pdf);
            if (read == null) { report.Problem = "Ce n'est pas un PDF."; return null; }
            if (read.Trailer.ContainsKey("Encrypt")) { report.Problem = "Ce PDF est verrouillé : faites-en d'abord une copie sans verrou avec l'Unlocker."; return null; }
            if (read.HasObjectStreams && !read.ObjectStreamsRead) { report.Problem = "La structure de ce PDF ne se lit pas entièrement : il n'a pas été réécrit."; return null; }
            object root;
            if (!read.Trailer.TryGetValue("Root", out root) || !(root is PdfRef) || !read.Objects.ContainsKey(((PdfRef)root).Number)) { report.Problem = "Ce PDF n'a pas de catalogue lisible : il n'a pas été réécrit."; return null; }

            // 0. Les ressources qu'une page ne dessine plus (24/12) : elles tombent, donc ce qu'elles citaient aussi.
            report.Unused = DropUnusedXObjects(read);

            // 1. Ce qui est atteint depuis le catalogue et la fiche d'informations.
            var reached = new HashSet<int>();
            var queue = new Stack<object>();
            queue.Push(root);
            object info;
            if (read.Trailer.TryGetValue("Info", out info)) queue.Push(info);
            while (queue.Count > 0)
            {
                var value = queue.Pop();
                var reference = value as PdfRef;
                if (reference != null)
                {
                    object target;
                    if (!reached.Add(reference.Number) || !read.Objects.TryGetValue(reference.Number, out target)) continue;
                    queue.Push(target);
                    continue;
                }
                var stream = value as PdfStream;
                if (stream != null) { queue.Push(stream.Dict); continue; }
                var dict = value as Dictionary<string, object>;
                if (dict != null) { foreach (var pair in dict) if (pair.Value != null) queue.Push(pair.Value); continue; }
                var list = value as List<object>;
                if (list != null) foreach (var item in list) if (item != null) queue.Push(item);
            }

            var numbers = new List<int>();
            var all = 0;
            foreach (var pair in read.Objects)
            {
                if (pair.Key <= 0) continue;
                var stream = pair.Value as PdfStream;
                var type = stream == null ? null : read.Name(stream.Dict, "Type");
                if (type == "ObjStm" || type == "XRef") continue; // la tuyauterie : refaite
                all++;
                if (reached.Contains(pair.Key)) numbers.Add(pair.Key);
            }
            numbers.Sort();
            report.Orphans = all - numbers.Count;

            // 2. Les flux : leurs octets (compressés s'ils ne l'étaient pas), et les doublons.
            var bodies = new Dictionary<int, byte[]>();
            var dicts = new Dictionary<int, Dictionary<string, object>>();
            var alias = new Dictionary<int, int>();
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
            {
                foreach (var number in numbers)
                {
                    var stream = read.Objects[number] as PdfStream;
                    if (stream == null) continue;
                    if (stream.Start < 0 || stream.Length < 0 || stream.Start + stream.Length > pdf.Length) { report.Problem = "Un flux de ce PDF déborde du fichier : il n'a pas été réécrit."; return null; }
                    var raw = new byte[stream.Length];
                    Array.Copy(pdf, stream.Start, raw, 0, stream.Length);
                    var dict = new Dictionary<string, object>(stream.Dict, StringComparer.Ordinal);
                    var packedHere = false;
                    if (!dict.ContainsKey("Filter") && !dict.ContainsKey("F") && raw.Length > 128)
                    {
                        var packed = Deflate(raw);
                        if (packed.Length < raw.Length * 0.95)
                        {
                            raw = packed;
                            dict["Filter"] = new PdfName("FlateDecode");
                            dict.Remove("DecodeParms");
                            report.Deflated++;
                            packedHere = true;
                        }
                    }
                    dict["Length"] = (double)raw.Length;
                    bodies[number] = raw;
                    dicts[number] = dict;
                    // Un flux identique déjà vu (mêmes octets, même dictionnaire) : celui-ci le cite.
                    var head = new MemoryStream();
                    WriteValue(head, dict, null);
                    var signature = Convert.ToBase64String(sha.ComputeHash(head.ToArray())) + ":" + Convert.ToBase64String(sha.ComputeHash(raw)) + ":" + raw.Length.ToString(CultureInfo.InvariantCulture);
                    int first;
                    if (raw.Length >= 256 && seen.TryGetValue(signature, out first)) { alias[number] = first; report.Duplicates++; if (packedHere) report.Deflated--; } // un doublon ne compte pas deux fois
                    else if (raw.Length >= 256) seen[signature] = number;
                }
            }
            if (alias.Count > 0) numbers.RemoveAll(delegate(int number) { return alias.ContainsKey(number); });

            // 3. La réécriture : numéros resserrés, table classique.
            var renumber = new Dictionary<int, int>();
            for (var i = 0; i < numbers.Count; i++) renumber[numbers[i]] = i + 1;
            foreach (var pair in alias)
            {
                int target;
                if (renumber.TryGetValue(pair.Value, out target)) renumber[pair.Key] = target;
            }
            var output = new MemoryStream();
            var offsets = new long[numbers.Count + 1];
            WriteAscii(output, "%PDF-" + (string.CompareOrdinal(read.Version, "1.4") > 0 && read.Version.Length == 3 ? read.Version : "1.4") + "\n%");
            output.Write(new byte[] { 0xE2, 0xE3, 0xCF, 0xD3, 0x0A }, 0, 5);
            for (var i = 0; i < numbers.Count; i++)
            {
                var number = numbers[i];
                offsets[i + 1] = output.Position;
                WriteAscii(output, (i + 1).ToString(CultureInfo.InvariantCulture) + " 0 obj\n");
                byte[] body;
                if (bodies.TryGetValue(number, out body))
                {
                    WriteValue(output, dicts[number], renumber);
                    WriteAscii(output, "\nstream\r\n");
                    output.Write(body, 0, body.Length);
                    WriteAscii(output, "\r\nendstream");
                }
                else WriteValue(output, read.Objects[number], renumber);
                WriteAscii(output, "\nendobj\n");
            }
            var size = numbers.Count + 1;
            var xref = output.Position;
            WriteAscii(output, "xref\n0 " + size.ToString(CultureInfo.InvariantCulture) + "\n0000000000 65535 f \n");
            for (var i = 1; i < size; i++) WriteAscii(output, offsets[i].ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n \n");
            WriteAscii(output, "trailer\n<< /Size " + size.ToString(CultureInfo.InvariantCulture) + " /Root " + renumber[((PdfRef)root).Number].ToString(CultureInfo.InvariantCulture) + " 0 R");
            int infoNumber;
            if (info is PdfRef && renumber.TryGetValue(((PdfRef)info).Number, out infoNumber)) WriteAscii(output, " /Info " + infoNumber.ToString(CultureInfo.InvariantCulture) + " 0 R");
            var ids = read.Trailer.ContainsKey("ID") ? read.Resolve(read.Trailer["ID"]) as List<object> : null;
            if (ids != null && ids.Count == 2 && read.Resolve(ids[0]) is PdfText && read.Resolve(ids[1]) is PdfText)
            {
                WriteAscii(output, " /ID [");
                WriteHex(output, ((PdfText)read.Resolve(ids[0])).Bytes);
                WriteHex(output, ((PdfText)read.Resolve(ids[1])).Bytes);
                WriteAscii(output, "]");
            }
            WriteAscii(output, " >>\nstartxref\n" + xref.ToString(CultureInfo.InvariantCulture) + "\n%%EOF\n");
            var bytes = output.ToArray();
            report.After = bytes.LongLength;
            return bytes;
        }

        // ================================================================ les ressources que plus rien ne dessine

        /// <summary>RETIRE DES RESSOURCES D'UNE PAGE LES IMAGES QU'ELLE NE DESSINE PLUS
        /// (24/12/2026, trouvé par l'essai de « Compresser » sur un vrai PDF de
        /// LibreOffice). Quand PDFium remplace une image par une version réduite,
        /// il pose la nouvelle sous un nouveau nom et laisse l'ancienne dans le
        /// dictionnaire /XObject de la page : plus rien ne la dessine, mais elle
        /// reste citée, donc « atteinte », donc écrite — et le fichier « allégé »
        /// pesait plus lourd que l'original.
        /// PRUDENT À DESSEIN : un nom reste dès qu'il apparaît quelque part dans le
        /// contenu de la page (même dans une chaîne) ; on ne touche à rien si un
        /// contenu ne se décode pas, si les ressources sont citées par autre chose
        /// que l'arbre des pages, ou si un formulaire, une police de type 3, un
        /// motif ou une annotation pourrait compter sur les ressources de la page.
        /// Les ressources héritées (posées sur un nœud de l'arbre, comme le fait
        /// LibreOffice) sont suivies : chaque page compte pour celles dont elle hérite.
        /// Rend le nombre d'entrées retirées.</summary>
        internal static int DropUnusedXObjects(PdfLite read)
        {
            // Les pages et les nœuds de l'arbre des pages : eux seuls ont le droit de citer des ressources.
            var tree = new HashSet<Dictionary<string, object>>();
            var pages = new List<Dictionary<string, object>>();
            foreach (var pair in read.Objects)
            {
                var dict = pair.Value as Dictionary<string, object>;
                var type = dict == null ? null : read.Name(dict, "Type");
                if (type != "Page" && type != "Pages") continue;
                tree.Add(dict);
                if (type == "Page") pages.Add(dict);
            }
            // Les dictionnaires de ressources posés sur l'arbre, et leurs dictionnaires d'images. Celui
            // d'un nœud dont plus aucune page n'hérite n'est dessiné par personne : tout y est de trop.
            var holders = new HashSet<Dictionary<string, object>>();
            var used = new Dictionary<Dictionary<string, object>, HashSet<string>>();
            foreach (var node in tree)
            {
                var resources = read.Get(node, "Resources") as Dictionary<string, object>;
                if (resources == null) continue;
                holders.Add(resources);
                var xobjects = read.Get(resources, "XObject") as Dictionary<string, object>;
                if (xobjects != null && xobjects.Count > 0 && !used.ContainsKey(xobjects)) used[xobjects] = new HashSet<string>(StringComparer.Ordinal);
            }
            if (used.Count == 0) return 0;

            // Chaque page marque, dans les ressources dont elle se sert (les siennes, sinon celles
            // du premier parent qui en a), les noms que son contenu écrit.
            var untouchable = new HashSet<Dictionary<string, object>>();
            foreach (var page in pages)
            {
                Dictionary<string, object> resources = null;
                var node = page;
                for (var depth = 0; depth < 64 && node != null && resources == null; depth++)
                {
                    resources = read.Get(node, "Resources") as Dictionary<string, object>;
                    if (resources == null) node = read.Get(node, "Parent") as Dictionary<string, object>;
                }
                var xobjects = resources == null ? null : read.Get(resources, "XObject") as Dictionary<string, object>;
                if (xobjects == null || !used.ContainsKey(xobjects)) continue;
                var names = ContentNames(read, page);
                if (names == null || !KeepsToItself(read, page, resources, xobjects)) { untouchable.Add(xobjects); continue; }
                used[xobjects].UnionWith(names);
            }

            // Un de ces dictionnaires cité par autre chose que l'arbre des pages (un formulaire qui
            // partage les ressources de sa page, par exemple) : on n'y touche pas.
            var numbers = new Dictionary<int, Dictionary<string, object>>();
            foreach (var pair in read.Objects)
            {
                var dict = pair.Value as Dictionary<string, object>;
                if (dict != null && (holders.Contains(dict) || used.ContainsKey(dict))) numbers[pair.Key] = dict;
            }
            foreach (var pair in read.Objects)
            {
                var owner = pair.Value is PdfStream ? ((PdfStream)pair.Value).Dict : pair.Value;
                var ownerDict = owner as Dictionary<string, object>;
                if (ownerDict != null && tree.Contains(ownerDict)) continue;
                foreach (var cited in References(owner))
                {
                    Dictionary<string, object> target;
                    if (!numbers.TryGetValue(cited, out target)) continue;
                    // Les ressources d'une page citent leur dictionnaire d'images : c'est le chemin attendu.
                    if (used.ContainsKey(target) && ownerDict != null && holders.Contains(ownerDict)) continue;
                    if (used.ContainsKey(target)) untouchable.Add(target);
                    var held = read.Get(target, "XObject") as Dictionary<string, object>;
                    if (held != null) untouchable.Add(held);
                }
            }

            var dropped = 0;
            foreach (var entry in used)
            {
                if (untouchable.Contains(entry.Key)) continue;
                foreach (var name in new List<string>(entry.Key.Keys))
                    if (!entry.Value.Contains(name)) { entry.Key.Remove(name); dropped++; }
            }
            return dropped;
        }

        /// <summary>Les numéros d'objets cités dans cette valeur (sans suivre les références).</summary>
        private static IEnumerable<int> References(object value)
        {
            var stack = new Stack<object>();
            stack.Push(value);
            while (stack.Count > 0)
            {
                var item = stack.Pop();
                var reference = item as PdfRef;
                if (reference != null) { yield return reference.Number; continue; }
                var stream = item as PdfStream;
                if (stream != null) { stack.Push(stream.Dict); continue; }
                var dict = item as Dictionary<string, object>;
                if (dict != null) { foreach (var pair in dict) if (pair.Value != null) stack.Push(pair.Value); continue; }
                var list = item as List<object>;
                if (list != null) foreach (var each in list) if (each != null) stack.Push(each);
            }
        }

        /// <summary>Tous les noms (/Nom) écrits dans le contenu de la page ; null si un contenu ne se décode pas.</summary>
        private static HashSet<string> ContentNames(PdfLite read, Dictionary<string, object> page)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            var contents = read.Get(page, "Contents");
            if (contents == null) return names; // une page sans contenu ne dessine rien
            var streams = new List<object>();
            var many = contents as List<object>;
            if (many != null) foreach (var item in many) streams.Add(read.Resolve(item));
            else streams.Add(contents);
            foreach (var item in streams)
            {
                var stream = item as PdfStream;
                if (stream == null) return null;
                var bytes = read.Decode(stream);
                if (bytes == null) return null;
                for (var i = 0; i < bytes.Length; i++)
                {
                    if (bytes[i] != (byte)'/') continue;
                    var name = new StringBuilder();
                    var k = i + 1;
                    for (; k < bytes.Length; k++)
                    {
                        var c = (char)bytes[k];
                        if (c <= ' ' || c == '/' || c == '(' || c == ')' || c == '<' || c == '>' || c == '[' || c == ']' || c == '{' || c == '}' || c == '%') break;
                        if (c == '#' && k + 2 < bytes.Length && Uri.IsHexDigit((char)bytes[k + 1]) && Uri.IsHexDigit((char)bytes[k + 2]))
                        {
                            name.Append((char)Convert.ToInt32(((char)bytes[k + 1]).ToString() + (char)bytes[k + 2], 16));
                            k += 2;
                        }
                        else name.Append(c);
                    }
                    if (name.Length > 0) names.Add(name.ToString());
                    i = k - 1;
                }
            }
            return names;
        }

        /// <summary>Vrai si rien, sur cette page, ne peut compter sur ses ressources sans le dire :
        /// un formulaire, une police de type 3 ou une apparence d'annotation SANS ressources propres
        /// hérite de celles de la page (une tolérance des vieux PDF).</summary>
        private static bool KeepsToItself(PdfLite read, Dictionary<string, object> page, Dictionary<string, object> resources, Dictionary<string, object> xobjects)
        {
            foreach (var pair in xobjects)
            {
                var stream = read.Resolve(pair.Value) as PdfStream;
                if (stream == null) return false; // une ressource qu'on ne lit pas : prudence
                if (read.Name(stream.Dict, "Subtype") == "Form" && read.Get(stream.Dict, "Resources") == null) return false;
            }
            var fonts = read.Get(resources, "Font") as Dictionary<string, object>;
            if (fonts != null)
                foreach (var pair in fonts)
                {
                    var font = read.Dict(pair.Value);
                    if (font != null && read.Name(font, "Subtype") == "Type3" && read.Get(font, "Resources") == null) return false;
                }
            if (read.Get(resources, "Pattern") != null)
            {
                var patterns = read.Get(resources, "Pattern") as Dictionary<string, object>;
                if (patterns == null) return false;
                foreach (var pair in patterns)
                {
                    var pattern = read.Resolve(pair.Value) as PdfStream;
                    if (pattern != null && read.Get(pattern.Dict, "Resources") == null) return false;
                }
            }
            var annotations = read.Get(page, "Annots") as List<object>;
            if (annotations != null)
                foreach (var item in annotations)
                {
                    var annotation = read.Dict(item);
                    var looks = annotation == null ? null : read.Get(annotation, "AP") as Dictionary<string, object>;
                    if (looks == null) continue;
                    foreach (var look in looks)
                    {
                        var resolved = read.Resolve(look.Value);
                        var one = resolved as PdfStream;
                        if (one != null) { if (read.Get(one.Dict, "Resources") == null) return false; continue; }
                        var states = resolved as Dictionary<string, object>;
                        if (states == null) continue;
                        foreach (var state in states)
                        {
                            var appearance = read.Resolve(state.Value) as PdfStream;
                            if (appearance != null && read.Get(appearance.Dict, "Resources") == null) return false;
                        }
                    }
                }
            return true;
        }

        private static byte[] Deflate(byte[] raw)
        {
            using (var buffer = new MemoryStream())
            {
                using (var zlib = new ZLibStream(buffer, CompressionLevel.SmallestSize, true)) zlib.Write(raw, 0, raw.Length);
                return buffer.ToArray();
            }
        }

        // ------------------------------------------------------------ écriture des objets (en clair)

        private static void WriteAscii(Stream output, string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            output.Write(bytes, 0, bytes.Length);
        }

        private static void WriteHex(Stream output, byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2 + 2);
            sb.Append('<');
            foreach (var b in bytes) sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
            sb.Append('>');
            WriteAscii(output, sb.ToString());
        }

        /// <summary>Une chaîne : entre parenthèses si elle est lisible, sinon en hexadécimal — au plus court.</summary>
        private static void WriteText(Stream output, byte[] bytes)
        {
            var plain = true;
            foreach (var b in bytes) if (b < 32 || b > 126) { plain = false; break; }
            if (!plain) { WriteHex(output, bytes); return; }
            var sb = new StringBuilder(bytes.Length + 2);
            sb.Append('(');
            foreach (var b in bytes)
            {
                var c = (char)b;
                if (c == '(' || c == ')' || c == '\\') sb.Append('\\');
                sb.Append(c);
            }
            sb.Append(')');
            WriteAscii(output, sb.ToString());
        }

        internal static string NameText(string name)
        {
            var sb = new StringBuilder("/");
            foreach (var c in name)
            {
                if (c < 33 || c > 126 || c == '#' || c == '(' || c == ')' || c == '<' || c == '>' || c == '[' || c == ']' || c == '{' || c == '}' || c == '/' || c == '%')
                    sb.Append('#').Append(((int)c & 0xFF).ToString("X2", CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        internal static string NumberText(double value)
        {
            if (value == Math.Floor(value) && Math.Abs(value) < 1e15) return ((long)value).ToString(CultureInfo.InvariantCulture);
            return value.ToString("0.########", CultureInfo.InvariantCulture);
        }

        /// <summary>renumber : les nouveaux numéros (null = ceux d'origine). Une référence vers un objet
        /// qui n'existe plus devient « null », comme le veut la norme.</summary>
        private static void WriteValue(Stream output, object value, Dictionary<int, int> renumber)
        {
            if (value == null) { WriteAscii(output, "null"); return; }
            if (value is bool) { WriteAscii(output, (bool)value ? "true" : "false"); return; }
            if (value is double) { WriteAscii(output, NumberText((double)value)); return; }
            var name = value as PdfName;
            if (name != null) { WriteAscii(output, NameText(name.Value)); return; }
            var reference = value as PdfRef;
            if (reference != null)
            {
                var number = reference.Number;
                if (renumber != null && !renumber.TryGetValue(reference.Number, out number)) { WriteAscii(output, "null"); return; }
                WriteAscii(output, number.ToString(CultureInfo.InvariantCulture) + " 0 R");
                return;
            }
            var text = value as PdfText;
            if (text != null) { WriteText(output, text.Bytes); return; }
            var list = value as List<object>;
            if (list != null)
            {
                WriteAscii(output, "[");
                for (var i = 0; i < list.Count; i++)
                {
                    if (i > 0) WriteAscii(output, " ");
                    WriteValue(output, list[i], renumber);
                }
                WriteAscii(output, "]");
                return;
            }
            var dict = value as Dictionary<string, object>;
            if (dict != null)
            {
                WriteAscii(output, "<<");
                foreach (var pair in dict)
                {
                    WriteAscii(output, " " + NameText(pair.Key) + " ");
                    WriteValue(output, pair.Value, renumber);
                }
                WriteAscii(output, " >>");
                return;
            }
            WriteAscii(output, "null"); // un mot égaré : rien à en tirer
        }
    }
}
