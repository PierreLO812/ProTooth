// Établi — AGPL-3.0
// Livraisons et tournées (M10) : bons de livraison regroupant les travaux
// prêts d'un même cabinet, modes tournée/transporteur/remise, passage à
// livré (dossier MDR vérifié, forçage gérant motivé), feuille de route.
// Aucun appel à un transporteur.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Etabli
{
    public class DeliveryPage : UserControl
    {
        public event Action<Travail> OpenWork;

        private DataGridView _grid;
        private DataGridView _linesGrid;
        private TextBox _scan;
        private ComboBox _filterCombo;
        private Label _countLabel;
        private ComboBox _clientCombo;
        private CheckedListBox _readyList;
        private Label _selLabel;
        private ComboBox _modeCombo;
        private TextBox _transporteur;
        private TextBox _suivi;
        private TextBox _remisA;
        private ComboBox _tourneeCombo;
        private ComboBox _tourCombo;
        private DateTimePicker _tourDate;
        private Label _tourInfo;
        private FlatButton _createBtn;
        private FlatButton _applyBtn;
        private FlatButton _deliverBtn;
        private FlatButton _printBtn;
        private FlatButton _routeBtn;
        private BonLivraison _sel;
        private EmptyStatePanel _empty;

        private static readonly string[] ModeCodes = new string[] { "remise", "transporteur", "tournee" };
        private static readonly string[] ModeLabels = new string[] { "Remise en main propre", "Transporteur", "Tournée" };

        public DeliveryPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Font = Theme.BodyFont;

            // ---- barre de scan + filtre BL (U11) ----
            FlowLayoutPanel top = Ui.Toolbar();
            top.Padding = new Padding(12, 8, 12, 6);
            Label scanLbl = Ui.Muted("Scan / n° :");
            scanLbl.Margin = new Padding(0, 7, 6, 4);
            _scan = Ui.Input();
            _scan.Name = "delivery.scan";
            _scan.Width = 220;
            _scan.Margin = new Padding(0, 3, 14, 3);
            Ui.SetPlaceholder(_scan, "N° de travail ou BL…");
            _scan.KeyDown += ScanKey;
            Label filterLbl = Ui.Muted("Afficher :");
            filterLbl.Margin = new Padding(0, 7, 6, 4);
            _filterCombo = Ui.Combo();
            _filterCombo.Name = "delivery.filter";
            _filterCombo.Width = 140;
            _filterCombo.Margin = new Padding(0, 3, 12, 3);
            _filterCombo.Items.Add("Tous");
            _filterCombo.Items.Add("À livrer");
            _filterCombo.Items.Add("Livrés");
            _filterCombo.SelectedIndex = 0;
            _filterCombo.SelectedIndexChanged += delegate { RefreshData(); };
            _countLabel = Ui.Muted("");
            _countLabel.Name = "delivery.count";
            _countLabel.Margin = new Padding(0, 7, 0, 4);
            top.Controls.Add(scanLbl);
            top.Controls.Add(_scan);
            top.Controls.Add(filterLbl);
            top.Controls.Add(_filterCombo);
            top.Controls.Add(_countLabel);

            // ---- deux colonnes ----
            TableLayoutPanel cols = new TableLayoutPanel();
            cols.Dock = DockStyle.Fill;
            cols.ColumnCount = 2;
            cols.RowCount = 1;
            cols.Padding = new Padding(12, 6, 12, 12);
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));

            // ================= colonne gauche : BL =================
            Panel left = new Panel();
            left.Dock = DockStyle.Fill;
            left.Padding = new Padding(0, 0, 8, 0);
            cols.Controls.Add(left, 0, 0);

            _grid = NewGrid();
            _grid.Name = "delivery.grid";
            _grid.Dock = DockStyle.Fill;
            _grid.Columns.Add("Numero", "N° BL");
            _grid.Columns.Add("Client", "Cabinet");
            _grid.Columns.Add("Date", "Date");
            _grid.Columns.Add("Mode", "Mode");
            _grid.Columns.Add("Statut", "Statut");
            _grid.Columns.Add("Count", "Travaux");
            _grid.Columns.Add("Total", "Total HT");
            _grid.Columns["Numero"].MinimumWidth = 105;
            _grid.SelectionChanged += delegate { OnBonSelected(); };

            Panel gridHost = new Panel();
            gridHost.Dock = DockStyle.Fill;
            gridHost.BackColor = Theme.Bg;
            _empty = new EmptyStatePanel(
                "Aucun bon de livraison",
                "Créez un bon depuis les travaux prêts ou changez le filtre.",
                "Créer le BL",
                delegate { CreateBon(); });
            _empty.Name = "delivery.empty";
            _empty.Visible = false;
            gridHost.Controls.Add(_empty);
            gridHost.Controls.Add(_grid);

            Panel linesCard = Ui.Card();
            linesCard.Height = 180;
            linesCard.Padding = new Padding(8, 8, 8, 8);
            _linesGrid = NewGrid();
            _linesGrid.Dock = DockStyle.Fill;
            _linesGrid.Columns.Add("Travail", "Travail");
            _linesGrid.Columns.Add("Libelle", "Désignation");
            _linesGrid.Columns.Add("Prix", "Prix HT");
            linesCard.Controls.Add(_linesGrid);
            Ui.Stack(left, gridHost, null, new Control[] { linesCard });

            // ================= colonne droite : actions (scrollable) =================
            Panel rightScroll = new Panel();
            rightScroll.Dock = DockStyle.Fill;
            rightScroll.AutoScroll = true;
            rightScroll.Padding = new Padding(8, 0, 4, 0);
            cols.Controls.Add(rightScroll, 1, 0);

            TableLayoutPanel right = new TableLayoutPanel();
            right.Dock = DockStyle.Top;
            right.AutoSize = true;
            right.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            right.ColumnCount = 1;
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            // ---- carte : nouveau bon de livraison ----
            Panel cardCreate = Ui.Card();
            cardCreate.Dock = DockStyle.Top;
            cardCreate.AutoSize = true;
            cardCreate.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            cardCreate.Padding = new Padding(12, 10, 12, 10);
            cardCreate.Margin = new Padding(0, 0, 0, 10);
            Label tCreate = Ui.Caption("Nouveau bon de livraison", true, 9.5f);
            _clientCombo = Ui.Combo();
            _clientCombo.SelectedIndexChanged += delegate { RefreshReadyList(); };
            _readyList = new CheckedListBox();
            _readyList.Height = 96;
            _readyList.CheckOnClick = true;
            _readyList.BorderStyle = BorderStyle.FixedSingle;
            _readyList.BackColor = Theme.Panel;
            _readyList.ForeColor = Theme.Text;
            _readyList.Font = Theme.FontOf(9f, FontStyle.Regular);
            _createBtn = FlatButton.SecondaryBtn("Créer le BL");
            _createBtn.Name = "delivery.create";
            _createBtn.Click += delegate { CreateBon(); };
            FlowLayoutPanel createBtns = Ui.Toolbar();
            createBtns.BackColor = Theme.Panel;
            createBtns.Padding = new Padding(0, 4, 0, 0);
            createBtns.Controls.Add(_createBtn);
            Ui.Form(cardCreate,
                tCreate,
                Ui.Field("Cabinet (travaux prêts à livrer) :", _clientCombo),
                _readyList,
                createBtns);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(cardCreate, 0, 0);

            // ---- carte : livraison du BL sélectionné ----
            Panel cardMode = Ui.Card();
            cardMode.Dock = DockStyle.Top;
            cardMode.AutoSize = true;
            cardMode.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            cardMode.Padding = new Padding(12, 10, 12, 10);
            cardMode.Margin = new Padding(0, 0, 0, 10);
            Label tMode = Ui.Caption("Livraison du bon sélectionné", true, 9.5f);
            _selLabel = Ui.Muted("Aucun bon sélectionné.");
            TableLayoutPanel fields = new TableLayoutPanel();
            fields.AutoSize = true;
            fields.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            fields.ColumnCount = 2;
            fields.RowCount = 3;
            for (int i = 0; i < 3; i++) fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            _modeCombo = Ui.Combo();
            foreach (string m in ModeLabels) _modeCombo.Items.Add(m);
            if (_modeCombo.Items.Count > 0) _modeCombo.SelectedIndex = 0;
            _tourneeCombo = Ui.Combo();
            Panel fMode = Ui.Field("Mode :", _modeCombo); fMode.Margin = new Padding(0, 0, 6, 4);
            Panel fTour = Ui.Field("Tournée :", _tourneeCombo); fTour.Margin = new Padding(6, 0, 0, 4);
            fields.Controls.Add(fMode, 0, 0);
            fields.Controls.Add(fTour, 1, 0);
            _transporteur = Ui.Input();
            _suivi = Ui.Input();
            Panel fTrans = Ui.Field("Transporteur :", _transporteur); fTrans.Margin = new Padding(0, 0, 6, 4);
            Panel fSuivi = Ui.Field("N° de suivi :", _suivi); fSuivi.Margin = new Padding(6, 0, 0, 4);
            fields.Controls.Add(fTrans, 0, 1);
            fields.Controls.Add(fSuivi, 1, 1);
            _remisA = Ui.Input();
            Panel fRemis = Ui.Field("Remis à :", _remisA); fRemis.Margin = new Padding(0, 0, 6, 4);
            fields.Controls.Add(fRemis, 0, 2);

            FlowLayoutPanel modeBtns = Ui.Toolbar();
            modeBtns.BackColor = Theme.Panel;
            modeBtns.Padding = new Padding(0, 4, 0, 0);
            _applyBtn = FlatButton.SecondaryBtn("Appliquer le mode");
            _applyBtn.Click += delegate { ApplyMode(); };
            _deliverBtn = FlatButton.PrimaryBtn("Livrer");
            _deliverBtn.Name = "delivery.deliver";
            _deliverBtn.Click += delegate { Deliver(); };
            _printBtn = FlatButton.GhostBtn("Imprimer le BL");
            _printBtn.Click += delegate { PrintBon(); };
            modeBtns.Controls.Add(_applyBtn);
            modeBtns.Controls.Add(_deliverBtn);
            modeBtns.Controls.Add(_printBtn);
            Ui.Form(cardMode, tMode, _selLabel, fields, modeBtns);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(cardMode, 0, 1);

            // ---- carte : tournée du jour ----
            Panel cardTour = Ui.Card();
            cardTour.Dock = DockStyle.Top;
            cardTour.AutoSize = true;
            cardTour.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            cardTour.Padding = new Padding(12, 10, 12, 10);
            Label tTour = Ui.Caption("Tournée du jour", true, 9.5f);
            TableLayoutPanel tourFields = new TableLayoutPanel();
            tourFields.AutoSize = true;
            tourFields.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tourFields.ColumnCount = 2;
            tourFields.RowCount = 1;
            tourFields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tourFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            tourFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            _tourCombo = Ui.Combo();
            _tourDate = Ui.DatePick();
            _tourDate.ValueChanged += delegate { RefreshTourInfo(); };
            Panel ft1 = Ui.Field("Tournée :", _tourCombo); ft1.Margin = new Padding(0, 0, 6, 4);
            Panel ft2 = Ui.Field("Jour :", _tourDate); ft2.Margin = new Padding(6, 0, 0, 4);
            tourFields.Controls.Add(ft1, 0, 0);
            tourFields.Controls.Add(ft2, 1, 0);
            _tourCombo.SelectedIndexChanged += delegate { RefreshTourInfo(); };
            _tourInfo = Ui.Muted("");
            FlowLayoutPanel tourBtns = Ui.Toolbar();
            tourBtns.BackColor = Theme.Panel;
            tourBtns.Padding = new Padding(0, 4, 0, 0);
            _routeBtn = FlatButton.SecondaryBtn("Feuille de route (PDF)");
            _routeBtn.Click += delegate { PrintRoute(); };
            tourBtns.Controls.Add(_routeBtn);
            Ui.Form(cardTour, tTour, tourFields, _tourInfo, tourBtns);
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(cardTour, 0, 2);

            rightScroll.Controls.Add(right);
            Ui.Stack(this, cols, new Control[] { top }, null);

            RefreshData();
        }

        // Recharge tout depuis le Store (appelé aussi par la coque).
        public void RefreshData()
        {
            _grid.Rows.Clear();
            int mode = _filterCombo != null ? _filterCombo.SelectedIndex : 0;
            int totalBons = 0, pendingBons = 0, deliveredBons = 0;
            foreach (BonLivraison bl in Store.Data.Bons
                .OrderByDescending(x => x.Date).ThenByDescending(x => x.Numero))
            {
                totalBons++;
                if (bl.Livre) deliveredBons++; else pendingBons++;
                if (mode == 1 && bl.Livre) continue;
                if (mode == 2 && !bl.Livre) continue;
                long total = 0;
                foreach (BonLigne l in bl.Lignes) total += l.PrixHtCents;
                int i = _grid.Rows.Add(bl.Numero, Store.ClientName(bl.ClientId), FmtDate(bl.Date),
                    ModeLabel(bl.Mode), bl.Livre ? "Livré" : "À livrer", bl.Lignes.Count, Eur(total));
                _grid.Rows[i].Tag = bl;
            }
            if (_countLabel != null)
                _countLabel.Text = totalBons + " bon(s) — " + pendingBons + " à livrer, " + deliveredBons + " livré(s)";
            bool empty = _grid.Rows.Count == 0;
            if (_empty != null) _empty.Visible = empty;
            _grid.Visible = !empty;
            if (_grid.Rows.Count > 0) _grid.Rows[0].Selected = true;
            else { _sel = null; OnBonSelected(); }
            FillClientCombo();
            FillTourneeCombo();
            RefreshReadyList();
            RefreshTourInfo();
            bool can = Store.Can("delivery.write");
            _createBtn.Enabled = can;
            _applyBtn.Enabled = can && _sel != null && !_sel.Livre;
            _deliverBtn.Enabled = can && _sel != null && !_sel.Livre;
            _printBtn.Enabled = _sel != null;
        }

        // ---------------- sélection ----------------

        private void OnBonSelected()
        {
            if (_grid.SelectedRows.Count == 0)
            {
                _sel = null;
                _selLabel.Text = "Aucun bon sélectionné.";
                _linesGrid.Rows.Clear();
                if (_applyBtn != null) _applyBtn.Enabled = false;
                if (_deliverBtn != null) _deliverBtn.Enabled = false;
                if (_printBtn != null) _printBtn.Enabled = false;
                return;
            }
            _sel = _grid.SelectedRows[0].Tag as BonLivraison;
            if (_sel == null) return;
            long total = 0;
            foreach (BonLigne l in _sel.Lignes) total += l.PrixHtCents;
            _selLabel.Text = _sel.Numero + " — " + Store.ClientName(_sel.ClientId) + " — " +
                (_sel.Livre ? "Livré" : "À livrer") + " — " + _sel.Lignes.Count + " travail(s) — " + Eur(total);
            _linesGrid.Rows.Clear();
            foreach (BonLigne l in _sel.Lignes)
            {
                int i = _linesGrid.Rows.Add(l.TravailNumero, l.Libelle, Eur(l.PrixHtCents));
                _linesGrid.Rows[i].Tag = l;
            }
            _modeCombo.SelectedIndex = Array.IndexOf(ModeCodes, _sel.Mode);
            if (_modeCombo.SelectedIndex < 0) _modeCombo.SelectedIndex = 0;
            _transporteur.Text = _sel.Transporteur;
            _suivi.Text = _sel.NumeroSuivi;
            _remisA.Text = _sel.RemisA;
            SelectComboByVal(_tourneeCombo, _sel.TourneeId);
            bool can = Store.Can("delivery.write");
            if (_applyBtn != null) _applyBtn.Enabled = can && !_sel.Livre;
            if (_deliverBtn != null) _deliverBtn.Enabled = can && !_sel.Livre;
            if (_printBtn != null) _printBtn.Enabled = true;
        }

        // ---------------- création d'un BL ----------------

        private void FillClientCombo()
        {
            string keep = null;
            CbItem cur = _clientCombo.SelectedItem as CbItem;
            if (cur != null) keep = cur.Val as string;
            _clientCombo.Items.Clear();
            foreach (Client c in Store.Data.Clients.Where(x => x.Actif).OrderBy(x => x.Nom))
            {
                CbItem it = new CbItem(c.Nom + (c.Ville.Length > 0 ? " — " + c.Ville : ""), c.Id);
                _clientCombo.Items.Add(it);
                if (keep != null && (string)it.Val == keep) _clientCombo.SelectedItem = it;
            }
            if (_clientCombo.SelectedItem == null && _clientCombo.Items.Count > 0)
                _clientCombo.SelectedIndex = 0;
        }

        private void RefreshReadyList()
        {
            _readyList.Items.Clear();
            CbItem it = _clientCombo.SelectedItem as CbItem;
            if (it == null) return;
            string clientId = (string)it.Val;
            foreach (Travail t in Store.Data.Travaux
                .Where(x => x.ClientId == clientId && x.Statut == "pret")
                .OrderBy(x => x.DateLivraisonPromise))
            {
                _readyList.Items.Add(new WorkItem(t), false);
            }
        }

        private void CreateBon()
        {
            CbItem it = _clientCombo.SelectedItem as CbItem;
            if (it == null) { Ui.Error(this, "Sélectionnez un cabinet."); return; }
            List<string> ids = new List<string>();
            foreach (object o in _readyList.CheckedItems)
            {
                WorkItem wi = o as WorkItem;
                if (wi != null) ids.Add(wi.Work.Id);
            }
            if (ids.Count == 0) { Ui.Error(this, "Cochez au moins un travail prêt."); return; }
            try
            {
                BonLivraison bl = Store.CreateBonLivraison((string)it.Val, ids);
                Ui.Notify("Bon de livraison " + bl.Numero + " créé (" + bl.Lignes.Count + " travail(s)).");
                RefreshData();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- mode de livraison ----------------

        private void ApplyMode()
        {
            if (_sel == null) { Ui.Error(this, "Aucun bon sélectionné."); return; }
            string mode = ModeCodes[Math.Max(0, _modeCombo.SelectedIndex)];
            string tourneeId = "";
            CbItem t = _tourneeCombo.SelectedItem as CbItem;
            if (mode == "tournee")
            {
                if (t == null) { Ui.Error(this, "Sélectionnez la tournée."); return; }
                tourneeId = (string)t.Val;
            }
            try
            {
                Store.SetBonMode(_sel, mode, _transporteur.Text, _suivi.Text, _remisA.Text, tourneeId);
                Ui.Notify("Mode de livraison enregistré sur " + _sel.Numero + ".");
                RefreshData();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- livraison (dossier MDR vérifié) ----------------

        private void Deliver()
        {
            if (_sel == null) { Ui.Error(this, "Aucun bon sélectionné."); return; }
            try
            {
                Store.DeliverBon(_sel, null);
                Ui.Notify("Bon " + _sel.Numero + " livré — travaux passés à « livré ».");
                RefreshData();
            }
            catch (Exception ex)
            {
                DeliverBlocked(ex);
            }
        }

        // Exception de blocage MDR : message + liste des travaux bloqués,
        // forçage possible au gérant avec motif audité.
        private void DeliverBlocked(Exception ex)
        {
            BonLivraison bl = _sel;
            List<string> blocking = new List<string>();
            foreach (BonLigne l in bl.Lignes)
            {
                Travail t = Store.GetTravail(l.TravailId);
                if (t == null || t.Statut == "livre") continue;
                string miss = Store.MdrCompletion(t);
                if (miss != null) blocking.Add(t.Numero + " — " + miss);
            }
            StringBuilder msg = new StringBuilder();
            msg.Append(ex.Message);
            if (blocking.Count > 0)
            {
                msg.Append("\r\n\r\nTravaux bloqués (dossier MDR incomplet) :\r\n");
                foreach (string b in blocking) msg.Append("• ").Append(b).Append("\r\n");
            }
            if (blocking.Count > 0 && Store.Can("settings.write"))
            {
                msg.Append("\r\nLe gérant peut forcer la livraison avec motif (audité, ");
                msg.Append("signalé sur la page Aujourd'hui).");
                if (Ui.Confirm(this, "Livraison bloquée (dossier MDR)", msg.ToString(), true))
                {
                    string motif = AskText(this, "Forçage gérant", "Motif du forçage :", "");
                    if (motif == null || motif.Trim().Length < 3)
                    {
                        Ui.Error(this, "Motif obligatoire (3 caractères minimum).");
                        return;
                    }
                    try
                    {
                        Store.DeliverBon(bl, motif.Trim());
                        Ui.Notify("Bon " + bl.Numero + " livré (forçage gérant : " + motif.Trim() + ").");
                        RefreshData();
                    }
                    catch (Exception ex2) { Ui.Error(this, ex2.Message); }
                }
                return;
            }
            Ui.Error(this, msg.ToString());
        }

        // ---------------- tournées ----------------

        private void FillTourneeCombo()
        {
            string keepTour = null, keepMode = null;
            CbItem t1 = _tourCombo.SelectedItem as CbItem;
            if (t1 != null) keepTour = t1.Val as string;
            CbItem t2 = _tourneeCombo.SelectedItem as CbItem;
            if (t2 != null) keepMode = t2.Val as string;
            _tourCombo.Items.Clear();
            _tourneeCombo.Items.Clear();
            foreach (Tournee tr in Store.Data.Tournees.OrderBy(x => x.Nom))
            {
                CbItem it = new CbItem(tr.Nom + (tr.Chauffeur.Length > 0 ? " — " + tr.Chauffeur : ""), tr.Id);
                _tourCombo.Items.Add(it);
                _tourneeCombo.Items.Add(it);
                if (keepTour != null && (string)it.Val == keepTour) _tourCombo.SelectedItem = it;
                if (keepMode != null && (string)it.Val == keepMode) _tourneeCombo.SelectedItem = it;
            }
            if (_tourCombo.SelectedItem == null && _tourCombo.Items.Count > 0) _tourCombo.SelectedIndex = 0;
            if (_tourneeCombo.SelectedItem == null && _tourneeCombo.Items.Count > 0) _tourneeCombo.SelectedIndex = 0;
        }

        private void RefreshTourInfo()
        {
            CbItem it = _tourCombo.SelectedItem as CbItem;
            if (it == null) { _tourInfo.Text = "Aucune tournée enregistrée."; return; }
            List<BonLivraison> bons = Store.BonsForTournee((string)it.Val, _tourDate.Value.Date);
            int travaux = 0;
            foreach (BonLivraison b in bons) travaux += b.Lignes.Count;
            _tourInfo.Text = bons.Count + " bon(s) à livrer — " + travaux + " travail(s).";
        }

        private void PrintRoute()
        {
            CbItem it = _tourCombo.SelectedItem as CbItem;
            if (it == null) { Ui.Error(this, "Sélectionnez une tournée."); return; }
            Tournee tr = Store.Data.Tournees.FirstOrDefault(x => x.Id == (string)it.Val);
            if (tr == null) return;
            List<BonLivraison> bons = Store.BonsForTournee(tr.Id, _tourDate.Value.Date);
            if (bons.Count == 0) { Ui.Error(this, "Aucun bon à livrer pour cette tournée à cette date."); return; }
            try
            {
                PdfCanvas c = new PdfCanvas(210, 297, "Feuille de route", Store.Data.Settings.RaisonSociale);
                DeliveryDocs.RouteSheet(tr, _tourDate.Value.Date, bons, c);
                SaveBytes("feuille-route-" + SafeName(tr.Nom) + "-" + _tourDate.Value.ToString("yyyy-MM-dd") + ".pdf",
                    c.ToBytes(), "Document PDF|*.pdf");
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- scan ----------------

        private void ScanKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            string s = _scan.Text.Trim();
            if (s.Length == 0) return;
            Travail t = Store.GetTravailByNumero(s);
            if (t != null)
            {
                _scan.Text = "";
                if (OpenWork != null) OpenWork(t);
                return;
            }
            BonLivraison bl = Store.Data.Bons.FirstOrDefault(b => b.Numero == s);
            if (bl != null)
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    if (row.Tag == bl) { row.Selected = true; break; }
                }
                Ui.Notify("Bon " + bl.Numero + " sélectionné.");
                _scan.Text = "";
                return;
            }
            Ui.Error(this, "Numéro inconnu : " + s);
        }

        // ---------------- impression du BL ----------------

        private void PrintBon()
        {
            if (_sel == null) { Ui.Error(this, "Aucun bon sélectionné."); return; }
            try
            {
                PdfCanvas c = new PdfCanvas(210, 297, "BL " + _sel.Numero, Store.Data.Settings.RaisonSociale);
                DeliveryDocs.BonLivraison(_sel, c);
                SaveBytes("BL-" + _sel.Numero + ".pdf", c.ToBytes(), "Document PDF|*.pdf");
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- aides locales ----------------

        private static void SelectComboByVal(ComboBox combo, string val)
        {
            foreach (object o in combo.Items)
            {
                CbItem it = o as CbItem;
                if (it != null && (string)it.Val == val) { combo.SelectedItem = it; return; }
            }
        }

        private static DataGridView NewGrid()
        {
            DataGridView g = new DataGridView();
            UiGrid.Setup(g);
            return g;
        }

        private static string Eur(long cents)
        {
            return (cents / 100m).ToString("0.00", CultureInfo.GetCultureInfo("fr-FR")) + " €";
        }

        private static string FmtDate(string iso)
        {
            DateTime d;
            if (DateTime.TryParse(iso, out d)) return d.ToString("dd/MM/yyyy");
            return iso ?? "";
        }

        private static string ModeLabel(string mode)
        {
            if (mode == "tournee") return "Tournée";
            if (mode == "transporteur") return "Transporteur";
            if (mode == "remise") return "Remise";
            return mode;
        }

        private static string SafeName(string s)
        {
            StringBuilder sb = new StringBuilder();
            char[] bad = Path.GetInvalidFileNameChars();
            foreach (char c in (s ?? ""))
            {
                bool ok = true;
                foreach (char b in bad) if (c == b) { ok = false; break; }
                if (ok) sb.Append(c); else sb.Append('-');
            }
            return sb.ToString();
        }

        private void SaveBytes(string fileName, byte[] data, string filter)
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.FileName = fileName;
                d.Filter = filter;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllBytes(d.FileName, data);
                try { Shell.Open(d.FileName); }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            }
        }

        // Saisie d'un texte court (motif de forçage).
        private static string AskText(IWin32Window owner, string title, string label, string initial)
        {
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(440, 176);
            f.Font = Theme.BodyFont;
            f.BackColor = Theme.Bg;

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(12, 10, 12, 6);
            body.BackColor = Theme.Bg;
            TextBox input = Ui.Input();
            input.Text = initial ?? "";
            Ui.Form(body, Ui.Field(label, input));

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Bottom;
            btns.Height = 50;
            btns.Padding = new Padding(10, 8, 10, 8);
            btns.FlowDirection = FlowDirection.RightToLeft;
            btns.BackColor = Theme.Bg;
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider");
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            btns.Controls.Add(ok);
            btns.Controls.Add(cancel);
            Ui.Stack(f, body, null, new Control[] { btns });
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            if (f.ShowDialog(owner) == DialogResult.OK) return input.Text;
            return null;
        }

        // élément de liste : un travail prêt, avec libellé lisible
        private class WorkItem
        {
            public Travail Work;
            public WorkItem(Travail t) { Work = t; }
            public override string ToString()
            {
                Patient p = Store.GetPatient(Work.PatientId);
                string pat = p != null ? p.Code : "?";
                List<LigneTravail> lignes = Store.LinesFor(Work.Id);
                string lib = lignes.Count > 0 ? lignes[0].Designation : "";
                string due = Work.DateLivraisonPromise.Length > 0 ? "  (livr. " + FmtDate(Work.DateLivraisonPromise) + ")" : "";
                return Work.Numero + "  —  " + pat + "  —  " + lib + due;
            }
        }

        // élément de combo : texte affiché + valeur
        private class CbItem
        {
            public string Text;
            public object Val;
            public CbItem(string text, object val) { Text = text; Val = val; }
            public override string ToString() { return Text; }
        }
    }
}
