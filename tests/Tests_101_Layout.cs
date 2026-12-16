// Établi v1.0.1 — Harnais de layout automatique (T74 100%, T75 150%, T76 negatif)
// et export de captures sans focus (--shots <dir>) via DrawToBitmap.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Etabli;

namespace Etabli.Tests
{
    internal static class LayoutAudit
    {
        public static void ForceLayout(Control root)
        {
            if (root == null) return;
            EnsureHandles(root);
            root.PerformLayout();
            PerformLayoutRecursive(root);
        }

        private static void EnsureHandles(Control c)
        {
            if (c == null) return;
            try { IntPtr h = c.Handle; if (h == IntPtr.Zero) { } } catch { }
            foreach (Control ch in c.Controls) EnsureHandles(ch);
        }

        private static void PerformLayoutRecursive(Control c)
        {
            if (c == null) return;
            c.PerformLayout();
            foreach (Control ch in c.Controls) PerformLayoutRecursive(ch);
            c.PerformLayout();
        }

        public static void ApplyScale150(Control root)
        {
            if (root == null) return;
            ScaleFontsRecursive(root, 1.5f);
            root.Scale(new SizeF(1.5f, 1.5f));
            ForceLayout(root);
        }

        public static void ScaleChildren150(Control parent)
        {
            if (parent == null) return;
            foreach (Control ch in parent.Controls)
            {
                ScaleFontsRecursive(ch, 1.5f);
                ch.Scale(new SizeF(1.5f, 1.5f));
            }
            ForceLayout(parent);
        }

        private static void ScaleFontsRecursive(Control c, float factor)
        {
            if (c == null) return;
            if (c.Font != null)
            {
                try
                {
                    c.Font = new Font(c.Font.FontFamily, c.Font.Size * factor, c.Font.Style, c.Font.Unit);
                }
                catch { }
            }
            DataGridView g = c as DataGridView;
            if (g != null)
            {
                try
                {
                    if (g.DefaultCellStyle.Font != null)
                        g.DefaultCellStyle.Font = new Font(g.DefaultCellStyle.Font.FontFamily, g.DefaultCellStyle.Font.Size * factor, g.DefaultCellStyle.Font.Style);
                    if (g.ColumnHeadersDefaultCellStyle.Font != null)
                        g.ColumnHeadersDefaultCellStyle.Font = new Font(g.ColumnHeadersDefaultCellStyle.Font.FontFamily, g.ColumnHeadersDefaultCellStyle.Font.Size * factor, g.ColumnHeadersDefaultCellStyle.Font.Style);
                    g.ColumnHeadersHeight = (int)Math.Ceiling(g.ColumnHeadersHeight * factor);
                    g.RowTemplate.Height = (int)Math.Ceiling(g.RowTemplate.Height * factor);
                }
                catch { }
            }
            foreach (Control ch in c.Controls) ScaleFontsRecursive(ch, factor);
        }

        public static Control HostControl(UserControl uc, bool scale150)
        {
            // Utiliser un Panel (non borne par WM_GETMINMAXINFO de l'ecran courant)
            // afin de simuler reellement 1280x800 @ 100% et 1920x1200 @ 150%.
            Panel host = new Panel();
            host.Bounds = new Rectangle(0, 0, 1280, 800);
            uc.Dock = DockStyle.Fill;
            host.Controls.Add(uc);
            host.Visible = true;
            ForceLayout(host);
            if (scale150)
            {
                ApplyScale150(host);
                host.Bounds = new Rectangle(0, 0, 1920, 1200);
                ForceLayout(host);
            }
            return host;
        }

        public static void PrepareForm(Form f, bool scale150)
        {
            f.WindowState = FormWindowState.Normal;
            Size orig = f.ClientSize;
            if (orig.Width < 100 || orig.Height < 100) orig = new Size(800, 600);
            Panel stage = new Panel();
            stage.Size = new Size(2400, 1600);
            f.TopLevel = false;
            f.FormBorderStyle = FormBorderStyle.None;
            f.Bounds = new Rectangle(0, 0, orig.Width, orig.Height);
            stage.Controls.Add(f);
            f.Visible = true;
            ForceLayout(f);
            if (scale150)
            {
                ApplyScale150(f);
                f.Bounds = new Rectangle(0, 0, (int)(orig.Width * 1.5f), (int)(orig.Height * 1.5f));
                ForceLayout(f);
            }
        }

        public static Point RelativeLocation(Control c, Control root)
        {
            int x = 0, y = 0;
            Control cur = c;
            while (cur != null && cur != root)
            {
                x += cur.Left;
                y += cur.Top;
                cur = cur.Parent;
            }
            return new Point(x, y);
        }

        public static Rectangle RelativeBounds(Control c, Control root)
        {
            Point p = RelativeLocation(c, root);
            return new Rectangle(p.X, p.Y, c.Width, c.Height);
        }

