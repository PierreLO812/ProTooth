// Établi — AGPL-3.0
// Facturation (M11) : facture mensuelle par cabinet (brouillon puis émission
// immuable), avoirs liés, règlements imputés et contre-passés, relances,
// exports comptables CSV / FEC / ZIP. Le logiciel n'envoie rien : les PDF
// et fichiers sont enregistrés par l'utilisateur.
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
    public class BillingPage : UserControl
    {
        private DataGridView _grid;
        private DataGridView _overdueGrid;
        private DataGridView _regGrid;
        private EmptyStatePanel _empty;
        private Label _tvaLabel;
        private Label _dueLabel;
        private ComboBox _clientCombo;
        private DateTimePicker _monthPick;
        private FlatButton _draftBtn;
        private FlatButton _issueBtn;
        private FlatButton _creditBtn;
        private FlatButton _payBtn;
        private FlatButton _docsBtn;
        private FlatButton _exportBtn;
        private FlatButton _reverseBtn;
        private ContextMenuStrip _docsMenu;
        private ContextMenuStrip _exportMenu;

        private static readonly string[] PayModes = new string[] { "cheque", "virement", "cb", "especes", "autre" };
        private static readonly string[] PayModeLabels = new string[] { "Chèque", "Virement", "CB", "Espèces", "Autre" };

        public BillingPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Font = Theme.BodyFont;

            // ================= barre d'outils (1 seule ligne, sans débordement) =================
            FlowLayoutPanel toolbar = new FlowLayoutPanel();
            toolbar.FlowDirection = FlowDirection.LeftToRight;
            toolbar.WrapContents = false;
            toolbar.AutoSize = true;
            toolbar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            toolbar.BackColor = Theme.Bg;
            toolbar.Padding = new Padding(12, 8, 12, 6);

            Label lClient = MutedWithMargin("Cabinet :");
            _clientCombo = Ui.Combo();
            _clientCombo.Width = 140;
            _clientCombo.Margin = new Padding(0, 2, 6, 2);

            Label lMonth = MutedWithMargin("Mois :");
            _monthPick = Ui.DatePick();
            _monthPick.Name = "bill.month";
            _monthPick.Format = DateTimePickerFormat.Custom;
            _monthPick.CustomFormat = "MM/yyyy";
            _monthPick.Width = 96;
            _monthPick.Margin = new Padding(0, 2, 8, 2);
            _monthPick.Value = Clock.Now().Date;

            _draftBtn = FlatButton.PrimaryBtn("Brouillon du mois");
            _draftBtn.Name = "bill.draft";
            _draftBtn.Padding = new Padding(8, 0, 8, 0);
            _draftBtn.Click += delegate { DraftMonth(); };

            _issueBtn = FlatButton.SecondaryBtn("Émettre");
            _issueBtn.Name = "bill.issue";
            _issueBtn.Padding = new Padding(8, 0, 8, 0);
            _issueBtn.Click += delegate { IssueSelected(); };

            _creditBtn = FlatButton.SecondaryBtn("Avoir…");
            _creditBtn.Name = "bill.credit";
            _creditBtn.Padding = new Padding(8, 0, 8, 0);
            _creditBtn.Click += delegate { CreditNote(); };

            _payBtn = FlatButton.SecondaryBtn("Règlement…");
            _payBtn.Name = "bill.pay";
            _payBtn.Padding = new Padding(8, 0, 8, 0);
            _payBtn.Click += delegate { ShowPaymentDialog(); };

            _docsMenu = new ContextMenuStrip();
            _docsMenu.Items.Add("Imprimer la facture PDF", null, delegate { PrintInvoice(); });
            _docsMenu.Items.Add("Courrier de relance PDF", null, delegate { PrintReminder(); });
            _docsBtn = FlatButton.GhostBtn("Documents ▾");
            _docsBtn.Padding = new Padding(8, 0, 8, 0);
            _docsBtn.Click += delegate
            {
                _docsMenu.Show(_docsBtn, new Point(0, _docsBtn.Height));
            };

            _exportMenu = new ContextMenuStrip();
            _exportMenu.Items.Add("Ventes CSV (période…)", null, delegate { ExportSales(); });
            _exportMenu.Items.Add("Export FEC (période…)", null, delegate { ExportFec(); });
            _exportMenu.Items.Add("ZIP des factures du mois", null, delegate { ExportZip(); });
            _exportBtn = FlatButton.GhostBtn("Exports ▾");
            _exportBtn.Padding = new Padding(8, 0, 8, 0);
            _exportBtn.Click += delegate
            {
                _exportMenu.Show(_exportBtn, new Point(0, _exportBtn.Height));
            };

            toolbar.Controls.Add(lClient);
            toolbar.Controls.Add(_clientCombo);
            toolbar.Controls.Add(lMonth);
            toolbar.Controls.Add(_monthPick);
            toolbar.Controls.Add(_draftBtn);
            toolbar.Controls.Add(_issueBtn);
            toolbar.Controls.Add(_creditBtn);
            toolbar.Controls.Add(_payBtn);
            toolbar.Controls.Add(_docsBtn);
            toolbar.Controls.Add(_exportBtn);

            // ================= zone principale + colonne droite =================
            TableLayoutPanel cols = new TableLayoutPanel();
            cols.Dock = DockStyle.Fill;
            cols.ColumnCount = 2;
            cols.RowCount = 1;
            cols.Padding = new Padding(12, 4, 12, 12);
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68F));
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            cols.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Panel main = new Panel();
            main.Dock = DockStyle.Fill;
            main.Padding = new Padding(0, 0, 8, 0);
            _grid = NewGrid();
            _grid.Name = "bill.grid";
            _grid.Columns.Add("Numero", "N°");
            _grid.Columns.Add("Type", "Type");
            _grid.Columns.Add("Client", "Cabinet");
            _grid.Columns.Add("Periode", "Période");
            _grid.Columns.Add("Emission", "Émission");
            _grid.Columns.Add("Echeance", "Échéance");
            _grid.Columns.Add("Ht", "Total HT");
            _grid.Columns.Add("Tva", "TVA");
            _grid.Columns.Add("Ttc", "Total TTC");
            _grid.Columns.Add("Paye", "Payé");
            _grid.Columns.Add("Statut", "Statut");
            _grid.Columns["Numero"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _grid.Columns["Numero"].MinimumWidth = 110;
            _grid.Columns["Type"].MinimumWidth = 60;
            _grid.Columns["Client"].FillWeight = 140;
            _grid.Columns["Periode"].MinimumWidth = 72;
            _grid.Columns["Statut"].MinimumWidth = 84;
            _grid.SelectionChanged += delegate { UpdateTvaLabel(); UpdateSelectionButtons(); };

            _empty = new EmptyStatePanel(
                "Aucune facture",
                "Générez le brouillon mensuel pour un cabinet pour commencer.",
                "Brouillon du mois",
                delegate { DraftMonth(); });
            _empty.Name = "bill.empty";

            Panel gridHost = new Panel();
            gridHost.Dock = DockStyle.Fill;
            gridHost.BackColor = Theme.Bg;
            _grid.Dock = DockStyle.Fill;
            gridHost.Controls.Add(_grid);
            gridHost.Controls.Add(_empty);

            _tvaLabel = Ui.Muted("");
            _tvaLabel.Padding = new Padding(0, 6, 0, 0);
            Ui.Stack(main, gridHost, null, new Control[] { _tvaLabel });
            cols.Controls.Add(main, 0, 0);

            TableLayoutPanel rightRows = new TableLayoutPanel();
            rightRows.Dock = DockStyle.Fill;
            rightRows.ColumnCount = 1;
            rightRows.RowCount = 2;
            rightRows.Padding = new Padding(6, 0, 0, 0);
            rightRows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            rightRows.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            rightRows.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));

            // ---- factures en retard ----
            Panel cardOver = Ui.Card();
            cardOver.Dock = DockStyle.Fill;
            cardOver.Padding = new Padding(10, 8, 10, 8);
            Label overTitle = Ui.Caption("Factures en retard (relances)", true, 9.5f);
            overTitle.Padding = new Padding(0, 0, 0, 6);
            _overdueGrid = NewGrid();
            _overdueGrid.Columns.Add("Numero", "N°");
            _overdueGrid.Columns.Add("Client", "Cabinet");
            _overdueGrid.Columns.Add("Echeance", "Échéance");
            _overdueGrid.Columns.Add("Reste", "Reste dû");
            _overdueGrid.Columns["Numero"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _overdueGrid.Columns["Numero"].MinimumWidth = 105;
            _dueLabel = Ui.Muted("");
            _dueLabel.Padding = new Padding(0, 6, 0, 0);
            Ui.Stack(cardOver, _overdueGrid, new Control[] { overTitle }, new Control[] { _dueLabel });
            rightRows.Controls.Add(cardOver, 0, 0);

            // ---- règlements récents ----
            Panel cardReg = Ui.Card();
            cardReg.Dock = DockStyle.Fill;
            cardReg.Padding = new Padding(10, 8, 10, 8);
            Label regTitle = Ui.Caption("Derniers règlements", true, 9.5f);
            regTitle.Padding = new Padding(0, 0, 0, 6);
            _regGrid = NewGrid();
            _regGrid.Columns.Add("Numero", "N°");
            _regGrid.Columns.Add("Date", "Date");
            _regGrid.Columns.Add("Montant", "Montant");
            _regGrid.Columns.Add("Mode", "Mode");
            _regGrid.Columns.Add("Etat", "État");
            _regGrid.SelectionChanged += delegate { UpdateSelectionButtons(); };
            FlowLayoutPanel regBtns = Ui.Toolbar();
            regBtns.BackColor = Theme.Panel;
            regBtns.Padding = new Padding(0, 6, 0, 0);
            _reverseBtn = FlatButton.SecondaryBtn("Contre-passer le règlement");
            _reverseBtn.Click += delegate { ReverseSelectedReglement(); };
            regBtns.Controls.Add(_reverseBtn);
            Ui.Stack(cardReg, _regGrid, new Control[] { regTitle }, new Control[] { regBtns });
            rightRows.Controls.Add(cardReg, 0, 1);
            cols.Controls.Add(rightRows, 1, 0);

            Ui.Stack(this, cols, new Control[] { toolbar }, null);

            RefreshData();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_docsMenu != null) { _docsMenu.Dispose(); _docsMenu = null; }
                if (_exportMenu != null) { _exportMenu.Dispose(); _exportMenu = null; }
            }
            base.Dispose(disposing);
        }

        private void UpdateSelectionButtons()
        {
            Facture sel = SelectedInvoice();
            bool inv = Store.Can("billing.invoice");
            bool cred = Store.Can("billing.credit");
            bool pay = Store.Can("billing.pay");
            if (_draftBtn != null) _draftBtn.Enabled = inv;
            if (_issueBtn != null) _issueBtn.Enabled = inv && sel != null && sel.Statut == "brouillon";
            if (_creditBtn != null) _creditBtn.Enabled = cred && sel != null && sel.Statut == "emise" && sel.TypeFacture == "facture";
            if (_payBtn != null) _payBtn.Enabled = pay;
            if (_reverseBtn != null) _reverseBtn.Enabled = pay && _regGrid.SelectedRows.Count > 0;
        }

        // Recharge tout depuis le Store (appelé aussi par la coque).
        public void RefreshData()
        {
            _grid.Rows.Clear();
            foreach (Facture f in Store.Data.Factures
                .OrderByDescending(x => x.DateEmission).ThenByDescending(x => x.Numero))
            {
                long sign = (f.TypeFacture == "avoir") ? -1L : 1L;
                int i = _grid.Rows.Add(f.Numero,
                    f.TypeFacture == "avoir" ? "Avoir" : "Facture",
                    Store.ClientName(f.ClientId), f.Periode,
                    FmtDate(f.DateEmission), FmtDate(f.DateEcheance),
                    Eur(sign * f.TotalHt), Eur(sign * f.TotalTva), Eur(sign * f.TotalTtc),
                    f.TypeFacture == "avoir" ? "—" : Eur(Store.InvoicePaidCents(f)), PayStatusLabel(f));
                _grid.Rows[i].Tag = f;
            }
            bool isEmpty = _grid.Rows.Count == 0;
            _empty.Visible = isEmpty;
            _grid.Visible = !isEmpty;
            if (isEmpty) _empty.BringToFront();

            _overdueGrid.Rows.Clear();
            long totalDue = 0;
            foreach (Facture f in Store.OverdueInvoices())
            {
                long reste = Store.InvoiceBalanceCents(f);
                totalDue += reste;
                int i = _overdueGrid.Rows.Add(f.Numero, Store.ClientName(f.ClientId),
                    FmtDate(f.DateEcheance), Eur(reste));
                _overdueGrid.Rows[i].Tag = f;
            }
            StringBuilder dues = new StringBuilder();
            dues.Append("Total des créances : ").Append(Eur(totalDue));
            List<string> seen = new List<string>();
            foreach (Facture f in Store.OverdueInvoices())
            {
                if (seen.Contains(f.ClientId)) continue;
                seen.Add(f.ClientId);
                long due = Store.ClientOverdue(f.ClientId);
                if (due > 0) dues.Append("  —  ").Append(Store.ClientName(f.ClientId)).Append(" : ").Append(Eur(due));
            }
            _dueLabel.Text = dues.ToString();

            _regGrid.Rows.Clear();
            foreach (Reglement r in Store.Data.Reglements.OrderByDescending(x => x.Date).ThenByDescending(x => x.Numero))
            {
                int i = _regGrid.Rows.Add(r.Numero, FmtDate(r.Date), Eur(r.MontantCents),
                    PayModeLabel(r.Mode), r.Contrepasse ? "contre-passé" : "ok");
                _regGrid.Rows[i].Tag = r;
            }

            FillClientCombo();
            UpdateSelectionButtons();
            UpdateTvaLabel();
        }

        // ---------------- facture mensuelle ----------------

        private void DraftMonth()
        {
            CbItem it = _clientCombo.SelectedItem as CbItem;
            if (it == null) { Ui.Error(this, "Sélectionnez un cabinet."); return; }
            string periode = _monthPick.Value.ToString("yyyy-MM");
            try
            {
                Facture f = Store.DraftMonthlyInvoice((string)it.Val, periode);
                string msg = "Brouillon pour " + Store.ClientName((string)it.Val) + " — " + periode + " :\r\n" +
                    f.Lignes.Count + " ligne(s) — HT " + Eur(f.TotalHt) + " — TVA " + Eur(f.TotalTva) +
                    " — TTC " + Eur(f.TotalTtc) + ".\r\nÉmettre la facture maintenant (elle devient immuable) ?";
                if (Ui.Confirm(this, "Facturation mensuelle", msg))
                {
                    Store.IssueInvoice(f);
                    Ui.Notify("Facture " + f.Numero + " émise — échéance " + FmtDate(f.DateEcheance) + ".");
                }
                else
                {
                    Ui.Notify("Brouillon abandonné (rien n'a été enregistré).");
                }
                RefreshData();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        private void IssueSelected()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.Error(this, "Sélectionnez une facture brouillon."); return; }
            if (f.Statut != "brouillon") { Ui.Error(this, "Cette facture est déjà émise : immuable."); return; }
            try
            {
                Store.IssueInvoice(f);
                Ui.Notify("Facture " + f.Numero + " émise — échéance " + FmtDate(f.DateEcheance) + ".");
                RefreshData();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- avoir ----------------

        private void CreditNote()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.Error(this, "Sélectionnez une facture émise."); return; }
            if (f.Statut != "emise" || f.TypeFacture != "facture")
            {
                Ui.Error(this, "Un avoir se prend uniquement sur une facture émise.");
                return;
            }
            try
            {
                Dictionary<string, string> regimes;
                Dictionary<string, long> remByRate = Store.CreditableHtByRate(f, out regimes);
                long maxHt = 0;
                foreach (long v in remByRate.Values) maxHt += v;
                if (maxHt <= 0)
                {
                    Ui.Error(this, "Cette facture a déjà été entièrement couverte par des avoirs.");
                    return;
                }
                string defMontant = (maxHt / 100m).ToString("0.00", CultureInfo.GetCultureInfo("fr-FR"));
                string montantS = AskText(this, "Avoir sur " + f.Numero,
                    "Montant HT de l'avoir (€ — max " + defMontant + " €) :", defMontant);
                if (montantS == null) return;
                long cents = Store.ParseDecimalCents(montantS);
                if (cents <= 0) { Ui.Error(this, "Montant de l'avoir invalide."); return; }
                string motif = AskText(this, "Avoir sur " + f.Numero, "Motif de l'avoir :", "");
                if (motif == null || motif.Trim().Length < 3)
                {
                    Ui.Error(this, "Motif de l'avoir obligatoire (3 caractères minimum).");
                    return;
                }
                // Repartit le montant HT proportionnellement aux taux de TVA creditables de la facture (M2).
                List<FactureLigne> lignes = new List<FactureLigne>();
                List<KeyValuePair<string, long>> buckets = remByRate.OrderByDescending(x => x.Value).ToList();
                long remaining = cents;
                for (int bi = 0; bi < buckets.Count && remaining > 0; bi++)
                {
                    string rateKey = buckets[bi].Key;
                    long cap = buckets[bi].Value;
                    long part;
                    if (cents >= maxHt) part = cap;
                    else if (bi == buckets.Count - 1) part = Math.Min(cap, remaining);
                    else
                    {
                        decimal share = (decimal)cents * cap / maxHt;
                        part = Math.Min(cap, Math.Min(remaining, (long)Math.Floor(share + 0.5m)));
                    }
                    if (part <= 0) continue;
                    int bp;
                    int.TryParse(rateKey, out bp);
                    string reg;
                    if (!regimes.TryGetValue(rateKey, out reg)) reg = bp > 0 ? "normal" : "exonere_261_4_1";
                    FactureLigne l = new FactureLigne();
                    l.Designation = "Avoir sur facture " + f.Numero;
                    l.Quantite = 1;
                    l.PrixHtCents = part;
                    l.RemiseBp = 0;
                    l.TvaBp = bp;
                    l.RegimeTva = reg;
                    l.MentionTva = Store.RegimeMention(reg, "");
                    l.TravailNumero = f.Numero;
                    lignes.Add(l);
                    remaining -= part;
                }
                if (remaining > 0 && lignes.Count > 0)
                    lignes[0].PrixHtCents += remaining; // laisse Store.CreateCreditNote rejeter proprement si depassement
                Facture av = Store.CreateCreditNote(f.Id, lignes, motif);
                Ui.Notify("Avoir " + av.Numero + " émis sur " + f.Numero + ".");
                RefreshData();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- règlements ----------------

        private void ShowPaymentDialog()
        {
            try
            {
                Form dlg = BuildPaymentDialog();
                if (dlg.ShowDialog(this) == DialogResult.OK) RefreshData();
                dlg.Dispose();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        private Form BuildPaymentDialog()
        {
            Form f = new TvForm();
            f.Text = "Saisir un règlement";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(470, 300);
            f.Font = Theme.BodyFont;
            f.BackColor = Theme.Bg;

            TableLayoutPanel fields = new TableLayoutPanel();
            fields.Dock = DockStyle.Fill;
            fields.ColumnCount = 2;
            fields.RowCount = 3;
            fields.Padding = new Padding(12, 12, 12, 0);
            for (int i = 0; i < 3; i++) fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            ComboBox clientCombo = Ui.Combo();
            foreach (Client c in Store.Data.Clients.Where(x => x.Actif).OrderBy(x => x.Nom))
                clientCombo.Items.Add(new CbItem(c.Nom, c.Id));
            CbItem cur = _clientCombo.SelectedItem as CbItem;
            if (cur != null) clientCombo.SelectedItem = SelectByVal(clientCombo, (string)cur.Val);
            if (clientCombo.SelectedItem == null && clientCombo.Items.Count > 0) clientCombo.SelectedIndex = 0;
            fields.Controls.Add(Ui.Field("Cabinet :", clientCombo), 0, 0);

            TextBox montant = Ui.Input();
            fields.Controls.Add(Ui.Field("Montant reçu (€) :", montant), 1, 0);

            ComboBox modeCombo = Ui.Combo();
            foreach (string m in PayModeLabels) modeCombo.Items.Add(m);
            if (modeCombo.Items.Count > 0) modeCombo.SelectedIndex = 1;
            fields.Controls.Add(Ui.Field("Mode :", modeCombo), 0, 1);

            TextBox reference = Ui.Input();
            fields.Controls.Add(Ui.Field("Référence (facultatif) :", reference), 1, 1);

            CheckBox auto = new CheckBox();
            auto.Text = "Imputer automatiquement sur les factures les plus anciennes";
            auto.Checked = true;
            auto.FlatStyle = FlatStyle.Flat;
            auto.ForeColor = Theme.Text;
            auto.AutoSize = true;
            fields.SetColumnSpan(auto, 2);
            fields.Controls.Add(auto, 0, 2);
            f.Controls.Add(fields);

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Bottom;
            btns.Height = 52;
            btns.Padding = new Padding(10, 8, 10, 8);
            btns.FlowDirection = FlowDirection.RightToLeft;
            btns.BackColor = Theme.Bg;
            f.Controls.Add(btns);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                try
                {
                    CbItem it = clientCombo.SelectedItem as CbItem;
                    if (it == null) { Ui.Error(f, "Sélectionnez un cabinet."); return; }
                    long cents = Store.ParseDecimalCents(montant.Text);
                    if (cents <= 0) { Ui.Error(f, "Montant du règlement invalide."); return; }
                    Reglement r = new Reglement();
                    r.ClientId = (string)it.Val;
                    r.MontantCents = cents;
                    r.Mode = PayModes[Math.Max(0, modeCombo.SelectedIndex)];
                    r.Reference = reference.Text.Trim();
                    r.Date = Clock.Today();
                    if (auto.Checked)
                    {
                        long left = cents;
                        foreach (Facture fa in Store.Data.Factures
                            .Where(x => x.ClientId == r.ClientId && x.Statut == "emise" && x.TypeFacture == "facture")
                            .OrderBy(x => x.DateEmission).ThenBy(x => x.Numero))
                        {
                            if (left <= 0) break;
                            long reste = Store.InvoiceBalanceCents(fa);
                            if (reste <= 0) continue;
                            long imput = Math.Min(reste, left);
                            Imputation im = new Imputation();
                            im.FactureId = fa.Id;
                            im.MontantCents = imput;
                            r.Imputations.Add(im);
                            left -= imput;
                        }
                    }
                    Store.SaveReglement(r);
                    Ui.Notify("Règlement " + r.Numero + " enregistré (" + r.Imputations.Count + " imputation(s)).");
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                }
                catch (Exception ex) { Ui.Error(f, ex.Message); }
            };
            btns.Controls.Add(ok);
            btns.Controls.Add(cancel);
            f.CancelButton = cancel;
            return f;
        }

        private void ReverseSelectedReglement()
        {
            if (_regGrid.SelectedRows.Count == 0) { Ui.Error(this, "Sélectionnez un règlement."); return; }
            Reglement r = _regGrid.SelectedRows[0].Tag as Reglement;
            if (r == null) return;
            if (r.Contrepasse) { Ui.Error(this, "Règlement déjà contre-passé : immuable."); return; }
            try
            {
                string motif = AskText(this, "Contre-passation " + r.Numero,
                    "Motif de la contre-passation (jamais de suppression) :", "");
                if (motif == null || motif.Trim().Length < 3)
                {
                    Ui.Error(this, "Motif obligatoire (3 caractères minimum).");
                    return;
                }
                Store.ReverseReglement(r, motif);
                Ui.Notify("Règlement " + r.Numero + " contre-passé.");
                RefreshData();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- impressions ----------------

        private void PrintInvoice()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.Error(this, "Sélectionnez une facture."); return; }
            if (f.Statut != "emise")
            {
                Ui.Error(this, "Brouillon : émettez la facture avant de l'imprimer.");
                return;
            }
            try
            {
                byte[] pdf = BillingDocs.InvoicePdf(f);
                SaveBytes(f.Numero + ".pdf", pdf, "Document PDF|*.pdf");
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        private void PrintReminder()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.Error(this, "Sélectionnez une facture émise impayée."); return; }
            if (f.Statut != "emise" || f.TypeFacture == "avoir" || Store.InvoiceBalanceCents(f) <= 0)
            {
                Ui.Error(this, "La relance concerne une facture émise non payée.");
                return;
            }
            try
            {
                byte[] pdf = BillingDocs.ReminderPdf(f);
                SaveBytes("relance-" + f.Numero + ".pdf", pdf, "Document PDF|*.pdf");
                Ui.Notify("Courrier de relance enregistré : à envoyer par vos soins.");
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- exports comptables ----------------

        private static bool AskDateRange(IWin32Window owner, string title, out DateTime from, out DateTime to)
        {
            from = new DateTime(Clock.Now().Year, 1, 1);
            to = Clock.Now().Date;
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(380, 210);
            f.Font = Theme.BodyFont;
            f.BackColor = Theme.Bg;

            DateTimePicker dpFrom = Ui.DatePick();
            dpFrom.Value = from;
            DateTimePicker dpTo = Ui.DatePick();
            dpTo.Value = to;

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(12, 10, 12, 6);
            body.BackColor = Theme.Bg;
            Ui.Form(body, Ui.Field("Du :", dpFrom), Ui.Field("Au :", dpTo));

            FlowLayoutPanel btns = Ui.ButtonsRow();
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Exporter");
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            btns.Controls.Add(ok);
            btns.Controls.Add(cancel);
            Ui.Stack(f, body, null, new Control[] { btns });
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            if (f.ShowDialog(owner) == DialogResult.OK)
            {
                from = dpFrom.Value.Date;
                to = dpTo.Value.Date;
                return true;
            }
            return false;
        }

        private void ExportSales()
        {
            try
            {
                DateTime from, to;
                if (!AskDateRange(this, "Exporter les ventes CSV", out from, out to)) return;
                string csv = Store.ExportSalesCsv(from, to);
                string name = "ventes-" + from.ToString("yyyy-MM-dd") + "-" + to.ToString("yyyy-MM-dd") + ".csv";
                SaveText(name, csv, "Fichier CSV|*.csv");
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        private void ExportFec()
        {
            try
            {
                DateTime from, to;
                if (!AskDateRange(this, "Export comptable FEC", out from, out to)) return;
                string fec = Store.ExportFec(from, to);
                string name = "FEC-" + from.ToString("yyyyMMdd") + "-" + to.ToString("yyyyMMdd") + ".txt";
                if (SaveText(name, fec, "Fichier FEC|*.txt"))
                {
                    Ui.Notify("FEC généré à partir des factures du logiciel : à contrôler avec votre comptable.");
                }
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        private void ExportZip()
        {
            try
            {
                string periode = _monthPick.Value.ToString("yyyy-MM");
                byte[] zip = Store.ExportInvoicesZip(periode);
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.FileName = "factures-" + periode + ".zip";
                    d.Filter = "Archive ZIP|*.zip";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    File.WriteAllBytes(d.FileName, zip);
                    Ui.Notify("Archive " + d.FileName + " enregistrée (PDF + CSV de la période).");
                }
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        // ---------------- aides ----------------

        private Facture SelectedInvoice()
        {
            if (_grid.SelectedRows.Count == 0) return null;
            return _grid.SelectedRows[0].Tag as Facture;
        }

        private void UpdateTvaLabel()
        {
            Facture f = SelectedInvoice();
            if (f == null) { _tvaLabel.Text = ""; return; }
            StringBuilder sb = new StringBuilder();
            sb.Append(f.Numero).Append(" — ").Append(Store.ClientName(f.ClientId)).Append(" — ");
            foreach (KeyValuePair<string, long> kv in f.TotauxParTaux.OrderBy(x => x.Key))
            {
                int bp;
                string label = int.TryParse(kv.Key, out bp) ? Store.TvaLabel(bp) : kv.Key;
                sb.Append("base ").Append(label).Append(" : ").Append(Eur(kv.Value)).Append("  ;  ");
            }
            sb.Append("statut : ").Append(PayStatusLabel(f));
            _tvaLabel.Text = sb.ToString();
        }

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

        private static CbItem SelectByVal(ComboBox combo, string val)
        {
            foreach (object o in combo.Items)
            {
                CbItem it = o as CbItem;
                if (it != null && (string)it.Val == val) return it;
            }
            return null;
        }

        private static string PayStatusLabel(Facture f)
        {
            if (f.TypeFacture == "avoir") return "avoir";
            return Store.InvoicePayStatus(f);
        }

        private static string PayModeLabel(string mode)
        {
            int i = Array.IndexOf(PayModes, mode);
            return i >= 0 ? PayModeLabels[i] : mode;
        }

        private static Label MutedWithMargin(string text)
        {
            Label l = Ui.Muted(text);
            l.Margin = new Padding(0, 7, 4, 4);
            return l;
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

        private bool SaveText(string fileName, string text, string filter)
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.FileName = fileName;
                d.Filter = filter;
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                File.WriteAllText(d.FileName, text, new UTF8Encoding(true));
                try { Shell.Open(d.FileName); }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
                return true;
            }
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

        // Saisie d'un texte court (montant, motif).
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
