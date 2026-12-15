// Établi — AGPL-3.0 (adapté de ToothVibe 1.1.2, AGPL-3.0)
// Outils d export : archive ZIP autonome (entrees stockees + CRC32) et
// generateur PDF minimal (WinAnsi). Aucune dependance externe : tout tient
// dans le framework .NET.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Etabli
{
    // ------------------------------------------------------------------
    // Ecriture ZIP : entrees stockees (non compressees) avec CRC32,
    // repertoire central et fin d'archive. Lisible par l'Explorateur
    // Windows, 7-Zip, et System.IO.Compression.
    // ------------------------------------------------------------------
    public class ZipWriter : IDisposable
    {
        private Stream _s;
        private BinaryWriter _w;
        private List<CentralEntry> _entries = new List<CentralEntry>();
        private bool _closed;

        private class CentralEntry
        {
            public string Name;
            public uint Crc;
            public long Size;
            public long Offset;
            public ushort Time;
            public ushort Date;
        }

        public ZipWriter(string path)
        {
            _s = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            _w = new BinaryWriter(_s);
        }

        public void Add(string name, byte[] data)
        {
            if (_closed) throw new InvalidOperationException("Archive fermee.");
            if (data == null) data = new byte[0];
            DateTime now = DateTime.Now;
            ushort dosTime = (ushort)((now.Hour << 11) | (now.Minute << 5) | (now.Second / 2));
            ushort dosDate = (ushort)(((now.Year - 1980) << 9) | (now.Month << 5) | now.Day);
            uint crc = Crc32(data);
            long offset = _s.Position;

            byte[] nameBytes = Encoding.UTF8.GetBytes(name.Replace('\\', '/'));
            _w.Write(0x04034b50u);
            _w.Write((ushort)20);          // version
            _w.Write((ushort)0);           // flags
            _w.Write((ushort)0);           // method stored
            _w.Write(dosTime);
            _w.Write(dosDate);
            _w.Write(crc);
            _w.Write((uint)data.Length);
            _w.Write((uint)data.Length);
            _w.Write((ushort)nameBytes.Length);
            _w.Write((ushort)0);           // extra
            _w.Write(nameBytes);
            if (data.Length > 0) _w.Write(data);

            CentralEntry e = new CentralEntry();
            e.Name = name.Replace('\\', '/');
            e.Crc = crc; e.Size = data.Length; e.Offset = offset;
            e.Time = dosTime; e.Date = dosDate;
            _entries.Add(e);
        }

        public void AddText(string name, string text)
        {
            Add(name, Encoding.UTF8.GetBytes(text ?? ""));
        }

        public void Close()
        {
            if (_closed) return;
            _closed = true;
            long cdStart = _s.Position;
            foreach (CentralEntry e in _entries)
            {
                byte[] nameBytes = Encoding.UTF8.GetBytes(e.Name);
                _w.Write(0x02014b50u);
                _w.Write((ushort)20);
                _w.Write((ushort)20);
                _w.Write((ushort)0);
                _w.Write((ushort)0);
                _w.Write(e.Time);
                _w.Write(e.Date);
                _w.Write(e.Crc);
                _w.Write((uint)e.Size);
                _w.Write((uint)e.Size);
                _w.Write((ushort)nameBytes.Length);
                _w.Write((ushort)0);
                _w.Write((ushort)0);
                _w.Write((ushort)0);
                _w.Write((ushort)0);
                _w.Write((uint)0);
                _w.Write((uint)e.Offset);
                _w.Write(nameBytes);
            }
            long cdSize = _s.Position - cdStart;
            _w.Write(0x06054b50u);
            _w.Write((ushort)0);
            _w.Write((ushort)0);
            _w.Write((ushort)_entries.Count);
            _w.Write((ushort)_entries.Count);
            _w.Write((uint)cdSize);
            _w.Write((uint)cdStart);
            _w.Write((ushort)0);
            _w.Flush();
            _w.Close();
        }

        public void Dispose() { Close(); }

        public static uint Crc32(byte[] data)
        {
            uint[] table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++) c = ((c & 1) != 0) ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                table[i] = c;
            }
            uint crc = 0xFFFFFFFFu;
            foreach (byte b in data) crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }
    }

    // ------------------------------------------------------------------
    // Lecteur ZIP minimal (entrees stockees et deflate non utilisees ici) :
    // sert a vérifier une archive en lecture. Prend en charge la methode
    // 0 (stockee). Suffisant pour relire nos propres archives.
    // ------------------------------------------------------------------
    public static class ZipReader
    {
        public static Dictionary<string, byte[]> ReadAll(string path)
        {
            return ReadAll(File.ReadAllBytes(path));
        }

        // Lecture en memoire d'un ZIP (entrees stockees uniquement) : jamais
        // d'ecriture sur disque, jamais de dossier temporaire en clair.
        public static Dictionary<string, byte[]> ReadAll(byte[] all)
        {
            Dictionary<string, byte[]> result = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            // verifications prealables : taille et nombre d'entrees plafonnes

            int pos = 0;
            int entries = 0;
            while (pos + 4 <= all.Length)
            {
                uint sig = BitConverter.ToUInt32(all, pos);
                if (sig != 0x04034b50) break;
                entries++;
                if (entries > 5000) throw new Exception("Trop d'entrées dans l'archive.");
                ushort method = BitConverter.ToUInt16(all, pos + 8);
                uint crc = BitConverter.ToUInt32(all, pos + 14);
                uint csize32 = BitConverter.ToUInt32(all, pos + 18);
                uint usize = BitConverter.ToUInt32(all, pos + 22);
                ushort nameLen = BitConverter.ToUInt16(all, pos + 26);
                ushort extraLen = BitConverter.ToUInt16(all, pos + 28);
                string name = Encoding.UTF8.GetString(all, pos + 30, nameLen);
                int dataStart = pos + 30 + nameLen + extraLen;
                if (dataStart + (long)csize32 > all.Length) throw new Exception("Archive tronquée.");
                if (method != 0) throw new Exception("Methode de compression non lue par cet outil (entree " + name + ").");
                byte[] data = new byte[usize];
                if (usize > 0) Buffer.BlockCopy(all, dataStart, data, 0, (int)usize);
                if (ZipWriter.Crc32(data) != crc) throw new Exception("CRC invalide pour " + name + ".");
                result[name] = data;
                pos = dataStart + (int)csize32;
            }
            return result;
        }
    }

    // ------------------------------------------------------------------
    // PDF minimal : texte WinAnsi, pagination, multi-pages. Généré un
    // document valide sans dependance externe.
    // ------------------------------------------------------------------
    public static class MiniPdf
    {
        // Généré un PDF multi-pages a partir de lignes.
        // Retourne les octets d'un document valide (Helvetica, WinAnsi).
        public static byte[] Build(List<PdfLine> lines, string title, float pageW, float pageH, float margin)
        {
            const float lineGap = 5f;
            List<List<PdfLine>> pages = new List<List<PdfLine>>();
            List<PdfLine> current = new List<PdfLine>();
            float y = margin;
            foreach (PdfLine l in lines)
            {
                float lh = l.Size + lineGap;
                if (y + lh > pageH - margin - 26)
                {
                    pages.Add(current);
                    current = new List<PdfLine>();
                    y = margin;
                }
                current.Add(l);
                y += lh;
            }
            if (current.Count > 0) pages.Add(current);
            if (pages.Count == 0) pages.Add(new List<PdfLine>());

            // objets : 1 catalogue, 2 pages, 3 police (F1 = gras, F2 = normal, meme fonte)
            List<string> objects = new List<string>();
            objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
            List<string> kidRefs = new List<string>();
            for (int i = 0; i < pages.Count; i++) kidRefs.Add((4 + i * 2) + " 0 R");
            objects.Add("<< /Type /Pages /Kids [" + string.Join(" ", kidRefs.ToArray()) + "] /Count " + pages.Count + " >>");
            objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");

            for (int i = 0; i < pages.Count; i++)
            {
                int pageId = 4 + i * 2;
                int contentId = pageId + 1;
                StringBuilder content = new StringBuilder();
                string m = margin.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                content.Append("BT /F2 8 Tf " + m + " " + (pageH - margin + 16).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " Td (" + Escape(title) + ") Tj ET\r\n");
                content.Append("0.7 w " + m + " " + (pageH - margin + 12).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " m " +
                    (pageW - margin).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " " + (pageH - margin + 12).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " l S\r\n");
                float yCursor = pageH - margin;
                foreach (PdfLine l in pages[i])
                {
                    yCursor -= l.Size + lineGap;
                    content.Append("BT /F" + (l.Bold ? "1" : "2") + " " + l.Size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                        " Tf " + m + " " + yCursor.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " Td (" + Escape(l.Text) + ") Tj ET\r\n");
                }
                string footer = "Établi - page " + (i + 1) + "/" + pages.Count;
                content.Append("BT /F2 7 Tf " + m + " " + (margin - 14).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " Td (" + Escape(footer) + ") Tj ET");
                objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + pageW.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                    " " + pageH.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "] /Resources << /Font << /F1 3 0 R /F2 3 0 R >> >> /Contents " + contentId + " 0 R >>");
                objects.Add("<< /Length " + Encoding.GetEncoding(1252).GetByteCount(content.ToString()) + " >>\r\nstream\r\n" + content + "\r\nendstream");
            }

            return Assemble(objects);
        }

        private static byte[] Assemble(List<string> objects)
        {
            MemoryStream ms = new MemoryStream();
            BinaryWriter w = new BinaryWriter(ms);
            w.Write(Encoding.GetEncoding(1252).GetBytes("%PDF-1.4\r\n"));
            List<long> offsets = new List<long>();
            for (int i = 0; i < objects.Count; i++)
            {
                offsets.Add(ms.Position);
                byte[] obj = Encoding.GetEncoding(1252).GetBytes((i + 1) + " 0 obj\r\n" + objects[i] + "\r\nendobj\r\n");
                w.Write(obj);
            }
            long xrefPos = ms.Position;
            StringBuilder xref = new StringBuilder();
            xref.Append("xref\r\n0 " + (objects.Count + 1) + "\r\n");
            xref.Append("0000000000 65535 f\r\n");
            for (int i = 0; i < objects.Count; i++)
                xref.Append(offsets[i].ToString("0000000000") + " 00000 n\r\n");
            xref.Append("trailer\r\n<< /Size " + (objects.Count + 1) + " /Root 1 0 R >>\r\nstartxref\r\n" + xrefPos + "\r\n%%EOF");
            w.Write(Encoding.GetEncoding(1252).GetBytes(xref.ToString()));
            w.Flush();
            return ms.ToArray();
        }

        private static string Escape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                if (c == '\\' || c == '(' || c == ')') sb.Append('\\').Append(c);
                else if (c == '\r' || c == '\n') sb.Append(' ');
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    public class PdfLine
    {
        public string Text = "";
        public float Size = 10f;
        public bool Bold = false;
        public PdfLine(string text, float size, bool bold) { Text = text; Size = size; Bold = bold; }
    }

}
