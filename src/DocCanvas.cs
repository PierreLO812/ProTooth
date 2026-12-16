// Établi — AGPL-3.0
// Impression et PDF (spec §8.4) : UNE API de dessin en millimetres
// (Text, Line, Rect, Image, NewPage) avec DEUX rendus : PdfCanvas (PDF
// Helvetica WinAnsi, table de largeurs integree, rectangles, JPEG
// DCTDecode, multi-pages, metadonnees) et GdiCanvas (PrintDocument +
// apercu). Une mise en page = une seule fonction, utilisee par les deux.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using System.Globalization;
using System.IO;
using System.Text;

namespace Etabli
{
    // API unique en millimetres (origine : coin superieur gauche).
    public abstract class DocCanvas : IDisposable
    {
        public const float MmPerPoint = 72f / 25.4f;   // 1 mm en points PDF

        public float WidthMm;
        public float HeightMm;
        public int PageCount = 1;
        protected int _page = 1;

        public abstract void Text(float xMm, float yMm, float wMm, string font,
            float sizePt, bool bold, int align, string text);
        public const int Left = 0, Center = 1, Right = 2;
        public abstract void Line(float x1, float y1, float x2, float y2, float widthPt);
        public abstract void Rect(float xMm, float yMm, float wMm, float hMm, bool fill);
        public abstract void Image(byte[] jpeg, float xMm, float yMm, float wMm, float hMm);
        public abstract void NewPage();
        public abstract byte[] ToBytes();

        public static float LineHeightMm(float sizePt)
        {
            float h = sizePt / MmPerPoint * 1.45f;
            return h < 3.2f ? 3.2f : h;
        }

        public virtual float MeasureTextMm(string text, string font, float sizePt, bool bold)
        {
            return PdfCanvas.TextWidthPt(text ?? "", sizePt, bold) / MmPerPoint;
        }

