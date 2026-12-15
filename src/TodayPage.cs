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

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 52;
            top.BackColor = Theme.Panel;
            Controls.Add(top);
            Label title = Ui.Caption("Aujourd'hui", true, 14f);
            title.Location = new Point(16, 8);
            top.Controls.Add(title);
            Label hint = Ui.Muted("Chaque ligne s'ouvre en un clic. F5 pour rafraîchir.");
            hint.Location = new Point(16, 30);
            top.Controls.Add(hint);

            _grid = new TableLayoutPanel();
            _grid.Dock = DockStyle.Fill;
            _grid.ColumnCount = 2;
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _grid.AutoScroll = true;
            _grid.Padding = new Padding(8);
            Controls.Add(_grid);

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
            _grid.Controls.Clear();
            _grid.RowCount = 0;

            DateTime now = Clock.Now();
            string today = now.ToString("yyyy-MM-dd");
            string tomorrow = now.AddDays(1).ToString("yyyy-MM-dd");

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

            int row = 0;
            for (int i = 0; i < sections.Count; i++)
            {
                _grid.RowCount = row + 1;
                _grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                _grid.Controls.Add(MakeCard(sections[i]), (row % 2) * 1, row);
                row++;
            }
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
            card.Dock = DockStyle.Top;
            card.Margin = new Padding(6);
            card.Height = 46 + Math.Min(6, Math.Max(1, s.Items.Count)) * 20;

            Label title = Ui.Caption(s.Title, true, 10.5f);
            title.ForeColor = s.TitleColor;
            title.Dock = DockStyle.Top;
            title.Height = 24;
            title.Text += s.Items.Count > 0 ? " (" + s.Items.Count + ")" : " (0)";
            card.Controls.Add(title);

            ListBox list = new ListBox();
            list.Dock = DockStyle.Fill;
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
            card.Controls.Add(list);
            if (s.Items.Count == 0)
            {
                Label empty = Ui.Muted("Rien à signaler.");
                empty.Dock = DockStyle.Fill;
                card.Controls.Add(empty);
            }
            return card;
        }
    }
}
