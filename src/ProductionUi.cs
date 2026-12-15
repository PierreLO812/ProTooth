// Établi — AGPL-3.0
// Page Production (M5) : vue Kanban des travaux par statut, file de
// l'opérateur connecté (démarrer / terminer), affectation, sous-traitance,
// contrôle qualité, génération des tâches d'un travail, retards
// prévisionnels et charge des opérateurs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Etabli
{
    public class ProductionPage : UserControl
    {
        public event Action<Travail> OpenWork;

        private static readonly string[] KanbanStatuts =
            new string[] { "recu", "planifie", "en_cours", "controle", "pret" };
        private static readonly string[] KanbanLabels =
            new string[] { "Reçus", "Planifiés", "En cours", "Contrôle", "Prêts" };
        private static readonly string[] DefaultCheckPoints = new string[]
            { "Teinte validée", "Points de contact", "Occlusion", "Marge", "Aspect de surface", "Dimensions" };

        private ListBox[] _kanbanLists = new ListBox[KanbanStatuts.Length];
        private Label[] _kanbanTitles = new Label[KanbanStatuts.Length];
        private DataGridView _queueGrid;
        private DataGridView _lateGrid;
        private DataGridView _loadGrid;
        private Label _selLabel;
        private ComboBox _operateurCombo;
        private TextBox _stNom;
        private TextBox _stPays;
        private ComboBox _workCombo;
        private FlatButton _btnStart;
        private FlatButton _btnFinish;
        private FlatButton _btnCheck;
        private FlatButton _btnAssign;
        private FlatButton _btnSub;
        private FlatButton _btnGen;

        public ProductionPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9f);
            Control kanban = BuildKanban();
            Control main = BuildMain();
            Controls.Add(main);      // Fill : ajouté avant les panneaux Top
            Controls.Add(kanban);    // Top
            RefreshData();
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        private static DataGridView Grid()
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
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Bg;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Bg;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Text;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
            g.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.RowTemplate.Height = 26;
            return g;
        }

        private static Control GridCard(DataGridView g)
        {
            Panel card = new Panel();
            card.BackColor = Theme.Panel;
            card.Padding = new Padding(1);
            card.Dock = DockStyle.Fill;
            card.Controls.Add(g);
            g.Dock = DockStyle.Fill;
            return card;
        }

        private static Label Cap(string text, bool section)
        {
            Label l = Ui.Caption(text, section, section ? 10f : 9.5f);
            if (section) l.ForeColor = Theme.Primary;
            return l;
        }

        private static FlowLayoutPanel ButtonsRow()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.FlowDirection = FlowDirection.LeftToRight;
            f.WrapContents = false;
            f.AutoSize = true;
            f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            f.Margin = new Padding(0, 6, 0, 4);
            return f;
        }

        private static Label FlowLabel(string text)
        {
            Label l = Ui.Muted(text);
            l.Margin = new Padding(0, 8, 4, 0);
            l.AutoSize = true;
            return l;
        }

        private Control BuildKanban()
        {
            Panel kanban = new Panel();
            kanban.Dock = DockStyle.Top;
            kanban.Height = 228;
            kanban.BackColor = Theme.Bg;
            kanban.Padding = new Padding(12, 2, 12, 4);
            Label title = Ui.Muted("Vue Kanban des travaux par statut — double-cliquez un travail pour l'ouvrir.");
            title.Dock = DockStyle.Top;
            title.Padding = new Padding(0, 4, 0, 4);
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = KanbanStatuts.Length;
            t.RowCount = 1;
            for (int i = 0; i < KanbanStatuts.Length; i++)
            {
                t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
                Panel col = new Panel();
                col.Dock = DockStyle.Fill;
                col.Margin = new Padding(0, 0, 6, 0);
                col.BackColor = Theme.Bg;
                Label head = Cap(KanbanLabels[i], true);
                head.Dock = DockStyle.Top;
                head.Height = 22;
                head.Padding = new Padding(4, 0, 0, 2);
                ListBox list = new ListBox();
                list.Dock = DockStyle.Fill;
                list.BorderStyle = BorderStyle.FixedSingle;
                list.BackColor = Theme.Panel;
                list.Font = new Font("Segoe UI", 8.5f);
                list.IntegralHeight = false;
                list.DoubleClick += KanbanDoubleClick;
                _kanbanLists[i] = list;
                _kanbanTitles[i] = head;
                col.Controls.Add(list);      // Fill
                col.Controls.Add(head);      // Top (ajouté après)
                t.Controls.Add(col, i, 0);
            }
            kanban.Controls.Add(t);          // Fill
            kanban.Controls.Add(title);     // Top
            return kanban;
        }

        private Control BuildMain()
        {
            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.ColumnCount = 2;
            main.RowCount = 1;
            main.Padding = new Padding(12, 2, 12, 8);
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
            main.Controls.Add(BuildLeftPanel(), 0, 0);
            main.Controls.Add(BuildRightPanel(), 1, 0);
            return main;
        }

        private Control BuildLeftPanel()
        {
            TableLayoutPanel p = new TableLayoutPanel();
            p.Dock = DockStyle.Fill;
            p.ColumnCount = 1;
            p.RowCount = 7;
            p.Margin = new Padding(0);

            Label caption = Cap("Ma file d'opérateur", true);
            caption.Dock = DockStyle.Top;
            caption.Margin = new Padding(2, 0, 0, 4);
            p.Controls.Add(caption, 0, 0);

            _queueGrid = Grid();
            _queueGrid.Columns.Add("c1", "Travail");
            _queueGrid.Columns.Add("c2", "Étape");
            _queueGrid.Columns.Add("c3", "Poste");
            _queueGrid.Columns.Add("c4", "Statut");
            _queueGrid.Columns.Add("c5", "Échéance");
            _queueGrid.Columns.Add("c6", "Min.");
            _queueGrid.Columns["c1"].FillWeight = 24;
            _queueGrid.Columns["c2"].FillWeight = 40;
            _queueGrid.Columns["c3"].FillWeight = 14;
            _queueGrid.Columns["c4"].FillWeight = 14;
            _queueGrid.Columns["c5"].FillWeight = 14;
            _queueGrid.Columns["c6"].FillWeight = 8;
            _queueGrid.SelectionChanged += QueueSelectionChanged;
            _queueGrid.DoubleClick += QueueDoubleClick;
            p.Controls.Add(GridCard(_queueGrid), 0, 1);

            _selLabel = Ui.Muted("Aucune tâche sélectionnée.");
            _selLabel.Dock = DockStyle.Top;
            _selLabel.Margin = new Padding(2, 5, 0, 2);
            p.Controls.Add(_selLabel, 0, 2);

            FlowLayoutPanel rowBtns = ButtonsRow();
            _btnStart = FlatButton.PrimaryBtn("Démarrer");
            _btnStart.Height = 28;
            _btnStart.Click += StartClick;
            _btnFinish = FlatButton.PrimaryBtn("Terminer");
            _btnFinish.Height = 28;
            _btnFinish.Click += FinishClick;
            _btnCheck = FlatButton.SecondaryBtn("Contrôle qualité…");
            _btnCheck.Height = 28;
            _btnCheck.Click += CheckClick;
            rowBtns.Controls.Add(_btnStart);
            rowBtns.Controls.Add(_btnFinish);
            rowBtns.Controls.Add(_btnCheck);
            p.Controls.Add(rowBtns, 0, 3);

            FlowLayoutPanel rowAssign = ButtonsRow();
            Label lblA = FlowLabel("Affecter à :");
            _operateurCombo = Ui.Combo();
            _operateurCombo.Width = 190;
            _operateurCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _btnAssign = FlatButton.SecondaryBtn("Affecter");
            _btnAssign.Height = 28;
            _btnAssign.Click += AssignClick;
            rowAssign.Controls.Add(lblA);
            rowAssign.Controls.Add(_operateurCombo);
            rowAssign.Controls.Add(_btnAssign);
            p.Controls.Add(rowAssign, 0, 4);

            FlowLayoutPanel rowSub = ButtonsRow();
            Label lblS = FlowLabel("Sous-traiter :");
            _stNom = Ui.Input();
            _stNom.Width = 150;
            _stPays = Ui.Input();
            _stPays.Width = 90;
            Label lblP = FlowLabel("pays :");
            _btnSub = FlatButton.SecondaryBtn("Confier");
            _btnSub.Height = 28;
            _btnSub.Click += SubcontractClick;
            rowSub.Controls.Add(lblS);
            rowSub.Controls.Add(_stNom);
            rowSub.Controls.Add(lblP);
            rowSub.Controls.Add(_stPays);
            rowSub.Controls.Add(_btnSub);
            p.Controls.Add(rowSub, 0, 5);

            FlowLayoutPanel rowGen = ButtonsRow();
            Label lblG = FlowLabel("Tâches du travail :");
            _workCombo = Ui.Combo();
            _workCombo.Width = 250;
            _workCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _btnGen = FlatButton.SecondaryBtn("Générer");
            _btnGen.Height = 28;
            _btnGen.Click += GenerateClick;
            rowGen.Controls.Add(lblG);
            rowGen.Controls.Add(_workCombo);
            rowGen.Controls.Add(_btnGen);
            p.Controls.Add(rowGen, 0, 6);

            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return p;
        }

        private Control BuildRightPanel()
        {
            TableLayoutPanel p = new TableLayoutPanel();
            p.Dock = DockStyle.Fill;
            p.ColumnCount = 1;
            p.RowCount = 4;
            p.Margin = new Padding(10, 0, 0, 0);

            Label captionLate = Cap("Retards prévisionnels", true);
            captionLate.Dock = DockStyle.Top;
            captionLate.Margin = new Padding(2, 0, 0, 4);
            p.Controls.Add(captionLate, 0, 0);

            _lateGrid = Grid();
            _lateGrid.Columns.Add("c1", "Travail");
            _lateGrid.Columns.Add("c2", "Cabinet");
            _lateGrid.Columns.Add("c3", "Livraison promise");
            _lateGrid.Columns.Add("c4", "Reste (min)");
            _lateGrid.Columns["c1"].FillWeight = 26;
            _lateGrid.Columns["c2"].FillWeight = 42;
            _lateGrid.Columns["c3"].FillWeight = 18;
            _lateGrid.Columns["c4"].FillWeight = 14;
            _lateGrid.DoubleClick += LateDoubleClick;
            p.Controls.Add(GridCard(_lateGrid), 0, 1);

            Label captionLoad = Cap("Charge des opérateurs (capacité 8 h/jour)", true);
            captionLoad.Dock = DockStyle.Top;
            captionLoad.Margin = new Padding(2, 6, 0, 4);
            p.Controls.Add(captionLoad, 0, 2);

            _loadGrid = Grid();
            _loadGrid.Columns.Add("c1", "Opérateur");
            _loadGrid.Columns.Add("c2", "Charge");
            _loadGrid.Columns.Add("c3", "État");
            _loadGrid.Columns["c1"].FillWeight = 52;
            _loadGrid.Columns["c2"].FillWeight = 24;
            _loadGrid.Columns["c3"].FillWeight = 24;
            p.Controls.Add(GridCard(_loadGrid), 0, 3);

            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
            return p;
        }

        // ------------------------------------------------------------------
        // Rafraîchissement
        // ------------------------------------------------------------------

        public void RefreshData()
        {
            // Kanban
            for (int i = 0; i < KanbanStatuts.Length; i++)
            {
                List<Travail> works = Store.KanbanWorks(KanbanStatuts[i]);
                _kanbanLists[i].BeginUpdate();
                _kanbanLists[i].Items.Clear();
                foreach (Travail t in works) _kanbanLists[i].Items.Add(new WorkItem(t));
                _kanbanLists[i].EndUpdate();
                _kanbanTitles[i].Text = KanbanLabels[i] + " (" + works.Count + ")";
            }

            // Ma file
            _queueGrid.Rows.Clear();
            foreach (Tache ta in Store.MyQueue())
            {
                Travail t = Store.GetTravail(ta.TravailId);
                int idx = _queueGrid.Rows.Add(
                    t != null ? t.Numero : "?",
                    ta.Libelle,
                    PosteLabel(ta.Poste),
                    TaskStatusLabel(ta.Statut),
                    t != null ? D(t.DateLivraisonPromise) : "",
                    EstimMin(ta).ToString());
                _queueGrid.Rows[idx].Tag = ta;
            }

            // Opérateurs (techniciens et gérant actifs)
            string keptOp = "";
            CbItem selOp = _operateurCombo.SelectedItem as CbItem;
            if (selOp != null && selOp.Value != null) keptOp = ((User)selOp.Value).Id;
            _operateurCombo.Items.Clear();
            _operateurCombo.Items.Add(new CbItem("— personne —", null));
            foreach (User u in Store.Data.Users)
            {
                if (!u.Actif) continue;
                if (u.Role != "technicien" && u.Role != "gerant") continue;
                _operateurCombo.Items.Add(new CbItem(u.DisplayName + " (" + Store.RoleLabel(u.Role) + ")", u));
            }
            _operateurCombo.SelectedIndex = 0;
            for (int i = 0; i < _operateurCombo.Items.Count; i++)
            {
                CbItem it = _operateurCombo.Items[i] as CbItem;
                if (it != null && it.Value != null && ((User)it.Value).Id == keptOp)
                {
                    _operateurCombo.SelectedIndex = i;
                    break;
                }
            }

            // Travaux planifiables (génération de tâches)
            string keptWork = "";
            CbItem selW = _workCombo.SelectedItem as CbItem;
            if (selW != null && selW.Value != null) keptWork = ((Travail)selW.Value).Id;
            _workCombo.Items.Clear();
            foreach (Travail t in Store.Data.Travaux)
            {
                if (t.ArchiveAnnee != 0) continue;
                if (t.Statut != "recu" && t.Statut != "planifie" &&
                    t.Statut != "en_cours" && t.Statut != "controle") continue;
                _workCombo.Items.Add(new CbItem(t.Numero + " — " + Store.ClientName(t.ClientId), t));
            }
            _workCombo.SelectedIndex = _workCombo.Items.Count > 0 ? 0 : -1;
            for (int i = 0; i < _workCombo.Items.Count; i++)
            {
                CbItem it = _workCombo.Items[i] as CbItem;
                if (it != null && it.Value != null && ((Travail)it.Value).Id == keptWork)
                {
                    _workCombo.SelectedIndex = i;
                    break;
                }
            }

            // Retards prévisionnels
            _lateGrid.Rows.Clear();
            foreach (Travail t in Store.PredictedLateWorks())
            {
                int idx = _lateGrid.Rows.Add(t.Numero, Store.ClientName(t.ClientId),
                    D(t.DateLivraisonPromise), RemainingMinutes(t).ToString());
                _lateGrid.Rows[idx].Tag = t;
            }

            // Charge des opérateurs
            _loadGrid.Rows.Clear();
            foreach (User u in Store.Data.Users)
            {
                if (!u.Actif) continue;
                if (u.Role != "technicien" && u.Role != "gerant") continue;
                long min = Store.OperatorLoadMinutes(u.Id);
                bool over = Store.IsOverloaded(u.Id, 8);
                int idx = _loadGrid.Rows.Add(u.DisplayName,
                    (min / 60.0).ToString("0.#") + " h",
                    over ? "Surcharge" : "OK");
                if (over) _loadGrid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Danger;
            }

            UpdateButtons();
            QueueSelectionChanged(null, EventArgs.Empty);
        }

        private void UpdateButtons()
        {
            bool canRun = Store.Can("prod.run");
            bool canPlan = Store.Can("prod.plan");
            _btnStart.Enabled = canRun;
            _btnFinish.Enabled = canRun;
            _btnCheck.Enabled = canRun;
            _btnAssign.Enabled = canPlan;
            _btnSub.Enabled = canPlan;
            _btnGen.Enabled = canPlan && _workCombo.SelectedIndex >= 0;
        }

        private void QueueSelectionChanged(object sender, EventArgs e)
        {
            Tache ta = SelectedTask();
            if (ta == null)
            {
                _selLabel.Text = "Aucune tâche sélectionnée.";
            }
            else
            {
                Travail t = Store.GetTravail(ta.TravailId);
                _selLabel.Text = "Sélection : " + (t != null ? t.Numero : "?") +
                    " — " + ta.Libelle + " (" + PosteLabel(ta.Poste) +
                    ", " + TaskStatusLabel(ta.Statut) + ")" +
                    (ta.SousTraitant.Length > 0 ? " — sous-traité à " + ta.SousTraitant : "");
                _stNom.Text = ta.SousTraitant;
                _stPays.Text = ta.SousTraitantPays;
                for (int i = 0; i < _operateurCombo.Items.Count; i++)
                {
                    CbItem it = _operateurCombo.Items[i] as CbItem;
                    if (it != null && it.Value != null && ((User)it.Value).Id == ta.OperateurId)
                    {
                        _operateurCombo.SelectedIndex = i;
                        break;
                    }
                }
            }
            bool canRun = Store.Can("prod.run");
            bool canPlan = Store.Can("prod.plan");
            _btnStart.Enabled = canRun && ta != null && ta.Statut == "a_faire";
            _btnFinish.Enabled = canRun && ta != null && ta.Statut == "en_cours";
            _btnCheck.Enabled = canRun && ta != null && ta.Poste == "controle" && ta.Statut != "fait";
            _btnAssign.Enabled = canPlan && ta != null && ta.Statut != "fait";
            _btnSub.Enabled = canPlan && ta != null && ta.Statut != "fait";
        }

        private Tache SelectedTask()
        {
            if (_queueGrid.SelectedRows.Count == 0) return null;
            return _queueGrid.SelectedRows[0].Tag as Tache;
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        private void StartClick(object sender, EventArgs e)
        {
            Tache ta = SelectedTask();
            if (ta == null) { Ui.NotifyError("Sélectionnez d'abord une tâche dans ma file."); return; }
            try
            {
                Store.StartTask(ta);
                Ui.Notify("Tâche démarrée.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void FinishClick(object sender, EventArgs e)
        {
            Tache ta = SelectedTask();
            if (ta == null) { Ui.NotifyError("Sélectionnez d'abord une tâche dans ma file."); return; }
            try
            {
                Store.FinishTask(ta);
                Ui.Notify("Tâche terminée (" + (ta.DureeSec / 60) + " min).");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void AssignClick(object sender, EventArgs e)
        {
            Tache ta = SelectedTask();
            if (ta == null) { Ui.NotifyError("Sélectionnez d'abord une tâche dans ma file."); return; }
            string opId = "";
            CbItem it = _operateurCombo.SelectedItem as CbItem;
            if (it != null && it.Value != null) opId = ((User)it.Value).Id;
            try
            {
                Store.AssignTask(ta, opId);
                Ui.Notify("Affectation enregistrée.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void SubcontractClick(object sender, EventArgs e)
        {
            Tache ta = SelectedTask();
            if (ta == null) { Ui.NotifyError("Sélectionnez d'abord une tâche dans ma file."); return; }
            try
            {
                Store.SubcontractTask(ta, _stNom.Text, _stPays.Text);
                Ui.Notify("Tâche confiée au sous-traitant.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void GenerateClick(object sender, EventArgs e)
        {
            CbItem it = _workCombo.SelectedItem as CbItem;
            Travail t = it != null ? it.Value as Travail : null;
            if (t == null) { Ui.NotifyError("Choisissez un travail dans la liste."); return; }
            try
            {
                List<Tache> created = Store.GenerateTasks(t.Id);
                Ui.Notify(created.Count + " tâche(s) générée(s) pour " + t.Numero + ".");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void CheckClick(object sender, EventArgs e)
        {
            Tache ta = SelectedTask();
            if (ta == null) { Ui.NotifyError("Sélectionnez d'abord une tâche de contrôle."); return; }
            if (ta.Poste != "controle") { Ui.NotifyError("Le contrôle qualité se fait sur une tâche de poste contrôle."); return; }
            Travail t = Store.GetTravail(ta.TravailId);
            QcResult r = ShowQcDialog(ta, t);
            if (!r.Ok) return;
            try
            {
                Store.QualityCheck(ta, r.Resultat, r.Points, r.CreateIncident);
                if (r.Resultat == "non_conforme")
                    Ui.Notify("Contrôle non conforme : travail remis en cours" +
                        (r.CreateIncident ? " et non-conformité enregistrée." : "."));
                else
                    Ui.Notify("Contrôle enregistré : " + ResultatLabel(r.Resultat) + ".");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void KanbanDoubleClick(object sender, EventArgs e)
        {
            ListBox lb = sender as ListBox;
            if (lb == null) return;
            WorkItem wi = lb.SelectedItem as WorkItem;
            if (wi != null) FireOpen(wi.Work);
        }

        private void QueueDoubleClick(object sender, EventArgs e)
        {
            Tache ta = SelectedTask();
            if (ta != null) FireOpen(Store.GetTravail(ta.TravailId));
        }

        private void LateDoubleClick(object sender, EventArgs e)
        {
            if (_lateGrid.SelectedRows.Count == 0) return;
            FireOpen(_lateGrid.SelectedRows[0].Tag as Travail);
        }

        private void FireOpen(Travail t)
        {
            if (t == null) return;
            Action<Travail> h = OpenWork;
            if (h != null) h(t);
        }

        // ------------------------------------------------------------------
        // Dialogue de contrôle qualité
        // ------------------------------------------------------------------

        private class QcResult
        {
            public bool Ok;
            public string Resultat = "";
            public string Points = "";
            public bool CreateIncident;
        }

        private QcResult ShowQcDialog(Tache ta, Travail t)
        {
            QcResult r = new QcResult();
            Form f = new TvForm();
            f.Text = "Contrôle qualité — " + (t != null ? t.Numero : "?");
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(430, 400);
            f.Font = new Font("Segoe UI", 9.5f);

            CheckedListBox clb = new CheckedListBox();
            clb.BorderStyle = BorderStyle.FixedSingle;
            clb.CheckOnClick = true;
            foreach (string pt in CheckPointsFor(ta)) clb.Items.Add(pt, false);

            CheckBox inc = new CheckBox();
            inc.Text = "Créer une non-conformité (incident) si non conforme";
            inc.Checked = true;
            inc.AutoSize = true;

            ComboBox combo = Ui.Combo();
            combo.Items.Add(new CbItem("Conforme", "conforme"));
            combo.Items.Add(new CbItem("Non conforme", "non_conforme"));
            combo.Items.Add(new CbItem("Retouche", "retouche"));
            combo.SelectedIndex = 0;

            Label head = Ui.Muted("Étape : " + ta.Libelle + " — travail " + (t != null ? t.Numero : "?"));
            Label lblR = Ui.Muted("Résultat du contrôle :");
            Label lblP = Ui.Muted("Points contrôlés :");

            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider le contrôle");
            ok.Click += delegate
            {
                CbItem sel = combo.SelectedItem as CbItem;
                r.Resultat = sel != null ? sel.Value as string : "conforme";
                List<string> pts = new List<string>();
                foreach (object o in clb.CheckedItems) pts.Add(o.ToString());
                r.Points = string.Join(", ", pts.ToArray());
                r.CreateIncident = inc.Checked;
                r.Ok = true;
                f.Close();
            };
            buttons.Add(cancel);
            buttons.Add(ok);

            // empilement (le dernier ajouté se place au-dessus)
            f.Controls.Add(clb);       // Fill
            f.Controls.Add(inc);
            f.Controls.Add(lblP);
            f.Controls.Add(combo);
            f.Controls.Add(lblR);
            f.Controls.Add(head);
            f.ShowDialog(this);
            return r;
        }

        private static List<string> CheckPointsFor(Tache ta)
        {
            List<string> pts = new List<string>();
            Produit p = null;
            foreach (LigneTravail l in Store.LinesFor(ta.TravailId))
            {
                if (l.Id != ta.LigneId) continue;
                p = Store.GetProduit(l.ProduitId);
                break;
            }
            if (p != null)
            {
                foreach (string s in p.PointsControle) pts.Add(s);
            }
            if (pts.Count == 0)
            {
                foreach (string s in DefaultCheckPoints) pts.Add(s);
            }
            return pts;
        }

        // ------------------------------------------------------------------
        // Petites aides
        // ------------------------------------------------------------------

        private class WorkItem
        {
            public Travail Work;
            public WorkItem(Travail t) { Work = t; }
            public override string ToString()
            {
                string s = Work.Numero + " · " + Store.ClientName(Work.ClientId);
                if (Work.DateLivraisonPromise.Length > 0) s += " · " + D(Work.DateLivraisonPromise);
                if (Work.Urgent) s += " · URGENT";
                return s;
            }
        }

        private class CbItem
        {
            public string Text;
            public object Value;
            public CbItem(string text, object value) { Text = text; Value = value; }
            public override string ToString() { return Text; }
        }

        private static long EstimMin(Tache ta)
        {
            if (ta.ModeleEtapeId.Length > 0)
            {
                foreach (ModeleEtape m in Store.Data.ModelesEtape)
                    if (m.Id == ta.ModeleEtapeId) return m.DureeMin;
            }
            return 30;
        }

        private static long RemainingMinutes(Travail t)
        {
            long min = 0;
            foreach (Tache ta in Store.TasksFor(t.Id))
            {
                if (ta.Statut == "fait") continue;
                min += EstimMin(ta);
            }
            return min;
        }

        private static string D(string iso)
        {
            DateTime dt;
            if (DateTime.TryParse(iso, out dt)) return dt.ToString("dd/MM/yyyy");
            return iso == null ? "" : iso;
        }

        private static string PosteLabel(string poste)
        {
            switch (poste)
            {
                case "cao": return "CAO";
                case "usinage": return "Usinage";
                case "impression": return "Impression";
                case "ceramique": return "Céramique";
                case "finition": return "Finition";
                case "controle": return "Contrôle";
                case "expedition": return "Expédition";
                default: return poste;
            }
        }

        private static string TaskStatusLabel(string s)
        {
            switch (s)
            {
                case "a_faire": return "À faire";
                case "en_cours": return "En cours";
                case "fait": return "Fait";
                default: return s;
            }
        }

        private static string ResultatLabel(string s)
        {
            switch (s)
            {
                case "conforme": return "conforme";
                case "non_conforme": return "non conforme";
                case "retouche": return "retouche";
                default: return s;
            }
        }
    }
}
