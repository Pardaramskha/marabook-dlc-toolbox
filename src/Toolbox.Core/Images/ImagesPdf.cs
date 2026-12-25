using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Toolbox.Images
{
    /// <summary>Une page du PDF : son image (en JPEG), ses pixels, la taille de la page en points.</summary>
    public sealed class PdfImagePage
    {
        public byte[] Jpeg;
        public int Width, Height;
        public double PageWidth, PageHeight;
    }

    /// <summary>IMAGES VERS PDF (25/12/2026) : une image par page. Un écrivain de PDF réduit à ce seul besoin —
    /// des pages, chacune portant une image JPEG posée entière, centrée, sans la déformer. Le PDF s'écrit page
    /// après page dans le flux : une seule image en mémoire à la fois.</summary>
    public sealed class ImagesPdf : IDisposable
    {
        public const double A4Width = 595.276, A4Height = 841.89, A5Width = 419.528, A5Height = 595.276;
        public const string SizeA4 = "a4", SizeA5 = "a5", SizeImage = "image";

        private readonly Stream _output;
        private readonly List<long> _offsets = new List<long>();
        private readonly List<int> _pages = new List<int>();
        private long _position;

        public ImagesPdf(Stream output)
        {
            _output = output;
            Write("%PDF-1.4\n%\u00E2\u00E3\u00CF\u00D3\n");
            // Les objets 1 (catalogue) et 2 (arbre des pages) s'écrivent à la fin : on réserve leurs numéros.
            _offsets.Add(0);
            _offsets.Add(0);
        }

        public int PageCount { get { return _pages.Count; } }

        /// <summary>La taille de la page pour cette image : A4 ou A5 (tournée en paysage pour une image en
        /// largeur), ou la taille de l'image à 300 ppp.</summary>
        public static void PageSize(string size, int width, int height, out double pageWidth, out double pageHeight)
        {
            if (size == SizeImage) { pageWidth = width * 72.0 / 300.0; pageHeight = height * 72.0 / 300.0; return; }
            var w = size == SizeA5 ? A5Width : A4Width;
            var h = size == SizeA5 ? A5Height : A4Height;
            var landscape = width > height;
            pageWidth = landscape ? h : w;
            pageHeight = landscape ? w : h;
        }

        private void Write(string text)
        {
            var bytes = Encoding.Latin1.GetBytes(text);
            _output.Write(bytes, 0, bytes.Length);
            _position += bytes.Length;
        }

        private int Begin()
        {
            _offsets.Add(_position);
            Write(_offsets.Count + " 0 obj\n");
            return _offsets.Count;
        }

        private static string N(double value) { return value.ToString("0.###", CultureInfo.InvariantCulture); }

        public void Add(PdfImagePage page)
        {
            var image = Begin();
            Write("<< /Type /XObject /Subtype /Image /Width " + page.Width + " /Height " + page.Height + " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + page.Jpeg.Length + " >>\nstream\n");
            _output.Write(page.Jpeg, 0, page.Jpeg.Length);
            _position += page.Jpeg.Length;
            Write("\nendstream\nendobj\n");
            // L'image entière dans la page, centrée, à ses proportions.
            var scale = Math.Min(page.PageWidth / page.Width, page.PageHeight / page.Height);
            var w = page.Width * scale;
            var h = page.Height * scale;
            var content = "q " + N(w) + " 0 0 " + N(h) + " " + N((page.PageWidth - w) / 2) + " " + N((page.PageHeight - h) / 2) + " cm /Im0 Do Q\n";
            var stream = Begin();
            Write("<< /Length " + content.Length + " >>\nstream\n" + content + "endstream\nendobj\n");
            var number = Begin();
            Write("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + N(page.PageWidth) + " " + N(page.PageHeight) + "] /Resources << /XObject << /Im0 " + image + " 0 R >> >> /Contents " + stream + " 0 R >>\nendobj\n");
            _pages.Add(number);
        }

        /// <summary>Termine le fichier : catalogue, arbre des pages, table des objets.</summary>
        public void Finish()
        {
            _offsets[0] = _position;
            Write("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            _offsets[1] = _position;
            var kids = new StringBuilder();
            foreach (var page in _pages) kids.Append(page).Append(" 0 R ");
            Write("2 0 obj\n<< /Type /Pages /Count " + _pages.Count + " /Kids [ " + kids + "] >>\nendobj\n");
            var xref = _position;
            Write("xref\n0 " + (_offsets.Count + 1) + "\n0000000000 65535 f \n");
            foreach (var offset in _offsets) Write(offset.ToString("0000000000", CultureInfo.InvariantCulture) + " 00000 n \n");
            Write("trailer\n<< /Size " + (_offsets.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            _output.Flush();
        }

        public void Dispose() { }
    }
}
