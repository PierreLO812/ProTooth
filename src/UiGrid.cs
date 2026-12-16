// Établi — AGPL-3.0
// Aides UI communes aux pages : grille standard, libelles de statut,
// formats de date et de montant.
using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Etabli
{
    public static class UiGrid
    {
        public static void Setup(DataGridView g)
        {
            g.BackgroundColor = Theme.Bg;
            g.BorderStyle = BorderStyle.None;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 30;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.EnableResizing;
            g.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.PrimaryDark;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.PrimaryDark;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            g.DefaultCellStyle.BackColor = Theme.Panel;
            g.DefaultCellStyle.ForeColor = Theme.Text;
            g.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            g.GridColor = Theme.Border;
            g.ColumnAdded += delegate(object s, DataGridViewColumnEventArgs e)
            {
                ApplyColumnMinWidth(g, e.Column);
            };
            g.Layout += delegate { ApplyMinWidths(g); };
            g.FontChanged += delegate { ApplyMinWidths(g); };
            g.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
            {
                // aucune coupure : retour a la ligne desactive, ellipsis par defaut
            };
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
            int minW = Math.Max(48, sz.Width + 16);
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

        public static Color StatusColor(string statut)
        {
            switch (statut)
            {
                case "recu": return Theme.Muted;
                case "planifie": return Theme.Primary;
                case "en_cours": return Theme.Accent;
                case "controle": return Theme.Warn;
                case "pret": return Theme.Ok;
                case "livre": return Theme.Ok;
                case "facture": return Theme.Muted;
                case "annule": return Theme.Danger;
                default: return Theme.Text;
            }
        }

        // Accepte "yyyy-MM-dd" et "yyyy-MM-ddTHH:mm:ssZ".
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

        // Colonne de statut coloree : a brancher sur CellFormatting.
        public static void PaintStatusCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            DataGridView g = (DataGridView)sender;
            if (e.CellStyle == null) return;
            string colName = g.Columns[e.ColumnIndex].Name;
            if (colName != "statut" && colName != "s") return;
            object v = g.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
            string s = v != null ? v.ToString() : "";
            e.CellStyle.ForeColor = StatusColor(Lower(s));
            e.CellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        }

        private static string Lower(string s)
        {
            switch (s)
            {
                case "Reçu": return "recu";
                case "Planifié": return "planifie";
                case "En cours": return "en_cours";
                case "Contrôle": return "controle";
                case "Prêt": return "pret";
                case "Livré": return "livre";
                case "Facturé": return "facture";
                case "Annulé": return "annule";
                default: return s;
            }
        }
    }
}
