// Établi — AGPL-3.0
// Statistiques (M15) : travaux par mois et statut, chiffre d'affaires par
// mois (factures émises, avoirs déduits), top cabinets, délai moyen
// réception→livraison, charge à venir. Un graphique à barres simple en
// GDI+ (aucune dépendance). Aucune donnée patient dans les statistiques.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Etabli
{
    public class StatsPage : UserControl
    {
        private Panel _chart;
        private ComboBox _periodCombo;
        private ComboBox _yearCombo;
        private ComboBox _quarterCombo;
        private DataGridView _worksGrid;
        private DataGridView _clientsGrid;
        private Label _indicators;
        private DateTime _from;
        private DateTime _to;
        private List<ChartBar> _chartData;

        private class ChartBar
        {
            public string Label;
            public long Cents;
            public ChartBar(string label, long cents) { Label = label; Cents = cents; }
        }

        public StatsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);

            // ================= zone de contenu (3 colonnes) =================
            TableLayoutPanel content = new TableLayoutPanel();
            content.Dock = DockStyle.Fill;
            content.ColumnCount = 3;
            content.RowCount = 1;
            content.Padding = new Padding(12, 8, 12, 12);
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28F));
            Controls.Add(content);

            // ---- travaux par mois ----
            Panel cardWorks = Ui.Card();
            cardWorks.Dock = DockStyle.Fill;
            cardWorks.Padding = new Padding(12, 10, 12, 10);
            _worksGrid = NewGrid();
            _worksGrid.Dock = DockStyle.Fill;
            _worksGrid.Columns.Add("Mois", "Mois");
            _worksGrid.Columns.Add("Recus", "Reçus");
            _worksGrid.Columns.Add("Actifs", "Actifs");
            _worksGrid.Columns.Add("Prets", "Prêts");
            _worksGrid.Columns.Add("Livres", "Livrés");
            _worksGrid.Columns.Add("Retards", "En retard");
            cardWorks.Controls.Add(_worksGrid);
            AddTitle(cardWorks, "Travaux par mois et statut");
            content.Controls.Add(cardWorks, 0, 0);

            // ---- top cabinets ----
            Panel cardClients = Ui.Card();
            cardClients.Dock = DockStyle.Fill;
            cardClients.Padding = new Padding(12, 10, 12, 10);
            _clientsGrid = NewGrid();
            _clientsGrid.Dock = DockStyle.Fill;
            _clientsGrid.Columns.Add("Client", "Cabinet");
            _clientsGrid.Columns.Add("Factures", "Factures");
            _clientsGrid.Columns.Add("Ca", "CA HT");
            cardClients.Controls.Add(_clientsGrid);
            AddTitle(cardClients, "Top cabinets par chiffre d'affaires");
            content.Controls.Add(cardClients, 1, 0);

            // ---- indicateurs et charge ----
            Panel cardInd = Ui.Card();
            cardInd.Dock = DockStyle.Fill;
            cardInd.Padding = new Padding(12, 10, 12, 10);
            _indicators = Ui.Muted("");
            _indicators.Dock = DockStyle.Fill;
            _indicators.TextAlign = ContentAlignment.TopLeft;
            cardInd.Controls.Add(_indicators);
            AddTitle(cardInd, "Indicateurs et charge à venir");
            content.Controls.Add(cardInd, 2, 0);

            // ================= graphique (CA par mois) =================
            _chart = new Panel();
            _chart.Dock = DockStyle.Top;
            _chart.Height = 240;
            _chart.BackColor = Theme.Panel;
            _chart.Padding = new Padding(12, 4, 12, 4);
            _chart.Paint += DrawChart;
            Controls.Add(_chart);

            // ================= barre de période (haut) =================
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 44;
            toolbar.Padding = new Padding(12, 8, 12, 0);
            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.WrapContents = false;
            Label l1 = Ui.Muted("Période :");
            l1.Padding = new Padding(0, 6, 6, 0);
            _periodCombo = Ui.Combo();
            _periodCombo.Width = 150;
            _periodCombo.Items.Add("Ce mois");
            _periodCombo.Items.Add("Ce trimestre");
            _periodCombo.Items.Add("Cette année");
            _periodCombo.Items.Add("12 derniers mois");
            _periodCombo.SelectedIndex = 3;
            _periodCombo.SelectedIndexChanged += delegate { RefreshData(); };
            Label l2 = Ui.Muted("Rapport qualité :");
            l2.Padding = new Padding(24, 6, 6, 0);
            _yearCombo = Ui.Combo();
            _yearCombo.Width = 80;
            int y = Clock.Now().Year;
            for (int i = 0; i < 6; i++) _yearCombo.Items.Add(y - i);
            _yearCombo.SelectedIndex = 0;
            _quarterCombo = Ui.Combo();
            _quarterCombo.Width = 60;
            _quarterCombo.Items.Add("T1");
            _quarterCombo.Items.Add("T2");
            _quarterCombo.Items.Add("T3");
            _quarterCombo.Items.Add("T4");
            _quarterCombo.SelectedIndex = (Clock.Now().Month - 1) / 3;
            FlatButton exportBtn = FlatButton.SecondaryBtn("Exporter le rapport (PDF)");
            exportBtn.Click += delegate { ExportQuarterReport(); };
            row.Controls.Add(l1);
            row.Controls.Add(_periodCombo);
            row.Controls.Add(l2);
            row.Controls.Add(_yearCombo);
            row.Controls.Add(_quarterCombo);
            row.Controls.Add(exportBtn);
            toolbar.Controls.Add(row);
            Controls.Add(toolbar);

            RefreshData();
        }

        // Recalcule toutes les statistiques depuis le Store.
        public void RefreshData()
        {
            ComputePeriod();
            List<DateTime> months = new List<DateTime>();
            for (DateTime m = new DateTime(_from.Year, _from.Month, 1); m <= _to; m = m.AddMonths(1))
                months.Add(m);

            // ---- travaux par mois et statut ----
            _worksGrid.Rows.Clear();
            foreach (DateTime m in months)
            {
                string key = m.ToString("yyyy-MM");
                int received = 0, active = 0, ready = 0, delivered = 0, late = 0;
                foreach (Travail t in Store.Data.Travaux)
                {
                    if (t.DateReception.StartsWith(key))
                    {
                        received++;
                        if (t.Statut == "pret") ready++;
                        if (t.Statut == "recu" || t.Statut == "planifie" || t.Statut == "en_cours" ||
                            t.Statut == "controle" || t.Statut == "pret")
                            active++;
                    }
                    if (t.DateLivraisonReelle.StartsWith(key))
                    {
                        delivered++;
                        DateTime prom, reel;
                        if (DateTime.TryParse(t.DateLivraisonPromise, out prom) &&
                            DateTime.TryParse(t.DateLivraisonReelle, out reel) && reel.Date > prom.Date)
                            late++;
                    }
                }
                _worksGrid.Rows.Add(m.ToString("MM/yy"), received, active, ready, delivered, late);
            }

            // ---- chiffre d'affaires par mois (factures émises, avoirs déduits) ----
            _chartData = new List<ChartBar>();
            foreach (DateTime m in months)
            {
                string key = m.ToString("yyyy-MM");
                long cents = 0;
                foreach (Facture f in Store.Data.Factures.Where(x => x.Statut == "emise" && x.DateEmission.StartsWith(key)))
                    cents += f.TypeFacture == "avoir" ? -f.TotalHt : f.TotalHt;
                _chartData.Add(new ChartBar(m.ToString("MM/yy"), cents));
            }

            // ---- top cabinets ----
            _clientsGrid.Rows.Clear();
            List<ClientRev> revs = new List<ClientRev>();
            foreach (Facture f in Store.Data.Factures.Where(x => x.Statut == "emise" && x.DateEmission.Length > 0))
            {
                DateTime d;
                if (!DateTime.TryParse(f.DateEmission, out d)) continue;
                if (d < _from || d > _to) continue;
                ClientRev r = revs.FirstOrDefault(x => x.ClientId == f.ClientId);
                if (r == null) { r = new ClientRev(f.ClientId); revs.Add(r); }
                if (f.TypeFacture == "avoir") r.Ca -= f.TotalHt;
                else { r.Ca += f.TotalHt; r.Count++; }
            }
            foreach (ClientRev r in revs.OrderByDescending(x => x.Ca).Take(10))
                _clientsGrid.Rows.Add(Store.ClientName(r.ClientId), r.Count, Eur(r.Ca));

            // ---- indicateurs ----
            double delaySum = 0;
            int delayCount = 0;
            foreach (Travail t in Store.Data.Travaux)
            {
                DateTime rec, reel;
                if (DateTime.TryParse(t.DateReception, out rec) && DateTime.TryParse(t.DateLivraisonReelle, out reel))
                {
                    delaySum += (reel.Date - rec.Date).TotalDays;
                    delayCount++;
                }
            }
            string avgDelay = delayCount > 0 ? (delaySum / delayCount).ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " jours" : "—";
            int lateWorks = Store.LateWorks().Count;
            DateTime today = Clock.Now().Date;
            DateTime week = today.AddDays(7);
            int dueWeek = 0;
            foreach (Travail t in Store.Data.Travaux)
            {
                if (t.Statut == "livre" || t.Statut == "facture" || t.Statut == "annule") continue;
                DateTime prom;
                if (DateTime.TryParse(t.DateLivraisonPromise, out prom) && prom.Date >= today && prom.Date <= week)
                    dueWeek++;
            }
            Dictionary<string, int> durees = new Dictionary<string, int>();
            foreach (ModeleEtape me in Store.Data.ModelesEtape) durees[me.Id] = me.DureeMin;
            int todo = 0, doing = 0, todoMin = 0;
            foreach (Tache ta in Store.Data.Taches)
            {
                if (ta.Statut == "en_cours") doing++;
                else if (ta.Statut == "a_faire")
                {
                    todo++;
                    int dmin;
                    if (durees.TryGetValue(ta.ModeleEtapeId, out dmin)) todoMin += dmin;
                }
            }
            _indicators.Text =
                "Délai moyen réception → livraison : " + avgDelay + "\r\n\r\n" +
                "Travaux en retard (non livrés, date promise dépassée) : " + lateWorks + "\r\n\r\n" +
                "Livraisons promises dans les 7 jours : " + dueWeek + "\r\n\r\n" +
                "Charge à venir : " + todo + " tâche(s) à faire (≈ " +
                (todoMin / 60m).ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " h)\r\n" +
                "Tâches en cours : " + doing;

            _chart.Invalidate();
        }

        // ---- période sélectionnée ----
        private void ComputePeriod()
        {
            DateTime now = Clock.Now().Date;
            int idx = Math.Max(0, _periodCombo.SelectedIndex);
            if (idx == 0)
            {
                _from = new DateTime(now.Year, now.Month, 1);
                _to = _from.AddMonths(1).AddDays(-1);
            }
            else if (idx == 1)
            {
                int q = (now.Month - 1) / 3;
                _from = new DateTime(now.Year, q * 3 + 1, 1);
                _to = _from.AddMonths(3).AddDays(-1);
            }
            else if (idx == 2)
            {
                _from = new DateTime(now.Year, 1, 1);
                _to = new DateTime(now.Year, 12, 31);
            }
            else
            {
                DateTime s = now.AddMonths(-11);
                _from = new DateTime(s.Year, s.Month, 1);
                _to = now;
            }
        }

        // ================= graphique GDI+ : barres du CA mensuel =================

        private void DrawChart(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle r = _chart.ClientRectangle;
            using (SolidBrush bg = new SolidBrush(Theme.Panel)) g.FillRectangle(bg, r);
            using (Font titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (Font small = new Font("Segoe UI", 7.5f))
            using (SolidBrush txt = new SolidBrush(Theme.Text))
            using (SolidBrush mut = new SolidBrush(Theme.Muted))
            using (SolidBrush barBrush = new SolidBrush(Theme.Primary))
            using (SolidBrush negBrush = new SolidBrush(Theme.Danger))
            using (Pen gridPen = new Pen(Theme.Border))
            using (Pen zeroPen = new Pen(Theme.Muted))
            {
                TextRenderer.DrawText(g,
                    "Chiffre d'affaires HT par mois — factures émises (avoirs déduits en rouge)",
                    titleFont, new Point(12, 6), Theme.Text);
                if (_chartData == null || _chartData.Count == 0)
                {
                    TextRenderer.DrawText(g, "Aucune donnée sur la période.", small, new Point(12, 30), Theme.Muted);
                    return;
                }
                long maxPos = 0, maxNeg = 0;
                foreach (ChartBar b in _chartData)
                {
                    if (b.Cents > maxPos) maxPos = b.Cents;
                    if (-b.Cents > maxNeg) maxNeg = -b.Cents;
                }
                if (maxPos == 0 && maxNeg == 0) maxPos = 1;
                if (maxPos == 0) maxPos = 1;
                long total = maxPos + maxNeg;
                float left = 70, top = 32, right = r.Width - 14, bottom = r.Height - 26;
                float plotW = right - left;
                float plotH = bottom - top;
                if (plotW <= 10 || plotH <= 10) return;
                float zeroY = top + plotH * maxPos / total;

                // grille horizontale + étiquettes de valeur
                for (int i = 0; i <= 4; i++)
                {
                    float yy = top + plotH * i / 4f;
                    g.DrawLine(gridPen, left, yy, right, yy);
                    long val = maxPos - total * i / 4;
                    TextRenderer.DrawText(g, ShortEur(val), small,
                        new Rectangle(2, (int)yy - 8, (int)left - 6, 16),
                        Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                }

                // barres
                float n = _chartData.Count;
                float slot = plotW / n;
                float barW = Math.Max(2f, slot * 0.62f);
                for (int i = 0; i < n; i++)
                {
                    ChartBar b = _chartData[i];
                    float h = plotH * Math.Abs(b.Cents) / total;
                    float x = left + slot * i + (slot - barW) / 2f;
                    if (b.Cents >= 0)
                    {
                        if (h > 0) g.FillRectangle(barBrush, x, zeroY - h, barW, h);
                    }
                    else
                    {
                        g.FillRectangle(negBrush, x, zeroY, barW, h);
                    }
                    TextRenderer.DrawText(g, b.Label, small,
                        new Rectangle((int)(left + slot * i), (int)bottom + 4, (int)slot, 16),
                        Theme.Muted, TextFormatFlags.HorizontalCenter);
                }
                g.DrawLine(zeroPen, left, zeroY, right, zeroY);
                g.DrawLine(zeroPen, left, top, left, bottom);
            }
        }

        // ---- rapport qualité trimestriel (PDF) ----
        private void ExportQuarterReport()
        {
            try
            {
                int year = (int)_yearCombo.SelectedItem;
                int quarter = Math.Max(1, _quarterCombo.SelectedIndex + 1);
                List<Incident> incidents = Store.IncidentsForQuarter(year, quarter);
                byte[] pdf = BillingDocs.QuarterlyReport(year, quarter, incidents);
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.FileName = "rapport-qualite-" + year + "-T" + quarter + ".pdf";
                    d.Filter = "Document PDF|*.pdf";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    File.WriteAllBytes(d.FileName, pdf);
                    try { Shell.Open(d.FileName); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); }
                }
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // ---------------- aides ----------------

        private static void AddTitle(Panel card, string title)
        {
            Label t = Ui.Caption(title, true, 9.5f);
            t.Dock = DockStyle.Top;
            t.Padding = new Padding(0, 0, 0, 8);
            card.Controls.Add(t);
        }

        private static DataGridView NewGrid()
        {
            DataGridView g = new DataGridView();
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.BackgroundColor = Theme.Panel;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Theme.Border;
            g.Font = new Font("Segoe UI", 9f);
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Bg;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 28;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            return g;
        }

        private static string Eur(long cents)
        {
            return (cents / 100m).ToString("0.00", CultureInfo.GetCultureInfo("fr-FR")) + " €";
        }

        // Étiquette d'axe compacte ("12 k€", "1,3 M€").
        private static string ShortEur(long cents)
        {
            long a = Math.Abs(cents);
            if (a >= 1000000) return (cents / 1000000m).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " M€";
            if (a >= 100000) return (cents / 100000m).ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " k€";
            return (cents / 100m).ToString("0", CultureInfo.GetCultureInfo("fr-FR")) + " €";
        }

        // CA cumulé d'un cabinet sur la période
        private class ClientRev
        {
            public string ClientId;
            public long Ca;
            public int Count;
            public ClientRev(string clientId) { ClientId = clientId; }
        }
    }
}
