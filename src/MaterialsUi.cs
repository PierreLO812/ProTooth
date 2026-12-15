// Établi — AGPL-3.0
// Page Matériaux (M7 + M9) : matériaux et lots, réception (saisie ou scan
// GS1), mouvements de stock justifiés, FEFO, alertes de péremption et de
// seuil, rappel de lot avec export CSV ; onglet MDR — aide à la conformité :
// déclarations de conformité (génération et signature par ré-authentification),
// fiche de traçabilité, registre des incidents et rapport trimestriel.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Etabli
{
    public class MaterialsPage : UserControl
    {
        public event Action<Travail> OpenWork;

        // onglet matériaux / lots
        private TextBox _scanInput;
        private TextBox _matFilter;
        private DataGridView _matGrid;
        private Label _lotTitle;
        private DataGridView _lotGrid;
        private Label _fefoLabel;
        private DataGridView _alertGrid;
        private FlatButton _btnMatNew;
        private FlatButton _btnMatEdit;
        private FlatButton _btnRecv;
        private FlatButton _btnAdjust;
        private FlatButton _btnRecall;

        // onglet MDR / conformité
        private DataGridView _mdrGrid;
        private Label _mdrMissingLabel;
        private DataGridView _decGrid;
        private DataGridView _incGrid;
        private ComboBox _yearCombo;
        private ComboBox _quarterCombo;
        private FlatButton _btnGenerate;
        private FlatButton _btnPdf;
        private FlatButton _btnTrace;
        private FlatButton _btnIncNew;
        private FlatButton _btnIncClose;
        private FlatButton _btnQuarterPdf;

        public MaterialsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9f);

            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Font = new Font("Segoe UI", 9.5f);

            TabPage tabMat = new TabPage("Matériaux et lots");
            tabMat.BackColor = Theme.Bg;
            BuildMaterialsTab(tabMat);

            TabPage tabMdr = new TabPage("MDR / conformité");
            tabMdr.BackColor = Theme.Bg;
            BuildMdrTab(tabMdr);

            tabs.TabPages.Add(tabMat);
            tabs.TabPages.Add(tabMdr);
            Controls.Add(tabs);
            RefreshData();
        }

        // ------------------------------------------------------------------
        // Onglet 1 : matériaux, lots, alertes
        // ------------------------------------------------------------------

        private void BuildMaterialsTab(TabPage tab)
        {
            FlowLayoutPanel scanRow = new FlowLayoutPanel();
            scanRow.Dock = DockStyle.Top;
            scanRow.FlowDirection = FlowDirection.LeftToRight;
            scanRow.WrapContents = false;
            scanRow.AutoSize = true;
            scanRow.Padding = new Padding(10, 8, 10, 2);
            Label lblScan = Ui.Caption("Scan (GS1 ou n° de lot) :", false, 9.5f);
            lblScan.Margin = new Padding(0, 8, 6, 0);
            _scanInput = Ui.Input();
            _scanInput.Width = 330;
            _scanInput.KeyDown += ScanKeyDown;
            Label hint = Ui.Muted("GTIN (01), lot (10), péremption (17) — Entrée pour valider.");
            hint.Margin = new Padding(10, 9, 0, 0);
            scanRow.Controls.Add(lblScan);
            scanRow.Controls.Add(_scanInput);
            scanRow.Controls.Add(hint);

            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.ColumnCount = 2;
            main.RowCount = 1;
            main.Padding = new Padding(10, 4, 10, 8);
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            main.Controls.Add(BuildMaterialsPanel(), 0, 0);
            main.Controls.Add(BuildLotsPanel(), 1, 0);

            tab.Controls.Add(main);       // Fill : ajouté avant la ligne Top
            tab.Controls.Add(scanRow);    // Top
        }

        private Control BuildMaterialsPanel()
        {
            TableLayoutPanel p = new TableLayoutPanel();
            p.Dock = DockStyle.Fill;
            p.ColumnCount = 1;
            p.RowCount = 4;
            p.Margin = new Padding(0);

            Label caption = Cap("Matériaux", true);
            caption.Dock = DockStyle.Top;
            caption.Margin = new Padding(2, 0, 0, 4);
            p.Controls.Add(caption, 0, 0);

            FlowLayoutPanel filterRow = ButtonsRow();
            Label lblF = FlowLabel("Filtre :");
            _matFilter = Ui.Input();
            _matFilter.Width = 150;
            _matFilter.KeyDown += FilterKeyDown;
            _matFilter.TextChanged += FilterTextChanged;
            filterRow.Controls.Add(lblF);
            filterRow.Controls.Add(_matFilter);
            p.Controls.Add(filterRow, 0, 1);

            _matGrid = Grid();
            _matGrid.Columns.Add("c1", "Fabricant");
            _matGrid.Columns.Add("c2", "Référence");
            _matGrid.Columns.Add("c3", "Libellé");
            _matGrid.Columns.Add("c4", "Marquage");
            _matGrid.Columns.Add("c5", "Stock");
            _matGrid.Columns.Add("c6", "Seuil");
            _matGrid.Columns["c1"].FillWeight = 22;
            _matGrid.Columns["c2"].FillWeight = 16;
            _matGrid.Columns["c3"].FillWeight = 30;
            _matGrid.Columns["c4"].FillWeight = 10;
            _matGrid.Columns["c5"].FillWeight = 12;
            _matGrid.Columns["c6"].FillWeight = 10;
            _matGrid.SelectionChanged += MatSelectionChanged;
            p.Controls.Add(GridCard(_matGrid), 0, 2);

            FlowLayoutPanel rowBtns = ButtonsRow();
            _btnMatNew = FlatButton.PrimaryBtn("Nouveau…");
            _btnMatNew.Height = 28;
            _btnMatNew.Click += MatNewClick;
            _btnMatEdit = FlatButton.SecondaryBtn("Modifier…");
            _btnMatEdit.Height = 28;
            _btnMatEdit.Click += MatEditClick;
            rowBtns.Controls.Add(_btnMatNew);
            rowBtns.Controls.Add(_btnMatEdit);
            p.Controls.Add(rowBtns, 0, 3);

            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return p;
        }

        private Control BuildLotsPanel()
        {
            TableLayoutPanel p = new TableLayoutPanel();
            p.Dock = DockStyle.Fill;
            p.ColumnCount = 1;
            p.RowCount = 6;
            p.Margin = new Padding(10, 0, 0, 0);

            _lotTitle = Cap("Lots", true);
            _lotTitle.Dock = DockStyle.Top;
            _lotTitle.Margin = new Padding(2, 0, 0, 4);
            p.Controls.Add(_lotTitle, 0, 0);

            _lotGrid = Grid();
            _lotGrid.Columns.Add("c1", "Numéro");
            _lotGrid.Columns.Add("c2", "Péremption");
            _lotGrid.Columns.Add("c3", "Quantité");
            _lotGrid.Columns.Add("c4", "Statut");
            _lotGrid.Columns.Add("c5", "Reçu le");
            _lotGrid.Columns["c1"].FillWeight = 30;
            _lotGrid.Columns["c2"].FillWeight = 20;
            _lotGrid.Columns["c3"].FillWeight = 18;
            _lotGrid.Columns["c4"].FillWeight = 14;
            _lotGrid.Columns["c5"].FillWeight = 18;
            _lotGrid.SelectionChanged += LotSelectionChanged;
            p.Controls.Add(GridCard(_lotGrid), 0, 1);

            _fefoLabel = Ui.Muted("");
            _fefoLabel.Dock = DockStyle.Top;
            _fefoLabel.Margin = new Padding(2, 5, 0, 2);
            p.Controls.Add(_fefoLabel, 0, 2);

            FlowLayoutPanel rowBtns = ButtonsRow();
            _btnRecv = FlatButton.PrimaryBtn("Réceptionner…");
            _btnRecv.Height = 28;
            _btnRecv.Click += RecvClick;
            _btnAdjust = FlatButton.SecondaryBtn("Ajuster…");
            _btnAdjust.Height = 28;
            _btnAdjust.Click += AdjustClick;
            _btnRecall = FlatButton.DangerBtn("Rappeler le lot…");
            _btnRecall.Height = 28;
            _btnRecall.Click += RecallClick;
            FlatButton labelBtn = FlatButton.SecondaryBtn("Étiquette (PDF)…");
            labelBtn.Height = 28;
            labelBtn.Click += delegate
            {
                try
                {
                    Lot l = SelectedLot();
                    using (System.Windows.Forms.SaveFileDialog d = new System.Windows.Forms.SaveFileDialog())
                    {
                        d.FileName = "lot-" + l.Numero + ".pdf";
                        d.Filter = "PDF (*.pdf)|*.pdf";
                        if (d.ShowDialog(FindForm()) != System.Windows.Forms.DialogResult.OK) return;
                        Materiau m = Store.GetMateriau(l.MateriauId);
                        System.IO.File.WriteAllBytes(d.FileName, LotDocs.LabelPdf(l, m));
                        Ui.Notify("Étiquette générée.");
                        Shell.Open(d.FileName);
                    }
                }
                catch (Exception ex) { Ui.NotifyError(ex.Message); }
            };
            rowBtns.Controls.Add(_btnRecv);
            rowBtns.Controls.Add(_btnAdjust);
            rowBtns.Controls.Add(_btnRecall);
            rowBtns.Controls.Add(labelBtn);
            p.Controls.Add(rowBtns, 0, 3);

            Label caption = Cap("Alertes stock", true);
            caption.Dock = DockStyle.Top;
            caption.Margin = new Padding(2, 6, 0, 4);
            p.Controls.Add(caption, 0, 4);

            _alertGrid = Grid();
            _alertGrid.Columns.Add("c1", "Alerte");
            _alertGrid.Columns.Add("c2", "Matériau");
            _alertGrid.Columns.Add("c3", "Lot");
            _alertGrid.Columns.Add("c4", "Détail");
            _alertGrid.Columns["c1"].FillWeight = 18;
            _alertGrid.Columns["c2"].FillWeight = 30;
            _alertGrid.Columns["c3"].FillWeight = 22;
            _alertGrid.Columns["c4"].FillWeight = 30;
            _alertGrid.DoubleClick += AlertDoubleClick;
            p.Controls.Add(GridCard(_alertGrid), 0, 5);

            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));
            return p;
        }

        // ------------------------------------------------------------------
        // Onglet 2 : MDR / conformité
        // ------------------------------------------------------------------

        private void BuildMdrTab(TabPage tab)
        {
            Label head = Ui.Muted("Dossier MDR — aide à la conformité. " + Store.MdrWarning);
            head.Dock = DockStyle.Top;
            head.Padding = new Padding(10, 6, 10, 4);
            head.Height = 30;

            TableLayoutPanel main = new TableLayoutPanel();
            main.Dock = DockStyle.Fill;
            main.ColumnCount = 2;
            main.RowCount = 1;
            main.Padding = new Padding(10, 2, 10, 8);
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
            main.Controls.Add(BuildMdrLeftPanel(), 0, 0);
            main.Controls.Add(BuildMdrRightPanel(), 1, 0);

            tab.Controls.Add(main);   // Fill
            tab.Controls.Add(head);   // Top
        }

        private Control BuildMdrLeftPanel()
        {
            TableLayoutPanel p = new TableLayoutPanel();
            p.Dock = DockStyle.Fill;
            p.ColumnCount = 1;
            p.RowCount = 7;
            p.Margin = new Padding(0);

            Label caption1 = Cap("Travaux sans déclaration de conformité", true);
            caption1.Dock = DockStyle.Top;
            caption1.Margin = new Padding(2, 0, 0, 4);
            p.Controls.Add(caption1, 0, 0);

            _mdrGrid = Grid();
            _mdrGrid.Columns.Add("c1", "Travail");
            _mdrGrid.Columns.Add("c2", "Cabinet");
            _mdrGrid.Columns.Add("c3", "Patient");
            _mdrGrid.Columns.Add("c4", "Livraison");
            _mdrGrid.Columns.Add("c5", "État");
            _mdrGrid.Columns["c1"].FillWeight = 18;
            _mdrGrid.Columns["c2"].FillWeight = 26;
            _mdrGrid.Columns["c3"].FillWeight = 12;
            _mdrGrid.Columns["c4"].FillWeight = 16;
            _mdrGrid.Columns["c5"].FillWeight = 28;
            _mdrGrid.SelectionChanged += MdrSelectionChanged;
            _mdrGrid.DoubleClick += MdrDoubleClick;
            p.Controls.Add(GridCard(_mdrGrid), 0, 1);

            _mdrMissingLabel = Ui.Muted("");
            _mdrMissingLabel.Dock = DockStyle.Top;
            _mdrMissingLabel.Height = 34;
            _mdrMissingLabel.Margin = new Padding(2, 4, 0, 2);
            p.Controls.Add(_mdrMissingLabel, 0, 2);

            FlowLayoutPanel rowGen = ButtonsRow();
            _btnGenerate = FlatButton.PrimaryBtn("Générer la déclaration…");
            _btnGenerate.Height = 28;
            _btnGenerate.Click += GenerateClick;
            rowGen.Controls.Add(_btnGenerate);
            p.Controls.Add(rowGen, 0, 3);

            Label caption2 = Cap("Déclarations signées", true);
            caption2.Dock = DockStyle.Top;
            caption2.Margin = new Padding(2, 6, 0, 4);
            p.Controls.Add(caption2, 0, 4);

            _decGrid = Grid();
            _decGrid.Columns.Add("c1", "Numéro");
            _decGrid.Columns.Add("c2", "Travail");
            _decGrid.Columns.Add("c3", "Signé le");
            _decGrid.Columns.Add("c4", "Signataire");
            _decGrid.Columns.Add("c5", "Motif / remplacement");
            _decGrid.Columns["c1"].FillWeight = 24;
            _decGrid.Columns["c2"].FillWeight = 16;
            _decGrid.Columns["c3"].FillWeight = 14;
            _decGrid.Columns["c4"].FillWeight = 20;
            _decGrid.Columns["c5"].FillWeight = 26;
            _decGrid.SelectionChanged += DecSelectionChanged;
            _decGrid.DoubleClick += DecDoubleClick;
            p.Controls.Add(GridCard(_decGrid), 0, 5);

            FlowLayoutPanel rowPdf = ButtonsRow();
            _btnPdf = FlatButton.SecondaryBtn("Voir le PDF…");
            _btnPdf.Height = 28;
            _btnPdf.Click += DeclarationPdfClick;
            _btnTrace = FlatButton.SecondaryBtn("Fiche de traçabilité…");
            _btnTrace.Height = 28;
            _btnTrace.Click += TraceClick;
            rowPdf.Controls.Add(_btnPdf);
            rowPdf.Controls.Add(_btnTrace);
            p.Controls.Add(rowPdf, 0, 6);

            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 46f));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 54f));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return p;
        }

        private Control BuildMdrRightPanel()
        {
            TableLayoutPanel p = new TableLayoutPanel();
            p.Dock = DockStyle.Fill;
            p.ColumnCount = 1;
            p.RowCount = 4;
            p.Margin = new Padding(10, 0, 0, 0);

            Label caption = Cap("Incidents du trimestre (registre qualité)", true);
            caption.Dock = DockStyle.Top;
            caption.Margin = new Padding(2, 0, 0, 4);
            p.Controls.Add(caption, 0, 0);

            _incGrid = Grid();
            _incGrid.Columns.Add("c1", "Ouvert le");
            _incGrid.Columns.Add("c2", "Type");
            _incGrid.Columns.Add("c3", "Description");
            _incGrid.Columns.Add("c4", "Gravité");
            _incGrid.Columns.Add("c5", "Clôture");
            _incGrid.Columns["c1"].FillWeight = 14;
            _incGrid.Columns["c2"].FillWeight = 16;
            _incGrid.Columns["c3"].FillWeight = 46;
            _incGrid.Columns["c4"].FillWeight = 10;
            _incGrid.Columns["c5"].FillWeight = 14;
            _incGrid.SelectionChanged += IncSelectionChanged;
            p.Controls.Add(GridCard(_incGrid), 0, 1);

            FlowLayoutPanel rowBtns = ButtonsRow();
            _btnIncNew = FlatButton.PrimaryBtn("Nouvel incident…");
            _btnIncNew.Height = 28;
            _btnIncNew.Click += IncNewClick;
            _btnIncClose = FlatButton.SecondaryBtn("Clôturer…");
            _btnIncClose.Height = 28;
            _btnIncClose.Click += IncCloseClick;
            rowBtns.Controls.Add(_btnIncNew);
            rowBtns.Controls.Add(_btnIncClose);
            p.Controls.Add(rowBtns, 0, 2);

            FlowLayoutPanel rowQuarter = ButtonsRow();
            Label lblQ = FlowLabel("Rapport trimestriel :");
            _yearCombo = Ui.Combo();
            _yearCombo.Width = 80;
            _yearCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _quarterCombo = Ui.Combo();
            _quarterCombo.Width = 50;
            _quarterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _btnQuarterPdf = FlatButton.SecondaryBtn("Exporter le PDF…");
            _btnQuarterPdf.Height = 28;
            _btnQuarterPdf.Click += QuarterPdfClick;
            rowQuarter.Controls.Add(lblQ);
            rowQuarter.Controls.Add(_yearCombo);
            rowQuarter.Controls.Add(_quarterCombo);
            rowQuarter.Controls.Add(_btnQuarterPdf);
            p.Controls.Add(rowQuarter, 0, 3);

            int curYear = Clock.Now().Year;
            for (int y = curYear + 1; y >= curYear - 4; y--)
                _yearCombo.Items.Add(new CbItem(y.ToString(), y));
            _yearCombo.SelectedIndex = 1;          // année courante
            for (int q = 1; q <= 4; q++)
                _quarterCombo.Items.Add(new CbItem("T" + q, q));
            _quarterCombo.SelectedIndex = (Clock.Now().Month - 1) / 3;
            _yearCombo.SelectedIndexChanged += QuarterChanged;
            _quarterCombo.SelectedIndexChanged += QuarterChanged;

            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            p.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return p;
        }

        // ------------------------------------------------------------------
        // Rafraîchissement
        // ------------------------------------------------------------------

        public void RefreshData()
        {
            LoadMaterials();
            LoadLots();
            LoadAlerts();
            LoadMdr();
            LoadIncidents();
            UpdateButtons();
        }

        private void LoadMaterials()
        {
            string keptId = "";
            Materiau kept = SelectedMaterial();
            if (kept != null) keptId = kept.Id;
            string q = Store.Normalize(_matFilter.Text);
            List<Materiau> list = new List<Materiau>();
            foreach (Materiau m in Store.Data.Materiaux)
            {
                if (q.Length > 0 &&
                    Store.Normalize(m.Libelle).IndexOf(q, StringComparison.Ordinal) < 0 &&
                    Store.Normalize(m.Reference).IndexOf(q, StringComparison.Ordinal) < 0 &&
                    Store.Normalize(m.Fabricant).IndexOf(q, StringComparison.Ordinal) < 0) continue;
                list.Add(m);
            }
            list.Sort(delegate(Materiau a, Materiau b)
            {
                return string.Compare(a.Libelle, b.Libelle, StringComparison.OrdinalIgnoreCase);
            });
            _matGrid.Rows.Clear();
            foreach (Materiau m in list)
            {
                long total = 0;
                foreach (Lot l in Store.LotsFor(m.Id))
                    if (l.Statut == "ok") total += l.QuantiteMilli;
                int idx = _matGrid.Rows.Add(m.Fabricant, m.Reference, m.Libelle,
                    m.MarquageCe ? "CE" : "—",
                    Milli(total) + " " + m.Unite, Milli(m.SeuilMilli));
                _matGrid.Rows[idx].Tag = m;
                if (!m.Actif) _matGrid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Muted;
            }
            if (keptId.Length > 0)
            {
                foreach (DataGridViewRow row in _matGrid.Rows)
                {
                    Materiau m = row.Tag as Materiau;
                    if (m != null && m.Id == keptId)
                    {
                        _matGrid.ClearSelection();
                        row.Selected = true;
                        _matGrid.FirstDisplayedScrollingRowIndex = row.Index;
                        break;
                    }
                }
            }
        }

        private void LoadLots()
        {
            Materiau m = SelectedMaterial();
            _lotGrid.Rows.Clear();
            if (m == null)
            {
                _lotTitle.Text = "Lots";
                _fefoLabel.Text = "Sélectionnez un matériau pour voir ses lots.";
                return;
            }
            _lotTitle.Text = "Lots — " + m.Libelle +
                (m.Reference.Length > 0 ? " (" + m.Reference + ")" : "");
            foreach (Lot l in Store.LotsFor(m.Id))
            {
                int idx = _lotGrid.Rows.Add(l.Numero, D(l.PeremptionDate),
                    Milli(l.QuantiteMilli) + " " + m.Unite,
                    LotStatusLabel(l.Statut), D(l.ReceptionDate));
                _lotGrid.Rows[idx].Tag = l;
                if (l.Statut == "rappele")
                    _lotGrid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Danger;
                else if (l.Statut == "quarantaine")
                    _lotGrid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Warn;
            }
            Lot fefo = Store.FefoLot(m.Id, 0);
            if (fefo != null)
                _fefoLabel.Text = "Lot FEFO proposé : " + fefo.Numero +
                    (fefo.PeremptionDate.Length > 0 ? " (péremption " + D(fefo.PeremptionDate) + ")" : "") + ".";
            else
                _fefoLabel.Text = "Aucun lot utilisable pour ce matériau (FEFO).";
        }

        private void LoadAlerts()
        {
            _alertGrid.Rows.Clear();
            foreach (Lot l in Store.ExpiredLots()) AddAlert("Périmé", l, "périmé le " + D(l.PeremptionDate));
            foreach (Lot l in Store.SoonExpiringLots(30))
                AddAlert("Périme < 30 j", l, "péremption le " + D(l.PeremptionDate));
            foreach (Materiau m in Store.MaterialsBelowThreshold())
            {
                long total = 0;
                foreach (Lot l in Store.LotsFor(m.Id))
                    if (l.Statut == "ok") total += l.QuantiteMilli;
                int idx = _alertGrid.Rows.Add("Sous le seuil", m.Libelle, "",
                    "stock " + Milli(total) + " " + m.Unite + " < seuil " + Milli(m.SeuilMilli));
                _alertGrid.Rows[idx].Tag = m;
                _alertGrid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Warn;
            }
        }

        private void AddAlert(string type, Lot l, string detail)
        {
            Materiau m = Store.GetMateriau(l.MateriauId);
            int idx = _alertGrid.Rows.Add(type, m != null ? m.Libelle : "?", l.Numero, detail);
            _alertGrid.Rows[idx].Tag = l;
            _alertGrid.Rows[idx].DefaultCellStyle.ForeColor =
                type == "Périmé" ? Theme.Danger : Theme.Warn;
        }

        private void LoadMdr()
        {
            // travaux concernés : livrés sans déclaration + à générer avant livraison
            List<Travail> incomplete = Store.IncompleteMdrWorks();
            _mdrGrid.Rows.Clear();
            foreach (Travail t in Store.Data.Travaux)
            {
                if (t.ArchiveAnnee != 0) continue;
                if (t.Statut == "annule" || t.Statut == "facture") continue;
                if (!Store.HasSurMesure(t)) continue;
                if (Store.LatestDeclaration(t.Id) != null) continue;
                bool liv = incomplete.Contains(t);
                Patient pat = Store.GetPatient(t.PatientId);
                int idx = _mdrGrid.Rows.Add(t.Numero, Store.ClientName(t.ClientId),
                    pat != null ? pat.Code : "", D(t.DateLivraisonPromise),
                    liv ? "livré — dossier incomplet" : "à générer avant livraison");
                _mdrGrid.Rows[idx].Tag = t;
                if (liv) _mdrGrid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Danger;
            }

            List<Declaration> decs = new List<Declaration>(Store.Data.Declarations);
            decs.Sort(delegate(Declaration a, Declaration b)
            {
                return string.Compare(b.SigneUtc, a.SigneUtc, StringComparison.Ordinal);
            });
            _decGrid.Rows.Clear();
            foreach (Declaration d in decs)
            {
                Travail t = Store.GetTravail(d.TravailId);
                string remplacement = d.Motif.Length > 0 ? d.Motif :
                    (d.Remplace.Length > 0 ? "remplace une version" : "");
                int idx = _decGrid.Rows.Add(d.Numero, t != null ? t.Numero : "?",
                    D(d.SigneUtc), d.SignataireNom, remplacement);
                _decGrid.Rows[idx].Tag = d;
            }
        }

        private void LoadIncidents()
        {
            int year = SelectedYear();
            int quarter = SelectedQuarter();
            _incGrid.Rows.Clear();
            foreach (Incident i in Store.IncidentsForQuarter(year, quarter))
            {
                int idx = _incGrid.Rows.Add(D(i.DateOuverture), IncidentTypeLabel(i.Type),
                    i.Description, i.Gravite,
                    i.DateCloture.Length > 0 ? D(i.DateCloture) : "ouverte");
                _incGrid.Rows[idx].Tag = i;
                if (i.DateCloture.Length > 0)
                    _incGrid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Muted;
            }
        }

        private void UpdateButtons()
        {
            bool matWrite = Store.Can("materials.write");
            Materiau m = SelectedMaterial();
            Lot l = SelectedLot();
            _btnMatNew.Enabled = matWrite;
            _btnMatEdit.Enabled = matWrite && m != null;
            _btnRecv.Enabled = matWrite && m != null;
            _btnAdjust.Enabled = matWrite && l != null;
            _btnRecall.Enabled = Store.Can("lots.recall") && l != null;
            _btnGenerate.Enabled = Store.Can("mdr.generate") && SelectedMdrWork() != null;
            _btnPdf.Enabled = SelectedDeclaration() != null;
            _btnTrace.Enabled = SelectedDeclaration() != null;
            _btnIncNew.Enabled = matWrite;
            Incident inc = SelectedIncident();
            _btnIncClose.Enabled = matWrite && inc != null && inc.DateCloture.Length == 0;
            _btnQuarterPdf.Enabled = true;
        }

        // ------------------------------------------------------------------
        // Sélections
        // ------------------------------------------------------------------

        private Materiau SelectedMaterial()
        {
            if (_matGrid.SelectedRows.Count == 0) return null;
            return _matGrid.SelectedRows[0].Tag as Materiau;
        }

        private Lot SelectedLot()
        {
            if (_lotGrid.SelectedRows.Count == 0) return null;
            return _lotGrid.SelectedRows[0].Tag as Lot;
        }

        private Travail SelectedMdrWork()
        {
            if (_mdrGrid.SelectedRows.Count == 0) return null;
            return _mdrGrid.SelectedRows[0].Tag as Travail;
        }

        private Declaration SelectedDeclaration()
        {
            if (_decGrid.SelectedRows.Count == 0) return null;
            return _decGrid.SelectedRows[0].Tag as Declaration;
        }

        private Incident SelectedIncident()
        {
            if (_incGrid.SelectedRows.Count == 0) return null;
            return _incGrid.SelectedRows[0].Tag as Incident;
        }

        private int SelectedYear()
        {
            CbItem it = _yearCombo.SelectedItem as CbItem;
            return it != null ? (int)it.Value : Clock.Now().Year;
        }

        private int SelectedQuarter()
        {
            CbItem it = _quarterCombo.SelectedItem as CbItem;
            return it != null ? (int)it.Value : 1;
        }

        private void SelectMaterial(Materiau m)
        {
            _matFilter.Text = "";
            foreach (DataGridViewRow row in _matGrid.Rows)
            {
                if (row.Tag == m)
                {
                    _matGrid.ClearSelection();
                    row.Selected = true;
                    _matGrid.FirstDisplayedScrollingRowIndex = row.Index;
                    return;
                }
            }
            _matGrid.ClearSelection();
            LoadLots();
        }

        private void SelectLot(Lot l)
        {
            foreach (DataGridViewRow row in _lotGrid.Rows)
            {
                if (row.Tag == l)
                {
                    _lotGrid.ClearSelection();
                    row.Selected = true;
                    _lotGrid.FirstDisplayedScrollingRowIndex = row.Index;
                    return;
                }
            }
        }

        private void MatSelectionChanged(object sender, EventArgs e)
        {
            LoadLots();
            UpdateButtons();
        }

        private void LotSelectionChanged(object sender, EventArgs e)
        {
            UpdateButtons();
        }

        private void MdrSelectionChanged(object sender, EventArgs e)
        {
            Travail t = SelectedMdrWork();
            if (t == null)
            {
                _mdrMissingLabel.Text = "";
            }
            else
            {
                List<string> missing = Store.MdrMissingLots(t.Id);
                if (missing.Count == 0)
                    _mdrMissingLabel.Text = "Matériaux tracables : tous les lots sont renseignés.";
                else
                    _mdrMissingLabel.Text = "Manques : " + string.Join(" ; ", missing.ToArray());
            }
            UpdateButtons();
        }

        private void DecSelectionChanged(object sender, EventArgs e)
        {
            UpdateButtons();
        }

        private void IncSelectionChanged(object sender, EventArgs e)
        {
            UpdateButtons();
        }

        private void QuarterChanged(object sender, EventArgs e)
        {
            LoadIncidents();
        }

        // ------------------------------------------------------------------
        // Scan (GS1 ou numéro de lot)
        // ------------------------------------------------------------------

        private void ScanKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            string s = _scanInput.Text.Trim();
            if (s.Length == 0) return;
            try
            {
                HandleScan(s);
                _scanInput.SelectAll();
            }
            catch (Exception ex)
            {
                Ui.NotifyError(ex.Message);
            }
        }

        private void HandleScan(string s)
        {
            bool gs1 = s.StartsWith("]d2", StringComparison.Ordinal) ||
                       s.StartsWith("]C1", StringComparison.Ordinal) ||
                       s.IndexOf((char)0x1D) >= 0 ||
                       s.IndexOf("(01)", StringComparison.Ordinal) >= 0 ||
                       s.IndexOf("(10)", StringComparison.Ordinal) >= 0 ||
                       s.IndexOf("(17)", StringComparison.Ordinal) >= 0;
            if (gs1)
            {
                Gs1Result r = Gs1.Parse(s);
                string warnings = string.Join(" ; ", r.Warnings.ToArray());
                Materiau m = null;
                if (r.Gtin.Length > 0)
                {
                    foreach (Materiau mm in Store.Data.Materiaux)
                    {
                        if (mm.Gtin == r.Gtin) { m = mm; break; }
                    }
                }
                Lot lot = null;
                if (r.Lot.Length > 0)
                {
                    List<Lot> pool = m != null ? Store.LotsFor(m.Id) : Store.Data.Lots;
                    foreach (Lot l in pool)
                    {
                        if (string.Compare(l.Numero, r.Lot, StringComparison.OrdinalIgnoreCase) == 0)
                        {
                            lot = l;
                            break;
                        }
                    }
                    if (lot != null && m == null) m = Store.GetMateriau(lot.MateriauId);
                }
                if (lot != null)
                {
                    SelectMaterial(Store.GetMateriau(lot.MateriauId));
                    SelectLot(lot);
                    Ui.Notify("Lot " + lot.Numero + " sélectionné.");
                    if (warnings.Length > 0) Ui.Info(this, warnings);
                    return;
                }
                if (m != null && r.Lot.Length > 0)
                {
                    if (Ui.Confirm(this, "Réception de stock",
                        "Le lot \"" + r.Lot + "\" du matériau \"" + m.Libelle + "\" est inconnu. Réceptionner ce lot ?"))
                    {
                        RecvInfo ri = ReceptionDialog(m, r.Lot, r.DatePeremption);
                        if (ri.Ok)
                        {
                            Lot l = Store.ReceiveStock(m.Id, ri.Numero, ri.Peremption, ri.QuantiteMilli, "");
                            Ui.Notify("Lot " + l.Numero + " reçu.");
                            RefreshData();
                            SelectMaterial(m);
                            SelectLot(l);
                        }
                    }
                    if (warnings.Length > 0) Ui.Info(this, warnings);
                    return;
                }
                if (m != null)
                {
                    SelectMaterial(m);
                    Ui.Notify("Matériau sélectionné : " + m.Libelle + ".");
                    if (warnings.Length > 0) Ui.Info(this, warnings);
                    return;
                }
                Ui.NotifyError("GTIN ou lot inconnu dans la base des matériaux" +
                    (r.Lot.Length > 0 ? " (lot " + r.Lot + ")." : "."));
                if (warnings.Length > 0) Ui.Info(this, warnings);
                return;
            }

            // numéro de lot simple : sélectionne le lot
            foreach (Lot l in Store.Data.Lots)
            {
                if (string.Compare(l.Numero, s, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    SelectMaterial(Store.GetMateriau(l.MateriauId));
                    SelectLot(l);
                    Ui.Notify("Lot " + l.Numero + " sélectionné.");
                    return;
                }
            }
            Ui.NotifyError("Lot introuvable : " + s + ".");
        }

        private void FilterTextChanged(object sender, EventArgs e)
        {
            LoadMaterials();
        }

        private void FilterKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            Materiau m = Store.ResolveMateriau(_matFilter.Text.Trim());
            if (m == null)
            {
                Ui.NotifyError("Aucun matériau ne correspond à \"" + _matFilter.Text.Trim() + "\".");
                return;
            }
            SelectMaterial(m);
        }

        // ------------------------------------------------------------------
        // Actions matériaux / lots
        // ------------------------------------------------------------------

        private void MatNewClick(object sender, EventArgs e)
        {
            Materiau m = new Materiau();
            if (!MaterialDialog(m)) return;
            try
            {
                Store.SaveMateriau(m);
                Ui.Notify("Matériau enregistré.");
                RefreshData();
                SelectMaterial(m);
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void MatEditClick(object sender, EventArgs e)
        {
            Materiau m = SelectedMaterial();
            if (m == null) { Ui.NotifyError("Sélectionnez un matériau."); return; }
            if (!MaterialDialog(m)) return;
            try
            {
                Store.SaveMateriau(m);
                Ui.Notify("Matériau enregistré.");
                RefreshData();
                SelectMaterial(m);
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void RecvClick(object sender, EventArgs e)
        {
            Materiau m = SelectedMaterial();
            if (m == null) { Ui.NotifyError("Sélectionnez un matériau."); return; }
            RecvInfo ri = ReceptionDialog(m, "", "");
            if (!ri.Ok) return;
            try
            {
                Lot l = Store.ReceiveStock(m.Id, ri.Numero, ri.Peremption, ri.QuantiteMilli, "");
                Ui.Notify("Lot " + l.Numero + " reçu.");
                RefreshData();
                SelectMaterial(m);
                SelectLot(l);
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void AdjustClick(object sender, EventArgs e)
        {
            Lot l = SelectedLot();
            if (l == null) { Ui.NotifyError("Sélectionnez un lot."); return; }
            AdjInfo ai = AdjustDialog(l);
            if (!ai.Ok) return;
            try
            {
                Store.AdjustStock(l, ai.DeltaMilli, ai.Motif, "");
                Ui.Notify("Mouvement de stock enregistré.");
                RefreshData();
                Materiau m = Store.GetMateriau(l.MateriauId);
                SelectMaterial(m);
                SelectLot(l);
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void RecallClick(object sender, EventArgs e)
        {
            Lot l = SelectedLot();
            if (l == null) { Ui.NotifyError("Sélectionnez un lot."); return; }
            string motif = PromptText("Rappel de lot",
                "Motif du rappel (obligatoire) :", "", true);
            if (motif == null || motif.Trim().Length < 3)
            {
                if (motif != null) Ui.NotifyError("Motif de rappel obligatoire (3 caractères minimum).");
                return;
            }
            if (!Ui.Confirm(this, "Rappel de lot",
                "Rappeler le lot " + l.Numero + " ? Il sera refusé à l'utilisation, un incident sera ouvert " +
                "et la liste des travaux concernés sera calculée.", true)) return;
            try
            {
                Store.RecallResult res = Store.RecallLot(l.Id, motif.Trim());
                Ui.Notify("Lot rappelé : " + res.Rows.Count + " travail(x) concerné(s).");
                RefreshData();
                ShowRecallResult(res);
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void AlertDoubleClick(object sender, EventArgs e)
        {
            if (_alertGrid.SelectedRows.Count == 0) return;
            Lot l = _alertGrid.SelectedRows[0].Tag as Lot;
            if (l != null)
            {
                SelectMaterial(Store.GetMateriau(l.MateriauId));
                SelectLot(l);
                return;
            }
            Materiau m = _alertGrid.SelectedRows[0].Tag as Materiau;
            if (m != null) SelectMaterial(m);
        }

        // ------------------------------------------------------------------
        // Actions MDR / incidents
        // ------------------------------------------------------------------

        private void GenerateClick(object sender, EventArgs e)
        {
            Travail t = SelectedMdrWork();
            if (t == null) { Ui.NotifyError("Sélectionnez un travail dans la liste."); return; }
            Declaration existing = Store.LatestDeclaration(t.Id);
            SignInfo si = SignDialog(t, existing);
            if (!si.Ok) return;
            try
            {
                Declaration prepared = Store.GenerateDeclaration(t.Id, si.Exigences);
                prepared.Motif = si.Motif;
                User signer = Store.CheckMdrSigner(si.Login, si.Password);
                Declaration signed = Store.SignDeclaration(prepared, signer);
                Ui.Notify("Déclaration " + signed.Numero + " signée.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void DeclarationPdfClick(object sender, EventArgs e)
        {
            Declaration d = SelectedDeclaration();
            if (d == null) { Ui.NotifyError("Sélectionnez une déclaration."); return; }
            try
            {
                byte[] pdf = MdrDocs.DeclarationPdf(d, Store.GetTravail(d.TravailId));
                SavePdf(pdf, "Declaration-" + d.Numero + ".pdf");
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void TraceClick(object sender, EventArgs e)
        {
            Declaration d = SelectedDeclaration();
            if (d == null) { Ui.NotifyError("Sélectionnez une déclaration."); return; }
            try
            {
                byte[] pdf = Store.TraceabilitySheet(d.TravailId);
                SavePdf(pdf, "Tracabilite-" + d.Instantane.TravailNumero + ".pdf");
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void IncNewClick(object sender, EventArgs e)
        {
            Incident i = new Incident();
            if (!IncidentDialog(i)) return;
            try
            {
                Store.SaveIncident(i);
                Ui.Notify("Incident enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void IncCloseClick(object sender, EventArgs e)
        {
            Incident i = SelectedIncident();
            if (i == null) { Ui.NotifyError("Sélectionnez un incident."); return; }
            string mesures = PromptText("Clôture d'incident",
                "Mesures prises (facultatif) :", i.Mesures, true);
            if (mesures == null) return;
            try
            {
                i.Mesures = mesures;
                i.DateCloture = Clock.Today();
                Store.SaveIncident(i);
                Ui.Notify("Incident clôturé.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void QuarterPdfClick(object sender, EventArgs e)
        {
            int year = SelectedYear();
            int quarter = SelectedQuarter();
            try
            {
                byte[] pdf = BillingDocs.QuarterlyReport(year, quarter,
                    Store.IncidentsForQuarter(year, quarter));
                SavePdf(pdf, "Rapport-qualite-T" + quarter + "-" + year + ".pdf");
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void MdrDoubleClick(object sender, EventArgs e)
        {
            Travail t = SelectedMdrWork();
            if (t != null) FireOpen(t);
        }

        private void DecDoubleClick(object sender, EventArgs e)
        {
            Declaration d = SelectedDeclaration();
            if (d != null) FireOpen(Store.GetTravail(d.TravailId));
        }

        private void FireOpen(Travail t)
        {
            if (t == null) return;
            Action<Travail> h = OpenWork;
            if (h != null) h(t);
        }

        // ------------------------------------------------------------------
        // Dialogues
        // ------------------------------------------------------------------

        private class CbItem
        {
            public string Text;
            public object Value;
            public CbItem(string text, object value) { Text = text; Value = value; }
            public override string ToString() { return Text; }
        }

        private class RecvInfo
        {
            public bool Ok;
            public string Numero = "";
            public string Peremption = "";
            public long QuantiteMilli;
        }

        private class AdjInfo
        {
            public bool Ok;
            public long DeltaMilli;
            public string Motif = "";
        }

        private class SignInfo
        {
            public bool Ok;
            public string Exigences = "";
            public string Motif = "";
            public string Login = "";
            public string Password = "";
        }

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

        private static Form DlgForm(string title, int width, int height)
        {
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(width, height);
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;
            return f;
        }

        private static TableLayoutPanel FormTable()
        {
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 2;
            t.Padding = new Padding(12, 10, 12, 6);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            return t;
        }

        private static void AddField(TableLayoutPanel t, string label, Control control)
        {
            int row = t.RowCount;
            t.RowCount = row + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label l = Ui.Caption(label, false, 9f);
            l.ForeColor = Theme.Muted;
            l.Dock = DockStyle.Top;
            l.Margin = new Padding(0, 9, 8, 2);
            control.Dock = DockStyle.Top;
            control.Margin = new Padding(0, 6, 0, 6);
            t.Controls.Add(control, 1, row);
            t.Controls.Add(l, 0, row);
        }

        private string PromptText(string title, string label, string initial, bool multiline)
        {
            Form f = DlgForm(title, 450, multiline ? 320 : 210);
            TableLayoutPanel t = FormTable();
            TextBox box = Ui.Input();
            if (multiline)
            {
                box.Multiline = true;
                box.Height = 100;
            }
            box.Text = initial ?? "";
            AddField(t, label, box);
            f.Controls.Add(t);
            string result = null;
            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider");
            ok.Click += delegate { result = box.Text; f.Close(); };
            if (!multiline)
            {
                box.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Enter)
                    {
                        e.SuppressKeyPress = true;
                        result = box.Text;
                        f.Close();
                    }
                };
            }
            buttons.Add(cancel);
            buttons.Add(ok);
            f.ShowDialog(this);
            return result;
        }

        private bool MaterialDialog(Materiau m)
        {
            Form f = DlgForm(m.Id.Length == 0 ? "Nouveau matériau" : "Modifier le matériau", 480, 430);
            TableLayoutPanel t = FormTable();
            TextBox libelle = Ui.Input(); libelle.Text = m.Libelle;
            TextBox fabricant = Ui.Input(); fabricant.Text = m.Fabricant;
            TextBox reference = Ui.Input(); reference.Text = m.Reference;
            TextBox gtin = Ui.Input(); gtin.Text = m.Gtin;
            TextBox indication = Ui.Input(); indication.Text = m.Indication;
            ComboBox unite = Ui.Combo();
            unite.DropDownStyle = ComboBoxStyle.DropDown;
            unite.Items.Add("g");
            unite.Items.Add("ml");
            unite.Items.Add("unité");
            unite.Items.Add("pièce");
            unite.Items.Add("cm");
            unite.Text = m.Unite.Length > 0 ? m.Unite : "g";
            TextBox seuil = Ui.Input();
            seuil.Text = m.SeuilMilli == 0 ? "" : Milli(m.SeuilMilli);
            CheckBox ce = new CheckBox();
            ce.Text = "Marquage CE";
            ce.Checked = m.MarquageCe;
            ce.AutoSize = true;
            CheckBox traceable = new CheckBox();
            traceable.Text = "Traçable (lot exigé sur les lignes)";
            traceable.Checked = m.Traceable;
            traceable.AutoSize = true;
            CheckBox actif = new CheckBox();
            actif.Text = "Actif";
            actif.Checked = m.Actif;
            actif.AutoSize = true;

            AddField(t, "Libellé * :", libelle);
            AddField(t, "Fabricant :", fabricant);
            AddField(t, "Référence :", reference);
            AddField(t, "GTIN (scan GS1) :", gtin);
            AddField(t, "Indication :", indication);
            AddField(t, "Unité :", unite);
            AddField(t, "Seuil d'alerte :", seuil);
            AddField(t, "Marquage CE :", ce);
            AddField(t, "Traçabilité :", traceable);
            AddField(t, "État :", actif);
            f.Controls.Add(t);

            bool okClicked = false;
            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                if (libelle.Text.Trim().Length < 2)
                {
                    Ui.NotifyError("Libellé du matériau requis (2 caractères minimum).");
                    return;
                }
                long seuilMilli = 0;
                string sv = seuil.Text.Trim();
                if (sv.Length > 0 && !TryParseMilli(sv, out seuilMilli))
                {
                    Ui.NotifyError("Seuil invalide (exemples : 10 ou 2,5).");
                    return;
                }
                m.Libelle = libelle.Text.Trim();
                m.Fabricant = fabricant.Text.Trim();
                m.Reference = reference.Text.Trim();
                m.Gtin = gtin.Text.Trim();
                m.Indication = indication.Text.Trim();
                string u = unite.Text.Trim();
                m.Unite = u.Length > 0 ? u : "u";
                m.SeuilMilli = seuilMilli;
                m.MarquageCe = ce.Checked;
                m.Traceable = traceable.Checked;
                m.Actif = actif.Checked;
                okClicked = true;
                f.Close();
            };
            buttons.Add(cancel);
            buttons.Add(ok);
            f.ShowDialog(this);
            return okClicked;
        }

        private RecvInfo ReceptionDialog(Materiau m, string numero, string peremption)
        {
            RecvInfo ri = new RecvInfo();
            Form f = DlgForm("Réception de stock — " + m.Libelle, 450, 300);
            TableLayoutPanel t = FormTable();
            TextBox lotBox = Ui.Input();
            lotBox.Text = numero ?? "";
            DateTimePicker dp = Ui.DatePick();
            dp.ShowCheckBox = true;
            dp.Checked = false;
            if ((peremption ?? "").Length > 0)
            {
                DateTime dt;
                if (DateTime.TryParse(peremption, out dt))
                {
                    dp.Value = dt;
                    dp.Checked = true;
                }
            }
            TextBox qty = Ui.Input();
            AddField(t, "Numéro de lot * :", lotBox);
            AddField(t, "Péremption :", dp);
            AddField(t, "Quantité (" + m.Unite + ") :", qty);
            f.Controls.Add(t);

            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Réceptionner");
            ok.Click += delegate
            {
                string n = lotBox.Text.Trim();
                if (n.Length == 0) { Ui.NotifyError("Numéro de lot requis."); return; }
                foreach (Lot l in Store.LotsFor(m.Id))
                {
                    if (string.Compare(l.Numero, n, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        Ui.NotifyError("Ce numéro de lot existe déjà pour ce matériau.");
                        return;
                    }
                }
                long milli = 0;
                string q = qty.Text.Trim();
                if (q.Length > 0 && !TryParseMilli(q, out milli))
                {
                    Ui.NotifyError("Quantité invalide (exemples : 10 ou 2,5).");
                    return;
                }
                if (milli < 0) { Ui.NotifyError("Quantité négative interdite."); return; }
                ri.Ok = true;
                ri.Numero = n;
                ri.Peremption = dp.Checked ? dp.Value.ToString("yyyy-MM-dd") : "";
                ri.QuantiteMilli = milli;
                f.Close();
            };
            buttons.Add(cancel);
            buttons.Add(ok);
            f.ShowDialog(this);
            return ri;
        }

        private AdjInfo AdjustDialog(Lot l)
        {
            AdjInfo ai = new AdjInfo();
            Materiau m = Store.GetMateriau(l.MateriauId);
            string unite = m != null ? m.Unite : "u";
            Form f = DlgForm("Ajustement de stock — lot " + l.Numero, 450, 320);
            Label info = Ui.Muted("Stock actuel : " + Milli(l.QuantiteMilli) + " " + unite +
                ". Tout mouvement est justifié et audité.");
            info.Dock = DockStyle.Top;
            info.Height = 30;
            info.Padding = new Padding(12, 10, 12, 4);
            f.Controls.Add(info);
            TableLayoutPanel t = FormTable();
            TextBox delta = Ui.Input();
            ComboBox motif = Ui.Combo();
            motif.DropDownStyle = ComboBoxStyle.DropDownList;
            motif.Items.Add(new CbItem("Entrée", "entree"));
            motif.Items.Add(new CbItem("Correction", "correction"));
            motif.Items.Add(new CbItem("Perte", "perte"));
            motif.SelectedIndex = 1;
            AddField(t, "Mouvement (" + unite + ") * :", delta);
            AddField(t, "Motif * :", motif);
            f.Controls.Add(t);

            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer le mouvement");
            ok.Click += delegate
            {
                long milli;
                if (!TryParseMilli(delta.Text, out milli) || milli == 0)
                {
                    Ui.NotifyError("Mouvement invalide (exemples : -0,5 ou 2).");
                    return;
                }
                CbItem sel = motif.SelectedItem as CbItem;
                if (sel == null) { Ui.NotifyError("Choisissez un motif."); return; }
                ai.Ok = true;
                ai.DeltaMilli = milli;
                ai.Motif = sel.Value as string;
                f.Close();
            };
            buttons.Add(cancel);
            buttons.Add(ok);
            f.ShowDialog(this);
            return ai;
        }

        private void ShowRecallResult(Store.RecallResult res)
        {
            Form f = DlgForm("Travaux concernés par le rappel", 660, 400);
            DataGridView g = Grid();
            g.Dock = DockStyle.Fill;
            g.Columns.Add("c1", "Travail");
            g.Columns.Add("c2", "Cabinet");
            g.Columns.Add("c3", "Patient");
            g.Columns.Add("c4", "Livraison");
            g.Columns.Add("c5", "Archive");
            foreach (Store.RecallRow row in res.Rows)
            {
                g.Rows.Add(row.TravailNumero, row.ClientNom, row.PatientCode,
                    D(row.DateLivraison), row.Archive ? "oui" : "non");
            }
            Label head = Ui.Muted(res.Rows.Count + " travail(x) utilisent ce lot (" +
                res.ActiveWorks.Count + " actif(s), " + res.ArchivedWorks.Count +
                " archivé(s)). Exportez la liste pour prévenir les cabinets.");
            head.Dock = DockStyle.Top;
            head.Padding = new Padding(12, 10, 12, 4);
            head.Height = 34;
            f.Controls.Add(g);
            f.Controls.Add(head);
            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton close = FlatButton.PrimaryBtn("Fermer");
            close.Click += delegate { f.Close(); };
            FlatButton csv = FlatButton.SecondaryBtn("Exporter le CSV…");
            csv.Click += delegate
            {
                SaveText(Store.RecallCsv(res), "rappel-lot.csv");
            };
            buttons.Add(close);
            buttons.Add(csv);
            f.ShowDialog(this);
        }

        private bool IncidentDialog(Incident i)
        {
            Form f = DlgForm("Nouvel incident", 480, 430);
            TableLayoutPanel t = FormTable();
            ComboBox type = Ui.Combo();
            type.DropDownStyle = ComboBoxStyle.DropDownList;
            type.Items.Add(new CbItem("Réclamation", "reclamation"));
            type.Items.Add(new CbItem("Non-conformité", "non_conformite"));
            type.Items.Add(new CbItem("Incident", "incident"));
            type.Items.Add(new CbItem("Autre", "autre"));
            type.SelectedIndex = 2;
            ComboBox gravite = Ui.Combo();
            gravite.DropDownStyle = ComboBoxStyle.DropDownList;
            gravite.Items.Add(new CbItem("À évaluer", "a_evaluer"));
            gravite.Items.Add(new CbItem("Mineure", "mineure"));
            gravite.Items.Add(new CbItem("Majeure", "majeure"));
            gravite.Items.Add(new CbItem("Grave", "grave"));
            gravite.SelectedIndex = 0;
            TextBox desc = Ui.Input();
            desc.Multiline = true;
            desc.Height = 90;
            TextBox mesures = Ui.Input();
            mesures.Multiline = true;
            mesures.Height = 60;
            AddField(t, "Type :", type);
            AddField(t, "Gravité :", gravite);
            AddField(t, "Description * :", desc);
            AddField(t, "Mesures :", mesures);
            f.Controls.Add(t);

            bool okClicked = false;
            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                if (desc.Text.Trim().Length < 5)
                {
                    Ui.NotifyError("Description requise (5 caractères minimum).");
                    return;
                }
                CbItem selType = type.SelectedItem as CbItem;
                CbItem selGrav = gravite.SelectedItem as CbItem;
                i.Type = selType != null ? selType.Value as string : "incident";
                i.Gravite = selGrav != null ? selGrav.Value as string : "a_evaluer";
                i.Description = desc.Text.Trim();
                i.Mesures = mesures.Text.Trim();
                okClicked = true;
                f.Close();
            };
            buttons.Add(cancel);
            buttons.Add(ok);
            f.ShowDialog(this);
            return okClicked;
        }

        private SignInfo SignDialog(Travail t, Declaration existing)
        {
            SignInfo si = new SignInfo();
            Form f = DlgForm("Déclaration de conformité — " + t.Numero, 500, 480);
            Label head = Ui.Muted("Aide à la conformité : l'instantané est construit depuis le travail, " +
                "ses lignes et les lots utilisés. " + Store.MdrWarning);
            head.Dock = DockStyle.Top;
            head.Height = 46;
            head.Padding = new Padding(12, 10, 12, 4);
            TableLayoutPanel t2 = FormTable();
            TextBox exig = Ui.Input();
            exig.Multiline = true;
            exig.Height = 54;
            TextBox motif = Ui.Input();
            motif.Enabled = existing != null;
            TextBox login = Ui.Input();
            login.Text = Store.CurrentUser != null ? Store.CurrentUser.Login : "";
            TextBox pass = Ui.Input();
            pass.UseSystemPasswordChar = true;
            AddField(t2, "Exigences non satisfaites et motifs :", exig);
            AddField(t2, existing != null ?
                "Motif de la nouvelle version * :" : "Motif (non requis à la v1) :", motif);
            AddField(t2, "Login du signataire * :", login);
            AddField(t2, "Mot de passe * :", pass);
            f.Controls.Add(t2);
            f.Controls.Add(head);

            FlowLayoutRow buttons = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Signer la déclaration");
            ok.Click += delegate
            {
                if (login.Text.Trim().Length == 0 || pass.Text.Length == 0)
                {
                    Ui.NotifyError("Login et mot de passe du signataire requis.");
                    return;
                }
                if (existing != null && motif.Text.Trim().Length < 3)
                {
                    Ui.NotifyError("Motif obligatoire pour une nouvelle version.");
                    return;
                }
                si.Ok = true;
                si.Exigences = exig.Text.Trim();
                si.Motif = motif.Text.Trim();
                si.Login = login.Text.Trim();
                si.Password = pass.Text;
                f.Close();
            };
            buttons.Add(cancel);
            buttons.Add(ok);
            f.ShowDialog(this);
            return si;
        }

        // ------------------------------------------------------------------
        // Exports volontaires (PDF / CSV)
        // ------------------------------------------------------------------

        private void SavePdf(byte[] pdf, string defaultName)
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Fichier PDF (*.pdf)|*.pdf";
                d.FileName = defaultName;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllBytes(d.FileName, pdf);
                }
                catch (Exception ex)
                {
                    Ui.NotifyError(ex.Message);
                    return;
                }
                if (Ui.Confirm(this, "Ouvrir le document",
                    "Fichier enregistré : " + d.FileName + ". Ouvrir le PDF ?"))
                {
                    try { Shell.Open(d.FileName); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); }
                }
            }
        }

        private void SaveText(string text, string defaultName)
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Fichier CSV (*.csv)|*.csv";
                d.FileName = defaultName;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(d.FileName, text, Encoding.UTF8);
                }
                catch (Exception ex)
                {
                    Ui.NotifyError(ex.Message);
                    return;
                }
                if (Ui.Confirm(this, "Ouvrir le fichier",
                    "Fichier enregistré : " + d.FileName + ". Ouvrir le fichier ?"))
                {
                    try { Shell.Open(d.FileName); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); }
                }
            }
        }

        // ------------------------------------------------------------------
        // Petites aides
        // ------------------------------------------------------------------

        private static string Milli(long milli)
        {
            return (milli / 1000.0).ToString("0.###");
        }

        private static bool TryParseMilli(string s, out long milli)
        {
            milli = 0;
            if (s == null) return false;
            string v = s.Trim().Replace('.', ',');
            if (v.Length == 0) return false;
            decimal d;
            if (!decimal.TryParse(v, NumberStyles.Number,
                CultureInfo.GetCultureInfo("fr-FR"), out d)) return false;
            milli = (long)Math.Round(d * 1000m);
            return true;
        }

        private static string D(string iso)
        {
            DateTime dt;
            if (DateTime.TryParse(iso, out dt)) return dt.ToString("dd/MM/yyyy");
            return iso == null ? "" : iso;
        }

        private static string LotStatusLabel(string s)
        {
            switch (s)
            {
                case "ok": return "OK";
                case "quarantaine": return "Quarantaine";
                case "rappele": return "Rappelé";
                default: return s;
            }
        }

        private static string IncidentTypeLabel(string s)
        {
            switch (s)
            {
                case "reclamation": return "Réclamation";
                case "non_conformite": return "Non-conformité";
                case "incident": return "Incident";
                case "autre": return "Autre";
                default: return s;
            }
        }
    }
}
