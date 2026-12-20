// Établi — AGPL-3.0
// Harnais de layout automatique (T74 100%, T75 150%, T76 negatif, T87-T89)
// et export de captures reelles sans vol de focus (--shots <dir>) via PrintWindow.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Etabli;

namespace Etabli.Tests
{
    internal static class LayoutAudit
    {
        private const int SW_HIDE = 0;
        private const int SW_SHOWNOACTIVATE = 4;
        private const uint PW_RENDERFULLCONTENT = 2;

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        [DllImport("user32.dll")]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

        private const uint RDW_INVALIDATE = 0x0001;
        private const uint RDW_ERASE = 0x0004;
        private const uint RDW_ALLCHILDREN = 0x0080;
        private const uint RDW_UPDATENOW = 0x0100;
        private const uint RDW_FRAME = 0x0400;

        public static readonly Dictionary<string, uint> ShotDpis = new Dictionary<string, uint>();
        public static uint LastCapturedDpi = 96;

        public static uint GetSystemDpi()
        {
            try
            {
                uint d = GetDpiForSystem();
                if (d > 0) return d;
            }
            catch { }
            return 96;
        }

        public static bool IsStrict150Dpi(uint dpi)
        {
            return dpi >= 143 && dpi <= 145;
        }

        public static int ProbeDpi150Child()
        {
            uint dpi = 0;
            if (Environment.GetEnvironmentVariable("ETABLI_TEST_FORCE_96_DPI") == "1")
            {
                dpi = 96;
                Console.WriteLine("DPI=" + dpi);
                return 0;
            }
            using (NoActivateHostForm f = new NoActivateHostForm(false))
            {
                f.ClientSize = new Size(320, 200);
                f.Location = new Point(0, 0);
                ShowWindow(f.Handle, SW_SHOWNOACTIVATE);
                Application.DoEvents();
                dpi = GetWindowDpi(f);
                ShowWindow(f.Handle, SW_HIDE);
            }
            Console.WriteLine("DPI=" + dpi);
            return 0;
        }

        public static uint MeasureReal150DpiViaChild()
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = Application.ExecutablePath;
            psi.Arguments = "--probe-dpi-150";
            psi.UseShellExecute = false;
            psi.RedirectStandardOutput = true;
            psi.CreateNoWindow = true;
            using (Process p = Process.Start(psi))
            {
                string stdout = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                foreach (string line in stdout.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (line.StartsWith("DPI=", StringComparison.Ordinal))
                    {
                        uint v;
                        if (uint.TryParse(line.Substring(4).Trim(), out v)) return v;
                    }
                }
            }
            return 0;
        }

        public static uint MeasureProbeWindowDpi()
        {
            uint dpi = 0;
            using (NoActivateHostForm f = new NoActivateHostForm(false))
            {
                f.ClientSize = new Size(320, 200);
                f.Location = new Point(0, 0);
                ShowWindow(f.Handle, SW_SHOWNOACTIVATE);
                Application.DoEvents();
                dpi = GetWindowDpi(f);
                ShowWindow(f.Handle, SW_HIDE);
            }
            return dpi;
        }

        private sealed class NoActivateHostForm : Form
        {
            private const int WM_GETMINMAXINFO = 0x0024;

            [StructLayout(LayoutKind.Sequential)]
            private struct POINT { public int x, y; }

            [StructLayout(LayoutKind.Sequential)]
            private struct MINMAXINFO
            {
                public POINT ptReserved;
                public POINT ptMaxSize;
                public POINT ptMaxPosition;
                public POINT ptMinTrackSize;
                public POINT ptMaxTrackSize;
            }

            public NoActivateHostForm() : this(false) { }

