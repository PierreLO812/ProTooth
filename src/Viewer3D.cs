// Établi — AGPL-3.0
// Visionneuse 3D : maillages STL / PLY / OBJ, orbite/zoom/pan, fil de fer,
// mesure de distance, decimation d'affichage a 60 000 triangles, comparatif
// de deux versions cote a cote, capture PNG. Reprise de Viewer3D.cs de
// ToothVibe (meme editeur), adaptee au modele FichierRef d'Établi.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Etabli
{
    // ------------------------------------------------------------------
    // Maillage 3D + chargeurs STL / OBJ / PLY.
    // ------------------------------------------------------------------
    public class Mesh
    {
        public float[] Vertices;   // xyz par sommet
        public int[] Triangles;    // indices
        public float[] FaceNormals;// xyz par triangle
        public int VertexCount;
        public int TriangleCount;
        public float MaxExtent;    // etendue originale pour les mesures
        public float[] Center;

        public void ComputeFaceNormals()
        {
            FaceNormals = new float[TriangleCount * 3];
            for (int t = 0; t < TriangleCount; t++)
            {
                int i0 = Triangles[t * 3] * 3, i1 = Triangles[t * 3 + 1] * 3, i2 = Triangles[t * 3 + 2] * 3;
                float ux = Vertices[i1] - Vertices[i0], uy = Vertices[i1 + 1] - Vertices[i0 + 1], uz = Vertices[i1 + 2] - Vertices[i0 + 2];
                float vx = Vertices[i2] - Vertices[i0], vy = Vertices[i2 + 1] - Vertices[i0 + 1], vz = Vertices[i2 + 2] - Vertices[i0 + 2];
                float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1e-12f) { nx = 0; ny = 0; nz = 1; len = 1; }
                FaceNormals[t * 3] = nx / len;
                FaceNormals[t * 3 + 1] = ny / len;
                FaceNormals[t * 3 + 2] = nz / len;
            }
        }

        public void Normalize()
        {
            Center = new float[] { 0, 0, 0 };
            int n = VertexCount;
            for (int i = 0; i < n; i++)
            {
                Center[0] += Vertices[i * 3]; Center[1] += Vertices[i * 3 + 1]; Center[2] += Vertices[i * 3 + 2];
            }
            Center[0] /= n; Center[1] /= n; Center[2] /= n;
            float maxR = 0;
            for (int i = 0; i < n; i++)
            {
                float dx = Vertices[i * 3] - Center[0], dy = Vertices[i * 3 + 1] - Center[1], dz = Vertices[i * 3 + 2] - Center[2];
                float r = dx * dx + dy * dy + dz * dz;
                if (r > maxR) maxR = r;
            }
            MaxExtent = (float)Math.Sqrt(maxR) * 2f;   // diametre approx en unites originales
            float s = 2f / Math.Max(1e-6f, (float)Math.Sqrt(maxR));
            for (int i = 0; i < n; i++)
            {
                Vertices[i * 3] = (Vertices[i * 3] - Center[0]) * s;
                Vertices[i * 3 + 1] = (Vertices[i * 3 + 1] - Center[1]) * s;
                Vertices[i * 3 + 2] = (Vertices[i * 3 + 2] - Center[2]) * s;
            }
        }

        // Decimation d'affichage par clustering de sommets sur une grille
        // reguliere : chaque sommet tombe dans une cellule, les triangles
        // dont les 3 sommets tombent dans la meme cellule sont ignores.
        // Deterministe, conserve la boite englobante (les representants
        // restent dans les cellules extremes).
        public static Mesh Decimate(Mesh src, int maxTriangles)
        {
            if (src.TriangleCount <= maxTriangles) return src;
            int g = Math.Max(2, (int)Math.Pow(maxTriangles / 2.0, 1.0 / 3.0));
            while (g < 4096)
            {
                Mesh m = ClusterGrid(src, g);
                if (m.TriangleCount <= maxTriangles) return m;
                g = g + Math.Max(1, g / 4);
            }
            return ClusterGrid(src, 4096);
        }

        private static Mesh ClusterGrid(Mesh src, int g)
        {
            // boite englobante du maillage source
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < src.VertexCount; i++)
            {
                float x = src.Vertices[i * 3], y = src.Vertices[i * 3 + 1], z = src.Vertices[i * 3 + 2];
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
                if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
            }
            float sx = Math.Max(1e-12f, maxX - minX);
            float sy = Math.Max(1e-12f, maxY - minY);
            float sz = Math.Max(1e-12f, maxZ - minZ);
            float cellX = sx / g, cellY = sy / g, cellZ = sz / g;

            Dictionary<long, int> cellRep = new Dictionary<long, int>();   // cle cellule -> index representant
            List<float> reps = new List<float>();                        // xyz representants
            int[] remap = new int[src.VertexCount];
            for (int i = 0; i < src.VertexCount; i++)
            {
                float x = src.Vertices[i * 3], y = src.Vertices[i * 3 + 1], z = src.Vertices[i * 3 + 2];
                int cx = Math.Min(g - 1, (int)((x - minX) / cellX));
                int cy = Math.Min(g - 1, (int)((y - minY) / cellY));
                int cz = Math.Min(g - 1, (int)((z - minZ) / cellZ));
                long key = ((long)cx * g + cy) * g + cz;
                int repIdx;
                if (!cellRep.TryGetValue(key, out repIdx))
                {
                    repIdx = reps.Count / 3;
                    cellRep[key] = repIdx;
                    reps.Add(x); reps.Add(y); reps.Add(z);
                }
                remap[i] = repIdx;
            }

            HashSet<ulong> seen = new HashSet<ulong>();
            List<int> tris = new List<int>();
            for (int t = 0; t < src.TriangleCount; t++)
            {
                int a = remap[src.Triangles[t * 3]];
                int b = remap[src.Triangles[t * 3 + 1]];
                int c = remap[src.Triangles[t * 3 + 2]];
                if (a == b || b == c || a == c) continue;         // aplati dans une cellule
                ulong k = SortKey(a, b, c);
                if (seen.Contains(k)) continue;                    // doublon
                seen.Add(k);
                tris.Add(a); tris.Add(b); tris.Add(c);
            }

            Mesh m2 = new Mesh();
            m2.VertexCount = reps.Count / 3;
            m2.Vertices = reps.ToArray();
            m2.Triangles = tris.ToArray();
            m2.TriangleCount = tris.Count / 3;
            return m2;
        }

        private static ulong SortKey(int a, int b, int c)
        {
            int t;
            if (a > b) { t = a; a = b; b = t; }
            if (b > c) { t = b; b = c; c = t; }
            if (a > b) { t = a; a = b; b = t; }
            return ((ulong)(uint)a << 42) | ((ulong)(uint)b << 21) | (ulong)(uint)c;
        }
    }

    // ------------------------------------------------------------------
    // Annotation de mesure (session courante uniquement ; non persistee).
    // ------------------------------------------------------------------
    public class ScanAnnotation
    {
        public string Kind = "mesure";
        public double[] A;
        public double[] B;
        public double Mm;
        public string CreatedAt = "";
        public string Author = "";
    }

    public static class MeshIO
    {
        public const long MaxFileBytes = 500L * 1024 * 1024;   // 500 Mo, meme limite que Store.ImportFile
        public const int DisplayTriangleBudget = 60000;

        public static Mesh Load(string path)
        {
            FileInfo fi = new FileInfo(path);
            if (fi.Length > MaxFileBytes)
                throw new Exception("Fichier trop volumineux (" + (fi.Length / 1024 / 1024) + " Mo, maximum 500 Mo).");
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            Mesh m = null;
            if (ext == ".stl") m = LoadStl(path);
            else if (ext == ".obj") m = LoadObj(path);
            else if (ext == ".ply") m = LoadPly(path);
            else throw new Exception("Format non supporte. Formats 3D acceptes : STL, PLY, OBJ.");
            if (m == null || m.TriangleCount == 0)
                throw new Exception("Le fichier ne contient aucun triangle exploitable.");
            m = Mesh.Decimate(m, DisplayTriangleBudget);
            m.ComputeFaceNormals();
            m.Normalize();
            return m;
        }

        private static Mesh LoadStl(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            string head = Encoding.ASCII.GetString(data, 0, Math.Min(512, data.Length));
            bool ascii = head.TrimStart().StartsWith("solid") && head.Contains("facet");
            if (ascii)
            {
                List<float> verts = new List<float>();
                using (StreamReader sr = new StreamReader(path))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        line = line.Trim();
                        if (line.StartsWith("vertex", StringComparison.OrdinalIgnoreCase))
                        {
                            string[] p = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                            if (p.Length >= 4)
                            {
                                verts.Add(ParseF(p[1])); verts.Add(ParseF(p[2])); verts.Add(ParseF(p[3]));
                            }
                        }
                    }
                }
                if (verts.Count % 9 != 0) throw new Exception("STL ASCII invalide.");
                Mesh m = new Mesh();
                m.VertexCount = verts.Count / 3;
                m.Vertices = verts.ToArray();
                m.Triangles = new int[m.VertexCount];
                for (int i = 0; i < m.VertexCount; i++) m.Triangles[i] = i;
                m.TriangleCount = m.VertexCount / 3;
                return m;
            }
            if (data.Length < 84) throw new Exception("Fichier STL binaire invalide (trop court).");
            uint count = BitConverter.ToUInt32(data, 80);
            if (count > 120000000 || (long)84 + (long)count * 50 > data.Length)
                throw new Exception("Fichier STL binaire tronque ou invalide.");
            Mesh mesh = new Mesh();
            mesh.VertexCount = (int)(count * 3);
            mesh.Vertices = new float[mesh.VertexCount * 3];
            mesh.Triangles = new int[mesh.VertexCount];
            int pos = 84;
            for (int t = 0; t < count; t++)
            {
                pos += 12; // normale
                for (int v = 0; v < 3; v++)
                {
                    mesh.Vertices[(t * 3 + v) * 3] = BitConverter.ToSingle(data, pos);
                    mesh.Vertices[(t * 3 + v) * 3 + 1] = BitConverter.ToSingle(data, pos + 4);
                    mesh.Vertices[(t * 3 + v) * 3 + 2] = BitConverter.ToSingle(data, pos + 8);
                    pos += 12;
                }
                pos += 2;
                mesh.Triangles[t * 3] = t * 3;
                mesh.Triangles[t * 3 + 1] = t * 3 + 1;
                mesh.Triangles[t * 3 + 2] = t * 3 + 2;
            }
            mesh.TriangleCount = (int)count;
            return mesh;
        }

        private static Mesh LoadObj(string path)
        {
            List<float> verts = new List<float>();
            List<int> tris = new List<int>();
            using (StreamReader sr = new StreamReader(path))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (line.StartsWith("v ") || line.StartsWith("v\t"))
                    {
                        string[] p = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        if (p.Length >= 4)
                        {
                            verts.Add(ParseF(p[1])); verts.Add(ParseF(p[2])); verts.Add(ParseF(p[3]));
                        }
                    }
                    else if (line.StartsWith("f "))
                    {
                        string[] p = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        List<int> idx = new List<int>();
                        for (int i = 1; i < p.Length; i++)
                        {
                            string tok = p[i].Split('/')[0];
                            int id;
                            if (!int.TryParse(tok, out id)) { idx = null; break; }
                            if (id < 0) id = verts.Count / 3 + id;
                            else id = id - 1;
                            idx.Add(id);
                        }
                        if (idx != null && idx.Count >= 3)
                        {
                            for (int i = 1; i + 1 < idx.Count; i++)
                            {
                                tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]);
                            }
                        }
                    }
                }
            }
            if (tris.Count == 0) throw new Exception("Aucun triangle trouve dans le OBJ.");
            Mesh m = new Mesh();
            m.VertexCount = verts.Count / 3;
            m.Vertices = verts.ToArray();
            m.Triangles = tris.ToArray();
            m.TriangleCount = tris.Count / 3;
            return m;
        }

        private static Mesh LoadPly(string path)
        {
            string header;
            long headerEnd;
            int vertexCount, faceCount;
            bool ascii;
            using (FileStream fs = File.OpenRead(path))
            using (BinaryReader br = new BinaryReader(fs))
            {
                string magic = new string(br.ReadChars(3));
                if (magic != "ply") throw new Exception("Fichier PLY invalide.");
                header = "ply\n";
                string line;
                while (true)
                {
                    line = ReadLineBinary(br);
                    if (line == null) throw new Exception("En-tete PLY incomplet.");
                    header += line + "\n";
                    if (line.Trim() == "end_header") break;
                }
                headerEnd = fs.Position;
                ascii = header.Contains("format ascii");
                vertexCount = 0; faceCount = 0;
                foreach (string l in header.Split('\n'))
                {
                    string[] p = l.Trim().Split(' ');
                    if (p.Length < 3) continue;
                    if (p[0] == "element")
                    {
                        if (p[1] == "vertex") int.TryParse(p[2], out vertexCount);
                        if (p[1] == "face") int.TryParse(p[2], out faceCount);
                    }
                }
                if (vertexCount == 0) throw new Exception("PLY sans sommets.");

                Mesh m = new Mesh();
                List<float> verts = new List<float>(vertexCount * 3);
                List<int> tris = new List<int>();
                if (ascii)
                {
                    using (StreamReader sr = new StreamReader(path))
                    {
                        string ln;
                        bool inBody = false;
                        int vRead = 0;
                        while ((ln = sr.ReadLine()) != null)
                        {
                            if (!inBody)
                            {
                                if (ln.Trim() == "end_header") inBody = true;
                                continue;
                            }
                            if (vRead < vertexCount)
                            {
                                string[] p = ln.Trim().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                                if (p.Length >= 3)
                                {
                                    verts.Add(ParseF(p[0])); verts.Add(ParseF(p[1])); verts.Add(ParseF(p[2]));
                                }
                                vRead++;
                            }
                            else
                            {
                                string[] p = ln.Trim().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                                if (p.Length >= 4 && p[0] == "3")
                                {
                                    int a, b, c;
                                    if (int.TryParse(p[1], out a) && int.TryParse(p[2], out b) && int.TryParse(p[3], out c))
                                    {
                                        tris.Add(a); tris.Add(b); tris.Add(c);
                                    }
                                }
                                else if (p.Length >= 2)
                                {
                                    int n;
                                    if (int.TryParse(p[0], out n) && n >= 3)
                                    {
                                        int[] idx = new int[n];
                                        bool ok = true;
                                        for (int i = 0; i < n; i++)
                                        {
                                            if (!int.TryParse(p[i + 1], out idx[i])) { ok = false; break; }
                                        }
                                        if (ok)
                                        {
                                            for (int i = 1; i + 1 < n; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                else
                {
                    fs.Position = headerEnd;
                    for (int v = 0; v < vertexCount; v++)
                    {
                        verts.Add(br.ReadSingle()); verts.Add(br.ReadSingle()); verts.Add(br.ReadSingle());
                    }
                    for (int f = 0; f < faceCount; f++)
                    {
                        int n = br.ReadByte();
                        if (n < 3) { for (int i = 0; i < n; i++) br.ReadInt32(); continue; }
                        int first = br.ReadInt32(), prev = br.ReadInt32();
                        for (int i = 2; i < n; i++)
                        {
                            int cur = br.ReadInt32();
                            tris.Add(first); tris.Add(prev); tris.Add(cur);
                            prev = cur;
                        }
                    }
                }
                if (tris.Count == 0) throw new Exception("Aucun triangle trouve dans le PLY.");
                m.VertexCount = verts.Count / 3;
                m.Vertices = verts.ToArray();
                m.Triangles = tris.ToArray();
                m.TriangleCount = tris.Count / 3;
                return m;
            }
        }

        private static string ReadLineBinary(BinaryReader br)
        {
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                int b = br.Read();
                if (b < 0) return null;
                if (b == '\n') return sb.ToString();
                if (b != '\r') sb.Append((char)b);
            }
        }

        private static float ParseF(string s)
        {
            float v;
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return 0f;
        }
    }

    // ------------------------------------------------------------------
    // Vue 3D : orbite, zoom, pan, fil de fer, mesure (logiciel, sans OpenGL).
    // ------------------------------------------------------------------
    public class View3D : Control
    {
        public Mesh MeshObj;
        public FichierRef FileRec;
        public Color Tint = Color.FromArgb(214, 219, 228);
        public bool ShowWire = false;
        public bool MeasureMode = false;
        public List<ScanAnnotation> Measures = new List<ScanAnnotation>();
        public Action MeasureChanged;
        public View3D LinkedPeer;

        public float Yaw = 0.6f, Pitch = 0.35f, Dist = 3.2f;
        public PointF Pan = new PointF(0, 0);
        private bool _dragging = false;
        private Point _last;
        private bool _suppressLink = false;
        private double[] _ptA = null;
        private double[] _ptTmp = null;

        private bool _autoFramed = false;

        public View3D()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(18, 24, 34);
            Cursor = Cursors.Hand;
            MouseDown += Down;
            MouseMove += Move2;
            MouseUp += Up;
            SizeChanged += delegate
            {
                if (!_autoFramed && Width > 40 && Height > 40 && MeshObj != null)
                {
                    _autoFramed = true;
                    ResetView();
                }
            };
            MouseWheel += delegate(object s, MouseEventArgs e)
            {
                Dist = Math.Max(1.15f, Math.Min(12f, Dist * (e.Delta > 0 ? 0.92f : 1.08f)));
                Invalidate();
                SyncPeer();
            };
        }

        private void SyncPeer()
        {
            if (LinkedPeer == null || _suppressLink) return;
            _suppressLink = true;
            LinkedPeer.Yaw = Yaw; LinkedPeer.Pitch = Pitch; LinkedPeer.Dist = Dist;
            LinkedPeer.Invalidate();
            _suppressLink = false;
        }

        public void SyncPeerPublic() { SyncPeer(); }

        private void Down(object sender, MouseEventArgs e)
        {
            Focus();
            _dragging = true;
            _last = e.Location;
            if (MeasureMode && MeshObj != null)
            {
                double[] hit = Pick(e.Location);
                if (hit != null)
                {
                    if (_ptA == null) { _ptA = hit; _ptTmp = null; }
                    else
                    {
                        double dx = hit[0] - _ptA[0], dy = hit[1] - _ptA[1], dz = hit[2] - _ptA[2];
                        double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        double mm = dist * MeshObj.MaxExtent / 2.0;
                        ScanAnnotation a = new ScanAnnotation();
                        a.Kind = "mesure";
                        a.A = _ptA; a.B = hit;
                        a.Mm = Math.Round(mm, 2);
                        a.CreatedAt = Store.NowISO();
                        a.Author = Store.CurrentUser != null ? Store.CurrentUser.DisplayName : "";
                        Measures.Add(a);
                        if (MeasureChanged != null) MeasureChanged();
                        _ptA = null;
                    }
                    Invalidate();
                }
            }
        }

        private void Move2(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            if (MeasureMode && _ptA != null)
            {
                _ptTmp = Pick(e.Location);
                Invalidate();
                return;
            }
            Yaw += (e.X - _last.X) * 0.011f;
            Pitch = Math.Max(-1.5f, Math.Min(1.5f, Pitch + (e.Y - _last.Y) * 0.011f));
            _last = e.Location;
            Invalidate();
            SyncPeer();
        }

        private void Up(object sender, MouseEventArgs e)
        {
            _dragging = false;
            _ptTmp = null;
            Invalidate();
        }

        public void ResetView()
        {
            Yaw = 0.6f; Pitch = 0.35f; Pan = new PointF(0, 0);
            Dist = ComputeAutoDist();
            Invalidate();
            SyncPeer();
        }

        // Calcule la distance camera pour cadrer le maillage entre 60% et 95% (cible ~76%) de la plus petite dimension du viewport (U7).
        private float ComputeAutoDist()
        {
            if (MeshObj == null || Width <= 20 || Height <= 20) return 5.8f;
            float d = 5.8f;
            double target = Math.Min(Width, Height) * 0.76;
            for (int iter = 0; iter < 6; iter++)
            {
                Dist = d;
                RectangleF b = ProjectedBounds();
                double span = Math.Max(b.Width, b.Height);
                if (span < 1.0) break;
                d = (float)Math.Max(2.2, Math.Min(12.0, d * (span / target)));
            }
            return d;
        }

        internal RectangleF ProjectedBounds()
        {
            if (MeshObj == null || MeshObj.VertexCount == 0) return RectangleF.Empty;
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            int step = Math.Max(1, MeshObj.VertexCount / 4000);
            for (int i = 0; i < MeshObj.VertexCount; i += step)
            {
                double[] v = new double[] { MeshObj.Vertices[i * 3], MeshObj.Vertices[i * 3 + 1], MeshObj.Vertices[i * 3 + 2] };
                double x, y, z;
                Rot(v, out x, out y, out z);
                Point p = Project(x, y, z);
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }
            return new RectangleF(minX, minY, Math.Max(0, maxX - minX), Math.Max(0, maxY - minY));
        }

        // ---- math camera ----
        private void Rot(double[] v, out double x, out double y, out double z)
        {
            double cy = Math.Cos(Yaw), sy = Math.Sin(Yaw);
            double cp = Math.Cos(Pitch), sp = Math.Sin(Pitch);
            double x1 = v[0] * cy + v[2] * sy;
            double z1 = -v[0] * sy + v[2] * cy;
            double y1 = v[1] * cp - z1 * sp;
            double z2 = v[1] * sp + z1 * cp;
            x = x1; y = y1; z = z2;
        }

        private void RotInv(double[] v, out double x, out double y, out double z)
        {
            double cy = Math.Cos(Yaw), sy = Math.Sin(Yaw);
            double cp = Math.Cos(Pitch), sp = Math.Sin(Pitch);
            double y1 = v[1] * cp + v[2] * sp;
            double z1 = -v[1] * sp + v[2] * cp;
            x = v[0] * cy - z1 * sy;
            double z2 = v[0] * sy + z1 * cy;
            y = y1;
            z = z2;
        }

        private double Focal { get { return Math.Max(60, Math.Min(Width, Height) * 1.15f); } }

        private Point Project(double x, double y, double z)
        {
            double zc = z + Dist;
            if (zc < 0.11) zc = 0.11;
            int sx = (int)(Width / 2.0 + Pan.X + x * Focal / zc);
            int sy = (int)(Height / 2.0 + Pan.Y - y * Focal / zc);
            return new Point(sx, sy);
        }

        // picking : rayon camera -> pixel (Moller-Trumbore, plus proche triangle)
        private double[] Pick(Point screen)
        {
            if (MeshObj == null) return null;
            double fx = (screen.X - Width / 2.0 - Pan.X) / Focal;
            double fy = -(screen.Y - Height / 2.0 - Pan.Y) / Focal;
            double[] dirView = new double[] { fx, fy, 1.0 };
            double[] orgView = new double[] { 0, 0, -Dist };
            double dx, dy, dz, ox, oy, oz;
            RotInv(dirView, out dx, out dy, out dz);
            RotInv(orgView, out ox, out oy, out oz);
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-12) return null;
            dx /= len; dy /= len; dz /= len;

            double bestT = double.MaxValue;
            double[] best = null;
            float[] V = MeshObj.Vertices;
            int[] T = MeshObj.Triangles;
            for (int t = 0; t < MeshObj.TriangleCount; t++)
            {
                int i0 = T[t * 3] * 3, i1 = T[t * 3 + 1] * 3, i2 = T[t * 3 + 2] * 3;
                double e1x = V[i1] - V[i0], e1y = V[i1 + 1] - V[i0 + 1], e1z = V[i1 + 2] - V[i0 + 2];
                double e2x = V[i2] - V[i0], e2y = V[i2 + 1] - V[i0 + 1], e2z = V[i2 + 2] - V[i0 + 2];
                double hx = dy * e2z - dz * e2y;
                double hy = dz * e2x - dx * e2z;
                double hz = dx * e2y - dy * e2x;
                double det = e1x * hx + e1y * hy + e1z * hz;
                if (det > -1e-9 && det < 1e-9) continue;
                double inv = 1.0 / det;
                double sx = ox - V[i0], sy2 = oy - V[i0 + 1], sz = oz - V[i0 + 2];
                double u = (sx * hx + sy2 * hy + sz * hz) * inv;
                if (u < 0 || u > 1) continue;
                double qx = sy2 * e1z - sz * e1y;
                double qy = sz * e1x - sx * e1z;
                double qz = sx * e1y - sy2 * e1x;
                double v = (dx * qx + dy * qy + dz * qz) * inv;
                if (v < 0 || u + v > 1) continue;
                double tt = (e2x * qx + e2y * qy + e2z * qz) * inv;
                if (tt > 1e-6 && tt < bestT)
                {
                    bestT = tt;
                    best = new double[] { ox + dx * tt, oy + dy * tt, oz + dz * tt };
                }
            }
            return best;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.None;
            if (MeshObj == null)
            {
                TextRenderer.DrawText(g, "Aucun maillage charge", new Font("Segoe UI", 10f),
                    new Point(10, 10), Color.FromArgb(148, 163, 184));
                return;
            }
            Mesh m = MeshObj;

            int n = m.TriangleCount;
            double[] zkey = new double[n];
            int[] order = new int[n];
            PointF[] pts = new PointF[m.VertexCount];
            double[] vx = new double[m.VertexCount], vy = new double[m.VertexCount], vz = new double[m.VertexCount];

            for (int i = 0; i < m.VertexCount; i++)
            {
                double[] v = new double[] { m.Vertices[i * 3], m.Vertices[i * 3 + 1], m.Vertices[i * 3 + 2] };
                double x, y, z;
                Rot(v, out x, out y, out z);
                vx[i] = x; vy[i] = y; vz[i] = z;
                Point p = Project(x, y, z);
                pts[i] = new PointF(p.X, p.Y);
            }
            for (int t = 0; t < n; t++)
            {
                zkey[t] = (vz[m.Triangles[t * 3]] + vz[m.Triangles[t * 3 + 1]] + vz[m.Triangles[t * 3 + 2]]) / 3.0;
                order[t] = t;
            }
            Array.Sort(zkey, order);

            double lx = -0.45, ly = 0.62, lz = 0.64;
            for (int oi = 0; oi < n; oi++)
            {
                int t = order[oi];
                int a = m.Triangles[t * 3], b = m.Triangles[t * 3 + 1], c = m.Triangles[t * 3 + 2];
                double e1x = vx[b] - vx[a], e1y = vy[b] - vy[a], e1z = vz[b] - vz[a];
                double e2x = vx[c] - vx[a], e2y = vy[c] - vy[a], e2z = vz[c] - vz[a];
                double nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x;
                double nl = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (nl < 1e-12) continue;
                nx /= nl; ny /= nl; nz /= nl;
                if (nz > 0) { nx = -nx; ny = -ny; nz = -nz; }
                double diff = Math.Max(0, nx * lx + ny * ly + nz * lz);
                int shade = (int)(255 * (0.28 + 0.72 * diff) * 0.92);
                if (shade > 255) shade = 255;
                int r = (Tint.R * shade) / 255, gg = (Tint.G * shade) / 255, bb2 = (Tint.B * shade) / 255;
                using (SolidBrush bsh = new SolidBrush(Color.FromArgb(r, gg, bb2)))
                {
                    g.FillPolygon(bsh, new PointF[] { pts[a], pts[b], pts[c] });
                }
                if (ShowWire)
                {
                    using (Pen pen = new Pen(Color.FromArgb(70, 40, 50, 65), 0.5f))
                    {
                        g.DrawLine(pen, pts[a], pts[b]);
                        g.DrawLine(pen, pts[b], pts[c]);
                        g.DrawLine(pen, pts[c], pts[a]);
                    }
                }
            }

            DrawMarkers(g);
            string info = m.TriangleCount.ToString("#,0", CultureInfo.InvariantCulture) + " triangles affiches";
            TextRenderer.DrawText(g, info, new Font("Segoe UI", 8f), new Point(8, 6), Color.FromArgb(148, 163, 184));
            if (MeasureMode)
            {
                string hint = _ptA != null ? "Cliquez le deuxieme point..." : "Mesure : cliquez deux points du maillage";
                TextRenderer.DrawText(g, hint, new Font("Segoe UI", 8.5f), new Point(8, 22), Color.FromArgb(255, 200, 60));
            }
        }

        private void DrawMarkers(Graphics g)
        {
            if (Measures == null) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(Color.FromArgb(255, 200, 60), 2f))
            using (SolidBrush bsh = new SolidBrush(Color.FromArgb(255, 200, 60)))
            using (Font f = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            {
                foreach (ScanAnnotation a in Measures)
                {
                    if (a.A == null || a.B == null) continue;
                    double x1, y1, z1, x2, y2, z2;
                    Rot(a.A, out x1, out y1, out z1);
                    Rot(a.B, out x2, out y2, out z2);
                    Point p1 = Project(x1, y1, z1);
                    Point p2 = Project(x2, y2, z2);
                    g.FillEllipse(bsh, p1.X - 3, p1.Y - 3, 6, 6);
                    g.FillEllipse(bsh, p2.X - 3, p2.Y - 3, 6, 6);
                    g.DrawLine(pen, p1, p2);
                    string label = a.Mm.ToString("0.0", CultureInfo.InvariantCulture) + " mm";
                    Point mid = new Point((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2 - 18);
                    TextRenderer.DrawText(g, label, f, mid, Color.FromArgb(255, 200, 60));
                }
                if (_ptA != null && _ptTmp != null)
                {
                    double x1, y1, z1, x2, y2, z2;
                    Rot(_ptA, out x1, out y1, out z1);
                    Rot(_ptTmp, out x2, out y2, out z2);
                    Point p1 = Project(x1, y1, z1);
                    Point p2 = Project(x2, y2, z2);
                    g.DrawLine(pen, p1, p2);
                    g.FillEllipse(bsh, p1.X - 3, p1.Y - 3, 6, 6);
                }
            }
        }

        public void ClearMeasures()
        {
            if (Measures != null) Measures.Clear();
            if (MeasureChanged != null) MeasureChanged();
            Invalidate();
        }
    }

    // ------------------------------------------------------------------
    // Fenetre visionneuse 3D : un ou deux fichiers (comparatif de versions).
    // ------------------------------------------------------------------
    public class ScanViewerForm : TvForm
    {
        private View3D _left, _right;
        private SplitContainer _split;

        internal View3D LeftView { get { return _left; } }

        public ScanViewerForm(FichierRef mainFile, FichierRef compareFile)
        {
            Text = "Établi - visionneuse 3D" + (compareFile != null ? " (comparatif)" : "");
            ClientSize = new Size(1200, 760);
            WindowState = FormWindowState.Maximized;
            BackColor = Color.FromArgb(10, 14, 22);
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
            FormClosed += delegate { Store.SweepTempDir(); };

            FlowLayoutPanel buttons = Ui.Toolbar();
            buttons.BackColor = Color.FromArgb(24, 32, 46);
            buttons.Padding = new Padding(8, 6, 8, 6);

            Action<string, EventHandler> addBtn = delegate(string text, EventHandler h)
            {
                FlatButton b = FlatButton.Styled(text, Color.FromArgb(51, 65, 85), Color.White);
                b.Font = new Font("Segoe UI", 8.5f);
                b.FitToText();
                b.Click += h;
                buttons.Controls.Add(b);
            };
            addBtn("Recentrer", delegate { if (_left != null) _left.ResetView(); if (_right != null) _right.ResetView(); });
            addBtn("Zoom +", delegate
            {
                if (_left != null) { _left.Dist = Math.Max(1.15f, _left.Dist * 0.85f); _left.Invalidate(); _left.SyncPeerPublic(); }
                if (_right != null) { _right.Dist = Math.Max(1.15f, _right.Dist * 0.85f); _right.Invalidate(); }
            });
            addBtn("Zoom -", delegate
            {
                if (_left != null) { _left.Dist = Math.Min(12f, _left.Dist * 1.18f); _left.Invalidate(); _left.SyncPeerPublic(); }
                if (_right != null) { _right.Dist = Math.Min(12f, _right.Dist * 1.18f); _right.Invalidate(); }
            });
            addBtn("Fil de fer", delegate
            {
                if (_left != null) { _left.ShowWire = !_left.ShowWire; _left.Invalidate(); }
                if (_right != null) { _right.ShowWire = _left != null && _left.ShowWire; _right.Invalidate(); }
            });

            FlatButton measureBtn = FlatButton.Styled("Mesurer (mm)", Theme.Primary, Color.White);
            measureBtn.Font = new Font("Segoe UI", 8.5f);
            measureBtn.FitToText();
            measureBtn.Click += delegate
            {
                bool on = !_left.MeasureMode;
                _left.MeasureMode = on;
                if (_right != null) _right.MeasureMode = on;
                measureBtn.BaseBackColor = on ? Theme.Accent : Theme.Primary;
                _left.Invalidate();
                if (_right != null) _right.Invalidate();
                if (on) Ui.Notify("Mesure : cliquez deux points du maillage. Unite : millimetres.");
            };
            buttons.Controls.Add(measureBtn);

            addBtn("Effacer les mesures", delegate
            {
                if (_left != null && _left.Measures != null && _left.Measures.Count > 0)
                {
                    if (Ui.Confirm(this, "Effacer toutes les mesures ?", "Les " + _left.Measures.Count + " mesures seront supprimees.", true))
                        _left.ClearMeasures();
                }
                else Ui.Notify("Aucune mesure a effacer.");
            });
            addBtn("Capture PNG", delegate { CapturePng(_left); });

            Label info = new Label();
            info.ForeColor = Color.FromArgb(148, 163, 184);
            info.BackColor = Color.FromArgb(24, 32, 46);
            info.AutoSize = false;
            info.Height = 26;
            info.Padding = new Padding(12, 0, 12, 0);
            info.TextAlign = ContentAlignment.MiddleLeft;
            info.Font = new Font("Segoe UI", 9f);
            info.Text = "Fichier : " + (mainFile != null ? mainFile.Nom : "") +
                (compareFile != null ? "  |  Comparatif : " + compareFile.Nom : "");

            _split = new SplitContainer();
            _split.BackColor = Color.FromArgb(10, 14, 22);
            _split.Panel2Collapsed = (compareFile == null);

            _left = MakeView(mainFile, Color.FromArgb(214, 219, 228));
            if (compareFile != null)
            {
                _right = MakeView(compareFile, Color.FromArgb(232, 202, 148));
                _left.LinkedPeer = _right;
                _right.LinkedPeer = _left;
                Label labL = new Label();
                labL.Text = mainFile != null ? mainFile.Nom : "";
                labL.AutoSize = false;
                labL.Font = new Font("Segoe UI", 9f);
                labL.ForeColor = Color.FromArgb(148, 163, 184);
                labL.BackColor = Color.FromArgb(24, 32, 46);
                labL.Height = 24;
                labL.TextAlign = ContentAlignment.MiddleCenter;
                Ui.Stack(_split.Panel1, _left, null, new Control[] { labL });

                Label labR = new Label();
                labR.Text = compareFile.Nom;
                labR.AutoSize = false;
                labR.Font = new Font("Segoe UI", 9f);
                labR.ForeColor = Color.FromArgb(148, 163, 184);
                labR.BackColor = Color.FromArgb(24, 32, 46);
                labR.Height = 24;
                labR.TextAlign = ContentAlignment.MiddleCenter;
                Ui.Stack(_split.Panel2, _right, null, new Control[] { labR });

                _split.SizeChanged += delegate
                {
                    if (!_split.Panel2Collapsed && _split.Width > 120)
                    {
                        int half = _split.Width / 2;
                        if (half >= _split.Panel1MinSize && _split.Width - half - _split.SplitterWidth >= _split.Panel2MinSize)
                            _split.SplitterDistance = half;
                    }
                };
            }
            else
            {
                _left.Dock = DockStyle.Fill;
                _split.Panel1.Controls.Add(_left);
            }

            Ui.Stack(this, _split, new Control[] { buttons }, new Control[] { info });
        }

        private View3D MakeView(FichierRef f, Color tint)
        {
            View3D v = new View3D();
            v.Dock = DockStyle.Fill;
            v.FileRec = f;
            v.Tint = tint;
            v.Measures = new List<ScanAnnotation>();
            try
            {
                if (f != null) v.MeshObj = MeshIO.Load(Store.MaterializeFile(f));
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            return v;
        }

        private void CapturePng(View3D view)
        {
            if (view == null || view.MeshObj == null) { Ui.NotifyError("Aucun maillage a capturer."); return; }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Capturer la vue 3D";
                dlg.Filter = "Image PNG (*.png)|*.png";
                dlg.FileName = (view.FileRec != null ? view.FileRec.Nom : "capture") + ".png";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int w = Math.Max(200, view.Width);
                    int h = Math.Max(200, view.Height);
                    using (Bitmap bmp = new Bitmap(w, h))
                    {
                        view.DrawToBitmap(bmp, new Rectangle(0, 0, w, h));
                        bmp.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Ui.Notify("Capture enregistree.");
                    Shell.Open(dlg.FileName);
                }
                catch (Exception ex)
                {
                    Ui.Error(this, "Echec de la capture : " + ex.Message);
                }
            }
        }
    }
}
