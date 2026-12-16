using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Etabli
{
    // ------------------------------------------------------------------
    // Theme : palette clinique sobre, contrastes lisibles.
    // ------------------------------------------------------------------
    public static class Theme
    {
        public static Color Primary = Color.FromArgb(14, 116, 144);      // teal fonce
        public static Color PrimaryDark = Color.FromArgb(11, 94, 117);
        public static Color PrimaryLight = Color.FromArgb(224, 242, 247);
        public static Color Accent = Color.FromArgb(20, 184, 166);
        public static Color Bg = Color.FromArgb(241, 245, 249);
        public static Color Panel = Color.White;
        public static Color Text = Color.FromArgb(15, 23, 42);
        public static Color Muted = Color.FromArgb(100, 116, 139);
        public static Color Border = Color.FromArgb(203, 213, 225);
        public static Color Danger = Color.FromArgb(220, 38, 38);
        public static Color DangerBg = Color.FromArgb(254, 242, 242);
        public static Color Ok = Color.FromArgb(22, 163, 74);
        public static Color Warn = Color.FromArgb(217, 119, 6);
        public static Color Amber = Color.FromArgb(245, 158, 11);

        // statuts dents
        public static Color ToothSain = Color.White;
        public static Color ToothCarie = Color.FromArgb(239, 68, 68);
        public static Color ToothResto = Color.FromArgb(59, 130, 246);
        public static Color ToothAbsent = Color.FromArgb(203, 213, 225);
        public static Color ToothCouronne = Color.FromArgb(245, 158, 11);
        public static Color ToothImplant = Color.FromArgb(139, 92, 246);
        public static Color ToothProthese = Color.FromArgb(20, 184, 166);
        public static Color ToothIncluse = Color.FromArgb(226, 232, 240);
    }

    // ------------------------------------------------------------------
    // Fenêtre de base : mise a l'échelle DPI correcte partout. Sans
    // AutoScaleDimensions, AutoScaleMode.Dpi ne met rien a l'échelle :
    // la base fixe la reference 96 dpi UNE seule fois, avant le mode.
    // ------------------------------------------------------------------
    public class TvForm : Form
    {
        private const int WM_DPICHANGED = 0x02E0;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct DpiRect
        {
            public int Left, Top, Right, Bottom;
        }

        public TvForm()
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DPICHANGED)
            {
                try
                {
                    DpiRect r = (DpiRect)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(DpiRect));
                    if (r.Right > r.Left && r.Bottom > r.Top)
                    {
                        SetBounds(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                    }
                    OnDpiChangedRefresh();
                }
                catch { }
            }
            base.WndProc(ref m);
        }

        protected virtual void OnDpiChangedRefresh()
        {
            PerformLayout();
            Invalidate(true);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            SyncAccessibleIds(this);
        }

        public static void SyncAccessibleIds(Control c)
        {
            if (c == null) return;
            if (!string.IsNullOrEmpty(c.Name) && string.IsNullOrEmpty(c.AccessibleDescription))
                c.AccessibleDescription = c.Name;
            foreach (Control ch in c.Controls) SyncAccessibleIds(ch);
        }
    }

    // ------------------------------------------------------------------
    // Bouton plat arrondi.
    // ------------------------------------------------------------------
    public class FlatButton : Button
    {
        public Color BaseBackColor = Theme.Primary;
        public Color BaseForeColor = Color.White;
        public int Radius = 6;
        private bool _hover = false;

        public FlatButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = BaseBackColor;
            ForeColor = BaseForeColor;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            Padding = new Padding(12, 0, 12, 0);
            MinimumSize = new Size(75, 32);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowOnly;
            Height = 32;
            Cursor = Cursors.Hand;
        }

        public static FlatButton PrimaryBtn(string text) { return Styled(text, Theme.Primary, Color.White); }
        public static FlatButton SecondaryBtn(string text) { return Styled(text, Color.White, Theme.Text); }
        public static FlatButton DangerBtn(string text) { return Styled(text, Theme.Danger, Color.White); }
        public static FlatButton GhostBtn(string text) { return Styled(text, Theme.Bg, Theme.Text); }

        public static FlatButton Styled(string text, Color back, Color fore)
        {
            FlatButton b = new FlatButton();
            b.BaseBackColor = back;
            b.BaseForeColor = fore;
            b.Text = text;
            b.FitToText();
            return b;
        }

        public void FitToText()
        {
            if (!AutoSize) return;
            Size pref = GetPreferredSize(Size.Empty);
            if (Dock == DockStyle.None)
            {
                if (Width < pref.Width) Width = pref.Width;
                if (Height < pref.Height) Height = pref.Height;
            }
            else if (Dock == DockStyle.Top || Dock == DockStyle.Bottom)
            {
                if (Height < pref.Height) Height = pref.Height;
            }
            else if (Dock == DockStyle.Left || Dock == DockStyle.Right)
            {
                if (Width < pref.Width) Width = pref.Width;
            }
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size sz = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
            int w = Math.Max(MinimumSize.Width, sz.Width + Padding.Horizontal + 12);
            int h = Math.Max(MinimumSize.Height, sz.Height + 10);
            return new Size(w, h);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            FitToText();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            FitToText();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundPath(r, Radius))
            {
                Color back = BaseBackColor;
                if (!Enabled) back = Color.FromArgb(148, 163, 184);
                else if (_hover) back = ControlPaint.Dark(back, 0.05f);
                using (SolidBrush b = new SolidBrush(back)) g.FillPath(b, path);
            }
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? BaseForeColor : Color.FromArgb(226, 232, 240),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    // ------------------------------------------------------------------
    // Aides UI.
    // ------------------------------------------------------------------
    public static class Ui
    {
        // Empilement WinForms deterministe (§5.1) :
        // tops[0] tout en haut, puis tops[1..], bottoms[last] tout en bas,
        // et fill en dernier plan (index 0) pour ne jamais recouvrir tops/bottoms.
        public static void Stack(Control host, Control fill, Control[] tops, Control[] bottoms)
        {
            host.SuspendLayout();
            if (tops != null)
            {
                for (int i = 0; i < tops.Length; i++)
                {
                    if (tops[i] == null) continue;
                    tops[i].Dock = DockStyle.Top;
                    if (tops[i].Parent != host) host.Controls.Add(tops[i]);
                    tops[i].BringToFront();
                }
            }
            if (bottoms != null)
            {
                for (int i = bottoms.Length - 1; i >= 0; i--)
                {
                    if (bottoms[i] == null) continue;
                    bottoms[i].Dock = DockStyle.Bottom;
                    if (bottoms[i].Parent != host) host.Controls.Add(bottoms[i]);
                    bottoms[i].BringToFront();
                }
            }
            if (fill != null)
            {
                fill.Dock = DockStyle.Fill;
                if (fill.Parent != host) host.Controls.Add(fill);
                fill.BringToFront();
            }
            host.ResumeLayout(true);
            TvForm.SyncAccessibleIds(host);
        }

        // Empilement vertical simple de haut en bas (rows[0] en haut).
        public static void Form(Control host, params Control[] rowsTopToBottom)
        {
            Stack(host, null, rowsTopToBottom, null);
            host.SizeChanged -= OnFormHostSizeChanged;
            host.SizeChanged += OnFormHostSizeChanged;
            UpdateFormHostLayout(host);
        }

        private static void OnFormHostSizeChanged(object sender, EventArgs e)
        {
            Control host = sender as Control;
            if (host != null) UpdateFormHostLayout(host);
        }

        private static void UpdateFormHostLayout(Control host)
        {
            if (host.ClientSize.Width <= 40) return;
            int maxW = Math.Max(120, host.ClientSize.Width - host.Padding.Horizontal - 20);
            foreach (Control c in host.Controls)
            {
                Label l = c as Label;
                if (l != null && l.AutoSize)
                {
                    l.MaximumSize = new Size(maxW, 0);
                }
            }
            if (host.AutoSize && host is Panel && !(host is FlowLayoutPanel) && !(host is TableLayoutPanel))
            {
                int needH = host.Padding.Vertical;
                foreach (Control c in host.Controls)
                {
                    if (!c.Visible) continue;
                    Size pref = c.GetPreferredSize(new Size(maxW, 0));
                    int ch = c.AutoSize ? pref.Height : c.Height;
                    needH += ch + c.Margin.Vertical;
                }
                if (host.MinimumSize.Height != needH)
                    host.MinimumSize = new Size(host.MinimumSize.Width, needH);
            }
        }

        // En-tete de page standard sans chevauchement (titre + sous-titre).
        public static Panel PageHeader(string titleText, string subText, out Label subLabel)
        {
            Panel head = new Panel();
            head.BackColor = Theme.Panel;
            head.Padding = new Padding(16, 8, 16, 8);
            Label title = new Label();
            title.Text = titleText;
            title.AutoSize = false;
            title.Height = 28;
            title.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            title.ForeColor = Theme.Text;
            title.TextAlign = ContentAlignment.MiddleLeft;

            subLabel = new Label();
            subLabel.Text = subText ?? "";
            subLabel.AutoSize = false;
            subLabel.Height = 20;
            subLabel.Font = new Font("Segoe UI", 9f);
            subLabel.ForeColor = Theme.Muted;
            subLabel.TextAlign = ContentAlignment.MiddleLeft;

            head.Height = 64;
            Form(head, title, subLabel);
            return head;
        }

        // Barre d'outils en FlowLayoutPanel avec retour a la ligne automatique.
        public static FlowLayoutPanel Toolbar()
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.FlowDirection = FlowDirection.LeftToRight;
            bar.WrapContents = true;
            bar.AutoSize = true;
            bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bar.Padding = new Padding(12, 6, 12, 6);
            bar.BackColor = Theme.Bg;
            return bar;
        }

        public static FlowLayoutPanel ButtonsRow()
        {
            FlowLayoutPanel row = new FlowLayoutPanel();
            row.FlowDirection = FlowDirection.RightToLeft;
            row.WrapContents = true;
            row.AutoSize = true;
            row.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            row.Padding = new Padding(12, 8, 12, 8);
            row.BackColor = Theme.Bg;
            return row;
        }

        public static GraphicsPath RoundPath(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Label Caption(string text, bool bold, float sizePt)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font("Segoe UI", sizePt, bold ? FontStyle.Bold : FontStyle.Regular);
            l.ForeColor = Theme.Text;
            return l;
        }

        public static Label Muted(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = new Font("Segoe UI", 9f);
            l.ForeColor = Theme.Muted;
            return l;
        }

        public static Panel Card()
        {
            Panel p = new Panel();
            p.BackColor = Theme.Panel;
            p.Padding = new Padding(16);
            return p;
        }

        public static TextBox Input()
        {
            TextBox t = new TextBox();
            t.Font = new Font("Segoe UI", 10f);
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Height = 28;
            return t;
        }

        public static ComboBox Combo()
        {
            ComboBox c = new ComboBox();
            c.Font = new Font("Segoe UI", 10f);
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            return c;
        }

        public static DateTimePicker DatePick()
        {
            DateTimePicker d = new DateTimePicker();
            d.Font = new Font("Segoe UI", 10f);
            d.Format = DateTimePickerFormat.Custom;
            d.CustomFormat = "dd/MM/yyyy";
            return d;
        }

        // Champ label + controle : hauteur explicite, jamais d'AutoSize a largeur 0 (§5.1).
        public static Panel Field(string label, Control control)
        {
            Panel p = new Panel();
            p.Tag = "ui-field";
            p.Dock = DockStyle.Top;
            p.Padding = new Padding(0, 0, 0, 6);
            Label l = new Label();
            l.Text = label;
            l.AutoSize = false;
            l.Height = 20;
            l.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            l.ForeColor = Theme.Muted;
            l.TextAlign = ContentAlignment.BottomLeft;
            l.Padding = new Padding(0, 0, 0, 2);
            int ctrlH = Math.Max(26, control.Height);
            p.Height = l.Height + ctrlH + 8;
            Form(p, l, control);
            return p;
        }

        // Champ label + controle + bouton sur la meme ligne (Parcourir, etc.).
        public static Panel FieldWithButton(string label, Control control, FlatButton button)
        {
            Panel p = new Panel();
            p.Tag = "ui-field";
            p.Dock = DockStyle.Top;
            p.Padding = new Padding(0, 0, 0, 6);
            Label l = new Label();
            l.Text = label;
            l.AutoSize = false;
            l.Height = 20;
            l.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            l.ForeColor = Theme.Muted;
            l.TextAlign = ContentAlignment.BottomLeft;
            l.Padding = new Padding(0, 0, 0, 2);

            TableLayoutPanel row = new TableLayoutPanel();
            row.ColumnCount = 2;
            row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.Margin = new Padding(0);
            row.Padding = new Padding(0);
            int rowH = Math.Max(34, Math.Max(control.Height, button.Height) + 2);
            row.Height = rowH;
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0, 2, 0, 2);
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(8, 0, 0, 0);
            row.Controls.Add(control, 0, 0);
            row.Controls.Add(button, 1, 0);

            p.Height = l.Height + rowH + 8;
            Form(p, l, row);
            return p;
        }

        public static void Margins(Control c, int left, int top, int right, int bottom)
        {
            // utilise dans TableLayoutPanel
        }

        // ---------------- notifications ----------------
        internal static bool SuppressDialogs = false;
        internal static string LastNotifyMessage = "";
        internal static string LastErrorMessage = "";

        public static void Notify(string message)
        {
            LastNotifyMessage = message ?? "";
            if (SuppressDialogs) return;
            Toast t = new Toast(message, Theme.Ok);
            t.Show();
        }

        public static void Notify(IWin32Window owner, string message)
        {
            Notify(message);
        }

        public static void NotifyError(string message)
        {
            LastErrorMessage = message ?? "";
            if (SuppressDialogs) return;
            Toast t = new Toast(message, Theme.Danger);
            t.Show();
        }

        // ---------------- dialogues ----------------
        public static bool Confirm(IWin32Window owner, string title, string message)
        {
            if (SuppressDialogs) return true;
            DialogResult r = MessageBox.Show(owner, message, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            return r == DialogResult.OK;
        }

        public static bool Confirm(IWin32Window owner, string title, string message, bool danger)
        {
            if (SuppressDialogs) return true;
            MessageBoxIcon icon = danger ? MessageBoxIcon.Warning : MessageBoxIcon.Question;
            DialogResult r = MessageBox.Show(owner, message, title, MessageBoxButtons.OKCancel, icon, MessageBoxDefaultButton.Button2);
            return r == DialogResult.OK;
        }

        public static void Info(IWin32Window owner, string message)
        {
            LastNotifyMessage = message ?? "";
            if (SuppressDialogs) return;
            MessageBox.Show(owner, message, "Établi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static void Error(IWin32Window owner, string message)
        {
            LastErrorMessage = message ?? "";
            if (SuppressDialogs) return;
            MessageBox.Show(owner, message, "Établi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // Confirmation par saisie du nom (effacement RGPD).
        public static bool ConfirmTyped(IWin32Window owner, string title, string message, string typedRequired)
        {
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false; f.MaximizeBox = false;
            f.ClientSize = new Size(480, 240);
            f.BackColor = Theme.Bg;
            f.Font = new Font("Segoe UI", 9.5f);

            Panel body = new Panel();
            body.Padding = new Padding(16, 12, 16, 8);
            body.BackColor = Theme.Bg;

            Label msg = new Label();
            msg.Text = message;
            msg.AutoSize = false;
            msg.Height = 76;
            msg.Padding = new Padding(0, 0, 0, 6);
            msg.ForeColor = Theme.Text;

            Label hint = new Label();
            hint.Text = "Saisir \"" + typedRequired + "\" pour confirmer :";
            hint.AutoSize = false;
            hint.Height = 24;
            hint.Font = new Font("Segoe UI", 9f);
            hint.ForeColor = Theme.Muted;

            TextBox input = Input();
            input.Font = new Font("Segoe UI", 11f);
            input.Height = 30;

            Form(body, msg, hint, input);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Height = 52;
            buttons.Padding = new Padding(12, 8, 12, 8);
            buttons.BackColor = Theme.Bg;

            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.DangerBtn("Confirmer");
            ok.Enabled = false;
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            input.TextChanged += delegate { ok.Enabled = input.Text.Trim() == typedRequired; };
            input.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter && ok.Enabled) ok.PerformClick(); };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);

            Stack(f, body, null, new Control[] { buttons });
            f.AcceptButton = null;
            f.CancelButton = cancel;
            if (f.ShowDialog(owner) == DialogResult.OK) return true;
            return false;
        }
    }

    // rangee de boutons alignee a droite, placee en bas d'un formulaire
    public class FlowLayoutRow : FlowLayoutPanel
    {
        public FlowLayoutRow(Control parent)
        {
            FlowDirection = FlowDirection.RightToLeft;
            Dock = DockStyle.Bottom;
            Height = 52;
            Padding = new Padding(10, 8, 10, 8);
            BackColor = Theme.Bg;
            parent.Controls.Add(this);
        }

        public void Add(Control c) { Controls.Add(c); }
    }

    // petit message temporaire en bas a droite de l'écran
    public class Toast : TvForm
    {
        private Timer _timer;
        private Timer _t2;
        private bool _disposed;
        private string _message;
        private Color _color;

        public Toast(string message, Color color)
        {
            _message = message;
            _color = color;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(15, 23, 42);
            Opacity = 0;
            Size = new Size(360, 48);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Size.Width - 16, wa.Bottom - Size.Height - 16);
            Paint += Draw;
            _timer = new Timer();
            _timer.Interval = 20;
            _timer.Tick += FadeIn;
            MainForm.RegisterTimer(_timer);
            _timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                MainForm.DisposeTimer(ref _timer);
                MainForm.DisposeTimer(ref _t2);
            }
            base.Dispose(disposing);
        }

        private double _op = 0;
        private int _hold = 0;
        private void FadeIn(object sender, EventArgs e)
        {
            if (_disposed || IsDisposed || Disposing) return;
            if (_hold == 0)
            {
                _op += 0.12;
                if (_op >= 1) { _op = 1; _hold = 1; }
                Opacity = _op;
            }
            else if (_hold == 1)
            {
                _hold = 2;
                _t2 = new Timer();
                _t2.Interval = 2600;
                _t2.Tick += delegate
                {
                    MainForm.DisposeTimer(ref _t2);
                    _hold = 3;
                };
                MainForm.RegisterTimer(_t2);
                _t2.Start();
            }
            else if (_hold == 3)
            {
                _op -= 0.10;
                if (_op <= 0)
                {
                    MainForm.DisposeTimer(ref _timer);
                    MainForm.DisposeTimer(ref _t2);
                    Close();
                    return;
                }
                Opacity = _op;
            }
        }

        private void Draw(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Ui.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (Pen pen = new Pen(_color, 3))
            {
                g.DrawPath(pen, p);
            }
            using (SolidBrush b = new SolidBrush(_color))
            {
                g.FillEllipse(b, 14, Height / 2 - 4, 8, 8);
            }
            using (Font f = new Font("Segoe UI", 9.5f))
            {
                TextRenderer.DrawText(g, _message, f, new Rectangle(30, 0, Width - 40, Height),
                    Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW : pas dans alt-tab
                return cp;
            }
        }
    }
}
