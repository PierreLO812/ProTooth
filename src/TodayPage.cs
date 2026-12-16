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
        private TableLayoutPanel _grid;

        public event Action<Travail> OpenWork;

        public TodayPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            Label hint;
            Panel top = Ui.PageHeader("Aujourd'hui", "Chaque ligne s'ouvre en un clic. F5 pour rafraîchir.", out hint);

            _grid = new TableLayoutPanel();
            _grid.Name = "today.grid";
            _grid.ColumnCount = 2;
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _grid.AutoScroll = true;
            _grid.Padding = new Padding(6);

            Ui.Stack(this, _grid, new Control[] { top }, null);

            RefreshData();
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
            _grid.SuspendLayout();
            _grid.Controls.Clear();
            _grid.RowStyles.Clear();
            _grid.RowCount = 0;

            DateTime now = Clock.Now();
            string today = now.ToString("yyyy-MM-dd");

            List<Section> sections = new List<Section>();

            Section s;

            s = new Section("À livrer aujourd'hui", Theme.Primary);
            foreach (Travail t in Store.DueWorks(now)) AddWork(s, t);
            sections.Add(s);

            s = new Section("À livrer demain", Theme.Text);
            foreach (Travail t in Store.DueWorks(now.AddDays(1))) AddWork(s, t);
            sections.Add(s);

            s = new Section("En retard", Theme.Danger);
            foreach (Travail t in Store.LateWorks()) AddWork(s, t);
            sections.Add(s);

            s = new Section("Essayages du jour", Theme.Accent);
            foreach (Travail t in Store.Data.Travaux)
            {
                if (t.EnEssayage && t.DateEssayage == today) AddWork(s, t);
            }
            sections.Add(s);

            s = new Section("Travaux sans tâche planifiée", Theme.Warn);
            foreach (Travail t in Store.UnplannedWorks()) AddWork(s, t);
            sections.Add(s);

            s = new Section("Dossiers MDR incomplets", Theme.Warn);
            foreach (Travail t in Store.IncompleteMdrWorks()) AddWork(s, t);
            sections.Add(s);

            s = new Section("Lots périmés", Theme.Danger);
            foreach (Lot l in Store.ExpiredLots())
            {
                Materiau m = Store.GetMateriau(l.MateriauId);
                s.Items.Add("Lot " + l.Numero + " (" + (m != null ? m.Libelle : "?") + ")");
            }
            sections.Add(s);

            s = new Section("Lots périmant sous 30 jours", Theme.Warn);
            foreach (Lot l in Store.SoonExpiringLots(30))
            {
                Materiau m = Store.GetMateriau(l.MateriauId);
                s.Items.Add("Lot " + l.Numero + " (" + (m != null ? m.Libelle : "?") + ") le " + UiGrid.DateFr(l.PeremptionDate));
            }
            sections.Add(s);

            s = new Section("Stock sous le seuil", Theme.Warn);
            foreach (Materiau m in Store.MaterialsBelowThreshold())
            {
                s.Items.Add(m.Libelle + " (" + m.Fabricant + " " + m.Reference + ")");
            }
            sections.Add(s);

            s = new Section("Lots rappelés", Theme.Danger);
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

            s = new Section("Factures en retard", Theme.Danger);
            foreach (Facture f in Store.OverdueInvoices())
            {
                s.Items.Add(f.Numero + " - " + Store.ClientName(f.ClientId) + " - " + UiGrid.Eur(f.TotalTtc) + " (échue le " + UiGrid.DateFr(f.DateEcheance) + ")");
            }
            sections.Add(s);

            s = new Section("État du poste", Theme.Text);
            string backup = Store.Data.Settings.LastDailyBackup == today
                ? "Sauvegarde du jour : OK"
                : "Sauvegarde du jour : à faire";
            s.Items.Add(backup);
            s.Items.Add("Licence : " + LicenseState.StatusText());
            s.Items.Add(NasLock.IsWriter ? "Verrou : poste écrivain" : "Verrou : lecture seule (autre poste)");
            if (Store.UiAlerts != null)
            {
                foreach (string a in Store.UiAlerts) s.Items.Add(a);
            }
            sections.Add(s);

            int rows = (sections.Count + 1) / 2;
            _grid.RowCount = rows;
            for (int r = 0; r < rows; r++)
            {
                _grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            for (int i = 0; i < sections.Count; i++)
            {
                int col = i % 2;
                int row = i / 2;
                _grid.Controls.Add(MakeCard(sections[i]), col, row);
            }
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
            card.Margin = new Padding(4);
            card.Padding = new Padding(10, 8, 10, 8);
            int cardH = 54 + Math.Min(6, Math.Max(1, s.Items.Count)) * 22;
            bool showResetBtn = s.Title == "État du poste" && LicenseState.ReadOnly &&
                Store.CurrentUser != null && Store.CurrentUser.Role == "gerant";
            if (showResetBtn) cardH += 36;
            card.Height = cardH;
            card.MinimumSize = new Size(0, cardH);

            Label title = new Label();
            title.Text = s.Title + (s.Items.Count > 0 ? " (" + s.Items.Count + ")" : " (0)");
            title.AutoSize = false;
            title.Height = 26;
            title.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            title.ForeColor = s.TitleColor;
            title.TextAlign = ContentAlignment.MiddleLeft;

            Control content;
            if (s.Items.Count == 0)
            {
                Label empty = new Label();
                empty.Text = "Rien à signaler.";
                empty.AutoSize = false;
                empty.Font = new Font("Segoe UI", 9f);
                empty.ForeColor = Theme.Muted;
                empty.TextAlign = ContentAlignment.MiddleLeft;
                content = empty;
            }
            else
            {
                ListBox list = new ListBox();
                list.BorderStyle = BorderStyle.None;
                list.BackColor = Theme.Panel;
                list.Font = new Font("Segoe UI", 9f);
                list.IntegralHeight = false;
                foreach (string item in s.Items) list.Items.Add(item);
                if (s.Works.Count > 0)
                {
                    List<Travail> works = s.Works;
                    list.DoubleClick += delegate
                    {
                        int idx = list.SelectedIndex;
                        if (idx >= 0 && idx < works.Count && OpenWork != null) OpenWork(works[idx]);
                    };
                }
                content = list;
            }

            if (showResetBtn)
            {
                FlowLayoutPanel bottom = new FlowLayoutPanel();
                bottom.FlowDirection = FlowDirection.LeftToRight;
                bottom.Height = 34;
                bottom.Padding = new Padding(0, 4, 0, 0);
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