            public NoActivateHostForm(bool dpiScale)
            {
                if (dpiScale)
                {
                    AutoScaleDimensions = new SizeF(96F, 96F);
                    AutoScaleMode = AutoScaleMode.Dpi;
                }
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                Location = new Point(0, 0);
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                    return cp;
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_GETMINMAXINFO)
                {
                    try
                    {
                        MINMAXINFO mmi = (MINMAXINFO)Marshal.PtrToStructure(m.LParam, typeof(MINMAXINFO));
                        mmi.ptMaxSize.x = 4096;
                        mmi.ptMaxSize.y = 4096;
                        mmi.ptMaxTrackSize.x = 4096;
                        mmi.ptMaxTrackSize.y = 4096;
                        Marshal.StructureToPtr(mmi, m.LParam, true);
                    }
                    catch { }
                }
                base.WndProc(ref m);
            }
        }

        private static readonly List<KeyValuePair<WeakReference, float>> _scaleState = new List<KeyValuePair<WeakReference, float>>();

        private static float GetAppliedScale(Control c)
        {
            for (int i = _scaleState.Count - 1; i >= 0; i--)
            {
                object target = _scaleState[i].Key.Target;
                if (target == null)
                {
                    _scaleState.RemoveAt(i);
                    continue;
                }
                if (object.ReferenceEquals(target, c)) return _scaleState[i].Value;
            }
            return 1.0f;
        }

        private static void SetAppliedScale(Control c, float factor)
        {
            for (int i = _scaleState.Count - 1; i >= 0; i--)
            {
                object target = _scaleState[i].Key.Target;
                if (target == null)
                {
                    _scaleState.RemoveAt(i);
                    continue;
                }
                if (object.ReferenceEquals(target, c))
                {
                    _scaleState[i] = new KeyValuePair<WeakReference, float>(_scaleState[i].Key, factor);
                    return;
                }
            }
            _scaleState.Add(new KeyValuePair<WeakReference, float>(new WeakReference(c), factor));
        }

        public static uint GetWindowDpi(Form f)
        {
            if (f == null) return 96;
            try
            {
                uint dpi = GetDpiForWindow(f.Handle);
                if (dpi > 0) return dpi;
            }
            catch { }
            return 96;
        }

        public static Bitmap CaptureRealBitmap(Form f)
        {
            if (f == null) return null;
            ForceLayout(f);
            bool wasVisible = f.Visible;
            if (!f.TopLevel)
            {
                // Si le formulaire est heberge en enfant (PrepareForm), passer par un hote NoActivate
                Control origParent = f.Parent;
                DockStyle origDock = f.Dock;
                Rectangle origBounds = f.Bounds;
                FormBorderStyle origBorder = f.FormBorderStyle;
                using (NoActivateHostForm host = new NoActivateHostForm())
                {
                    if (f.BackColor != Color.Transparent) host.BackColor = f.BackColor;
                    host.ClientSize = new Size(Math.Max(1, f.Width), Math.Max(1, f.Height));
                    if (origParent != null) origParent.Controls.Remove(f);
                    f.Dock = DockStyle.Fill;
                    host.Controls.Add(f);
                    Bitmap bmp = CaptureTopLevelBitmap(host);
                    host.Controls.Remove(f);
                    f.FormBorderStyle = origBorder;
                    f.Dock = origDock;
                    f.Bounds = origBounds;
                    if (origParent != null) origParent.Controls.Add(f);
                    f.Visible = wasVisible;
                    return bmp;
                }
            }
            return CaptureTopLevelBitmap(f);
        }

        private static void UpdateRecursive(Control c)
        {
            if (c == null || !c.Visible) return;
            c.Invalidate(true);
            c.Update();
            foreach (Control ch in c.Controls) UpdateRecursive(ch);
        }

        private static Bitmap CaptureTopLevelBitmap(Form f)
        {
            IntPtr h = f.Handle;
            bool wasVis = f.Visible;
            FormStartPosition origStart = f.StartPosition;
            if (!wasVis)
            {
                f.StartPosition = FormStartPosition.Manual;
                if (f.Left < -1000 || f.Top < -1000) f.Location = new Point(0, 0);
                ShowWindow(h, SW_SHOWNOACTIVATE);
            }
            ForceLayout(f);
            Application.DoEvents();
            RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME);
            UpdateRecursive(f);
            Application.DoEvents();
            RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME);
            LastCapturedDpi = GetWindowDpi(f);

            int w = Math.Max(1, f.Width);
            int hPx = Math.Max(1, f.Height);
            Bitmap bmp = new Bitmap(w, hPx);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(f.BackColor != Color.Transparent ? f.BackColor : Theme.Bg);
                IntPtr hdc = g.GetHdc();
                bool ok = false;
                try
                {
                    ok = PrintWindow(h, hdc, PW_RENDERFULLCONTENT);
                    if (!ok) ok = PrintWindow(h, hdc, 0);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }
                if (!ok) f.DrawToBitmap(bmp, new Rectangle(0, 0, w, hPx));
            }
            if (!wasVis)
            {
                ShowWindow(h, SW_HIDE);
                f.StartPosition = origStart;
            }
            return bmp;
        }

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
            ApplyScale(root, 1.5f);
        }

        public static void ApplyScale(Control root, float factor)
        {
            if (root == null || factor <= 0.05f) return;
            List<ScaleSnapshot> snaps = new List<ScaleSnapshot>();
            CollectScaleSnapshots(root, root, snaps);

            // 1) Mettre a l'echelle uniquement les polices explicites (et la racine si 1.0x),
            //    a partir du snapshot pris AVANT toute mutation, pour ne jamais multiplier
            //    en cascade une police heritee.
            foreach (ScaleSnapshot s in snaps)
            {
                float delta = factor / s.CurrentScale;
                if (Math.Abs(delta - 1.0f) < 0.01f) continue;
                bool scaleOwnFont = s.IsExplicitFont || object.ReferenceEquals(s.Ctrl, root) || s.Ctrl.Parent == null;
                if (scaleOwnFont && s.SnapshotFont != null)
                {
                    try
                    {
                        s.Ctrl.Font = new Font(s.SnapshotFont.FontFamily, s.SnapshotFont.Size * delta, s.SnapshotFont.Style, s.SnapshotFont.Unit);
                    }
                    catch { }
                }
                DataGridView g = s.Ctrl as DataGridView;
                if (g != null)
                {
                    try
                    {
                        if (g.DefaultCellStyle.Font != null)
                            g.DefaultCellStyle.Font = new Font(g.DefaultCellStyle.Font.FontFamily, g.DefaultCellStyle.Font.Size * delta, g.DefaultCellStyle.Font.Style);
                        if (g.ColumnHeadersDefaultCellStyle.Font != null)
                            g.ColumnHeadersDefaultCellStyle.Font = new Font(g.ColumnHeadersDefaultCellStyle.Font.FontFamily, g.ColumnHeadersDefaultCellStyle.Font.Size * delta, g.ColumnHeadersDefaultCellStyle.Font.Style);
                        g.ColumnHeadersHeight = (int)Math.Ceiling(g.ColumnHeadersHeight * delta);
                        g.RowTemplate.Height = (int)Math.Ceiling(g.RowTemplate.Height * delta);
                    }
                    catch { }
                }
            }

            // 2) Mettre a l'echelle les dimensions des sous-arbres pas encore a 'factor'
            ScaleUnscaledSubtrees(root, factor);

            // 3) Enregistrer l'echelle appliquee
            foreach (ScaleSnapshot s in snaps) SetAppliedScale(s.Ctrl, factor);
            ForceLayout(root);
        }

        public static void ScaleChildren150(Control parent)
        {
            if (parent == null) return;
            ApplyScale(parent, 1.5f);
        }

        private sealed class ScaleSnapshot
        {
            public Control Ctrl;
            public Font SnapshotFont;
            public bool IsExplicitFont;
            public float CurrentScale;
        }

        private static bool HasExplicitFont(Control c)
        {
            try
            {
                PropertyDescriptor pd = TypeDescriptor.GetProperties(c)["Font"];
                if (pd != null) return pd.ShouldSerializeValue(c);
            }
            catch { }
            return c.Parent == null || !object.ReferenceEquals(c.Font, c.Parent.Font);
        }

        private static void CollectScaleSnapshots(Control c, Control root, List<ScaleSnapshot> acc)
        {
            if (c == null) return;
            ScaleSnapshot s = new ScaleSnapshot();
            s.Ctrl = c;
            s.SnapshotFont = c.Font;
            s.IsExplicitFont = HasExplicitFont(c);
            s.CurrentScale = GetAppliedScale(c);
            acc.Add(s);
            foreach (Control ch in c.Controls) CollectScaleSnapshots(ch, root, acc);
        }

        private static void ScaleUnscaledSubtrees(Control c, float factor)
        {
            if (c == null) return;
            float cur = GetAppliedScale(c);
            float delta = factor / cur;
            if (Math.Abs(delta - 1.0f) >= 0.01f)
            {
                c.Scale(new SizeF(delta, delta));
                return;
            }
            foreach (Control ch in c.Controls) ScaleUnscaledSubtrees(ch, factor);
        }

        public static void ApplyBoundsScale(Control root, float factor)
        {
            if (root == null || factor <= 0.05f || Math.Abs(factor - 1.0f) < 0.01f) return;
            ScaleDataGridHeights(root, factor);
            ScaleBoundsSubtrees(root, factor);
            ForceLayout(root);
        }

        private static void ScaleBoundsSubtrees(Control c, float factor)
        {
            if (c == null) return;
            float cur = GetAppliedScale(c);
            float delta = factor / cur;
            if (Math.Abs(delta - 1.0f) >= 0.01f)
            {
                c.Scale(new SizeF(delta, delta));
                MarkScaleRecursive(c, factor);
                return;
            }
            foreach (Control ch in c.Controls) ScaleBoundsSubtrees(ch, factor);
        }

        private static void ScaleDataGridHeights(Control c, float factor)
        {
            if (c == null) return;
            DataGridView g = c as DataGridView;
            if (g != null)
            {
                float cur = GetAppliedScale(g);
                float delta = factor / cur;
                if (Math.Abs(delta - 1.0f) >= 0.01f)
                {
                    try
                    {
                        g.ColumnHeadersHeight = (int)Math.Ceiling(g.ColumnHeadersHeight * delta);
                        g.RowTemplate.Height = (int)Math.Ceiling(g.RowTemplate.Height * delta);
                    }
                    catch { }
                }
            }
            foreach (Control ch in c.Controls) ScaleDataGridHeights(ch, factor);
        }

        private static void MarkScaleRecursive(Control c, float factor)
        {
            if (c == null) return;
            SetAppliedScale(c, factor);
            foreach (Control ch in c.Controls) MarkScaleRecursive(ch, factor);
        }

        public static Control HostControl(UserControl uc, bool scale150)
        {
            return HostControl(uc, scale150 ? 1.5f : 1.0f, false);
        }

        public static Control HostControl(UserControl uc, float scale)
        {
            return HostControl(uc, scale, false);
        }

        public static Control HostControl(UserControl uc, float scale, bool realDpi)
        {
            // Utiliser un Panel (non borne par WM_GETMINMAXINFO de l'ecran courant)
            // afin de simuler reellement 1280x800 @ 100%, 1600x1000 @ 125%, 1920x1200 @ 150%, 2560x1600 @ 200%.
            Panel host = new Panel();
            host.Bounds = new Rectangle(0, 0, 1280, 800);
            uc.Dock = DockStyle.Fill;
            host.Controls.Add(uc);
            host.Visible = true;
            ForceLayout(host);
            if (Math.Abs(scale - 1.0f) >= 0.01f)
            {
                if (realDpi) ApplyBoundsScale(host, scale);
                else ApplyScale(host, scale);
                host.Bounds = new Rectangle(0, 0, (int)Math.Round(1280 * scale), (int)Math.Round(800 * scale));
                ForceLayout(host);
            }
            return host;
        }

        public static void PrepareForm(Form f, bool scale150)
        {
            PrepareForm(f, scale150 ? 1.5f : 1.0f, false);
        }

        public static void PrepareForm(Form f, float scale)
        {
            PrepareForm(f, scale, false);
        }

        public static void PrepareForm(Form f, float scale, bool realDpi)
        {
            f.WindowState = FormWindowState.Normal;
            Size orig = f.ClientSize;
            if (!(f is Toast) && (orig.Width < 100 || orig.Height < 100)) orig = new Size(800, 600);
            Panel stage = new Panel();
            stage.Size = new Size(Math.Max(2800, (int)(orig.Width * scale) + 120), Math.Max(1800, (int)(orig.Height * scale) + 120));
            f.TopLevel = false;
            f.FormBorderStyle = FormBorderStyle.None;
            f.Bounds = new Rectangle(0, 0, orig.Width, orig.Height);
            stage.Controls.Add(f);
            f.Visible = true;
            ForceLayout(f);
            if (Math.Abs(scale - 1.0f) >= 0.01f)
            {
                int targetW = (int)Math.Round(orig.Width * scale);
                int targetH = (int)Math.Round(orig.Height * scale);
                if (realDpi) ApplyBoundsScale(f, scale);
                else ApplyScale(f, scale);
                f.MaximumSize = new Size(Math.Max(4096, targetW + 64), Math.Max(4096, targetH + 64));
                f.Bounds = new Rectangle(0, 0, targetW, targetH);
                if (f.Width < targetW - 2 || f.Height < targetH - 2)
                {
                    try { MoveWindow(f.Handle, 0, 0, targetW, targetH, true); }
                    catch { }
                }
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
            Form form = root as Form;
            bool tempHosted = false;
            bool origTopLevel = true;
            bool origVisible = false;
            Rectangle origBounds = Rectangle.Empty;
            FormBorderStyle origBorder = FormBorderStyle.Sizable;
            Panel tempStage = null;
            if (form != null && !form.Visible && form.Parent == null)
            {
                tempHosted = true;
                origTopLevel = form.TopLevel;
                origVisible = form.Visible;
                origBounds = form.Bounds;
                origBorder = form.FormBorderStyle;
                tempStage = new Panel();
                tempStage.Size = new Size(Math.Max(2400, form.Width), Math.Max(1600, form.Height));
                form.TopLevel = false;
                form.FormBorderStyle = FormBorderStyle.None;
                tempStage.Controls.Add(form);
                form.Visible = true;
            }
            try
            {
                ForceLayout(root);
                AuditRecursive(root, root, screenName, issues);
                // (h) boutons de dialogue visibles dans la ClientSize du Form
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
            }
            finally
            {
                if (tempHosted && form != null)
                {
                    form.Visible = origVisible;
                    if (tempStage != null) tempStage.Controls.Remove(form);
                    form.FormBorderStyle = origBorder;
                    form.TopLevel = origTopLevel;
                    form.Bounds = origBounds;
                    if (tempStage != null) tempStage.Dispose();
                }
            }
            return issues;
        }

        private static Color ResolveOpaqueBg(Control c)
        {
            Control cur = c;
            while (cur != null)
            {
                if (cur.BackColor.A == 255 && cur.BackColor != Color.Transparent)
                    return cur.BackColor;
                cur = cur.Parent;
            }
            return Theme.Panel;
        }

        private static double SrgbLin(int v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        private static double ContrastRatio(Color a, Color b)
        {
            double la = 0.2126 * SrgbLin(a.R) + 0.7152 * SrgbLin(a.G) + 0.0722 * SrgbLin(a.B);
            double lb = 0.2126 * SrgbLin(b.R) + 0.7152 * SrgbLin(b.G) + 0.0722 * SrgbLin(b.B);
            double max = la > lb ? la : lb;
            double min = la > lb ? lb : la;
            return (max + 0.05) / (min + 0.05);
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
                        issues.Add(screenName + " [out-of-bounds] [bounds-x] debordement horizontal : " + Desc(c) +
                            " bounds=" + c.Bounds + " parent=" + Desc(parent) + " client=" + client);
                    }
                    if (!parentAutoScroll && (c.Top < client.Top - tol || c.Bottom > client.Bottom + tol))
                    {
                        issues.Add(screenName + " [out-of-bounds] [bounds-y] debordement vertical : " + Desc(c) +
                            " bounds=" + c.Bounds + " parent=" + Desc(parent) + " client=" + client);
                    }
                }

                // (b2) champ invisible (TextBox sans bordure hors UiFieldBox avec fond == parent)
                if (c is TextBox && c.Width > 0 && c.Height > 0)
                {
                    TextBox tb = (TextBox)c;
                    if (tb.BorderStyle == BorderStyle.None && !(tb.Parent is UiFieldBox))
                    {
                        Color pbg = ResolveOpaqueBg(parent);
                        int diff = Math.Abs(tb.BackColor.R - pbg.R) + Math.Abs(tb.BackColor.G - pbg.G) + Math.Abs(tb.BackColor.B - pbg.B);
                        if (diff < 30)
                        {
                            issues.Add(screenName + " [field-invisible] champ sans bordure de meme fond que le parent : " + Desc(tb));
                        }
                    }
                }

                // (c2) contraste WCAG AA sur textes visibles actives (Labels, CheckBoxes, FlatButtons)
                if ((c is Label || c is CheckBox || c is FlatButton) && c.Enabled && !string.IsNullOrEmpty(c.Text) && c.Width > 0 && c.Height > 0)
                {
                    Color fg = c.ForeColor;
                    Color bg = ResolveOpaqueBg(c);
                    FlatButton fb = c as FlatButton;
                    if (fb != null)
                    {
                        Color dummyBorder;
                        fb.ResolveColors(false, false, fb.Enabled, out bg, out fg, out dummyBorder);
                    }
                    if (fg.A == 255 && bg.A == 255)
                    {
                        bool large = c.Font != null && (c.Font.Size >= 18f || (c.Font.Bold && c.Font.Size >= 14f));
                        double minRatio = large ? 3.0 : 4.5;
                        double ratio = ContrastRatio(fg, bg);
                        if (ratio < minRatio)
                        {
                            issues.Add(screenName + " [contrast-aa] contraste insuffisant (" + ratio.ToString("0.00") + ":1 < " +
                                minRatio.ToString("0.0") + ") sur " + Desc(c) + " fg=" + fg + " bg=" + bg);
                        }
                    }
                }

                // (d) troncature de texte sur boutons et labels fixes
                if (c is Button && !string.IsNullOrEmpty(c.Text) && c.Width > 0)
                {
                    MethodInfo clm = c.GetType().GetMethod("ComputeLayoutMetrics", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    PropertyInfo shP = c.GetType().GetProperty("ShortcutHint", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    PropertyInfo colP = c.GetType().GetProperty("Collapsed", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (clm != null && shP != null)
                    {
                        string shVal = shP.GetValue(c, null) as string;
                        bool isCol = colP != null && (bool)colP.GetValue(c, null);
                        if (!isCol && !string.IsNullOrEmpty(shVal))
                        {
                            object[] margs = new object[] { 0, Rectangle.Empty, Rectangle.Empty, null };
                            clm.Invoke(c, margs);
                            Rectangle txtR = (Rectangle)margs[1];
                            Rectangle hintR = (Rectangle)margs[2];
                            Font hFont = (margs[3] as Font) ?? Theme.SmallFont;
                            Size hNeed = TextRenderer.MeasureText(shVal, hFont, new Size(int.MaxValue, int.MaxValue),
                                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                            if (hintR.Width < hNeed.Width + 2 || hintR.Left < txtR.Right)
                            {
                                issues.Add(screenName + " [trunc-shortcut] raccourci tronque : '" + shVal + "' hintW=" + hintR.Width + " requis=" + (hNeed.Width + 2));
                            }
                        }
                    }
                    else
                    {
                        Size measured = TextRenderer.MeasureText(c.Text.Trim(), c.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                        int avail = c.Width - 6;
                        if (measured.Width > avail)
                        {
                            issues.Add(screenName + " [trunc-btn] bouton tronque : '" + c.Text + "' requis=" + measured.Width + "px dispo=" + avail + "px (width=" + c.Width + ")");
                        }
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
                else if (c is CheckBox && !string.IsNullOrEmpty(c.Text) && c.Width > 0)
                {
                    CheckBox cb = (CheckBox)c;
                    int lineH = Math.Max(1, TextRenderer.MeasureText("Mg", cb.Font).Height);
                    int glyphSz = 16;
                    try
                    {
                        using (Graphics cg = cb.CreateGraphics())
                        {
                            glyphSz = CheckBoxRenderer.GetGlyphSize(cg, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal).Height;
                        }
                    }
                    catch { }
                    if (cb.Font.Size > 26f || cb.Height > (lineH * 2) + 12 || glyphSz > (int)Math.Ceiling(lineH * 1.6))
                    {
                        issues.Add(screenName + " [checkbox-size] CheckBox géante : '" + cb.Text + "' font=" + cb.Font.Size + "pt h=" + cb.Height + " glyph=" + glyphSz);
                    }
                    Size measured = TextRenderer.MeasureText(cb.Text.Trim(), cb.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                    int avail = cb.Width - cb.Padding.Horizontal - 14;
                    if (measured.Width > avail && cb.Height < lineH * 2 + 4)
                    {
                        issues.Add(screenName + " [checkbox-trunc] CheckBox tronquée : '" + cb.Text + "' requis=" + measured.Width + "px dispo=" + avail + "px");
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
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Form form = root as Form;
            if (form != null)
            {
                using (Bitmap bmp = CaptureRealBitmap(form))
                {
                    if (bmp != null)
                    {
                        bmp.Save(path, ImageFormat.Png);
                        ShotDpis[path] = LastCapturedDpi;
                        return;
                    }
                }
            }
            Control origParent = root.Parent;
            DockStyle origDock = root.Dock;
            Rectangle origBounds = root.Bounds;
            bool origVis = root.Visible;
            using (NoActivateHostForm host = new NoActivateHostForm())
            {
                host.BackColor = root.BackColor != Color.Transparent ? root.BackColor : Theme.Bg;
                host.ClientSize = new Size(Math.Max(1, root.Width), Math.Max(1, root.Height));
                if (origParent != null) origParent.Controls.Remove(root);
                root.Dock = DockStyle.Fill;
                root.Visible = true;
                host.Controls.Add(root);
                using (Bitmap bmp = CaptureTopLevelBitmap(host))
                {
                    if (bmp != null)
                    {
                        bmp.Save(path, ImageFormat.Png);
                        ShotDpis[path] = LastCapturedDpi;
                    }
                }
                host.Controls.Remove(root);
                root.Dock = origDock;
                root.Bounds = origBounds;
                root.Visible = origVis;
                if (origParent != null) origParent.Controls.Add(root);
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

        internal static void AuditAllScreens(bool scale150, string shotsDir, string tag)
        {
            AuditAllScreens(scale150 ? 1.5f : 1.0f, shotsDir, tag, false);
        }

        internal static void AuditAllScreens(float scale, string shotsDir, string tag)
        {
            AuditAllScreens(scale, shotsDir, tag, false);
        }

        internal static void AuditAllScreens(float scale, string shotsDir, string tag, bool realDpi)
        {
            Travail work;
            LigneTravail line;
            FichierRef stlFile;
            SeedLayoutDataset(out work, out line, out stlFile);
            if (shotsDir != null)
            {
                Store.Data.Settings.DossierInbox = @"C:\Etabli-Demo\Scans";
                Store.Save();
            }
            int pct = (int)Math.Round(scale * 100f);
            string suffix = "-" + pct + ".png";
            string pctTag = "@" + pct;
            bool isScaled = Math.Abs(scale - 1.0f) >= 0.01f;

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
                using (Control host = LayoutAudit.HostControl(uc, scale, realDpi))
                {
                    List<string> iss = LayoutAudit.Audit(host, kv.Key + pctTag);
                    // Auditer aussi chaque onglet interne des pages multi-onglets
                    TabControl innerTc = FindTabControl(uc);
                    if (innerTc != null && innerTc.TabPages.Count > 1)
                    {
                        for (int ti = 0; ti < innerTc.TabPages.Count; ti++)
                        {
                            innerTc.SelectedIndex = ti;
                            LayoutAudit.ForceLayout(host);
                            iss.AddRange(LayoutAudit.Audit(host, kv.Key + "/tab:" + innerTc.TabPages[ti].Text + pctTag));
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

            // 1b) Boites de dialogue Parametres (§5.5)
            using (SettingsPage spDlg = new SettingsPage())
            {
                using (Form dlgAdd = spDlg.BuildAddUserDialog())
                {
                    LayoutAudit.PrepareForm(dlgAdd, scale, realDpi);
                    List<string> iss = LayoutAudit.Audit(dlgAdd, "SettingsAddUser" + pctTag);
                    Check(iss.Count == 0, tag + " SettingsAddUser" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                }
                using (Form dlgPwd = spDlg.BuildChangeOwnPasswordDialog())
                {
                    LayoutAudit.PrepareForm(dlgPwd, scale, realDpi);
                    List<string> iss = LayoutAudit.Audit(dlgPwd, "SettingsOwnPwd" + pctTag);
                    Check(iss.Count == 0, tag + " SettingsOwnPwd" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                }
            }

            // 2) WorkForm (chaque onglet)
            using (WorkForm wf = new WorkForm(work.Id))
            using (Control host = LayoutAudit.HostControl(wf, scale, realDpi))
            {
                List<string> iss = new List<string>();
                TabControl tc = FindTabControl(wf);
                if (tc != null)
                {
                    for (int ti = 0; ti < tc.TabPages.Count; ti++)
                    {
                        tc.SelectedIndex = ti;
                        LayoutAudit.ForceLayout(host);
                        iss.AddRange(LayoutAudit.Audit(host, "WorkForm/" + tc.TabPages[ti].Text + pctTag));
                        if (shotsDir != null && tc.TabPages[ti].Text == "Fichiers")
                        {
                            LayoutAudit.SaveShot(host, Path.Combine(shotsDir, "work-files" + suffix));
                        }
                    }
                    tc.SelectedIndex = 0;
                    LayoutAudit.ForceLayout(host);
                }
                else
                {
                    iss.AddRange(LayoutAudit.Audit(host, "WorkForm" + pctTag));
                }
                Check(iss.Count == 0, tag + " WorkForm" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(host, Path.Combine(shotsDir, "work-form" + suffix));
            }

            // 3) LoginForm (U4 + ordre visuel)
            using (LoginForm lf = new LoginForm(false))
            {
                LayoutAudit.PrepareForm(lf, scale, realDpi);
                List<string> iss = LayoutAudit.Audit(lf, "LoginForm" + pctTag);
                iss.AddRange(LayoutAudit.CheckVisualOrder(lf, new string[] { "Établi", "Utilisateur", "Mot de passe" }, "LoginForm"));
                Check(iss.Count == 0, tag + " LoginForm" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(lf, Path.Combine(shotsDir, "login" + suffix));
            }

            // 4) PassphrasePrompt (U4 + ordre visuel)
            using (PassphrasePrompt pp = new PassphrasePrompt())
            {
                LayoutAudit.PrepareForm(pp, scale, realDpi);
                List<string> iss = LayoutAudit.Audit(pp, "PassphrasePrompt" + pctTag);
                iss.AddRange(LayoutAudit.CheckVisualOrder(pp, new string[] { "phrase de récupération", "Déverrouiller" }, "PassphrasePrompt"));
                Check(iss.Count == 0, tag + " PassphrasePrompt" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(pp, Path.Combine(shotsDir, "passphrase" + suffix));
            }

            // 5) FirstRunWizard — 6 etapes (U1-U3 + ordres visuels)
            string wizDir = Path.Combine(_root, "wiz-layout-" + pct + "-" + Guid.NewGuid().ToString("N").Substring(0, 4));
            Directory.CreateDirectory(wizDir);
            string savedRoot = Boot.RootDir;
            string savedData = Boot.DataFolder;
            string savedStoreDir = Store.DataDir;
            try
            {
                string wizTarget = shotsDir != null ? @"C:\Etabli-Demo\Donnees" : wizDir;
                Boot.RootDir = wizDir;
                Boot.DataFolder = wizTarget;
                Store.DataDir = wizDir;
                using (FirstRunWizard wiz = new FirstRunWizard())
                {
                    LayoutAudit.PrepareForm(wiz, scale, realDpi);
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
                        if (isScaled && bodyF != null)
                        {
                            Control wizBody = bodyF.GetValue(wiz) as Control;
                            if (wizBody != null)
                            {
                                if (realDpi) LayoutAudit.ApplyBoundsScale(wizBody, scale);
                                else LayoutAudit.ApplyScale(wizBody, scale);
                            }
                        }
                        LayoutAudit.ForceLayout(wiz);
                        string sName = "Wizard-step" + (st + 1) + pctTag;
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
                LayoutAudit.PrepareForm(qe, scale, realDpi);
                List<string> iss = LayoutAudit.Audit(qe, "QuickEntryDialog" + pctTag);
                iss.AddRange(LayoutAudit.CheckVisualOrder(qe, new string[] { "Exemple :", "Lignes :", "Créer (Entrée)" }, "QuickEntryDialog-order"));
                Check(iss.Count == 0, tag + " QuickEntryDialog" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
            }

            // 7) CommandPalette, LineEditorDialog, WorkPickerDialog
            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, scale, realDpi);
                List<string> issMf = LayoutAudit.Audit(mf, "MainForm" + pctTag);
                // U9 : logo "Établi" au-dessus des entrees de navigation dans la barre laterale
                issMf.AddRange(LayoutAudit.CheckVisualOrder(mf, new string[] { "Établi", "Aujourd'hui", "Paramètres" }, "MainForm-sidebar"));
                Check(issMf.Count == 0, tag + " MainForm" + (issMf.Count > 0 ? " -> " + string.Join(" | ", issMf.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(mf, Path.Combine(shotsDir, "main-form" + suffix));

                using (CommandPalette cp = new CommandPalette(mf))
                {
                    LayoutAudit.PrepareForm(cp, scale, realDpi);
                    List<string> iss = LayoutAudit.Audit(cp, "CommandPalette" + pctTag);
                    Check(iss.Count == 0, tag + " CommandPalette" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                    if (shotsDir != null) LayoutAudit.SaveShot(cp, Path.Combine(shotsDir, "palette" + suffix));
                }
            }

            using (LineEditorDialog le = new LineEditorDialog(line))
            {
                LayoutAudit.PrepareForm(le, scale, realDpi);
                List<string> iss = LayoutAudit.Audit(le, "LineEditorDialog" + pctTag);
                Check(iss.Count == 0, tag + " LineEditorDialog" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
            }

            using (WorkPickerDialog wp = new WorkPickerDialog())
            {
                LayoutAudit.PrepareForm(wp, scale, realDpi);
                List<string> iss = LayoutAudit.Audit(wp, "WorkPickerDialog" + pctTag);
                Check(iss.Count == 0, tag + " WorkPickerDialog" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
            }

            // 8) ScanViewerForm (1 vue et 2 vues, U7)
            using (ScanViewerForm sv1 = new ScanViewerForm(stlFile, null))
            {
                LayoutAudit.PrepareForm(sv1, scale, realDpi);
                List<string> iss = LayoutAudit.Audit(sv1, "ScanViewerForm-1" + pctTag);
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
                LayoutAudit.PrepareForm(sv2, scale, realDpi);
                List<string> iss = LayoutAudit.Audit(sv2, "ScanViewerForm-2" + pctTag);
                SplitContainer sc = FindControlOfType<SplitContainer>(sv2);
                if (sc != null && sc.Panel2Collapsed)
                    iss.Add("ScanViewerForm-2 [U7] Panel2Collapsed doit etre false en mode comparaison");
                Check(iss.Count == 0, tag + " ScanViewerForm-2" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                if (shotsDir != null) LayoutAudit.SaveShot(sv2, Path.Combine(shotsDir, "viewer-3d-compare" + suffix));
            }

            // 9) AtelierForm (U5 — jumelage + ecran principal)
            string atDir = Path.Combine(_root, "atelier-layout-" + pct + "-" + Guid.NewGuid().ToString("N").Substring(0, 4));
            Directory.CreateDirectory(atDir);
            string savedAtRoot = Boot.RootDir;
            try
            {
                Boot.RootDir = atDir;
                using (AtelierForm af = new AtelierForm())
                {
                    LayoutAudit.PrepareForm(af, scale, realDpi);
                    List<string> iss = LayoutAudit.Audit(af, "AtelierForm" + pctTag);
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
                    LayoutAudit.PrepareForm(afMain, scale, realDpi);
                    List<string> iss = LayoutAudit.Audit(afMain, "AtelierForm-main" + pctTag);
                    iss.AddRange(LayoutAudit.CheckVisualOrder(afMain, new string[] { "Pointage atelier", "Opérateur", "Numéro de travail" }, "AtelierForm-main-order"));
                    Check(iss.Count == 0, tag + " AtelierForm-main" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(4).ToArray()) : ""));
                    if (shotsDir != null) LayoutAudit.SaveShot(afMain, Path.Combine(shotsDir, "atelier-main" + suffix));
                }
            }
            finally
            {
                Boot.RootDir = savedAtRoot;
            }

            // 10) Etat vide + Toast (captures dediees)
            if (shotsDir != null)
            {
                CaptureExtraShots(shotsDir, suffix, scale, realDpi);
            }
        }

        private static void CaptureExtraShots(string shotsDir, string suffix, float scale, bool realDpi)
        {
            Prepare("shots-empty-" + Guid.NewGuid().ToString("N").Substring(0, 4));
            AddUsers();
            As(_uGerant);
            using (WorkListPage wp = new WorkListPage())
            using (Control host = LayoutAudit.HostControl(wp, scale, realDpi))
            {
                LayoutAudit.SaveShot(host, Path.Combine(shotsDir, "empty-state" + suffix));
            }
            Store.Data.Settings.DossierInbox = "";
            using (ReceptionPage rp = new ReceptionPage())
            using (Control host = LayoutAudit.HostControl(rp, scale, realDpi))
            {
                LayoutAudit.SaveShot(host, Path.Combine(shotsDir, "empty-recep" + suffix));
            }
            bool savedAhead = LicenseState.ClockAhead;
            string savedAheadDate = LicenseState.ClockAheadDateStr;
            try
            {
                LicenseState.ClockAhead = true;
                LicenseState.ClockAheadDateStr = "16/01/2027";
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, scale, realDpi);
                    mf.UpdateStatus();
                    LayoutAudit.ForceLayout(mf);
                    LayoutAudit.SaveShot(mf, Path.Combine(shotsDir, "clock-ahead" + suffix));
                }
            }
            finally
            {
                LicenseState.ClockAhead = savedAhead;
                LicenseState.ClockAheadDateStr = savedAheadDate;
            }
            bool savedDark = Theme.IsDark;
            Theme.ApplyTheme("clair");
            try
            {
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, scale, realDpi);
                    mf.NavTo("today");
                    LayoutAudit.ForceLayout(mf);
                    Theme.ApplyTheme("sombre");
                    Application.DoEvents();
                    LayoutAudit.ForceLayout(mf);
                    LayoutAudit.SaveShot(mf, Path.Combine(shotsDir, "hot-dark" + suffix));
                }
            }
            finally
            {
                Theme.ApplyTheme(savedDark ? "sombre" : "clair");
            }
            using (Toast t = new Toast("Travail TR-2026-0001 enregistré.", ToastKind.Ok))
            {
                t.SnapOpaque();
                LayoutAudit.PrepareForm(t, scale, realDpi);
                t.SnapOpaque();
                LayoutAudit.SaveShot(t, Path.Combine(shotsDir, "toast" + suffix));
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

        private static string CreateNeutralShotsRoot()
        {
            string tag = "Etabli-Demo-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            string[] candidates = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), tag),
                Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), tag)
            };
            foreach (string dir in candidates)
            {
                try
                {
                    Directory.CreateDirectory(dir);
                    string probe = Path.Combine(dir, ".probe");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return dir;
                }
                catch { }
            }
            string fb = Path.Combine(Path.GetTempPath(), tag);
            Directory.CreateDirectory(fb);
            return fb;
        }

        private static void CaptureDarkShots(string darkDir)
        {
            Directory.CreateDirectory(darkDir);
            bool prevDark = Theme.IsDark;
            Theme.SetDark(true);
            try
            {
                Travail work;
                LigneTravail line;
                FichierRef stlFile;
                SeedLayoutDataset(out work, out line, out stlFile);
                Store.Data.Settings.DossierInbox = @"C:\Etabli-Demo\Scans";
                Store.Save();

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
                    using (Control host = LayoutAudit.HostControl(uc, 1.0f, false))
                    {
                        LayoutAudit.SaveShot(host, Path.Combine(darkDir, kv.Key + "-100.png"));
                    }
                }
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, 1.0f, false);
                    LayoutAudit.SaveShot(mf, Path.Combine(darkDir, "main-form-100.png"));
                    using (CommandPalette cp = new CommandPalette(mf))
                    {
                        LayoutAudit.PrepareForm(cp, 1.0f, false);
                        LayoutAudit.SaveShot(cp, Path.Combine(darkDir, "palette-100.png"));
                    }
                }
                using (LoginForm lf = new LoginForm(false))
                {
                    LayoutAudit.PrepareForm(lf, 1.0f, false);
                    LayoutAudit.SaveShot(lf, Path.Combine(darkDir, "login-100.png"));
                }
                using (WorkForm wf = new WorkForm(work.Id))
                using (Control host = LayoutAudit.HostControl(wf, 1.0f, false))
                {
                    LayoutAudit.SaveShot(host, Path.Combine(darkDir, "work-form-100.png"));
                }
            }
            finally
            {
                Theme.SetDark(prevDark);
            }
        }

        internal static int RunShots150Real(string outDir)
        {
            _pwHash = Pbkdf2.HashPassword("Etabli-2026-A");
            _root = CreateNeutralShotsRoot();
            Directory.CreateDirectory(outDir);
            LayoutAudit.ShotDpis.Clear();
            uint sysDpi = LayoutAudit.GetSystemDpi();
            uint winDpi = LayoutAudit.MeasureProbeWindowDpi();
            if (!LayoutAudit.IsStrict150Dpi(sysDpi) || !LayoutAudit.IsStrict150Dpi(winDpi))
            {
                Console.Error.WriteLine("ERREUR N3 : capture 150 % impossible sans session 144 DPI reelle (SYS_DPI=" + sysDpi + ", WIN_DPI=" + winDpi + ").");
                return 2;
            }
            float scale = sysDpi / 96.0f;
            try
            {
                AuditAllScreens(scale, outDir, "SHOTS-150", true);
                foreach (KeyValuePair<string, uint> kv in LayoutAudit.ShotDpis)
                {
                    if (!LayoutAudit.IsStrict150Dpi(kv.Value))
                    {
                        Console.Error.WriteLine("ERREUR N3 : capture '" + Path.GetFileName(kv.Key) + "' hors plage 144+-1 DPI (obtenu " + kv.Value + ").");
                        return 3;
                    }
                }
                // Ecrire la carte des DPI effectifs lus par GetDpiForWindow
                string dpisFile = Path.Combine(outDir, "_dpis150.txt");
                List<string> lines = new List<string>();
                lines.Add("SYS_DPI=" + winDpi);
                lines.Add("REAL_DPI=1");
                foreach (KeyValuePair<string, uint> kv in LayoutAudit.ShotDpis)
                {
                    lines.Add(Path.GetFileName(kv.Key) + "=" + kv.Value);
                }
                File.WriteAllLines(dpisFile, lines.ToArray(), Encoding.UTF8);
                return 0;
            }
            finally
            {
                Cleanup();
            }
        }

        private static void BuildAvantApresMontages(string dirBefore, string beforeVer, string dirAfter, string outMontageDir)
        {
            if (!Directory.Exists(dirBefore) || !Directory.Exists(dirAfter)) return;
            Directory.CreateDirectory(outMontageDir);
            string[] afterFiles = Directory.GetFiles(dirAfter, "*.png");
            Array.Sort(afterFiles, StringComparer.OrdinalIgnoreCase);
            foreach (string afterPath in afterFiles)
            {
                string name = Path.GetFileName(afterPath);
                string beforePath = Path.Combine(dirBefore, name);
                if (!File.Exists(beforePath)) continue;
                try
                {
                    using (Bitmap b1 = new Bitmap(beforePath))
                    using (Bitmap b2 = new Bitmap(afterPath))
                    {
                        int pad = 16;
                        int headerH = 38;
                        int maxH = Math.Max(b1.Height, b2.Height);
                        int w = b1.Width + b2.Width + pad * 3;
                        int h = maxH + headerH + pad * 2;
                        using (Bitmap canvas = new Bitmap(w, h))
                        using (Graphics g = Graphics.FromImage(canvas))
                        using (Font hf = new Font("Segoe UI", 12f, FontStyle.Bold))
                        using (SolidBrush bg = new SolidBrush(Color.FromArgb(241, 245, 249)))
                        using (SolidBrush bar = new SolidBrush(Color.FromArgb(15, 23, 42)))
                        using (SolidBrush fg = new SolidBrush(Color.White))
                        using (Pen sep = new Pen(Color.FromArgb(148, 163, 184), 1f))
                        {
                            g.Clear(bg.Color);
                            g.FillRectangle(bar, 0, 0, w, headerH);
                            g.DrawString("Avant — Établi v" + beforeVer + " (" + name + ")", hf, fg, pad, 8);
                            g.DrawString("Après — Établi v" + AppInfo.Version + " (" + name + ")", hf, fg, b1.Width + pad * 2, 8);
                            g.DrawImageUnscaled(b1, pad, headerH + pad);
                            g.DrawLine(sep, b1.Width + pad + pad / 2, headerH + 6, b1.Width + pad + pad / 2, h - 6);
                            g.DrawImageUnscaled(b2, b1.Width + pad * 2, headerH + pad);
                            canvas.Save(Path.Combine(outMontageDir, name), ImageFormat.Png);
                        }
                    }
                }
                catch { }
            }
        }

        private static void WriteScreensIndex(string qaBaseDir, string dirOut, string beforeVer, Dictionary<string, uint> dpis100, Dictionary<string, uint> dpis150, uint sysDpi150, bool usedReal150)
        {
            string relFolder = Path.GetFileName(dirOut);
            if (string.IsNullOrEmpty(relFolder)) relFolder = AppInfo.Version;
            bool strictReal = usedReal150 && LayoutAudit.IsStrict150Dpi(sysDpi150);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Captures d'écrans QA — Établi " + AppInfo.Version);
            sb.AppendLine();
            sb.AppendLine("- **Captures 100 % (96 DPI)** : `PrintWindow(PW_RENDERFULLCONTENT)` sans activation (`ShowWithoutActivation`) dans un processus 96 DPI.");
            sb.AppendLine("- **Captures 150 % (" + (strictReal ? ("réel Windows PerMonitorV2, " + sysDpi150 + " DPI mesuré") : ("non conforme 144 DPI — mesuré " + sysDpi150 + " DPI")) + ")** : processus enfant séparé `--shots-150-real` initialisé avec `SetProcessDpiAwarenessContext(PER_MONITOR_AWARE_V2)` avant toute création de fenêtre.");
            sb.AppendLine("- **Données** : jeu de données fictif uniquement, dossier neutre (aucun chemin utilisateur `C:\\Users\\`).");
            sb.AppendLine();
            sb.AppendLine("## Captures " + AppInfo.Version + " (thème clair, 100 % et 150 %)");
            sb.AppendLine();
            sb.AppendLine("| Fichier | Échelle | Dimensions | DPI effectif (`GetDpiForWindow`) | Méthode |");
            sb.AppendLine("| --- | --- | --- | --- | --- |");

            string[] files = Directory.GetFiles(dirOut, "*.png");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string f in files)
            {
                string nm = Path.GetFileName(f);
                bool is150 = nm.EndsWith("-150.png", StringComparison.OrdinalIgnoreCase);
                uint dpi = 0;
                if (is150)
                {
                    if (!dpis150.TryGetValue(nm, out dpi)) dpi = sysDpi150;
                }
                else
                {
                    if (!dpis100.TryGetValue(nm, out dpi)) dpi = 96;
                }
                string dims = "";
                try { using (Image img = Image.FromFile(f)) dims = img.Width + "×" + img.Height; } catch { }
                string meth;
                if (is150)
                {
                    meth = (usedReal150 && LayoutAudit.IsStrict150Dpi(dpi))
                        ? "Processus PerMonitorV2 réel + PrintWindow"
                        : ("DPI mesuré hors cible (" + dpi + " DPI)");
                }
                else
                {
                    meth = "PrintWindow (" + dpi + " DPI)";
                }
                sb.AppendLine("| `" + relFolder + "/" + nm + "` | " + (is150 ? "150 %" : "100 %") + " | " + dims + " | " + dpi + " DPI | " + meth + " |");
            }

            string darkDir = Path.Combine(dirOut, "dark");
            if (Directory.Exists(darkDir))
            {
                sb.AppendLine();
                sb.AppendLine("## Captures " + AppInfo.Version + " — thème sombre (100 %)");
                sb.AppendLine();
                sb.AppendLine("| Fichier | Dimensions | DPI effectif (`GetDpiForWindow`) |");
                sb.AppendLine("| --- | --- | --- |");
                string[] dFiles = Directory.GetFiles(darkDir, "*.png");
                Array.Sort(dFiles, StringComparer.OrdinalIgnoreCase);
                foreach (string f in dFiles)
                {
                    string nm = Path.GetFileName(f);
                    uint dpi = 96;
                    dpis100.TryGetValue("dark/" + nm, out dpi);
                    if (dpi == 0) dpi = 96;
                    string dims = "";
                    try { using (Image img = Image.FromFile(f)) dims = img.Width + "×" + img.Height; } catch { }
                    sb.AppendLine("| `" + relFolder + "/dark/" + nm + "` | " + dims + " | " + dpi + " DPI |");
                }
            }

            string montDir = Path.Combine(qaBaseDir, "avant-apres");
            if (Directory.Exists(montDir) && !string.IsNullOrEmpty(beforeVer))
            {
                string[] mFiles = Directory.GetFiles(montDir, "*.png");
                Array.Sort(mFiles, StringComparer.OrdinalIgnoreCase);
                sb.AppendLine();
                sb.AppendLine("## Planches avant / après (`" + beforeVer + "` vs `" + AppInfo.Version + "`)");
                sb.AppendLine();
                sb.AppendLine("| Planche | Dimensions |");
                sb.AppendLine("| --- | --- |");
                foreach (string f in mFiles)
                {
                    string nm = Path.GetFileName(f);
                    string dims = "";
                    try { using (Image img = Image.FromFile(f)) dims = img.Width + "×" + img.Height; } catch { }
                    sb.AppendLine("| `avant-apres/" + nm + "` | " + dims + " |");
                }
            }

            File.WriteAllText(Path.Combine(qaBaseDir, "index.md"), sb.ToString(), new UTF8Encoding(false));
        }

        internal static int RunShots(string outDir)
        {
            _pwHash = Pbkdf2.HashPassword("Etabli-2026-A");
            _root = CreateNeutralShotsRoot();
            string fullOut = Path.GetFullPath(outDir);
            Directory.CreateDirectory(fullOut);
            LayoutAudit.ShotDpis.Clear();
            try
            {
                // 1) Captures 100 % clair
                AuditAllScreens(1.0f, fullOut, "SHOTS-100", false);
                Dictionary<string, uint> dpis100 = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, uint> kv in LayoutAudit.ShotDpis)
                {
                    dpis100[Path.GetFileName(kv.Key)] = kv.Value;
                }

                // 2) Captures 100 % sombre
                LayoutAudit.ShotDpis.Clear();
                CaptureDarkShots(Path.Combine(fullOut, "dark"));
                foreach (KeyValuePair<string, uint> kv in LayoutAudit.ShotDpis)
                {
                    dpis100["dark/" + Path.GetFileName(kv.Key)] = kv.Value;
                }

                // 3) Captures 150 % dans un processus enfant PerMonitorV2 separe
                string dpis150File = Path.Combine(fullOut, "_dpis150.txt");
                if (File.Exists(dpis150File)) File.Delete(dpis150File);
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.Arguments = "--shots-150-real \"" + fullOut + "\"";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process child = Process.Start(psi))
                {
                    child.WaitForExit();
                    if (child.ExitCode != 0) throw new Exception("Echec sous-processus --shots-150-real (code " + child.ExitCode + ")");
                }

                if (!File.Exists(dpis150File))
                    throw new Exception("Fichier _dpis150.txt manquant apres --shots-150-real");

                Dictionary<string, uint> dpis150 = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
                uint sysDpi150 = 0;
                bool usedReal150 = false;
                foreach (string line in File.ReadAllLines(dpis150File, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    if (k == "SYS_DPI") { uint.TryParse(v, out sysDpi150); }
                    else if (k == "REAL_DPI") { usedReal150 = (v == "1"); }
                    else { uint dv; if (uint.TryParse(v, out dv)) dpis150[k] = dv; }
                }
                File.Delete(dpis150File);

                if (!usedReal150 || !LayoutAudit.IsStrict150Dpi(sysDpi150))
                    throw new Exception("DPI 150 % non strict : SYS_DPI=" + sysDpi150 + ", REAL_DPI=" + usedReal150);

                // 4) Planches avant/apres & index.md si dossier parent contient 1.0.3/, 1.0.2/ ou 1.0.1/
                string parentDir = Path.GetDirectoryName(fullOut);
                string dir103 = parentDir != null ? Path.Combine(parentDir, "1.0.3") : "";
                string dir102 = parentDir != null ? Path.Combine(parentDir, "1.0.2") : "";
                string dir101 = parentDir != null ? Path.Combine(parentDir, "1.0.1") : "";
                if (!string.IsNullOrEmpty(dir103) && Directory.Exists(dir103) && !string.Equals(Path.GetFullPath(dir103), fullOut, StringComparison.OrdinalIgnoreCase))
                {
                    BuildAvantApresMontages(dir103, "1.0.3", fullOut, Path.Combine(parentDir, "avant-apres"));
                    WriteScreensIndex(parentDir, fullOut, "1.0.3", dpis100, dpis150, sysDpi150, usedReal150);
                }
                else if (!string.IsNullOrEmpty(dir102) && Directory.Exists(dir102) && !string.Equals(Path.GetFullPath(dir102), fullOut, StringComparison.OrdinalIgnoreCase))
                {
                    BuildAvantApresMontages(dir102, "1.0.2", fullOut, Path.Combine(parentDir, "avant-apres"));
                    WriteScreensIndex(parentDir, fullOut, "1.0.2", dpis100, dpis150, sysDpi150, usedReal150);
                }
                else if (!string.IsNullOrEmpty(dir101) && Directory.Exists(dir101) && !string.Equals(Path.GetFullPath(dir101), fullOut, StringComparison.OrdinalIgnoreCase))
                {
                    BuildAvantApresMontages(dir101, "1.0.1", fullOut, Path.Combine(parentDir, "avant-apres"));
                    WriteScreensIndex(parentDir, fullOut, "1.0.1", dpis100, dpis150, sysDpi150, usedReal150);
                }
                else
                {
                    WriteScreensIndex(fullOut, fullOut, "", dpis100, dpis150, sysDpi150, usedReal150);
                }

                Console.WriteLine("Captures enregistrees dans : " + fullOut + " (" + Directory.GetFiles(fullOut, "*.png").Length + " PNG, 150%=" + sysDpi150 + " DPI)");
                return 0;
            }
            finally
            {
                Cleanup();
            }
        }
    }
}
