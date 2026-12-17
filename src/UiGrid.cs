// Établi — AGPL-3.0
// Aides UI communes aux pages : grille moderne (34 px, zébrage, survol,
// sans quadrillage vertical, pastilles de statut avec texte, montants EUR à droite).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;

namespace Etabli
{
    public static class UiGrid
    {
        public static void ApplyTheme(DataGridView g)
        {
            if (g == null || g.IsDisposed) return;
            g.BackgroundColor = Theme.Panel;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.PanelAlt;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.PanelAlt;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Text;

            g.DefaultCellStyle.BackColor = Theme.Panel;
            g.DefaultCellStyle.ForeColor = Theme.Text;
            g.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;

            g.AlternatingRowsDefaultCellStyle.BackColor = Theme.PanelAlt;
            g.AlternatingRowsDefaultCellStyle.ForeColor = Theme.Text;
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Theme.Text;
            g.GridColor = Theme.Border;
            g.Invalidate(true);
        }

        public static void Setup(DataGridView g)
        {
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            g.RowTemplate.Height = 34;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 36;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.EnableResizing;

            g.DefaultCellStyle.Font = Theme.BodyFont;
            g.ColumnHeadersDefaultCellStyle.Font = Theme.BodyBoldFont;
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(Theme.S2, 0, Theme.S2, 0);
            g.DefaultCellStyle.Padding = new Padding(Theme.S2, 2, Theme.S2, 2);

            ApplyTheme(g);

            try
            {
                PropertyInfo db = typeof(DataGridView).GetProperty("DoubleBuffered",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (db != null) db.SetValue(g, true, null);
            }
            catch { }

            int hoverRow = -1;
            g.CellMouseEnter += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex != hoverRow)
                {
                    int prev = hoverRow;
                    hoverRow = e.RowIndex;
                    if (prev >= 0 && prev < g.RowCount) g.InvalidateRow(prev);
                    if (hoverRow >= 0 && hoverRow < g.RowCount) g.InvalidateRow(hoverRow);
                }
            };
            g.MouseLeave += delegate
            {
                if (hoverRow >= 0)
                {
                    int prev = hoverRow;
                    hoverRow = -1;
                    if (prev < g.RowCount) g.InvalidateRow(prev);
                }
            };
            g.RowPrePaint += delegate(object s, DataGridViewRowPrePaintEventArgs e)
            {
                if (e.RowIndex < 0 || e.RowIndex >= g.RowCount) return;
                DataGridViewRow row = g.Rows[e.RowIndex];
                if (!row.Selected && e.RowIndex == hoverRow)
                {
                    row.DefaultCellStyle.BackColor = Theme.PrimaryLight;
                }
                else
                {
                    row.DefaultCellStyle.BackColor = Color.Empty;
                }
            };

            g.CellPainting += delegate(object s, DataGridViewCellPaintingEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string colName = g.Columns[e.ColumnIndex].Name ?? "";
                string normCol = colName.Trim().ToLowerInvariant();
                if (normCol != "statut" && normCol != "s" && normCol != "status" && normCol != "etat") return;

                string text = e.FormattedValue != null ? e.FormattedValue.ToString().Trim() : "";
                if (string.IsNullOrEmpty(text)) return;

                Color fg, pillBg;
                PillColors(text, out fg, out pillBg);

                bool selected = (e.State & DataGridViewElementStates.Selected) == DataGridViewElementStates.Selected;
                Color rowBg = selected ? e.CellStyle.SelectionBackColor
                    : (e.RowIndex == hoverRow ? Theme.PrimaryLight
                    : ((e.RowIndex % 2 == 1) ? g.AlternatingRowsDefaultCellStyle.BackColor : g.DefaultCellStyle.BackColor));
                if (rowBg == Color.Empty) rowBg = g.DefaultCellStyle.BackColor;

                Graphics gr = e.Graphics;
                using (SolidBrush br = new SolidBrush(rowBg)) gr.FillRectangle(br, e.CellBounds);
                using (Pen linePen = new Pen(g.GridColor, 1f))
                    gr.DrawLine(linePen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right - 1, e.CellBounds.Bottom - 1);

                Font pf = Theme.SmallBoldFont;
                Size txtSz = TextRenderer.MeasureText(text, pf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                int padX = 10;
                int pillW = Math.Min(Math.Max(28, txtSz.Width + padX * 2), Math.Max(28, e.CellBounds.Width - 12));
                int pillH = Math.Min(Math.Max(20, txtSz.Height + 6), Math.Max(20, e.CellBounds.Height - 8));
                int pillX = e.CellBounds.X + 8;
                int pillY = e.CellBounds.Y + (e.CellBounds.Height - pillH) / 2;
                Rectangle pillRect = new Rectangle(pillX, pillY, pillW, pillH);

                SmoothingMode prevSm = gr.SmoothingMode;
                gr.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = Ui.RoundPath(pillRect, pillH / 2))
                using (SolidBrush pBr = new SolidBrush(pillBg))
                {
                    gr.FillPath(pBr, path);
                }
                gr.SmoothingMode = prevSm;

                TextRenderer.DrawText(gr, text, pf, pillRect, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

                e.Handled = true;
            };

            g.ColumnAdded += delegate(object s, DataGridViewColumnEventArgs e)
            {
                ApplyColumnStyle(g, e.Column);
            };
            g.Layout += delegate { ApplyMinWidths(g); };
            g.FontChanged += delegate { ApplyMinWidths(g); };
        }