        public List<string> WrapLines(string text, float wMm, string font, float sizePt, bool bold)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                lines.Add("");
                return lines;
            }
            float maxW = wMm > 2f ? wMm : 2f;
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] paragraphs = normalized.Split('\n');
            foreach (string para in paragraphs)
            {
                if (para.Length == 0)
                {
                    lines.Add("");
                    continue;
                }
                string[] words = para.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length == 0)
                {
                    lines.Add("");
                    continue;
                }
                string current = "";
                foreach (string word in words)
                {
                    string candidate = current.Length == 0 ? word : (current + " " + word);
                    if (MeasureTextMm(candidate, font, sizePt, bold) <= maxW)
                    {
                        current = candidate;
                    }
                    else
                    {
                        if (current.Length > 0)
                        {
                            lines.Add(current);
                            current = "";
                        }
                        if (MeasureTextMm(word, font, sizePt, bold) <= maxW)
                        {
                            current = word;
                        }
                        else
                        {
                            // Mot plus long que la ligne : decoupe au caractere
                            StringBuilder part = new StringBuilder();
                            foreach (char ch in word)
                            {
                                string next = part.ToString() + ch;
                                if (part.Length > 0 && MeasureTextMm(next, font, sizePt, bold) > maxW)
                                {
                                    lines.Add(part.ToString());
                                    part.Length = 0;
                                }
                                part.Append(ch);
                            }
                            current = part.ToString();
                        }
                    }
                }
                if (current.Length > 0) lines.Add(current);
            }
            if (lines.Count == 0) lines.Add("");
            return lines;
        }

        public float TextWrapped(float xMm, float yMm, float wMm, string font, float sizePt, bool bold, string text)
        {
            List<string> lines = WrapLines(text, wMm, font, sizePt, bold);
            float lh = LineHeightMm(sizePt);
            float cy = yMm;
            foreach (string line in lines)
            {
                if (line.Length > 0) Text(xMm, cy, wMm, font, sizePt, bold, Left, line);
                cy += lh;
            }
            return cy - yMm;
        }

        public static string Num(float mm)
        {
            return (mm * MmPerPoint).ToString("0.##", CultureInfo.InvariantCulture);
        }

        public void Dispose() { }
    }

    // ---------------- rendu PDF ----------------
    public class PdfCanvas : DocCanvas
    {
        private List<string> _pagesContent = new List<string>();
        private StringBuilder _cur = new StringBuilder();
        private List<byte[]> _images = new List<byte[]>();   // XObjects
        private string _title = "";
        private string _author = "";

        public PdfCanvas(float widthMm, float heightMm, string title, string author)
        {
            WidthMm = widthMm;
            HeightMm = heightMm;
            _title = title ?? "";
            _author = author ?? "";
            _pagesContent.Add(null);   // marque la premiere page
        }

        // Largeurs AFM Helvetica (32-126) ; etendu WinAnsi : 556 par defaut.
        private static readonly int[] HelveticaWidths = new int[]
        {
            278,278,355,556,556,889,667,191,333,333,389,584,278,333,278,278,
            556,556,556,556,556,556,556,556,556,556,278,278,584,584,584,556,
            1015,667,667,722,722,667,611,778,722,278,500,667,556,833,722,778,
            667,778,722,667,611,722,667,944,667,667,611,278,278,278,469,556,
            333,556,556,500,556,556,278,556,556,222,222,500,222,833,556,556,
            556,556,333,500,278,556,500,722,500,500,500,334,260,334,584
        };
        private static readonly int[] HelveticaBoldWidths = new int[]
        {
            278,333,474,556,556,889,722,238,333,333,389,584,278,333,278,278,
            556,556,556,556,556,556,556,556,556,556,333,333,584,584,584,611,
            975,722,722,722,722,667,611,778,722,278,556,722,611,833,722,778,
            667,778,722,667,611,722,667,944,667,667,611,333,278,333,584,556,
            333,556,611,556,611,556,333,611,611,278,278,556,278,889,611,611,
            611,611,389,556,333,611,556,778,556,556,500,389,280,389,584
        };

        public static float TextWidthPt(string text, float sizePt, bool bold)
        {
            int[] w = bold ? HelveticaBoldWidths : HelveticaWidths;
            float total = 0;
            foreach (char c in text ?? "")
            {
                int code = c <= 126 ? c : WinAnsiByte(c);
                int width = (code >= 32 && code <= 126) ? w[code - 32] : 556;
                total += width * sizePt / 1000f;
            }
            return total;
        }

        // Caractere hors WinAnsi : remplace proprement (spec §8.4).
        public static string Sanitize(string text)
        {
            if (text == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in text)
            {
                int b = WinAnsiByte(c);
                if (b > 0) sb.Append(c);
                else sb.Append('?');
            }
            return sb.ToString();
        }

        // -1 si le caractere n'existe pas en WinAnsi.
        public static int WinAnsiByte(char c)
        {
            if (c >= 32 && c <= 126) return c;
            if (c == '\u00A0') return 32;      // espace insecable
            if (c == '\u20AC') return 128;      // Euro
            if (c >= 0x00A0 && c <= 0x00FF) return c;
            if (c >= 0x0152 && c <= 0x0178) return LatinA(c);
            if (c >= 0x0192 && c <= 0x2122) return LatinExt(c);
            return -1;
        }

        private static int LatinA(char c)
        {
            switch (c)
            {
                case '\u0152': return 140;
                case '\u0153': return 156;
                case '\u0160': return 138;
                case '\u0161': return 154;
                case '\u0178': return 159;
                case '\u017D': return 142;
                case '\u017E': return 158;
                default: return -1;
            }
        }

        private static int LatinExt(char c)
        {
            switch (c)
            {
                case '\u0192': return 131;
                case '\u2018': return 145;
                case '\u2019': return 146;
                case '\u201C': return 147;
                case '\u201D': return 148;
                case '\u2013': return 150;
                case '\u2014': return 151;
                case '\u2026': return 133;
                case '\u2022': return 149;
                case '\u2039': return 139;
                case '\u203A': return 155;
                case '\u02C6': return 136;
                case '\u2030': return 137;
                case '\u2122': return 153;
                default: return -1;
            }
        }

        private static string PdfEscape(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in Sanitize(s))
            {
                if (c == '\\' || c == '(' || c == ')') sb.Append('\\').Append(c);
                else if (c == '\r' || c == '\n') sb.Append(' ');
                else
                {
                    int b = WinAnsiByte(c);
                    if (b >= 128) sb.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0'));
                    else sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public override void Text(float xMm, float yMm, float wMm, string font,
            float sizePt, bool bold, int align, string text)
        {
            string t = text ?? "";
            float widthPt = TextWidthPt(t, sizePt, bold);
            float xPt = xMm * MmPerPoint;
            if (align == Right) xPt = (xMm + wMm) * MmPerPoint - widthPt;
            else if (align == Center) xPt = (xMm + wMm / 2f) * MmPerPoint - widthPt / 2f;
            _cur.Append("BT /F").Append(bold ? 1 : 2).Append(' ')
                .Append(sizePt.ToString("0.##", CultureInfo.InvariantCulture)).Append(" Tf ")
                .Append(xPt.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
                .Append(((HeightMm - yMm) * MmPerPoint).ToString("0.##", CultureInfo.InvariantCulture))
                .Append(" Td (").Append(PdfEscape(t)).Append(") Tj ET\r\n");
        }

        public override void Line(float x1, float y1, float x2, float y2, float widthPt)
        {
            _cur.Append(widthPt.ToString("0.##", CultureInfo.InvariantCulture)).Append(" w ")
                .Append(Num(x1)).Append(' ').Append(Num(HeightMm - y1)).Append(" m ")
                .Append(Num(x2)).Append(' ').Append(Num(HeightMm - y2)).Append(" l S\r\n");
        }

        public override void Rect(float xMm, float yMm, float wMm, float hMm, bool fill)
        {
            _cur.Append(Num(xMm)).Append(' ').Append(Num(HeightMm - yMm - hMm)).Append(' ')
                .Append(Num(wMm)).Append(' ').Append(Num(hMm)).Append(" re ")
                .Append(fill ? "f" : "S").Append("\r\n");
        }

        public override void Image(byte[] jpeg, float xMm, float yMm, float wMm, float hMm)
        {
            if (jpeg == null || jpeg.Length == 0) return;
            int idx = _images.Count;
            _images.Add(jpeg);
            _cur.Append("q ").Append(Num(wMm)).Append(" 0 0 ").Append(Num(hMm)).Append(' ')
                .Append(Num(xMm)).Append(' ').Append(Num(HeightMm - yMm - hMm))
                .Append(" cm /Im").Append(idx).Append(" Do Q\r\n");
        }

        public override void NewPage()
        {
            _pagesContent[_pagesContent.Count - 1] = _cur.ToString();
            _cur = new StringBuilder();
            _pagesContent.Add(null);
            PageCount++;
        }

        public override byte[] ToBytes()
        {
            _pagesContent[_pagesContent.Count - 1] = _cur.ToString();
            // objets : 1 catalogue, 2 pages, 3 F1 (bold), 4 F2, 5 infos,
            // puis par page : page + contenu, puis les XObjects images.
            int pageObjStart = 6;
            int imageObjStart = pageObjStart + _pagesContent.Count * 2;
            List<string> objects = new List<string>();
            objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
            StringBuilder kids = new StringBuilder();
            for (int i = 0; i < _pagesContent.Count; i++)
                kids.Append((pageObjStart + i * 2) + " 0 R ");
            objects.Add("<< /Type /Pages /Kids [" + kids.ToString().Trim() + "] /Count " +
                _pagesContent.Count + " >>");
            objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
            objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
            objects.Add("<< /Title (" + PdfEscape(_title) + ") /Author (" + PdfEscape(_author) +
                ") /Producer (Etabli) >>");
            for (int i = 0; i < _pagesContent.Count; i++)
            {
                int pageId = pageObjStart + i * 2;
                int contentId = pageId + 1;
                string res = "<< /Font << /F1 3 0 R /F2 4 0 R >>";
                if (_images.Count > 0)
                {
                    StringBuilder xo = new StringBuilder(" /XObject << ");
                    for (int k = 0; k < _images.Count; k++)
                        xo.Append("/Im" + k + " " + (imageObjStart + k) + " 0 R ");
                    xo.Append(">>");
                    res += xo.ToString();
                }
                res += " >>";
                objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + Num(WidthMm) + " " +
                    Num(HeightMm) + "] /Resources " + res + " /Contents " + contentId + " 0 R >>");
                string content = _pagesContent[i] ?? "";
                objects.Add("<< /Length " + Encoding.GetEncoding(1252).GetByteCount(content) +
                    " >>\r\nstream\r\n" + content + "\r\nendstream");
            }
            for (int k = 0; k < _images.Count; k++)
            {
                byte[] jpeg = _images[k];
                objects.Add("<< /Type /XObject /Subtype /Image /Width " + JpegWidth(jpeg) +
                    " /Height " + JpegHeight(jpeg) + " /ColorSpace /DeviceRGB /BitsPerComponent 8 " +
                    "/Filter /DCTDecode /Length " + jpeg.Length + " >>\r\nstream\r\n~~BIN" + k +
                    "~~\r\nendstream");
            }
            return Assemble(objects, _images);
        }

        private static byte[] Assemble(List<string> objects, List<byte[]> images)
        {
            MemoryStream ms = new MemoryStream();
            BinaryWriter w = new BinaryWriter(ms);
            w.Write(Encoding.GetEncoding(1252).GetBytes("%PDF-1.4\r\n"));
            List<long> offsets = new List<long>();
            for (int i = 0; i < objects.Count; i++)
            {
                offsets.Add(ms.Position);
                string obj = objects[i];
                w.Write(Encoding.GetEncoding(1252).GetBytes((i + 1) + " 0 obj\r\n"));
                int bin;
                if (obj.Contains("~~BIN"))
                {
                    int a = obj.IndexOf("~~BIN") + 5;
                    int b = obj.IndexOf("~~", a);
                    bin = int.Parse(obj.Substring(a, b - a), CultureInfo.InvariantCulture);
                    string head = obj.Substring(0, obj.IndexOf("~~BIN"));
                    string tail = obj.Substring(b + 2);
                    w.Write(Encoding.GetEncoding(1252).GetBytes(head));
                    w.Write(images[bin]);
                    w.Write(Encoding.GetEncoding(1252).GetBytes(tail));
                }
                else
                {
                    w.Write(Encoding.GetEncoding(1252).GetBytes(obj));
                }
                w.Write(Encoding.GetEncoding(1252).GetBytes("\r\nendobj\r\n"));
            }
            long xrefPos = ms.Position;
            StringBuilder xref = new StringBuilder();
            xref.Append("xref\r\n0 " + (objects.Count + 1) + "\r\n");
            xref.Append("0000000000 65535 f\r\n");
            for (int i = 0; i < objects.Count; i++)
                xref.Append(offsets[i].ToString("0000000000") + " 00000 n\r\n");
            xref.Append("trailer\r\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R >>\r\nstartxref\r\n" +
                xrefPos + "\r\n%%EOF");
            w.Write(Encoding.GetEncoding(1252).GetBytes(xref.ToString()));
            w.Flush();
            return ms.ToArray();
        }

        // Dimensions d'un JPEG (marqueurs SOF0/SOF2).
        internal static int JpegWidth(byte[] j)
        {
            int i = 2;
            while (i + 9 < j.Length)
            {
                if (j[i] != 0xFF) { i++; continue; }
                int marker = j[i + 1];
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                    return (j[i + 7] << 8) | j[i + 8];
                int len = (j[i + 2] << 8) | j[i + 3];
                i += 2 + len;
            }
            return 0;
        }

        internal static int JpegHeight(byte[] j)
        {
            int i = 2;
            while (i + 9 < j.Length)
            {
                if (j[i] != 0xFF) { i++; continue; }
                int marker = j[i + 1];
                if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
                    return (j[i + 5] << 8) | j[i + 6];
                int len = (j[i + 2] << 8) | j[i + 3];
                i += 2 + len;
            }
            return 0;
        }
    }

    // ---------------- rendu GDI (impression + apercu) ----------------
    public class GdiCanvas : DocCanvas
    {
        private PrintDocument _doc;
        private List<Action<Graphics, int>> _ops = new List<Action<Graphics, int>>();
        private List<int> _opPages = new List<int>();
        private int _printPageIndex = 1;

        public GdiCanvas(float widthMm, float heightMm, string docName)
        {
            WidthMm = widthMm;
            HeightMm = heightMm;
            _doc = new PrintDocument();
            _doc.DocumentName = docName ?? AppInfo.ProductName;
            _doc.BeginPrint += delegate { _printPageIndex = 1; };
            _doc.PrintPage += delegate(object s, PrintPageEventArgs e)
            {
                DrawPage(e.Graphics, _printPageIndex);
                _printPageIndex++;
                e.HasMorePages = _printPageIndex <= PageCount;
            };
        }

        public override float MeasureTextMm(string text, string font, float sizePt, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return 0f;
            try
            {
                using (Bitmap bmp = new Bitmap(1, 1))
                using (Graphics g = Graphics.FromImage(bmp))
                using (Font f = new Font(string.IsNullOrEmpty(font) ? "Arial" : font, sizePt,
                    bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point))
                {
                    g.PageUnit = GraphicsUnit.Millimeter;
                    return g.MeasureString(text, f, int.MaxValue, StringFormat.GenericTypographic).Width;
                }
            }
            catch
            {
                return base.MeasureTextMm(text, font, sizePt, bold);
            }
        }

        private void AddOp(Action<Graphics, int> op)
        {
            _ops.Add(op);
            _opPages.Add(PageCount);
        }

        private void DrawPage(Graphics g, int targetPage)
        {
            g.PageUnit = GraphicsUnit.Display;
            for (int i = 0; i < _ops.Count; i++)
            {
                if (_opPages[i] == targetPage) _ops[i](g, targetPage);
            }
        }

        public override void Text(float xMm, float yMm, float wMm, string font,
            float sizePt, bool bold, int align, string text)
        {
            AddOp(delegate(Graphics g, int page)
            {
                using (Font f = new Font("Arial", sizePt * 96f / 72f, bold ? FontStyle.Bold : FontStyle.Regular))
                using (SolidBrush b = new SolidBrush(Color.Black))
                {
                    StringFormat sf = new StringFormat();
                    if (align == Center) sf.Alignment = StringAlignment.Center;
                    else if (align == Right) sf.Alignment = StringAlignment.Far;
                    else sf.Alignment = StringAlignment.Near;
                    g.DrawString(text ?? "", f, b, new RectangleF(
                        Pt(xMm), Pt(yMm) - 2, Pt(wMm), Pt(8)), sf);
                }
            });
        }

        private float Pt(float mm) { return mm * MmPerPoint; }

        public override void Line(float x1, float y1, float x2, float y2, float widthPt)
        {
            AddOp(delegate(Graphics g, int page)
            {
                using (Pen p = new Pen(Color.Black, widthPt))
                    g.DrawLine(p, Pt(x1), Pt(y1), Pt(x2), Pt(y2));
            });
        }

        public override void Rect(float xMm, float yMm, float wMm, float hMm, bool fill)
        {
            AddOp(delegate(Graphics g, int page)
            {
                if (fill)
                {
                    using (SolidBrush b = new SolidBrush(Color.Black))
                        g.FillRectangle(b, Pt(xMm), Pt(yMm), Pt(wMm), Pt(hMm));
                }
                else
                {
                    using (Pen p = new Pen(Color.Black, 0.5f))
                        g.DrawRectangle(p, Pt(xMm), Pt(yMm), Pt(wMm), Pt(hMm));
                }
            });
        }

        public override void Image(byte[] jpeg, float xMm, float yMm, float wMm, float hMm)
        {
            AddOp(delegate(Graphics g, int page)
            {
                using (MemoryStream ms = new MemoryStream(jpeg))
                {
                    Image img = System.Drawing.Image.FromStream(ms);
                    g.DrawImage(img, Pt(xMm), Pt(yMm), Pt(wMm), Pt(hMm));
                    img.Dispose();
                }
            });
        }

        public override void NewPage()
        {
            PageCount++;
        }

        // Dessin complet (utilise par l'apercu avant impression).
        public void DrawPreview(Graphics g)
        {
            DrawPage(g, 1);
        }

        public PrintDocument Document { get { return _doc; } }

        public void Print()
        {
            _doc.Print();
        }

        // Apercu : montre le dialogue standard d'apercu avant impression.
        public void ShowPreview(IWin32Window owner)
        {
            PrintPreviewDialog dlg = new PrintPreviewDialog();
            dlg.Width = 900;
            dlg.Height = 700;
            dlg.Document = _doc;
            dlg.ShowDialog(owner);
        }

        public override byte[] ToBytes()
        {
            // le rendu GDI ne produit pas d'octets : pour un fichier, la
            // mise en page doit etre jouee sur un PdfCanvas
            throw new InvalidOperationException("Utilisez PdfCanvas pour produire un fichier PDF.");
        }
    }
}
