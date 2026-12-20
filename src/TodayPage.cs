// Établi — AGPL-3.0
// Page Aujourd'hui : tableau de bord calcule (aucune donnee inventee) :
// livraisons du jour et du lendemain, retards, essayages, travaux sans
// tache, lots, stock, BL non factures, factures en retard, sauvegarde,
// verrou et licence.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Etabli
{
    public class TodayPage : UserControl
    {
        private TableLayoutPanel _kpiRow;
        private Label _kpiDueVal, _kpiLateVal, _kpiFitVal, _kpiInvVal;
        private TableLayoutPanel _grid;

        public event Action<Travail> OpenWork;

        public TodayPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            Label hint;
            Panel top = Ui.PageHeader("Aujourd'hui", "Chaque ligne s'ouvre en un clic. F5 pour rafraîchir.", out hint);

            _kpiRow = new TableLayoutPanel();
            _kpiRow.Name = "today.kpi";
            _kpiRow.Height = 84;
            _kpiRow.ColumnCount = 4;
            _kpiRow.RowCount = 1;
            _kpiRow.Padding = new Padding(Theme.S3, Theme.S1, Theme.S3, Theme.S1);
            _kpiRow.BackColor = Theme.Bg;
            for (int c = 0; c < 4; c++) _kpiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            _kpiRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _kpiRow.Controls.Add(MakeKpiCard("À livrer aujourd'hui", "kpi.due.value", "today", out _kpiDueVal), 0, 0);
            _kpiRow.Controls.Add(MakeKpiCard("En retard", "kpi.late.value", "works", out _kpiLateVal), 1, 0);
            _kpiRow.Controls.Add(MakeKpiCard("Essayages du jour", "kpi.fit.value", "prod", out _kpiFitVal), 2, 0);
            _kpiRow.Controls.Add(MakeKpiCard("Factures en retard", "kpi.inv.value", "billing", out _kpiInvVal), 3, 0);

            _grid = new TableLayoutPanel();
            _grid.Name = "today.grid";
            _grid.ColumnCount = 3;
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            _grid.AutoScroll = true;
            _grid.Padding = new Padding(Theme.S2, Theme.S1, Theme.S2, Theme.S1);

            Ui.Stack(this, _grid, new Control[] { top, _kpiRow }, null);

            RefreshData();
        }

        private Control MakeKpiCard(string titleText, string valueName, string iconKey, out Label valueLbl)
        {
            Panel card = Ui.Card();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(Theme.S1);
            card.Padding = new Padding(Theme.S3, Theme.S2, Theme.S3, Theme.S1);

            Panel topRow = new Panel();
            topRow.Height = 24;
            topRow.BackColor = Theme.Panel;
            topRow.Margin = new Padding(0);

            Label cap = new Label();
            cap.Text = titleText;
            cap.Font = Theme.SmallFont;
            cap.ForeColor = Theme.Muted;
            cap.BackColor = Theme.Panel;
            cap.AutoSize = false;
            cap.Dock = DockStyle.Fill;
            cap.TextAlign = ContentAlignment.MiddleLeft;

            Panel iconBox = new Panel();
            iconBox.Width = 26;
            iconBox.Dock = DockStyle.Right;
            iconBox.BackColor = Theme.Panel;
            iconBox.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                UiIcons.Draw(e.Graphics, iconKey, new Rectangle(4, 3, 18, 18), Theme.PrimaryText);
            };

            topRow.Controls.Add(cap);
            topRow.Controls.Add(iconBox);

            valueLbl = new Label();
            valueLbl.Name = valueName;
            valueLbl.AccessibleName = titleText;
            valueLbl.Text = "0";
            valueLbl.Font = Theme.DisplayFont;
            valueLbl.ForeColor = Theme.Text;
            valueLbl.BackColor = Theme.Panel;
            valueLbl.AutoSize = false;
            valueLbl.TextAlign = ContentAlignment.MiddleLeft;

            Ui.Stack(card, valueLbl, new Control[] { topRow }, null);
            return card;
        }

        private class Section
        {
            public string Title;
            public List<string> Items = new List<string>();
            public List<Travail> Works = new List<Travail>();
            public Color TitleColor = Theme.Text;

            public Section(string title, Color color)
            {
                Title = title;
                TitleColor = color;
            }
        }

        public void RefreshData()
        {
            DateTime now = Clock.Now();
            string today = now.ToString("yyyy-MM-dd");

            List<Travail> dueToday = Store.DueWorks(now);
            List<Travail> dueTomorrow = Store.DueWorks(now.AddDays(1));
            List<Travail> lateWorks = Store.LateWorks();
            List<Travail> fittings = new List<Travail>();
            foreach (Travail t in Store.Data.Travaux)
            {
                if (t.EnEssayage && t.DateEssayage == today) fittings.Add(t);
            }
            List<Facture> overdueInv = Store.OverdueInvoices();

            Color alertTone = Theme.DangerText;
            Color warnTone = Theme.WarnText;

            if (_kpiDueVal != null)
            {
                _kpiDueVal.Text = dueToday.Count.ToString();
                _kpiDueVal.ForeColor = dueToday.Count > 0 ? Theme.PrimaryText : Theme.Text;
            }
            if (_kpiLateVal != null)
            {
                _kpiLateVal.Text = lateWorks.Count.ToString();
                _kpiLateVal.ForeColor = lateWorks.Count > 0 ? alertTone : Theme.Text;
            }
            if (_kpiFitVal != null)
            {
                _kpiFitVal.Text = fittings.Count.ToString();
                _kpiFitVal.ForeColor = fittings.Count > 0 ? Theme.PrimaryText : Theme.Text;
            }
            if (_kpiInvVal != null)
            {
                _kpiInvVal.Text = overdueInv.Count.ToString();
                _kpiInvVal.ForeColor = overdueInv.Count > 0 ? alertTone : Theme.Text;
            }

            _grid.SuspendLayout();
            _grid.Controls.Clear();
            _grid.RowStyles.Clear();
            _grid.RowCount = 0;

            List<Section> sections = new List<Section>();

            Section s;

            s = new Section("À livrer aujourd'hui", Theme.PrimaryText);
            foreach (Travail t in dueToday) AddWork(s, t);
            sections.Add(s);

            s = new Section("À livrer demain", Theme.Text);
            foreach (Travail t in dueTomorrow) AddWork(s, t);
            sections.Add(s);

            s = new Section("En retard", alertTone);
            foreach (Travail t in lateWorks) AddWork(s, t);
            sections.Add(s);

            s = new Section("Essayages du jour", Theme.PrimaryText);
            foreach (Travail t in fittings) AddWork(s, t);
            sections.Add(s);

            s = new Section("Travaux sans tâche planifiée", warnTone);
            foreach (Travail t in Store.UnplannedWorks()) AddWork(s, t);
            sections.Add(s);

            s = new Section("Dossiers MDR incomplets", warnTone);
            foreach (Travail t in Store.IncompleteMdrWorks()) AddWork(s, t);
            sections.Add(s);

            s = new Section("Lots périmés", alertTone);
            foreach (Lot l in Store.ExpiredLots())
            {
                Materiau m = Store.GetMateriau(l.MateriauId);
                s.Items.Add("Lot " + l.Numero + " (" + (m != null ? m.Libelle : "?") + ")");
            }
            sections.Add(s);

            s = new Section("Lots périmant sous 30 jours", warnTone);
            foreach (Lot l in Store.SoonExpiringLots(30))
            {
                Materiau m = Store.GetMateriau(l.MateriauId);
                s.Items.Add("Lot " + l.Numero + " (" + (m != null ? m.Libelle : "?") + ") le " + UiGrid.DateFr(l.PeremptionDate));
            }
            sections.Add(s);

            s = new Section("Stock sous le seuil", warnTone);
            foreach (Materiau m in Store.MaterialsBelowThreshold())
            {
                s.Items.Add(m.Libelle + " (" + m.Fabricant + " " + m.Reference + ")");
            }
            sections.Add(s);

            s = new Section("Lots rappelés", alertTone);
            foreach (Lot l in Store.RecalledLots())
            {
                Materiau m = Store.GetMateriau(l.MateriauId);
                s.Items.Add("Lot " + l.Numero + " (" + (m != null ? m.Libelle : "?") + ") : " + l.MotifRappel);
            }
            sections.Add(s);

            s = new Section("BL livrés non facturés", Theme.Text);
            foreach (BonLivraison bl in Store.Data.Bons)
            {
                if (bl.Livre && bl.FactureId.Length == 0)
                {
                    s.Items.Add(bl.Numero + " - " + Store.ClientName(bl.ClientId) + " - " + bl.Lignes.Count + " travail(x)");
                }
            }
            sections.Add(s);

            s = new Section("Factures en retard", alertTone);
            foreach (Facture f in overdueInv)
            {
                s.Items.Add(f.Numero + " - " + Store.ClientName(f.ClientId) + " - " + UiGrid.Eur(f.TotalTtc) + " (échue le " + UiGrid.DateFr(f.DateEcheance) + ")");
            }
            sections.Add(s);

            s = new Section("État du poste", Theme.Text);
            string backup = Store.Data.Settings.LastDailyBackup == today
                ? "Sauvegarde du jour : OK"
                : "Sauvegarde du jour : à faire";
            s.Items.Add(backup);
            s.Items.Add("Licence — " + LicenseState.StatusText());
            s.Items.Add(LicenseState.ClockAhead
                ? "Verrou : poste lecteur (horloge en avance)"
                : (NasLock.IsWriter ? "Verrou : poste écrivain" : "Verrou : lecture seule (autre poste)"));
            foreach (string a in Store.GetAlertsSnapshot()) s.Items.Add(a);
            sections.Add(s);

            int gridCount = sections.Count - 1; // 12 sections sur 3 colonnes -> 4 lignes, dernière carte pleine largeur sur ligne 4
            int gridRows = (gridCount + 2) / 3;
            int totalRows = gridRows + 1;
            _grid.RowCount = totalRows + 1;
            for (int r = 0; r < totalRows; r++)
            {
                _grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            _grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            for (int i = 0; i < gridCount; i++)
            {
                int col = i % 3;
                int row = i / 3;
                _grid.Controls.Add(MakeCard(sections[i]), col, row);
            }
            Control statusCard = MakeCard(sections[sections.Count - 1]);
            _grid.Controls.Add(statusCard, 0, gridRows);
            _grid.SetColumnSpan(statusCard, 3);
            _grid.ResumeLayout(true);
        }

        private void AddWork(Section s, Travail t)
        {
            Patient p = Store.GetPatient(t.PatientId);
            s.Items.Add(t.Numero + " - " + Store.ClientName(t.ClientId) +
                " - " + (p != null ? (p.Nom.Length > 0 ? p.Nom : p.Code) : "?") +
                " (" + UiGrid.StatusLabel(t.Statut) + ")");
            s.Works.Add(t);
        }

        private Control MakeCard(Section s)
        {
            Panel card = Ui.Card();
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(2);
            card.Padding = new Padding(10, 5, 10, 5);
            bool isPostStatus = s.Title == "État du poste";
            bool showResetBtn = isPostStatus && LicenseState.ReadOnly &&
                Store.CurrentUser != null && Store.CurrentUser.Role == "gerant";
            int alertCount = isPostStatus ? Math.Max(0, s.Items.Count - 3) : 0;
            int cardH;
            if (isPostStatus)
            {
                cardH = 54 + (alertCount * 22) + (showResetBtn ? 34 : 0);
            }
            else if (s.Items.Count == 0)
            {
                cardH = 44;
            }
            else
            {
                cardH = 38 + Math.Min(4, s.Items.Count) * 18;
            }
            card.Height = cardH;
            card.MinimumSize = new Size(0, cardH);

            Label title = new Label();
            title.Text = s.Title + " (" + s.Items.Count + ")";
            title.AutoSize = false;
            title.Height = 20;
            title.Font = Theme.BodyBoldFont;
            title.ForeColor = s.TitleColor;
            title.BackColor = Theme.Panel;
            title.TextAlign = ContentAlignment.MiddleLeft;

            Control content;
            if (s.Items.Count == 0)
            {
                Label empty = new Label();
                empty.Text = "Rien à signaler.";
                empty.AutoSize = false;
                empty.Font = Theme.SmallFont;
                empty.ForeColor = Theme.Muted;
                empty.BackColor = Theme.Panel;
                empty.TextAlign = ContentAlignment.MiddleLeft;
                content = empty;
            }
            else if (isPostStatus)
            {
                FlowLayoutPanel row = new FlowLayoutPanel();
                row.FlowDirection = FlowDirection.LeftToRight;
                row.WrapContents = true;
                row.BackColor = Theme.Panel;
                row.Margin = new Padding(0);
                row.Padding = new Padding(0);
                List<Label> alertLabels = new List<Label>();
                for (int i = 0; i < s.Items.Count; i++)
                {
                    bool isAlert = i >= 3;
                    string txt = s.Items[i] ?? "";
                    if (isAlert)
                        txt = txt.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
                    Label itemLbl = new Label();
                    itemLbl.Text = isAlert ? ("!  " + txt) : ((i > 0 ? "•  " : "") + txt);
                    itemLbl.AutoSize = true;
                    itemLbl.Font = isAlert ? Theme.SmallBoldFont : Theme.SmallFont;
                    itemLbl.ForeColor = isAlert ? Theme.DangerText : Theme.Text;
                    itemLbl.BackColor = Theme.Panel;
                    itemLbl.Margin = isAlert ? new Padding(0, 2, 4, 2) : new Padding(0, 1, 14, 1);
                    if (isAlert)
                    {
                        itemLbl.MaximumSize = new Size(880, 0);
                        alertLabels.Add(itemLbl);
                    }
                    row.Controls.Add(itemLbl);
                    if (i == 2 && s.Items.Count > 3) row.SetFlowBreak(itemLbl, true);
                    if (isAlert) row.SetFlowBreak(itemLbl, true);
                }
                if (alertLabels.Count > 0)
                {
                    Action fitAlerts = delegate
                    {
                        int avail = row.ClientSize.Width > 80 ? row.ClientSize.Width : 880;
                        int totalContentH = 22;
                        foreach (Label al in alertLabels)
                        {
                            int maxW = Math.Max(120, avail - al.Margin.Horizontal - 4);
                            al.MaximumSize = new Size(maxW, 0);
                            Size pref = TextRenderer.MeasureText(al.Text, al.Font,
                                new Size(maxW, int.MaxValue), TextFormatFlags.WordBreak);
                            totalContentH += pref.Height + al.Margin.Vertical + 2;
                        }
                        int needCardH = card.Padding.Vertical + title.Height + totalContentH + (showResetBtn ? 34 : 0) + 6;
                        if (needCardH > card.MinimumSize.Height || card.Height != needCardH)
                        {
                            card.MinimumSize = new Size(0, needCardH);
                            card.Height = needCardH;
                        }
                    };
                    row.SizeChanged += delegate { fitAlerts(); };
                    fitAlerts();
                }
                content = row;
            }
            else
            {
                ListBox list = new ListBox();
                list.BorderStyle = BorderStyle.None;
                list.BackColor = Theme.Panel;
                list.ForeColor = Theme.Text;
                list.Font = Theme.SmallFont;
                list.IntegralHeight = false;
                list.AccessibleName = s.Title;
                foreach (string item in s.Items) list.Items.Add(item);
                if (s.Works.Count > 0)
                {
                    list.Cursor = Cursors.Hand;
                    List<Travail> works = s.Works;
                    list.MouseClick += delegate(object sender, MouseEventArgs me)
                    {
                        int idx = list.IndexFromPoint(me.Location);
                        if (idx >= 0 && idx < works.Count && OpenWork != null) OpenWork(works[idx]);
                    };
                    list.DoubleClick += delegate
                    {
                        int idx = list.SelectedIndex;
                        if (idx >= 0 && idx < works.Count && OpenWork != null) OpenWork(works[idx]);
                    };
                    list.KeyDown += delegate(object sender, KeyEventArgs ke)
                    {
                        if (ke.KeyCode == Keys.Enter)
                        {
                            int idx = list.SelectedIndex;
                            if (idx >= 0 && idx < works.Count && OpenWork != null) OpenWork(works[idx]);
                            ke.Handled = true;
                        }
                    };
                }
                content = list;
            }

            if (showResetBtn)
            {
                FlowLayoutPanel bottom = new FlowLayoutPanel();
                bottom.FlowDirection = FlowDirection.LeftToRight;
                bottom.Height = 32;
                bottom.Padding = new Padding(0, Theme.S1, 0, 0);
                bottom.BackColor = Theme.Panel;
                FlatButton resetBtn = FlatButton.SecondaryBtn("Réinitialiser le suivi de dates…");
                resetBtn.Name = "today.license.resetDates";
                resetBtn.Click += delegate
                {
                    if (SettingsPage.PromptResetTrialTracking(this))
                    {
                        RefreshData();
                        MainForm mf = FindForm() as MainForm;
                        if (mf != null) mf.UpdateStatus();
                    }
                };
                bottom.Controls.Add(resetBtn);
                Ui.Stack(card, content, new Control[] { title }, new Control[] { bottom });
            }
            else
            {
                Ui.Stack(card, content, new Control[] { title }, null);
            }
            return card;
        }
    }
}