        public static void RightAlignEur(DataGridViewColumn col)
        {
            if (col == null) return;
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }

        private static void ApplyColumnStyle(DataGridView g, DataGridViewColumn col)
        {
            ApplyColumnMinWidth(g, col);
            if (col == null) return;
            string n = (col.Name ?? "").ToLowerInvariant();
            string h = (col.HeaderText ?? "").ToLowerInvariant();
            if (n.Contains("ht") || n.Contains("ttc") || n.Contains("montant") || n.Contains("prix") || n == "ca" ||
                h.Contains("ht") || h.Contains("ttc") || h.Contains("montant") || h.Contains("prix") || h.Contains("€"))
            {
                RightAlignEur(col);
            }
        }

        public static void ApplyMinWidths(DataGridView g)
        {
            if (g == null) return;
            foreach (DataGridViewColumn col in g.Columns)
            {
                ApplyColumnMinWidth(g, col);
            }
        }

        private static void ApplyColumnMinWidth(DataGridView g, DataGridViewColumn col)
        {
            if (col == null) return;
            Font hf = g.ColumnHeadersDefaultCellStyle.Font ?? g.Font;
            if (hf == null || string.IsNullOrEmpty(col.HeaderText)) return;
            Size sz = TextRenderer.MeasureText(col.HeaderText, hf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
            int minW = Math.Max(48, sz.Width + 20);
            if (col.MinimumWidth < minW) col.MinimumWidth = minW;
        }

        public static string StatusLabel(string statut)
        {
            switch (statut)
            {
                case "recu": return "Reçu";
                case "planifie": return "Planifié";
                case "en_cours": return "En cours";
                case "controle": return "Contrôle";
                case "pret": return "Prêt";
                case "livre": return "Livré";
                case "facture": return "Facturé";
                case "annule": return "Annulé";
                case "a_faire": return "À faire";
                case "fait": return "Fait";
                case "brouillon": return "Brouillon";
                case "emise": return "Émise";
                case "ok": return "OK";
                case "quarantaine": return "Quarantaine";
                case "rappele": return "Rappelé";
                default: return statut;
            }
        }

        public static void PillColors(string status, out Color fg, out Color bg)
        {
            string key = NormalizeStatusKey(status);
            switch (key)
            {
                case "pret":
                case "livre":
                case "payee":
                case "fait":
                case "ok":
                case "signee":
                case "conforme":
                    fg = Theme.Ok;
                    bg = Theme.OkBg;
                    return;

                case "planifie":
                case "en_cours":
                case "emise":
                case "a_faire":
                    fg = Color.FromArgb(11, 94, 117);      // #0B5E75 (> 6:1 sur #E0F2FE)
                    bg = Color.FromArgb(224, 242, 254);    // #E0F2FE
                    return;

                case "controle":
                case "impayee":
                    fg = Theme.Warn;
                    bg = Theme.WarnBg;
                    return;

                case "annule":
                case "en_retard":
                case "quarantaine":
                case "rappele":
                case "erreur":
                    fg = Theme.Danger;
                    bg = Theme.DangerBg;
                    return;

                default: // recu, facture, brouillon, avoiree, etc.
                    fg = Color.FromArgb(51, 65, 85);       // #334155 (> 7.8:1 sur #E2E8F0)
                    bg = Color.FromArgb(226, 232, 240);    // #E2E8F0
                    return;
            }
        }

        public static Color StatusColor(string statut)
        {
            Color fg, bg;
            PillColors(statut, out fg, out bg);
            return fg;
        }

        private static string NormalizeStatusKey(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = Store.Normalize(s).Replace(' ', '_').Replace('-', '_');
            if (t.StartsWith("impay")) return "impayee";
            if (t.StartsWith("pay")) return "payee";
            if (t.StartsWith("en_retard") || t == "retard") return "en_retard";
            if (t.StartsWith("avoir")) return "avoiree";
            if (t.StartsWith("emis")) return "emise";
            return t;
        }

        public static string DateFr(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return "";
            DateTime d;
            if (DateTime.TryParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d.ToString("dd/MM/yyyy");
            if (DateTime.TryParseExact(iso, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                return d.ToString("dd/MM/yyyy HH:mm");
            return iso;
        }

        public static string Eur(long cents)
        {
            double v = cents / 100.0;
            return v.ToString("0.00", CultureInfo.InvariantCulture).Replace(".", ",") + " €";
        }

        public static void PaintStatusCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            DataGridView g = (DataGridView)sender;
            if (e.CellStyle == null) return;
            string colName = (g.Columns[e.ColumnIndex].Name ?? "").ToLowerInvariant();
            if (colName != "statut" && colName != "s" && colName != "status" && colName != "etat") return;
            object v = g.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
            string s = v != null ? v.ToString() : "";
            e.CellStyle.ForeColor = StatusColor(s);
            e.CellStyle.Font = Theme.SmallBoldFont;
        }
    }
}