        private static bool IsAuditIgnored(Control c)
        {
            return c.Tag is string && ((string)c.Tag).IndexOf("audit-ignore", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsOverlay(Control c)
        {
            return c.Tag is string && ((string)c.Tag).IndexOf("overlay", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsEffectivelyVisible(Control c, Control root)
        {
            Control cur = c;
            while (cur != null && cur != root)
            {
                if (!cur.Visible) return false;
                if (cur.Parent is TabControl)
                {
                    TabControl tc = (TabControl)cur.Parent;
                    if (tc.SelectedTab != cur) return false;
                }
                if (cur is SplitterPanel && cur.Parent is SplitContainer)
                {
                    SplitContainer sc = (SplitContainer)cur.Parent;
                    if (cur == sc.Panel1 && sc.Panel1Collapsed) return false;
                    if (cur == sc.Panel2 && sc.Panel2Collapsed) return false;
                }
                cur = cur.Parent;
            }
            return true;
        }

        public static List<string> Audit(Control root, string screenName)
        {
            List<string> issues = new List<string>();
            ForceLayout(root);
            AuditRecursive(root, root, screenName, issues);
            // (h) boutons de dialogue visibles dans la ClientSize du Form
            Form form = root as Form;
            if (form != null)
            {
                if (form.AcceptButton is Control)
                {
                    Control btn = (Control)form.AcceptButton;
                    if (IsEffectivelyVisible(btn, form))
                    {
                        Rectangle rb = RelativeBounds(btn, form);
                        if (rb.Left < -1 || rb.Top < -1 || rb.Right > form.ClientSize.Width + 2 || rb.Bottom > form.ClientSize.Height + 2)
                            issues.Add(screenName + " [dialog-btn] AcceptButton hors ClientSize : " + btn.Text + " " + rb + " vs " + form.ClientSize);
                    }
                }
                if (form.CancelButton is Control)
                {
                    Control btn = (Control)form.CancelButton;
                    if (IsEffectivelyVisible(btn, form))
                    {
                        Rectangle rb = RelativeBounds(btn, form);
                        if (rb.Left < -1 || rb.Top < -1 || rb.Right > form.ClientSize.Width + 2 || rb.Bottom > form.ClientSize.Height + 2)
                            issues.Add(screenName + " [dialog-btn] CancelButton hors ClientSize : " + btn.Text + " " + rb + " vs " + form.ClientSize);
                    }
                }
            }
            return issues;
        }

        private static void AuditRecursive(Control parent, Control root, string screenName, List<string> issues)
        {
            if (parent == null) return;
            // Collecter les enfants visibles
            List<Control> vis = new List<Control>();
            bool parentAutoScroll = false;
            ScrollableControl scParent = parent as ScrollableControl;
            if (scParent != null && scParent.AutoScroll) parentAutoScroll = true;

            foreach (Control c in parent.Controls)
            {
                if (!c.Visible) continue;
                if (parent is TabControl && ((TabControl)parent).SelectedTab != c) continue;
                if (c is SplitterPanel && parent is SplitContainer)
                {
                    SplitContainer sc = (SplitContainer)parent;
                    if (c == sc.Panel1 && sc.Panel1Collapsed) continue;
                    if (c == sc.Panel2 && sc.Panel2Collapsed) continue;
                }
                if (IsAuditIgnored(c)) continue;
                // Ignorer les barres de defilement internes WinForms
                if (c is HScrollBar || c is VScrollBar) continue;
                vis.Add(c);
            }

            // (a) largeur et hauteur > 0 + (b) inclusion dans le client du parent
            Rectangle client = parent.ClientRectangle;
            foreach (Control c in vis)
            {
                bool emptyAutoLabel = (c is Label && string.IsNullOrEmpty(c.Text));
                if (!emptyAutoLabel && (c.Width <= 0 || c.Height <= 0))
                {
                    issues.Add(screenName + " [size] controle taille nulle : " + Desc(c) + " (" + c.Width + "x" + c.Height + ")");
                }
                if (!emptyAutoLabel && !(parent is TabControl) && !(parent is SplitContainer))
                {
                    int tol = 2;
                    if (c.Left < client.Left - tol || c.Right > client.Right + (parentAutoScroll ? 24 : tol))
                    {
                        issues.Add(screenName + " [bounds-x] debordement horizontal : " + Desc(c) +
                            " bounds=" + c.Bounds + " parent=" + Desc(parent) + " client=" + client);
                    }
                    if (!parentAutoScroll && (c.Top < client.Top - tol || c.Bottom > client.Bottom + tol))
                    {
                        issues.Add(screenName + " [bounds-y] debordement vertical : " + Desc(c) +
                            " bounds=" + c.Bounds + " parent=" + Desc(parent) + " client=" + client);
                    }
                }

                // (d) troncature de texte sur boutons et labels fixes
                if (c is Button && !string.IsNullOrEmpty(c.Text) && c.Width > 0)
                {
                    Size measured = TextRenderer.MeasureText(c.Text.Trim(), c.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                    int avail = c.Width - 6;
                    if (measured.Width > avail)
                    {
                        issues.Add(screenName + " [trunc-btn] bouton tronque : '" + c.Text + "' requis=" + measured.Width + "px dispo=" + avail + "px (width=" + c.Width + ")");
                    }
                }
                else if (c is Label && !string.IsNullOrEmpty(c.Text) && c.Width > 0)
                {
                    Label lbl = (Label)c;
                    if (lbl.AutoEllipsis)
                    {
                        issues.Add(screenName + " [ellipsis] AutoEllipsis interdit sur label fixe : '" + lbl.Text + "'");
                    }
                    bool singleLine = lbl.Text.IndexOf('\n') < 0 && lbl.Height < lbl.Font.Height * 2;
                    if (singleLine && !lbl.AutoSize)
                    {
                        Size measured = TextRenderer.MeasureText(lbl.Text, lbl.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                        int avail = lbl.Width - lbl.Padding.Horizontal + 4;
                        if (measured.Width > avail && lbl.Text.Length <= 48)
                        {
                            issues.Add(screenName + " [trunc-lbl] label tronque : '" + lbl.Text + "' requis=" + measured.Width + "px dispo=" + avail + "px");
                        }
                    }
                }

                // (e) Ui.Field : libelle au-dessus du champ
                if (c is Panel && c.Controls.Count == 2)
                {
                    Label fl = null;
                    Control fi = null;
                    foreach (Control fc in c.Controls)
                    {
                        if (fc is Label && fl == null) fl = (Label)fc;
                        else if ((fc is TextBox || fc is ComboBox || fc is DateTimePicker || fc is NumericUpDown) && fi == null) fi = fc;
                    }
                    if (fl != null && fi != null && fl.Visible && fi.Visible && fl.Left == fi.Left)
                    {
                        if (fl.Bottom > fi.Top + 2)
                        {
                            issues.Add(screenName + " [field] label pas au-dessus du champ : '" + fl.Text + "' label.Bottom=" + fl.Bottom + " input.Top=" + fi.Top);
                        }
                    }
                }

                // (g) DataGridView
                DataGridView dgv = c as DataGridView;
                if (dgv != null)
                {
                    if (dgv.Width <= 60 || dgv.Height <= 60)
                    {
                        issues.Add(screenName + " [grid-size] DataGridView trop petite : " + Desc(dgv) + " (" + dgv.Width + "x" + dgv.Height + ")");
                    }
                    int visCols = 0;
                    Font hf = dgv.ColumnHeadersDefaultCellStyle.Font ?? dgv.Font;
                    foreach (DataGridViewColumn col in dgv.Columns)
                    {
                        if (!col.Visible) continue;
                        visCols++;
                        if (!string.IsNullOrEmpty(col.HeaderText))
                        {
                            Size hm = TextRenderer.MeasureText(col.HeaderText, hf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                            if (col.Width < hm.Width)
                            {
                                issues.Add(screenName + " [grid-hdr] en-tete de colonne tronque : '" + col.HeaderText + "' colWidth=" + col.Width + " requis=" + hm.Width);
                            }
                        }
                    }
                    if (visCols == 0)
                    {
                        issues.Add(screenName + " [grid-cols] DataGridView sans colonne visible : " + Desc(dgv));
                    }
                }
            }

            // (c) recouvrement entre freres visibles > 4 px^2
            if (!(parent is TabControl) && !(parent is SplitContainer))
            {
                for (int i = 0; i < vis.Count; i++)
                {
                    Control a = vis[i];
                    if (IsOverlay(a) || (a is Label && string.IsNullOrEmpty(a.Text))) continue;
                    for (int j = i + 1; j < vis.Count; j++)
                    {
                        Control b = vis[j];
                        if (IsOverlay(b) || (b is Label && string.IsNullOrEmpty(b.Text))) continue;
                        Rectangle inter = Rectangle.Intersect(a.Bounds, b.Bounds);
                        if (inter.Width > 0 && inter.Height > 0 && (inter.Width * inter.Height) > 4)
                        {
                            issues.Add(screenName + " [overlap] recouvrement " + (inter.Width * inter.Height) + "px2 entre " +
                                Desc(a) + " " + a.Bounds + " et " + Desc(b) + " " + b.Bounds);
                        }
                    }
                }
            }

            foreach (Control c in vis)
            {
                if (!(c is DataGridView) && !(c is ComboBox) && !(c is DateTimePicker) && !(c is NumericUpDown))
                    AuditRecursive(c, root, screenName, issues);
            }
        }

        // (f) Verifie que les controles visibles contenant ces textes apparaissent
        // dans cet ordre exact de haut en bas (Top croissant).
        public static List<string> CheckVisualOrder(Control root, string[] expectedPrefixes, string screenName)
        {
            List<string> issues = new List<string>();
            ForceLayout(root);
            List<KeyValuePair<string, int>> found = new List<KeyValuePair<string, int>>();
            List<Control> all = new List<Control>();
            CollectVisible(root, root, all);

            foreach (string prefix in expectedPrefixes)
            {
                Control match = null;
                int bestTop = int.MaxValue;
                foreach (Control c in all)
                {
                    if (string.IsNullOrEmpty(c.Text)) continue;
                    if (c.Text.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        int top = RelativeLocation(c, root).Y;
                        if (top < bestTop) { bestTop = top; match = c; }
                    }
                }
                if (match == null)
                {
                    issues.Add(screenName + " [order-missing] element attendu introuvable ou invisible : '" + prefix + "'");
                }
                else
                {
                    found.Add(new KeyValuePair<string, int>(prefix, bestTop));
                }
            }

            for (int i = 1; i < found.Count; i++)
            {
                if (found[i].Value < found[i - 1].Value)
                {
                    issues.Add(screenName + " [order] ordre inverse : '" + found[i - 1].Key + "' (Top=" + found[i - 1].Value +
                        ") devrait etre au-dessus de '" + found[i].Key + "' (Top=" + found[i].Value + ")");
                }
            }
            return issues;
        }

        private static void CollectVisible(Control parent, Control root, List<Control> acc)
        {
            foreach (Control c in parent.Controls)
            {
                if (!c.Visible) continue;
                if (parent is TabControl && ((TabControl)parent).SelectedTab != c) continue;
                acc.Add(c);
                CollectVisible(c, root, acc);
            }
        }

        private static string Desc(Control c)
        {
            string t = string.IsNullOrEmpty(c.Text) ? "" : ("'" + (c.Text.Length > 28 ? c.Text.Substring(0, 28) + "…" : c.Text) + "'");
            string n = string.IsNullOrEmpty(c.Name) ? "" : ("#" + c.Name);
            return c.GetType().Name + n + (t.Length > 0 ? "(" + t + ")" : "");
        }

        public static void SaveShot(Control root, string path)
        {
            ForceLayout(root);
            int w = Math.Max(1, root.Width);
            int h = Math.Max(1, root.Height);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (Bitmap bmp = new Bitmap(w, h))
            {
                root.DrawToBitmap(bmp, new Rectangle(0, 0, w, h));
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }

    public static partial class Tests
    {
        // Genere un STL binaire fictif : sphere deformee de 1 152 triangles (24x24 quads x 2).
        internal static byte[] BuildSyntheticDentalStl()
        {
            int lat = 24;
            int lon = 24;
            int triCount = lat * lon * 2; // 1152 triangles
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms, Encoding.ASCII))
            {
                byte[] header = new byte[80];
                byte[] tag = Encoding.ASCII.GetBytes("Etabli fictitious dental arch test mesh");
                Array.Copy(tag, header, Math.Min(tag.Length, 80));
                w.Write(header);
                w.Write((uint)triCount);
                for (int i = 0; i < lat; i++)
                {
                    double th0 = Math.PI * i / lat;
                    double th1 = Math.PI * (i + 1) / lat;
                    for (int j = 0; j < lon; j++)
                    {
                        double ph0 = 2.0 * Math.PI * j / lon;
                        double ph1 = 2.0 * Math.PI * (j + 1) / lon;
                        float[] p00 = DentalPt(th0, ph0);
                        float[] p10 = DentalPt(th1, ph0);
                        float[] p11 = DentalPt(th1, ph1);
                        float[] p01 = DentalPt(th0, ph1);
                        WriteTri(w, p00, p10, p11);
                        WriteTri(w, p00, p11, p01);
                    }
                }
                return ms.ToArray();
            }
        }

        private static float[] DentalPt(double th, double ph)
        {
            double r = 10.0 + 1.8 * Math.Sin(3.0 * th) * Math.Cos(2.0 * ph);
            float x = (float)(r * Math.Sin(th) * Math.Cos(ph) * 1.4);
            float y = (float)(r * Math.Sin(th) * Math.Sin(ph));
            float z = (float)(r * Math.Cos(th) * 0.75);
            return new float[] { x, y, z };
        }

        private static void WriteTri(BinaryWriter w, float[] a, float[] b, float[] c)
        {
            w.Write(0f); w.Write(0f); w.Write(1f);
            w.Write(a[0]); w.Write(a[1]); w.Write(a[2]);
            w.Write(b[0]); w.Write(b[1]); w.Write(b[2]);
            w.Write(c[0]); w.Write(c[1]); w.Write(c[2]);
            w.Write((ushort)0);
        }

        // Monte un jeu de donnees fictif riche pour les tests layout et les captures.
        private static void SeedLayoutDataset(out Travail work, out LigneTravail line, out FichierRef stlFile)
        {
            Client c = StdSetup();
            Store.Data.Settings.RaisonSociale = "Laboratoire Fictif Prothèse";
            Store.Data.Settings.Ville = "Lyon";
            Store.Data.Settings.Siret = "12345678900011";
            Store.InstallSampleCatalog();
            Produit prod = AddProduit("COUR-ZIR-LAY", "Couronne zircone fictive", 12000, true, false, 48, "dent");
            Materiau mat = AddMateriau("Zircone Fictive HT", "ZIR-HT", true);
            Lot lot = AddLot(mat, "LOT-2026-01", "2028-06-30", 50000);
            work = MkWork(c, prod, "36");
            string wId = work.Id;
            Store.GenerateTasks(wId);
            Store.UseLot(wId, "", lot.Id, 1000, "test");
            line = Store.Data.Lignes.First(l => l.TravailId == wId);
            byte[] stlBytes = BuildSyntheticDentalStl();
            stlFile = Store.ImportFileBytes("arcade-fictive.stl", stlBytes, wId, "scan3d");
            // Second travail livre + facture + avoir pour peupler Livraisons & Facturation
            Travail w2 = MkWork(c, prod, "16");
            Store.SetWorkStatus(w2.Id, "planifie", "");
            Store.SetWorkStatus(w2.Id, "en_cours", "");
            Store.SetWorkStatus(w2.Id, "controle", "");
            Store.SetWorkStatus(w2.Id, "pret", "");
            BonLivraison bl = Store.CreateBonLivraison(c.Id, new List<string> { w2.Id });
            Store.DeliverBon(bl, "remis");
            Facture fa = Store.DraftMonthlyInvoice(c.Id, Clock.Now().ToString("yyyy-MM"));
            Store.IssueInvoice(fa);
            FactureLigne refL = fa.Lignes[0];
            Store.CreateCreditNote(fa.Id, new List<FactureLigne>
            {
                new FactureLigne
                {
                    Designation = "Geste commercial fictif",
                    Quantite = 1,
                    PrixHtCents = Math.Min(2000, refL.TotalHtCents),
                    TvaBp = refL.TvaBp,
                    RegimeTva = refL.RegimeTva,
                    MentionTva = refL.MentionTva
                }
            }, "Remise commerciale");
            Store.Save();
        }

        private static void AuditAllScreens(bool scale150, string shotsDir, string tag)
        {
            Travail work;
            LigneTravail line;
            FichierRef stlFile;
            SeedLayoutDataset(out work, out line, out stlFile);
            string suffix = scale150 ? "-150.png" : "-100.png";

            // 1) Les 12 pages principales
            KeyValuePair<string, Func<UserControl>>[] pages = new KeyValuePair<string, Func<UserControl>>[]
            {
                new KeyValuePair<string, Func<UserControl>>("page-today", delegate { TodayPage p = new TodayPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-works", delegate { WorkListPage p = new WorkListPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-prod", delegate { ProductionPage p = new ProductionPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-recep", delegate { ReceptionPage p = new ReceptionPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-clients", delegate { ClientsPage p = new ClientsPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-catalog", delegate { CatalogPage p = new CatalogPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-materials", delegate { MaterialsPage p = new MaterialsPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-delivery", delegate { DeliveryPage p = new DeliveryPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-billing", delegate { BillingPage p = new BillingPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-stats", delegate { StatsPage p = new StatsPage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-exchange", delegate { ExchangePage p = new ExchangePage(); p.RefreshData(); return p; }),
                new KeyValuePair<string, Func<UserControl>>("page-settings", delegate { SettingsPage p = new SettingsPage(); p.RefreshData(); return p; })
            };

            foreach (KeyValuePair<string, Func<UserControl>> kv in pages)
            {
                using (UserControl uc = kv.Value())
                using (Control host = LayoutAudit.HostControl(uc, scale150))
                {
                    List<string> iss = LayoutAudit.Audit(host, kv.Key + (scale150 ? "@150" : "@100"));
                    // Auditer aussi chaque onglet interne des pages multi-onglets
                    TabControl innerTc = FindTabControl(uc);
                    if (innerTc != null && innerTc.TabPages.Count > 1)
                    {
                        for (int ti = 0; ti < innerTc.TabPages.Count; ti++)
                        {
                            innerTc.SelectedIndex = ti;
                            LayoutAudit.ForceLayout(host);
                            iss.AddRange(LayoutAudit.Audit(host, kv.Key + "/tab:" + innerTc.TabPages[ti].Text + (scale150 ? "@150" : "@100")));
                        }
                        innerTc.SelectedIndex = 0;
                        LayoutAudit.ForceLayout(host);
                    }
                    Check(iss.Count == 0, tag + " " + kv.Key + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                    // U11 : DeliveryPage affiche par defaut les BL deja livres ("Tous" selectionne, ligne "Livré")
                    if (kv.Key == "page-delivery")
                    {
                        Control[] foundG = uc.Controls.Find("delivery.grid", true);
                        DataGridView dg = foundG.Length > 0 ? foundG[0] as DataGridView : FindControlOfType<DataGridView>(uc);
                        bool hasDelivered = false;
                        if (dg != null)
                        {
                            foreach (DataGridViewRow row in dg.Rows)
                            {
                                foreach (DataGridViewCell cell in row.Cells)
                                {
                                    if (cell.Value != null && cell.Value.ToString().IndexOf("Livré", StringComparison.OrdinalIgnoreCase) >= 0)
                                        hasDelivered = true;
                                }
                            }
                        }
                        Check(hasDelivered, tag + " U11 DeliveryPage affiche les BL livrés par défaut (filtre Tous)");
                    }
                    // U13 : BillingPage affiche un montant negatif sur la ligne d'avoir
                    if (kv.Key == "page-billing")
                    {
                        Control[] foundG = uc.Controls.Find("bill.grid", true);
                        DataGridView bg = foundG.Length > 0 ? foundG[0] as DataGridView : FindControlOfType<DataGridView>(uc);
                        bool hasNegativeCredit = false;
                        if (bg != null)
                        {
                            foreach (DataGridViewRow row in bg.Rows)
                            {
                                bool isAvoir = false;
                                bool hasNeg = false;
                                foreach (DataGridViewCell cell in row.Cells)
                                {
                                    string sv = cell.Value != null ? cell.Value.ToString() : "";
                                    if (sv.IndexOf("avoir", StringComparison.OrdinalIgnoreCase) >= 0) isAvoir = true;
                                    if (sv.StartsWith("-")) hasNeg = true;
                                }
                                if (isAvoir && hasNeg) hasNegativeCredit = true;
                            }
                        }
                        Check(hasNegativeCredit, tag + " U13 BillingPage affiche les avoirs en montant négatif");
                    }
                    if (shotsDir != null) LayoutAudit.SaveShot(host, Path.Combine(shotsDir, kv.Key + suffix));
                }
            }

            // 2) WorkForm (chaque onglet)
            using (WorkForm wf = new WorkForm(work.Id))
            using (Control host = LayoutAudit.HostControl(wf, scale150))
            {
                List<string> iss = new List<string>();
                TabControl tc = FindTabControl(wf);
                if (tc != null)
                {
                    for (int ti = 0; ti < tc.TabPages.Count; ti++)
                    {
                        tc.SelectedIndex = ti;
                        LayoutAudit.ForceLayout(host);
                        iss.AddRange(LayoutAudit.Audit(host, "WorkForm/" + tc.TabPages[ti].Text + (scale150 ? "@150" : "@100")));
                    }
                    tc.SelectedIndex = 0;
                    LayoutAudit.ForceLayout(host);
                }
                else
                {
                    iss.AddRange(LayoutAudit.Audit(host, "WorkForm" + (scale150 ? "@150" : "@100")));
                }
                Check(iss.Count == 0, tag + " WorkForm" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(host, Path.Combine(shotsDir, "work-form" + suffix));
            }

            // 3) LoginForm (U4 + ordre visuel)
            using (LoginForm lf = new LoginForm(false))
            {
                LayoutAudit.PrepareForm(lf, scale150);
                List<string> iss = LayoutAudit.Audit(lf, "LoginForm" + (scale150 ? "@150" : "@100"));
                iss.AddRange(LayoutAudit.CheckVisualOrder(lf, new string[] { "Établi", "Utilisateur", "Mot de passe" }, "LoginForm"));
                Check(iss.Count == 0, tag + " LoginForm" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(lf, Path.Combine(shotsDir, "login" + suffix));
            }

            // 4) PassphrasePrompt (U4 + ordre visuel)
            using (PassphrasePrompt pp = new PassphrasePrompt())
            {
                LayoutAudit.PrepareForm(pp, scale150);
                List<string> iss = LayoutAudit.Audit(pp, "PassphrasePrompt" + (scale150 ? "@150" : "@100"));
                iss.AddRange(LayoutAudit.CheckVisualOrder(pp, new string[] { "phrase de récupération", "Déverrouiller" }, "PassphrasePrompt"));
                Check(iss.Count == 0, tag + " PassphrasePrompt" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
            }

            // 5) FirstRunWizard — 6 etapes (U1-U3 + ordres visuels)
            string wizDir = Path.Combine(_root, "wiz-layout-" + (scale150 ? "150" : "100") + "-" + Guid.NewGuid().ToString("N").Substring(0, 4));
            Directory.CreateDirectory(wizDir);
            string savedRoot = Boot.RootDir;
            string savedData = Boot.DataFolder;
            string savedStoreDir = Store.DataDir;
            try
            {
                Boot.RootDir = wizDir;
                Boot.DataFolder = wizDir;
                Store.DataDir = wizDir;
                using (FirstRunWizard wiz = new FirstRunWizard())
                {
                    LayoutAudit.PrepareForm(wiz, scale150);
                    FieldInfo stepF = typeof(FirstRunWizard).GetField("_step", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo bodyF = typeof(FirstRunWizard).GetField("_body", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo showStep = typeof(FirstRunWizard).GetMethod("ShowStep", BindingFlags.Instance | BindingFlags.NonPublic);
                    // Injecter une phrase fictive pour etapes 3-4 (indices 3 et 4)
                    FieldInfo phraseF = typeof(FirstRunWizard).GetField("_passphrase", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo phraseBoxF = typeof(FirstRunWizard).GetField("_phrase", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (phraseF != null && string.IsNullOrEmpty((string)phraseF.GetValue(wiz)))
                    {
                        string demoPhrase = "arbre beton calme dense email fibre galet herbe image jauge lacet marin";
                        phraseF.SetValue(wiz, demoPhrase);
                        TextBox pb = phraseBoxF != null ? phraseBoxF.GetValue(wiz) as TextBox : null;
                        if (pb != null) pb.Text = demoPhrase;
                    }
                    string[][] expectedOrders = new string[][]
                    {
                        new string[] { "Dossier des données", "chiffrement" },
                        new string[] { "Raison sociale", "Forme juridique", "SIRET", "Adresse", "Code postal", "Ville", "Téléphone", "Email" },
                        new string[] { "Identifiant", "Nom affiché", "Initiales", "Mot de passe", "Confirmez" },
                        new string[] { "Copier", "noté" },
                        new string[] { "Mot n°", "Mot n°" },
                        new string[] { "scans", "catalogue d'exemple" }
                    };
                    for (int st = 0; st < 6; st++)
                    {
                        if (stepF != null) stepF.SetValue(wiz, st);
                        if (showStep != null) showStep.Invoke(wiz, null);
                        if (scale150 && bodyF != null)
                        {
                            Control wizBody = bodyF.GetValue(wiz) as Control;
                            if (wizBody != null) LayoutAudit.ScaleChildren150(wizBody);
                        }
                        LayoutAudit.ForceLayout(wiz);
                        string sName = "Wizard-step" + (st + 1) + (scale150 ? "@150" : "@100");
                        List<string> iss = LayoutAudit.Audit(wiz, sName);
                        if (st != 4)
                        {
                            iss.AddRange(LayoutAudit.CheckVisualOrder(wiz, expectedOrders[st], sName));
                        }
                        else
                        {
                            // Etape 5 : deux libelles "Mot n°" visibles et ordonnes
                            List<Control> motLbls = new List<Control>();
                            FindLabelsContaining(wiz, "Mot n°", motLbls);
                            if (motLbls.Count < 2) iss.Add(sName + " [order] 2 libelles 'Mot n°' attendus, trouves=" + motLbls.Count);
                        }
                        Check(iss.Count == 0, tag + " " + sName + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                        if (shotsDir != null) LayoutAudit.SaveShot(wiz, Path.Combine(shotsDir, "wizard-step-" + (st + 1) + suffix));
                    }
                }
            }
            finally
            {
                Boot.RootDir = savedRoot;
                Boot.DataFolder = savedData;
                Store.DataDir = savedStoreDir;
            }

            // 6) QuickEntryDialog (U12 + ordre visuel)
            using (QuickEntryDialog qe = new QuickEntryDialog())
            {
                LayoutAudit.PrepareForm(qe, scale150);
                List<string> iss = LayoutAudit.Audit(qe, "QuickEntryDialog" + (scale150 ? "@150" : "@100"));
                iss.AddRange(LayoutAudit.CheckVisualOrder(qe, new string[] { "Exemple :", "Lignes :", "Créer (Entrée)" }, "QuickEntryDialog-order"));
                Check(iss.Count == 0, tag + " QuickEntryDialog" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
            }

            // 7) CommandPalette, LineEditorDialog, WorkPickerDialog
            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, scale150);
                List<string> issMf = LayoutAudit.Audit(mf, "MainForm" + (scale150 ? "@150" : "@100"));
                // U9 : logo "Établi" au-dessus des entrees de navigation dans la barre laterale
                issMf.AddRange(LayoutAudit.CheckVisualOrder(mf, new string[] { "Établi", "Aujourd'hui", "Paramètres" }, "MainForm-sidebar"));
                Check(issMf.Count == 0, tag + " MainForm" + (issMf.Count > 0 ? " -> " + string.Join(" | ", issMf.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(mf, Path.Combine(shotsDir, "main-form" + suffix));

                using (CommandPalette cp = new CommandPalette(mf))
                {
                    LayoutAudit.PrepareForm(cp, scale150);
                    List<string> iss = LayoutAudit.Audit(cp, "CommandPalette" + (scale150 ? "@150" : "@100"));
                    Check(iss.Count == 0, tag + " CommandPalette" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                }
            }

            using (LineEditorDialog le = new LineEditorDialog(line))
            {
                LayoutAudit.PrepareForm(le, scale150);
                List<string> iss = LayoutAudit.Audit(le, "LineEditorDialog" + (scale150 ? "@150" : "@100"));
                Check(iss.Count == 0, tag + " LineEditorDialog" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
            }

            using (WorkPickerDialog wp = new WorkPickerDialog())
            {
                LayoutAudit.PrepareForm(wp, scale150);
                List<string> iss = LayoutAudit.Audit(wp, "WorkPickerDialog" + (scale150 ? "@150" : "@100"));
                Check(iss.Count == 0, tag + " WorkPickerDialog" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
            }

            // 8) ScanViewerForm (1 vue et 2 vues, U7)
            using (ScanViewerForm sv1 = new ScanViewerForm(stlFile, null))
            {
                LayoutAudit.PrepareForm(sv1, scale150);
                List<string> iss = LayoutAudit.Audit(sv1, "ScanViewerForm-1" + (scale150 ? "@150" : "@100"));
                SplitContainer sc = FindControlOfType<SplitContainer>(sv1);
                if (sc != null && !sc.Panel2Collapsed)
                    iss.Add("ScanViewerForm-1 [U7] Panel2Collapsed doit etre true en mode 1 vue");
                View3D mv = FindControlOfType<View3D>(sv1);
                if (mv != null)
                {
                    RectangleF pb = mv.ProjectedBounds();
                    float refDim = Math.Min(mv.Width, mv.Height);
                    float occ = Math.Max(pb.Width, pb.Height) / Math.Max(1f, refDim);
                    if (occ < 0.60f || occ > 0.95f)
                        iss.Add("ScanViewerForm-1 [U7] ProjectedBounds hors [0.60,0.95] : occ=" + occ.ToString("0.00") + " (" + pb + " sur " + mv.Size + ")");
                }
                Check(iss.Count == 0, tag + " ScanViewerForm-1" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(sv1, Path.Combine(shotsDir, "viewer-3d-single" + suffix));
            }
            using (ScanViewerForm sv2 = new ScanViewerForm(stlFile, stlFile))
            {
                LayoutAudit.PrepareForm(sv2, scale150);
                List<string> iss = LayoutAudit.Audit(sv2, "ScanViewerForm-2" + (scale150 ? "@150" : "@100"));
                SplitContainer sc = FindControlOfType<SplitContainer>(sv2);
                if (sc != null && sc.Panel2Collapsed)
                    iss.Add("ScanViewerForm-2 [U7] Panel2Collapsed doit etre false en mode comparaison");
                Check(iss.Count == 0, tag + " ScanViewerForm-2" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(sv2, Path.Combine(shotsDir, "viewer-3d-compare" + suffix));
            }

            // 9) AtelierForm (U5 — jumelage + ecran principal)
            string atDir = Path.Combine(_root, "atelier-layout-" + (scale150 ? "150" : "100") + "-" + Guid.NewGuid().ToString("N").Substring(0, 4));
            Directory.CreateDirectory(atDir);
            string savedAtRoot = Boot.RootDir;
            try
            {
                Boot.RootDir = atDir;
                using (AtelierForm af = new AtelierForm())
                {
                    LayoutAudit.PrepareForm(af, scale150);
                    List<string> iss = LayoutAudit.Audit(af, "AtelierForm" + (scale150 ? "@150" : "@100"));
                    iss.AddRange(LayoutAudit.CheckVisualOrder(af, new string[] { "Jumelage", "Phrase de protection", "Fichier de jumelage", "Jumeler" }, "AtelierForm-pair"));
                    Check(iss.Count == 0, tag + " AtelierForm" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                    if (shotsDir != null) LayoutAudit.SaveShot(af, Path.Combine(shotsDir, "atelier-pairing" + suffix));
                }

                // Ecran principal d'atelier (avec jumelage importe)
                Store.SetAtelierPin(_uTech.Id, "1234");
                string pairFile = Path.Combine(atDir, "test.etpair");
                Atelier.BuildPairingFile("phrase-atelier-test", pairFile);
                Atelier.ImportPairing(pairFile, "phrase-atelier-test");
                using (AtelierForm afMain = new AtelierForm())
                {
                    LayoutAudit.PrepareForm(afMain, scale150);
                    List<string> iss = LayoutAudit.Audit(afMain, "AtelierForm-main" + (scale150 ? "@150" : "@100"));
                    iss.AddRange(LayoutAudit.CheckVisualOrder(afMain, new string[] { "Pointage atelier", "Opérateur", "Numéro de travail" }, "AtelierForm-main-order"));
                    Check(iss.Count == 0, tag + " AtelierForm-main" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                    if (shotsDir != null) LayoutAudit.SaveShot(afMain, Path.Combine(shotsDir, "atelier-main" + suffix));
                }
            }
            finally
            {
                Boot.RootDir = savedAtRoot;
            }
        }

        private static void FindLabelsContaining(Control root, string text, List<Control> acc)
        {
            foreach (Control c in root.Controls)
            {
                if (!c.Visible) continue;
                if (c is Label && c.Text != null && c.Text.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) acc.Add(c);
                FindLabelsContaining(c, text, acc);
            }
        }

        private static T FindControlOfType<T>(Control root) where T : Control
        {
            foreach (Control c in root.Controls)
            {
                if (c is T) return (T)c;
                T found = FindControlOfType<T>(c);
                if (found != null) return found;
            }
            return null;
        }

        private static void T74Layout100()
        {
            AuditAllScreens(false, null, "T74");
        }

        private static void T75Layout150()
        {
            AuditAllScreens(true, null, "T75");
        }

        // T76 : test negatif du harnais — doit detecter les 3 defauts v1.0.0
        private static void T76LayoutAuditNegative()
        {
            using (Form bad = new TvForm())
            {
                bad.ClientSize = new Size(640, 420);
                // Defaut 1 : brand Top ajoute AVANT body Fill => Fill recouvre Top !
                Label brand = new Label { Text = "Établi", Dock = DockStyle.Top, Height = 40, Font = new Font("Segoe UI", 14f, FontStyle.Bold) };
                bad.Controls.Add(brand);
                Panel body = new Panel { Dock = DockStyle.Fill };
                bad.Controls.Add(body);
                // Defaut 2 : 3 Dock=Top ajoutes dans l'ordre visuel => empiles a l'envers !
                Label l1 = new Label { Text = "Premier champ", Dock = DockStyle.Top, Height = 24, AutoSize = false };
                Label l2 = new Label { Text = "Deuxième champ", Dock = DockStyle.Top, Height = 24, AutoSize = false };
                Label l3 = new Label { Text = "Troisième champ", Dock = DockStyle.Top, Height = 24, AutoSize = false };
                body.Controls.Add(l1);
                body.Controls.Add(l2);
                body.Controls.Add(l3);
                // Defaut 3 : bouton 75 px avec long libelle => troncature !
                Button trunc = new Button { Text = "Créer un travail depuis ce fichier", AutoSize = false, Width = 75, Height = 32, Location = new Point(10, 120) };
                body.Controls.Add(trunc);

                LayoutAudit.PrepareForm(bad, false);
                List<string> issues = LayoutAudit.Audit(bad, "BadV100");
                issues.AddRange(LayoutAudit.CheckVisualOrder(bad, new string[] { "Premier champ", "Deuxième champ", "Troisième champ" }, "BadV100"));

                bool caughtOverlap = issues.Any(s => s.Contains("[overlap]"));
                bool caughtOrder = issues.Any(s => s.Contains("[order]"));
                bool caughtTrunc = issues.Any(s => s.Contains("[trunc-btn]"));
                Check(caughtOverlap, "T76 harnais detecte le recouvrement brand/Fill v1.0.0");
                Check(caughtOrder, "T76 harnais detecte l'ordre inverse des Dock=Top v1.0.0");
                Check(caughtTrunc, "T76 harnais detecte la troncature du bouton 75px v1.0.0");
            }
        }

        internal static int RunShots(string outDir)
        {
            _pwHash = Pbkdf2.HashPassword("Etabli-2026-A");
            _root = Path.Combine(Path.GetTempPath(), "etabli-shots-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(_root);
            Directory.CreateDirectory(outDir);
            try
            {
                AuditAllScreens(false, outDir, "SHOTS-100");
                AuditAllScreens(true, outDir, "SHOTS-150");
                Console.WriteLine("Captures enregistrees dans : " + outDir + " (" + Directory.GetFiles(outDir, "*.png").Length + " PNG)");
                return 0;
            }
            finally
            {
                Cleanup();
            }
        }
    }
}
