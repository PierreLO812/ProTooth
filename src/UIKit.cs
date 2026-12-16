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
        public TvForm()
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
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
            return b;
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
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    // ------------------------------------------------------------------
    // Aides UI.
    // ------------------------------------------------------------------
    public static class Ui
    {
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

        // Champ label + controle, retourne le panel (hauteur ~64).
        public static Panel Field(string label, Control control)
        {
            Panel p = new Panel();
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Label l = Caption(label, false, 9);
            l.Dock = DockStyle.Top;
            l.ForeColor = Theme.Muted;
            l.Padding = new Padding(0, 0, 0, 3);
            control.Dock = DockStyle.Top;
            p.Controls.Add(control);
            p.Controls.Add(l);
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
            f.ClientSize = new Size(460, 230);
            f.Font = new Font("Segoe UI", 9.5f);

            // empilement : dernier ajoute = place en premier (en haut)
            TextBox input = new TextBox();
            input.Dock = DockStyle.Top;
            input.Font = new Font("Segoe UI", 11f);
            f.Controls.Add(input);

            Label hint = Muted("Saisir \"" + typedRequired + "\" pour confirmer :");
            hint.Dock = DockStyle.Top;
            hint.Padding = new Padding(4, 8, 4, 4);
            f.Controls.Add(hint);

            Label msg = new Label();
            msg.Text = message;
            msg.Dock = DockStyle.Top;
            msg.Height = 80;
            msg.Padding = new Padding(4);
            msg.ForeColor = Theme.Text;
            f.Controls.Add(msg);

            FlowLayoutRow buttons = new FlowLayoutRow(f);

            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.DangerBtn("Confirmer");
            ok.Enabled = false;
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            input.TextChanged += delegate { ok.Enabled = input.Text.Trim() == typedRequired; };
            input.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter && ok.Enabled) ok.PerformClick(); };
            buttons.Add(cancel);
            buttons.Add(ok);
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
            _timer.Start();
        }

        private double _op = 0;
        private int _hold = 0;
        private void FadeIn(object sender, EventArgs e)
        {
            if (_hold == 0)
            {
                _op += 0.12;
                if (_op >= 1) { _op = 1; _hold = 1; }
                Opacity = _op;
            }
            else if (_hold == 1)
            {
                _hold = 2;
                Timer t2 = new Timer();
                t2.Interval = 2600;
                t2.Tick += delegate
                {
                    t2.Stop();
                    _hold = 3;
                };
                t2.Start();
            }
            else if (_hold == 3)
            {
                _op -= 0.10;
                if (_op <= 0) { Close(); return; }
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
            TextRenderer.DrawText(g, _message, new Font("Segoe UI", 9.5f), new Rectangle(30, 0, Width - 40, Height),
                Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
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
