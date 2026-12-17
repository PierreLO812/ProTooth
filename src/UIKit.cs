// Établi — AGPL-3.0
// Composants UI réutilisables : fenêtre DPI, boutons 4 variantes, cartes avec ombre,
// champs UiFieldBox (placeholder + erreur en ligne + anneau de focus),
// états vides illustrés GDI+, toasts empilables non bloquants.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Etabli
{
    public enum ButtonVariant
    {
        Primary,
        Secondary,
        Danger,
        Ghost,
        Custom
    }

    public enum ToastKind
    {
        Ok,
        Info,
        Warn,
        Danger
    }

    // ------------------------------------------------------------------
    // Fenêtre de base : mise à l'échelle DPI correcte partout (96 dpi ref).
    // ------------------------------------------------------------------
    public class TvForm : Form
    {
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_DPICHANGED = 0x02E0;

        [StructLayout(LayoutKind.Sequential)]
        private struct DpiRect
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WinPoint { public int x, y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WinMinMaxInfo
        {
            public WinPoint ptReserved;
            public WinPoint ptMaxSize;
            public WinPoint ptMaxPosition;
            public WinPoint ptMinTrackSize;
            public WinPoint ptMaxTrackSize;
        }

        public TvForm()
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.BodyFont;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_GETMINMAXINFO && !TopLevel)
            {
                try
                {
                    WinMinMaxInfo mmi = (WinMinMaxInfo)Marshal.PtrToStructure(m.LParam, typeof(WinMinMaxInfo));
                    mmi.ptMaxSize.x = 4096;
                    mmi.ptMaxSize.y = 4096;
                    mmi.ptMaxTrackSize.x = 4096;
                    mmi.ptMaxTrackSize.y = 4096;
                    Marshal.StructureToPtr(mmi, m.LParam, true);
                }
                catch { }
            }
            if (m.Msg == WM_DPICHANGED)
            {
                try
                {
                    DpiRect r = (DpiRect)Marshal.PtrToStructure(m.LParam, typeof(DpiRect));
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

        private static string InferSiblingLabel(Control c)
        {
            if (c == null || c.Parent == null) return "";
            int idx = c.Parent.Controls.IndexOf(c);
            for (int i = idx - 1; i >= 0; i--)
            {
                Control prev = c.Parent.Controls[i];
                if (prev is Label && !string.IsNullOrEmpty(prev.Text))
                    return prev.Text.Trim().TrimEnd(':', ' ');
                if (!(prev is Label)) break;
            }
            return "";
        }

        public static void SyncAccessibleIds(Control c)
        {
            if (c == null) return;
            if (!string.IsNullOrEmpty(c.Name) && string.IsNullOrEmpty(c.AccessibleDescription))
                c.AccessibleDescription = c.Name;
            if (c is Button || c is CheckBox || c is RadioButton)
            {
                if (string.IsNullOrEmpty(c.AccessibleName) && !string.IsNullOrEmpty(c.Text))
                    c.AccessibleName = c.Text.Trim();
            }
            else if (c is DataGridView && string.IsNullOrEmpty(c.AccessibleName))
            {
                DataGridView g = (DataGridView)c;
                List<string> cols = new List<string>();
                foreach (DataGridViewColumn col in g.Columns)
                {
                    if (col.Visible && !string.IsNullOrEmpty(col.HeaderText)) cols.Add(col.HeaderText);
                    if (cols.Count >= 3) break;
                }
                c.AccessibleName = cols.Count > 0 ? ("Tableau " + string.Join(", ", cols.ToArray())) : "Tableau de données";
            }
            else if ((c is TextBox || c is ComboBox || c is ListBox || c is DateTimePicker || c is NumericUpDown) &&
                     string.IsNullOrEmpty(c.AccessibleName))
            {
                string inferred = InferSiblingLabel(c);
                if (!string.IsNullOrEmpty(inferred)) c.AccessibleName = inferred;
                else if (!string.IsNullOrEmpty(c.Name)) c.AccessibleName = c.Name;
                else if (c is ComboBox) c.AccessibleName = "Sélection";
                else if (c is ListBox) c.AccessibleName = "Liste d'éléments";
                else if (c is DateTimePicker) c.AccessibleName = "Date";
                else if (c is NumericUpDown) c.AccessibleName = "Valeur numérique";
                else c.AccessibleName = "Champ de saisie";
            }
            foreach (Control ch in c.Controls) SyncAccessibleIds(ch);
        }
    }

    // ------------------------------------------------------------------
    // Bouton moderne owner-drawn : 4 variantes, survol/pression/désactivé,
    // anneau de focus clavier 2 px, icône vectorielle optionnelle.
    // ------------------------------------------------------------------
    public class FlatButton : Button
    {
        public Color BaseBackColor = Theme.Primary;
        public Color BaseForeColor = Color.White;
        public ButtonVariant Variant = ButtonVariant.Primary;
        public int Radius = Theme.RadiusControl;
        public string IconKey = "";
        public bool DrawFocusRingWhenUnfocused { get; set; }

        private bool _hover;
        private bool _pressed;
        private bool _focused;

        public FlatButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.Primary;
            ForeColor = Color.White;
            Font = Theme.BodyFont;
            Padding = new Padding(12, 0, 12, 0);
            MinimumSize = new Size(75, 32);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowOnly;
            Height = 32;
            Cursor = Cursors.Hand;
        }

        public static FlatButton PrimaryBtn(string text)
        {
            return CreateVariant(text, ButtonVariant.Primary, Theme.Primary, Color.White);
        }

        public static FlatButton SecondaryBtn(string text)
        {
            return CreateVariant(text, ButtonVariant.Secondary, Theme.Panel, Theme.Text);
        }

        public static FlatButton DangerBtn(string text)
        {
            return CreateVariant(text, ButtonVariant.Danger, Theme.Danger, Color.White);
        }

        public static FlatButton GhostBtn(string text)
        {
            return CreateVariant(text, ButtonVariant.Ghost, Theme.Bg, Theme.Text);
        }

        public static FlatButton Styled(string text, Color back, Color fore)
        {
            ButtonVariant v = ButtonVariant.Custom;
            if (back == Theme.Primary) v = ButtonVariant.Primary;
            else if (back == Theme.Danger) v = ButtonVariant.Danger;
            else if (back == Theme.Panel) v = ButtonVariant.Secondary;
            else if (back == Theme.Bg) v = ButtonVariant.Ghost;
            return CreateVariant(text, v, back, fore);
        }

        private static FlatButton CreateVariant(string text, ButtonVariant variant, Color back, Color fore)
        {
            FlatButton b = new FlatButton();
            b.Variant = variant;
            b.BaseBackColor = back;
            b.BaseForeColor = fore;
            b.BackColor = back;
            b.ForeColor = fore;
            b.Text = text;
            b.FitToText();
            return b;
        }

        public void ResolveColors(bool hover, bool pressed, bool enabled, out Color back, out Color fore, out Color border)
        {
            if (!enabled)
            {
                back = Theme.DisabledBack;
                fore = Theme.DisabledFore;
                border = Theme.Border;
                return;
            }
            if (Variant == ButtonVariant.Primary)
            {
                back = pressed ? Theme.PrimaryPressed : (hover ? Theme.PrimaryHover : Theme.Primary);
                fore = Color.White;
                border = back;
                return;
            }
            if (Variant == ButtonVariant.Danger)
            {
                back = pressed ? Theme.DangerPressed : (hover ? Theme.DangerHover : Theme.Danger);
                fore = Color.White;
                border = back;
                return;
            }
            if (Variant == ButtonVariant.Secondary)
            {
                back = pressed ? Theme.SecondaryPressed : (hover ? Theme.SecondaryHover : Theme.Panel);
                fore = Theme.Text;
                border = Theme.Border;
                return;
            }
            if (Variant == ButtonVariant.Ghost)
            {
                back = pressed ? Theme.GhostPressed : (hover ? Theme.GhostHover : Theme.Bg);
                fore = Theme.Text;
                border = hover || pressed ? Theme.BorderFocus : Theme.Border;
                return;
            }
            // Custom fallback
            back = pressed ? ControlPaint.Dark(BaseBackColor, 0.14f)
                : (hover ? ControlPaint.Dark(BaseBackColor, 0.06f) : BaseBackColor);
            fore = BaseForeColor;
            border = back;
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
            int iconPad = string.IsNullOrEmpty(IconKey) ? 0 : 18;
            int w = Math.Max(MinimumSize.Width, sz.Width + Padding.Horizontal + 12 + iconPad);
            int h = Math.Max(MinimumSize.Height, sz.Height + 12);
            return new Size(w, h);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            if (!string.IsNullOrEmpty(Text)) AccessibleName = Text.Trim();
            FitToText();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            FitToText();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { _focused = true; Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { _focused = false; Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            g.Clear(parentBg);

            Color back, fore, border;
            ResolveColors(_hover, _pressed, Enabled, out back, out fore, out border);

            Rectangle r = new Rectangle(1, 1, Math.Max(4, Width - 3), Math.Max(4, Height - 3));
            using (GraphicsPath path = Ui.RoundPath(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(back)) g.FillPath(b, path);
                if (border != back)
                {
                    using (Pen bp = new Pen(border, 1f)) g.DrawPath(bp, path);
                }
            }

            if (_focused || DrawFocusRingWhenUnfocused)
            {
                Rectangle rf = new Rectangle(0, 0, Math.Max(4, Width - 1), Math.Max(4, Height - 1));
                using (GraphicsPath fpath = Ui.RoundPath(rf, Radius + 1))
                using (Pen fp = new Pen(Theme.BorderFocus, 2f))
                {
                    g.DrawPath(fp, fpath);
                }
            }

            Rectangle textRect = r;
            if (!string.IsNullOrEmpty(IconKey))
            {
                int sz = 14;
                int ix = r.X + 10;
                int iy = r.Y + (r.Height - sz) / 2;
                UiIcons.Draw(g, IconKey, new Rectangle(ix, iy, sz, sz), fore);
                textRect = new Rectangle(ix + sz + 4, r.Y, Math.Max(10, r.Width - (sz + 14)), r.Height);
            }

            TextRenderer.DrawText(g, Text, Font, textRect, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    // ------------------------------------------------------------------
    // Carte arrondie avec ombre douce (surface Panel + bordure Theme.Border).
    // ------------------------------------------------------------------
    public class CardPanel : Panel
    {
        public int Radius = Theme.RadiusCard;

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            Padding = new Padding(Theme.S4);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            e.Graphics.Clear(parentBg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle card = new Rectangle(1, 1, Math.Max(6, Width - 3), Math.Max(6, Height - 4));
            Theme.DrawShadow(g, card, Radius);
            using (GraphicsPath path = Ui.RoundPath(card, Radius))
            {
                using (SolidBrush br = new SolidBrush(Theme.Panel)) g.FillPath(br, path);
                using (Pen p = new Pen(Theme.Border, 1f)) g.DrawPath(p, path);
            }
        }
    }

    // ------------------------------------------------------------------
    // Champ enveloppé avec bordure arrondie, focus accent 2 px et état erreur.
    // ------------------------------------------------------------------
    public class UiFieldBox : Panel
    {
        public Control Inner { get; private set; }
        public bool HasError { get; set; }
        private bool _focused;

        public UiFieldBox(Control inner)
        {
            Inner = inner;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Padding = new Padding(8, 5, 8, 5);
            BackColor = Theme.Panel;
            Height = Math.Max(32, inner.Height + 10);

            TextBox tb = inner as TextBox;
            if (tb != null)
            {
                tb.BorderStyle = BorderStyle.None;
                tb.BackColor = Theme.Panel;
                tb.ForeColor = Theme.Text;
                if (tb.Multiline) Height = Math.Max(64, tb.Height + 12);
            }
            ComboBox cb = inner as ComboBox;
            if (cb != null)
            {
                cb.FlatStyle = FlatStyle.Flat;
                cb.BackColor = Theme.Panel;
                cb.ForeColor = Theme.Text;
                Height = Math.Max(32, cb.Height + 6);
                Padding = new Padding(4, 3, 4, 3);
            }
            DateTimePicker dp = inner as DateTimePicker;
            if (dp != null)
            {
                Height = Math.Max(32, dp.Height + 6);
                Padding = new Padding(4, 3, 4, 3);
            }

            inner.Dock = DockStyle.Fill;
            inner.Enter += delegate { _focused = true; Invalidate(); };
            inner.Leave += delegate { _focused = false; Invalidate(); };
            Controls.Add(inner);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : Theme.Bg;
            e.Graphics.Clear(parentBg);
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Panel;
            if (Inner != null)
            {
                if (Inner is TextBox || Inner is ComboBox)
                {
                    Inner.BackColor = Theme.Panel;
                    Inner.ForeColor = Theme.Text;
                }
                else
                {
                    Inner.ForeColor = Theme.Text;
                }
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(1, 1, Math.Max(4, Width - 3), Math.Max(4, Height - 3));
            Color bg = (Inner != null && !Inner.Enabled) ? Theme.PanelAlt : Theme.Panel;
            if (Inner != null && Inner.BackColor != bg && (Inner is TextBox || Inner is ComboBox))
            {
                try { Inner.BackColor = bg; } catch { }
            }
            using (GraphicsPath path = Ui.RoundPath(r, Theme.RadiusControl))
            {
                using (SolidBrush br = new SolidBrush(bg)) g.FillPath(br, path);
                Color bc = HasError ? Theme.Danger : (_focused ? Theme.BorderFocus : Theme.Border);
                float bw = (HasError || _focused) ? 2f : 1f;
                using (Pen p = new Pen(bc, bw)) g.DrawPath(p, path);
            }
        }
    }

    // ------------------------------------------------------------------
    // État vide illustré GDI+ avec message court et bouton d'action CTA.
    // ------------------------------------------------------------------
    public class EmptyStatePanel : Panel
    {
        public string TitleText { get; private set; }
        public string SubtitleText { get; private set; }
        public FlatButton ActionButton { get; private set; }

        private Label _titleLbl;
        private Label _subLbl;

        public EmptyStatePanel(string title, string subtitle, string ctaText, EventHandler onAction)
        {
            TitleText = title ?? "";
            SubtitleText = subtitle ?? "";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Dock = DockStyle.Fill;

            _titleLbl = new Label();
            _titleLbl.Text = TitleText;
            _titleLbl.Font = Theme.SectionFont;
            _titleLbl.ForeColor = Theme.Text;
            _titleLbl.TextAlign = ContentAlignment.MiddleCenter;
            _titleLbl.AutoSize = false;
            _titleLbl.Height = 28;

            _subLbl = new Label();
            _subLbl.Text = SubtitleText;
            _subLbl.Font = Theme.BodyFont;
            _subLbl.ForeColor = Theme.Muted;
            _subLbl.TextAlign = ContentAlignment.TopCenter;
            _subLbl.AutoSize = false;
            _subLbl.Height = 40;

            Controls.Add(_titleLbl);
            Controls.Add(_subLbl);

            if (!string.IsNullOrEmpty(ctaText))
            {
                ActionButton = FlatButton.PrimaryBtn(ctaText);
                if (onAction != null) ActionButton.Click += onAction;
                Controls.Add(ActionButton);
            }

            Resize += delegate { PositionContent(); };
            PositionContent();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Bg;
            if (_titleLbl != null)
            {
                _titleLbl.BackColor = Theme.Bg;
                _titleLbl.ForeColor = Theme.Text;
            }
            if (_subLbl != null)
            {
                _subLbl.BackColor = Theme.Bg;
                _subLbl.ForeColor = Theme.Muted;
            }
            if (ActionButton != null) Theme.ApplyToTree(ActionButton);
            Invalidate();
        }

        private void PositionContent()
        {
            int cx = Width / 2;
            int contentW = Math.Max(220, Math.Min(440, Width - 32));
            int totalH = 72 + 28 + 42 + (ActionButton != null ? 40 : 0);
            int topY = Math.Max(16, (Height - totalH) / 2) + 72;

            _titleLbl.SetBounds(cx - contentW / 2, topY, contentW, 28);
            _subLbl.SetBounds(cx - contentW / 2, topY + 30, contentW, 38);
            if (ActionButton != null)
            {
                ActionButton.FitToText();
                ActionButton.Location = new Point(cx - ActionButton.Width / 2, topY + 74);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = Width / 2;
            int totalH = 72 + 28 + 42 + (ActionButton != null ? 40 : 0);
            int iconTop = Math.Max(16, (Height - totalH) / 2);

            Rectangle circle = new Rectangle(cx - 28, iconTop, 56, 56);
            using (SolidBrush bgBr = new SolidBrush(Theme.PrimaryLight)) g.FillEllipse(bgBr, circle);
            using (Pen ring = new Pen(Theme.Border, 1.5f)) g.DrawEllipse(ring, circle);
            UiIcons.Draw(g, "works", new Rectangle(cx - 14, iconTop + 14, 28, 28), Theme.PrimaryText);
        }
    }

    // ------------------------------------------------------------------
    // Contrôle d'onglets owner-drawn harmonisé au thème clair / sombre (U9).
    // ------------------------------------------------------------------
    public class UiTabControl : TabControl
    {
        private int _hoverIdx = -1;
        private Color _backColor = Theme.Bg;

        public override Color BackColor
        {
            get { return _backColor; }
            set
            {
                _backColor = value;
                Invalidate();
            }
        }

        public UiTabControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Padding = new Point(14, 6);
            Font = Theme.BodyFont;
            _backColor = Theme.Bg;
            ForeColor = Theme.Text;
        }

        public void ApplyTheme()
        {
            _backColor = Theme.Bg;
            ForeColor = Theme.Text;
            foreach (TabPage p in TabPages)
            {
                p.BackColor = Theme.Bg;
                p.ForeColor = Theme.Text;
                p.Invalidate();
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = -1;
            for (int i = 0; i < TabCount; i++)
            {
                if (GetTabRect(i).Contains(e.Location)) { hit = i; break; }
            }
            if (hit != _hoverIdx) { _hoverIdx = hit; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIdx != -1) { _hoverIdx = -1; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Bg);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Bg);

            int stripBottom = Theme.Px(this, 30);
            if (TabCount > 0)
            {
                for (int i = 0; i < TabCount; i++)
                {
                    int b = GetTabRect(i).Bottom;
                    if (b > stripBottom) stripBottom = b;
                }
            }

            using (SolidBrush bgBr = new SolidBrush(Theme.Bg))
            {
                g.FillRectangle(bgBr, 0, 0, Width, Width > 0 ? Height : stripBottom);
            }
            using (Pen divPen = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(divPen, 0, stripBottom, Width, stripBottom);
                Rectangle dr = DisplayRectangle;
                if (dr.Width > 2 && dr.Height > 2)
                {
                    g.DrawRectangle(divPen, dr.X - 1, dr.Y - 1, dr.Width + 1, dr.Height + 1);
                }
            }

            for (int i = 0; i < TabCount; i++)
            {
                Rectangle r = GetTabRect(i);
                bool sel = (i == SelectedIndex);
                bool hov = (i == _hoverIdx);
                Rectangle tabRect = sel
                    ? new Rectangle(r.X, r.Y + 1, Math.Max(4, r.Width), Math.Max(4, stripBottom - r.Y))
                    : new Rectangle(r.X + 1, r.Y + 3, Math.Max(4, r.Width - 2), Math.Max(4, stripBottom - r.Y - 3));

                Color fill = sel ? Theme.Panel : (hov ? Theme.PanelAlt : Theme.Bg);
                using (SolidBrush br = new SolidBrush(fill))
                {
                    g.FillRectangle(br, tabRect);
                }

                if (sel)
                {
                    using (Pen bp = new Pen(Theme.Border, 1f))
                    {
                        g.DrawLine(bp, tabRect.Left, tabRect.Bottom, tabRect.Left, tabRect.Top);
                        g.DrawLine(bp, tabRect.Left, tabRect.Top, tabRect.Right - 1, tabRect.Top);
                        g.DrawLine(bp, tabRect.Right - 1, tabRect.Top, tabRect.Right - 1, tabRect.Bottom);
                    }
                    using (SolidBrush accent = new SolidBrush(Theme.Primary))
                    {
                        g.FillRectangle(accent, tabRect.Left + 1, tabRect.Bottom - 2, Math.Max(2, tabRect.Width - 2), 2);
                    }
                }

                Font f = sel ? Theme.BodyBoldFont : Theme.BodyFont;
                Color tc = sel ? (Theme.IsDark ? Theme.PrimaryText : Theme.Text) : (hov ? Theme.Text : Theme.Muted);
                string title = TabPages[i].Text ?? "";
                TextRenderer.DrawText(g, title, f, tabRect, tc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    // ------------------------------------------------------------------
    // Icônes vectorielles GDI+ (GraphicsPath) pour barre latérale, en-tête et boutons.
    // ------------------------------------------------------------------
    public static class UiIcons
    {
        public static void Draw(Graphics g, string key, Rectangle r, Color color)
        {
            if (g == null || r.Width <= 2 || r.Height <= 2) return;
            float x = r.X;
            float y = r.Y;
            float w = r.Width;
            float h = r.Height;

            using (Pen pen = new Pen(color, Math.Max(1.6f, w / 9.5f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                using (GraphicsPath p = new GraphicsPath())
                {
                    switch (key)
                    {
                        case "today":
                            // Soleil / calendrier du jour
                            p.AddRectangle(new RectangleF(x + w * 0.14f, y + h * 0.22f, w * 0.72f, h * 0.64f));
                            p.StartFigure();
                            p.AddLine(x + w * 0.14f, y + h * 0.42f, x + w * 0.86f, y + h * 0.42f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.34f, y + h * 0.12f, x + w * 0.34f, y + h * 0.28f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.66f, y + h * 0.12f, x + w * 0.66f, y + h * 0.28f);
                            break;
                        case "works":
                            // Dossier / fiche travail
                            p.AddRectangle(new RectangleF(x + w * 0.20f, y + h * 0.14f, w * 0.60f, h * 0.72f));
                            p.StartFigure();
                            p.AddLine(x + w * 0.34f, y + h * 0.36f, x + w * 0.66f, y + h * 0.36f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.34f, y + h * 0.54f, x + w * 0.66f, y + h * 0.54f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.34f, y + h * 0.70f, x + w * 0.54f, y + h * 0.70f);
                            break;
                        case "prod":
                            // Engrenage / flux de production
                            p.AddEllipse(x + w * 0.28f, y + h * 0.28f, w * 0.44f, h * 0.44f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.50f, y + h * 0.10f, x + w * 0.50f, y + h * 0.24f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.50f, y + h * 0.76f, x + w * 0.50f, y + h * 0.90f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.10f, y + h * 0.50f, x + w * 0.24f, y + h * 0.50f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.76f, y + h * 0.50f, x + w * 0.90f, y + h * 0.50f);
                            break;
                        case "recep":
                            // Boîte de réception avec flèche entrante
                            p.AddLine(x + w * 0.16f, y + h * 0.56f, x + w * 0.16f, y + h * 0.84f);
                            p.AddLine(x + w * 0.16f, y + h * 0.84f, x + w * 0.84f, y + h * 0.84f);
                            p.AddLine(x + w * 0.84f, y + h * 0.84f, x + w * 0.84f, y + h * 0.56f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.50f, y + h * 0.14f, x + w * 0.50f, y + h * 0.62f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.32f, y + h * 0.44f, x + w * 0.50f, y + h * 0.62f);
                            p.AddLine(x + w * 0.50f, y + h * 0.62f, x + w * 0.68f, y + h * 0.44f);
                            break;
                        case "clients":
                            // Silhouette praticien / cabinet
                            p.AddEllipse(x + w * 0.32f, y + h * 0.14f, w * 0.36f, h * 0.36f);
                            p.StartFigure();
                            p.AddArc(x + w * 0.16f, y + h * 0.56f, w * 0.68f, h * 0.50f, 180, 180);
                            break;
                        case "catalog":
                            // Grille catalogue 2x2
                            p.AddRectangle(new RectangleF(x + w * 0.16f, y + h * 0.16f, w * 0.26f, h * 0.26f));
                            p.AddRectangle(new RectangleF(x + w * 0.58f, y + h * 0.16f, w * 0.26f, h * 0.26f));
                            p.AddRectangle(new RectangleF(x + w * 0.16f, y + h * 0.58f, w * 0.26f, h * 0.26f));
                            p.AddRectangle(new RectangleF(x + w * 0.58f, y + h * 0.58f, w * 0.26f, h * 0.26f));
                            break;
                        case "materials":
                            // Prisme / lot matériau (hexagone + trait médian)
                            p.AddPolygon(new PointF[]
                            {
                                new PointF(x + w * 0.50f, y + h * 0.12f),
                                new PointF(x + w * 0.84f, y + h * 0.30f),
                                new PointF(x + w * 0.84f, y + h * 0.70f),
                                new PointF(x + w * 0.50f, y + h * 0.88f),
                                new PointF(x + w * 0.16f, y + h * 0.70f),
                                new PointF(x + w * 0.16f, y + h * 0.30f)
                            });
                            p.StartFigure();
                            p.AddLine(x + w * 0.16f, y + h * 0.30f, x + w * 0.50f, y + h * 0.50f);
                            p.AddLine(x + w * 0.84f, y + h * 0.30f, x + w * 0.50f, y + h * 0.50f);
                            p.AddLine(x + w * 0.50f, y + h * 0.50f, x + w * 0.50f, y + h * 0.88f);
                            break;
                        case "delivery":
                            // Camion / tournée
                            p.AddRectangle(new RectangleF(x + w * 0.12f, y + h * 0.26f, w * 0.50f, h * 0.42f));
                            p.AddPolygon(new PointF[]
                            {
                                new PointF(x + w * 0.62f, y + h * 0.38f),
                                new PointF(x + w * 0.84f, y + h * 0.38f),
                                new PointF(x + w * 0.88f, y + h * 0.56f),
                                new PointF(x + w * 0.88f, y + h * 0.68f),
                                new PointF(x + w * 0.62f, y + h * 0.68f)
                            });
                            p.AddEllipse(x + w * 0.22f, y + h * 0.70f, w * 0.16f, h * 0.16f);
                            p.AddEllipse(x + w * 0.66f, y + h * 0.70f, w * 0.16f, h * 0.16f);
                            break;
                        case "billing":
                            // Facture / reçu
                            p.AddRectangle(new RectangleF(x + w * 0.20f, y + h * 0.14f, w * 0.60f, h * 0.72f));
                            p.StartFigure();
                            p.AddLine(x + w * 0.34f, y + h * 0.38f, x + w * 0.66f, y + h * 0.38f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.34f, y + h * 0.58f, x + w * 0.66f, y + h * 0.58f);
                            break;
                        case "stats":
                            // Barres statistiques
                            p.AddLine(x + w * 0.24f, y + h * 0.82f, x + w * 0.24f, y + h * 0.54f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.50f, y + h * 0.82f, x + w * 0.50f, y + h * 0.22f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.76f, y + h * 0.82f, x + w * 0.76f, y + h * 0.38f);
                            break;
                        case "exchange":
                            // Flèches aller-retour
                            p.AddLine(x + w * 0.18f, y + h * 0.36f, x + w * 0.82f, y + h * 0.36f);
                            p.AddLine(x + w * 0.64f, y + h * 0.20f, x + w * 0.82f, y + h * 0.36f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.82f, y + h * 0.66f, x + w * 0.18f, y + h * 0.66f);
                            p.AddLine(x + w * 0.36f, y + h * 0.82f, x + w * 0.18f, y + h * 0.66f);
                            break;
                        case "settings":
                            // Curseurs / réglages
                            p.AddLine(x + w * 0.16f, y + h * 0.30f, x + w * 0.84f, y + h * 0.30f);
                            p.AddEllipse(x + w * 0.28f, y + h * 0.20f, w * 0.20f, h * 0.20f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.16f, y + h * 0.70f, x + w * 0.84f, y + h * 0.70f);
                            p.AddEllipse(x + w * 0.56f, y + h * 0.60f, w * 0.20f, h * 0.20f);
                            break;
                        case "search":
                            p.AddEllipse(x + w * 0.14f, y + h * 0.14f, w * 0.52f, h * 0.52f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.58f, y + h * 0.58f, x + w * 0.86f, y + h * 0.86f);
                            break;
                        case "plus":
                            p.AddLine(x + w * 0.50f, y + h * 0.18f, x + w * 0.50f, y + h * 0.82f);
                            p.StartFigure();
                            p.AddLine(x + w * 0.18f, y + h * 0.50f, x + w * 0.82f, y + h * 0.50f);
                            break;
                        default:
                            p.AddRectangle(new RectangleF(x + w * 0.20f, y + h * 0.20f, w * 0.60f, h * 0.60f));
                            break;
                    }
                    g.DrawPath(pen, p);
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // Aides UI communes.
    // ------------------------------------------------------------------
    public static class Ui
    {
        private const int EM_SETCUEBANNER = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        private static readonly List<KeyValuePair<WeakReference, string>> _placeholders = new List<KeyValuePair<WeakReference, string>>();
        private static readonly List<KeyValuePair<WeakReference, FieldErrorState>> _fieldErrors = new List<KeyValuePair<WeakReference, FieldErrorState>>();

        private sealed class FieldErrorState
        {
            public UiFieldBox Box;
            public Label ErrorLabel;
            public Panel Wrapper;
            public int BaseHeight;
        }

        public static void SetPlaceholder(Control c, string placeholder)
        {
            if (c == null) return;
            string ph = placeholder ?? "";
            for (int i = _placeholders.Count - 1; i >= 0; i--)
            {
                object target = _placeholders[i].Key.Target;
                if (target == null) { _placeholders.RemoveAt(i); continue; }
                if (object.ReferenceEquals(target, c))
                {
                    _placeholders[i] = new KeyValuePair<WeakReference, string>(_placeholders[i].Key, ph);
                    goto ApplyCue;
                }
            }
            _placeholders.Add(new KeyValuePair<WeakReference, string>(new WeakReference(c), ph));

        ApplyCue:
            TextBox tb = c as TextBox;
            if (tb != null && !tb.Multiline)
            {
                EventHandler apply = delegate
                {
                    try
                    {
                        if (tb.IsHandleCreated)
                            SendMessage(tb.Handle, EM_SETCUEBANNER, new IntPtr(1), ph);
                    }
                    catch { }
                };
                tb.HandleCreated -= apply;
                tb.HandleCreated += apply;
                if (tb.IsHandleCreated) apply(tb, EventArgs.Empty);
            }
        }

        public static string GetPlaceholder(Control c)
        {
            if (c == null) return "";
            for (int i = _placeholders.Count - 1; i >= 0; i--)
            {
                object target = _placeholders[i].Key.Target;
                if (target == null) { _placeholders.RemoveAt(i); continue; }
                if (object.ReferenceEquals(target, c)) return _placeholders[i].Value ?? "";
            }
            return "";
        }

        public static void SetFieldError(Control c, string message)
        {
            if (c == null) return;
            FieldErrorState state = null;
            for (int i = _fieldErrors.Count - 1; i >= 0; i--)
            {
                object target = _fieldErrors[i].Key.Target;
                if (target == null) { _fieldErrors.RemoveAt(i); continue; }
                if (object.ReferenceEquals(target, c))
                {
                    state = _fieldErrors[i].Value;
                    break;
                }
            }
            if (state == null) return;
            bool hasErr = !string.IsNullOrEmpty(message);
            if (state.Box != null)
            {
                state.Box.HasError = hasErr;
                state.Box.Invalidate();
            }
            if (state.ErrorLabel != null)
            {
                state.ErrorLabel.Text = message ?? "";
                state.ErrorLabel.Visible = hasErr;
                state.ErrorLabel.Height = hasErr ? 16 : 0;
            }
            if (state.Wrapper != null)
            {
                state.Wrapper.Height = state.BaseHeight + (hasErr ? 18 : 0);
                if (state.Wrapper.Parent != null) state.Wrapper.Parent.PerformLayout();
            }
        }

        // Empilement WinForms déterministe (§5.1)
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

        // En-tête de page standard sans chevauchement (titre + sous-titre).
        public static Panel PageHeader(string titleText, string subText, out Label subLabel)
        {
            Panel head = new Panel();
            head.BackColor = Theme.Panel;
            head.Padding = new Padding(Theme.S4, Theme.S2, Theme.S4, Theme.S2);
            Label title = new Label();
            title.Text = titleText;
            title.AutoSize = false;
            title.Height = 28;
            title.Font = Theme.TitleFont;
            title.ForeColor = Theme.Text;
            title.TextAlign = ContentAlignment.MiddleLeft;

            subLabel = new Label();
            subLabel.Text = subText ?? "";
            subLabel.AutoSize = false;
            subLabel.Height = 20;
            subLabel.Font = Theme.SmallFont;
            subLabel.ForeColor = Theme.Muted;
            subLabel.TextAlign = ContentAlignment.MiddleLeft;

            head.Height = 64;
            Form(head, title, subLabel);
            return head;
        }

        public static FlowLayoutPanel Toolbar()
        {
            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.FlowDirection = FlowDirection.LeftToRight;
            bar.WrapContents = true;
            bar.AutoSize = true;
            bar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bar.Padding = new Padding(Theme.S3, 6, Theme.S3, 6);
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
            row.Padding = new Padding(Theme.S3, Theme.S2, Theme.S3, Theme.S2);
            row.BackColor = Theme.Bg;
            return row;
        }

        public static GraphicsPath RoundPath(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Max(2, radius * 2);
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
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
            l.Font = Theme.FontOf(sizePt, bold ? FontStyle.Bold : FontStyle.Regular);
            l.ForeColor = Theme.Text;
            return l;
        }

        public static Label Muted(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Font = Theme.SmallFont;
            l.ForeColor = Theme.Muted;
            return l;
        }

        public static Panel Card()
        {
            return new CardPanel();
        }

        public static UiFieldBox FieldBox(Control inner, int width)
        {
            UiFieldBox box = new UiFieldBox(inner);
            if (width > 0) box.Width = width;
            return box;
        }

        public static TextBox Input()
        {
            TextBox t = new TextBox();
            t.Font = Theme.BodyFont;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.BackColor = Theme.Panel;
            t.ForeColor = Theme.Text;
            t.Height = 28;
            return t;
        }

        public static ComboBox Combo()
        {
            ComboBox c = new ComboBox();
            c.Font = Theme.BodyFont;
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.FlatStyle = FlatStyle.Flat;
            c.BackColor = Theme.Panel;
            c.ForeColor = Theme.Text;
            return c;
        }

        public static DateTimePicker DatePick()
        {
            DateTimePicker d = new DateTimePicker();
            d.Font = Theme.BodyFont;
            d.Format = DateTimePickerFormat.Custom;
            d.CustomFormat = "dd/MM/yyyy";
            return d;
        }

        // Champ label + UiFieldBox + erreur en ligne masquée par défaut.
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
            l.Font = Theme.SmallFont;
            l.ForeColor = Theme.Muted;
            l.TextAlign = ContentAlignment.BottomLeft;
            l.Padding = new Padding(0, 0, 0, 2);

            Control innerTarget = control;
            UiFieldBox box = null;
            Control fieldRow = control;
            if (control is TextBox || control is ComboBox || control is DateTimePicker || control is NumericUpDown)
            {
                box = new UiFieldBox(control);
                fieldRow = box;
            }

            Label err = new Label();
            err.Text = "";
            err.Visible = false;
            err.AutoSize = false;
            err.Height = 0;
            err.Font = Theme.SmallFont;
            err.ForeColor = Theme.DangerText;
            err.TextAlign = ContentAlignment.TopLeft;

            int baseH = l.Height + fieldRow.Height + 8;
            p.Height = baseH;
            Form(p, l, fieldRow, err);

            if (innerTarget != null)
            {
                if (string.IsNullOrEmpty(innerTarget.AccessibleName) && !string.IsNullOrEmpty(label))
                    innerTarget.AccessibleName = label.TrimEnd(':', ' ');
                FieldErrorState st = new FieldErrorState();
                st.Box = box;
                st.ErrorLabel = err;
                st.Wrapper = p;
                st.BaseHeight = baseH;
                _fieldErrors.Add(new KeyValuePair<WeakReference, FieldErrorState>(new WeakReference(innerTarget), st));
            }
            return p;
        }

        // Champ label + UiFieldBox + bouton sur la même ligne (Parcourir, etc.).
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
            l.Font = Theme.SmallFont;
            l.ForeColor = Theme.Muted;
            l.TextAlign = ContentAlignment.BottomLeft;
            l.Padding = new Padding(0, 0, 0, 2);

            Control fieldHost = control;
            UiFieldBox box = null;
            if (control is TextBox || control is ComboBox || control is DateTimePicker || control is NumericUpDown)
            {
                box = new UiFieldBox(control);
                fieldHost = box;
            }

            TableLayoutPanel row = new TableLayoutPanel();
            row.ColumnCount = 2;
            row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.Margin = new Padding(0);
            row.Padding = new Padding(0);
            int rowH = Math.Max(34, Math.Max(fieldHost.Height, button.Height) + 2);
            row.Height = rowH;
            fieldHost.Dock = DockStyle.Fill;
            fieldHost.Margin = new Padding(0, 1, 0, 1);
            button.Dock = DockStyle.Fill;
            button.Margin = new Padding(Theme.S2, 0, 0, 0);
            row.Controls.Add(fieldHost, 0, 0);
            row.Controls.Add(button, 1, 0);

            Label err = new Label();
            err.Text = "";
            err.Visible = false;
            err.AutoSize = false;
            err.Height = 0;
            err.Font = Theme.SmallFont;
            err.ForeColor = Theme.DangerText;

            int baseH = l.Height + rowH + 8;
            p.Height = baseH;
            Form(p, l, row, err);

            if (control != null)
            {
                if (string.IsNullOrEmpty(control.AccessibleName) && !string.IsNullOrEmpty(label))
                    control.AccessibleName = label.TrimEnd(':', ' ');
                FieldErrorState st = new FieldErrorState();
                st.Box = box;
                st.ErrorLabel = err;
                st.Wrapper = p;
                st.BaseHeight = baseH;
                _fieldErrors.Add(new KeyValuePair<WeakReference, FieldErrorState>(new WeakReference(control), st));
            }
            return p;
        }

        public static void Margins(Control c, int left, int top, int right, int bottom)
        {
        }

        // ---------------- notifications ----------------
        internal static bool SuppressDialogs = false;
        internal static string LastNotifyMessage = "";
        internal static string LastErrorMessage = "";
        internal static string LastModalErrorMessage = "";

        public static void Notify(string message) { ShowToast(message, ToastKind.Ok); }
        public static void Notify(IWin32Window owner, string message) { ShowToast(message, ToastKind.Ok); }
        public static void ToastInfo(string message) { ShowToast(message, ToastKind.Info); }
        public static void NotifyWarn(string message) { ShowToast(message, ToastKind.Warn); }
        public static void NotifyError(string message) { ShowToast(message, ToastKind.Danger); }

        public static void ShowToast(string message, ToastKind kind)
        {
            if (kind == ToastKind.Danger) LastErrorMessage = message ?? "";
            else LastNotifyMessage = message ?? "";
            if (SuppressDialogs) return;
            Toast t = new Toast(message, kind);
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
            LastModalErrorMessage = message ?? "";
            if (SuppressDialogs) return;
            MessageBox.Show(owner, message, "Établi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static bool ConfirmTyped(IWin32Window owner, string title, string message, string typedRequired)
        {
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false; f.MaximizeBox = false;
            f.ClientSize = new Size(480, 250);
            f.BackColor = Theme.Bg;
            f.Font = Theme.BodyFont;

            Panel body = new Panel();
            body.Padding = new Padding(Theme.S4, Theme.S3, Theme.S4, Theme.S2);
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
            hint.Font = Theme.SmallFont;
            hint.ForeColor = Theme.Muted;

            TextBox input = Input();
            input.Font = Theme.FontOf(11f, FontStyle.Regular);
            UiFieldBox box = new UiFieldBox(input);

            Form(body, msg, hint, box);

            FlowLayoutPanel buttons = ButtonsRow();
            buttons.Height = 52;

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

    // Toast non bloquant empilable verticalement sans vol de focus.
    public class Toast : TvForm
    {
        private static readonly List<Toast> _active = new List<Toast>();
        private Timer _timer;
        private Timer _t2;
        private bool _disposed;
        private string _message;
        private ToastKind _kind;
        private Color _color;

        public Toast(string message, Color color) : this(message, KindFromColor(color)) { }

        public Toast(string message, ToastKind kind)
        {
            _message = message ?? "";
            _kind = kind;
            _color = ColorForKind(kind);

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Color.FromArgb(15, 23, 42);
            Opacity = 0;
            Size = new Size(380, 52);
            Cursor = Cursors.Hand;
            _active.Add(this);
            RepositionAll();

            Paint += Draw;
            Click += delegate { DismissNow(); };
            _timer = new Timer();
            _timer.Interval = 20;
            _timer.Tick += FadeIn;
            MainForm.RegisterTimer(_timer);
            _timer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        internal void SnapOpaque()
        {
            MainForm.DisposeTimer(ref _timer);
            MainForm.DisposeTimer(ref _t2);
            _op = 1.0;
            _hold = 2;
            Opacity = 1.0;
            Invalidate();
        }

        private static ToastKind KindFromColor(Color c)
        {
            if (c == Theme.Danger) return ToastKind.Danger;
            if (c == Theme.Warn || c == Theme.Amber) return ToastKind.Warn;
            if (c == Theme.Primary || c == Theme.PrimaryText) return ToastKind.Info;
            return ToastKind.Ok;
        }

        private static Color ColorForKind(ToastKind k)
        {
            switch (k)
            {
                case ToastKind.Danger: return Color.FromArgb(248, 113, 113);
                case ToastKind.Warn: return Color.FromArgb(251, 191, 36);
                case ToastKind.Info: return Color.FromArgb(56, 189, 248);
                default: return Color.FromArgb(74, 222, 128);
            }
        }

        private static void RepositionAll()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int bottomY = wa.Bottom - 16;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                Toast t = _active[i];
                if (t == null || t.IsDisposed) { _active.RemoveAt(i); continue; }
                t.Location = new Point(wa.Right - t.Size.Width - 16, bottomY - t.Size.Height);
                bottomY -= (t.Size.Height + 8);
            }
        }

        private void DismissNow()
        {
            MainForm.DisposeTimer(ref _timer);
            MainForm.DisposeTimer(ref _t2);
            if (!IsDisposed) Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                _active.Remove(this);
                RepositionAll();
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
                _op += 0.14;
                if (_op >= 1) { _op = 1; _hold = 1; }
                Opacity = _op;
            }
            else if (_hold == 1)
            {
                _hold = 2;
                _t2 = new Timer();
                _t2.Interval = 2800;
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
                _op -= 0.12;
                if (_op <= 0)
                {
                    DismissNow();
                    return;
                }
                Opacity = _op;
            }
        }

        private void Draw(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int rad = Theme.Px(this, 8);
            int padX = Theme.Px(this, 12);
            int iconSz = Theme.Px(this, 18);
            int txtX = Theme.Px(this, 38);
            int txtRight = Theme.Px(this, 62);
            int closeW = Theme.Px(this, 22);
            using (GraphicsPath p = Ui.RoundPath(new Rectangle(0, 0, Width - 1, Height - 1), rad))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (Pen pen = new Pen(_color, 2f))
            {
                g.FillPath(bg, p);
                g.DrawPath(pen, p);
            }

            // Icône GDI+ par sévérité
            Rectangle ir = new Rectangle(padX, (Height - iconSz) / 2, iconSz, iconSz);
            using (SolidBrush br = new SolidBrush(_color)) g.FillEllipse(br, ir);
            string glyph = _kind == ToastKind.Danger ? "!" : (_kind == ToastKind.Warn ? "!" : (_kind == ToastKind.Info ? "i" : "✓"));
            TextRenderer.DrawText(g, glyph, Theme.SmallBoldFont, ir, Color.FromArgb(15, 23, 42),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            TextRenderer.DrawText(g, _message, Theme.BodyFont, new Rectangle(txtX, 4, Width - txtRight, Height - 8),
                Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, "×", Theme.SmallBoldFont, new Rectangle(Width - closeW - 4, 0, closeW, Height),
                Color.FromArgb(148, 163, 184), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
