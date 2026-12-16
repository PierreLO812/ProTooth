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
        private Label _tvaLabel;
        private Label _dueLabel;
        private ComboBox _clientCombo;
        private DateTimePicker _monthPick;
        private DateTimePicker _fromPick;
        private DateTimePicker _toPick;
        private FlatButton _draftBtn;
        private FlatButton _issueBtn;
        private FlatButton _creditBtn;
        private FlatButton _payBtn;
        private FlatButton _printBtn;
        private FlatButton _remindBtn;
        private FlatButton _csvBtn;
        private FlatButton _fecBtn;
        private FlatButton _zipBtn;
        private FlatButton _reverseBtn;

        private static readonly string[] PayModes = new string[] { "cheque", "virement", "cb", "especes", "autre" };
        private static readonly string[] PayModeLabels = new string[] { "Chèque", "Virement", "CB", "Espèces", "Autre" };

        public BillingPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);

            // ================= zone principale (factures) =================
            Panel main = new Panel();
            main.Dock = DockStyle.Fill;
            main.Padding = new Padding(12, 8, 0, 12);
            _grid = NewGrid();
            _grid.Dock = DockStyle.Fill;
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
            _grid.SelectionChanged += delegate { UpdateTvaLabel(); };
            main.Controls.Add(_grid);
            _tvaLabel = Ui.Muted("");
            _tvaLabel.Dock = DockStyle.Bottom;
            _tvaLabel.Height = 26;
            _tvaLabel.Padding = new Padding(0, 6, 0, 0);
            main.Controls.Add(_tvaLabel);
            Controls.Add(main);

            // ================= colonne droite =================
            Panel right = new Panel();
            right.Dock = DockStyle.Right;
            right.Width = 372;
            right.Padding = new Padding(10, 8, 12, 12);
            TableLayoutPanel rightRows = new TableLayoutPanel();
            rightRows.Dock = DockStyle.Fill;
            rightRows.ColumnCount = 1;
            rightRows.RowCount = 2;
            rightRows.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
            rightRows.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
            right.Controls.Add(rightRows);

            // ---- factures en retard ----
            Panel cardOver = Ui.Card();
            cardOver.Dock = DockStyle.Fill;
            cardOver.Padding = new Padding(12, 10, 12, 10);
            _overdueGrid = NewGrid();
            _overdueGrid.Dock = DockStyle.Fill;
            _overdueGrid.Columns.Add("Numero", "N°");
            _overdueGrid.Columns.Add("Client", "Cabinet");
            _overdueGrid.Columns.Add("Echeance", "Échéance");
            _overdueGrid.Columns.Add("Reste", "Reste dû");
            cardOver.Controls.Add(_overdueGrid);
            _dueLabel = Ui.Muted("");
            _dueLabel.Dock = DockStyle.Bottom;
            _dueLabel.Height = 34;
            _dueLabel.Padding = new Padding(0, 6, 0, 0);
            cardOver.Controls.Add(_dueLabel);
            AddTitle(cardOver, "Factures en retard (relances)");
            rightRows.Controls.Add(cardOver, 0, 0);

            // ---- règlements récents ----
            Panel cardReg = Ui.Card();
            cardReg.Dock = DockStyle.Fill;
            cardReg.Padding = new Padding(12, 10, 12, 10);
            _regGrid = NewGrid();
            _regGrid.Dock = DockStyle.Fill;
            _regGrid.Columns.Add("Numero", "N°");
            _regGrid.Columns.Add("Date", "Date");
            _regGrid.Columns.Add("Montant", "Montant");
            _regGrid.Columns.Add("Mode", "Mode");
            _regGrid.Columns.Add("Etat", "État");
            cardReg.Controls.Add(_regGrid);
            FlowLayoutPanel regBtns = new FlowLayoutPanel();
            regBtns.Dock = DockStyle.Bottom;
            regBtns.Height = 42;
            regBtns.Padding = new Padding(0, 8, 0, 0);
            _reverseBtn = FlatButton.SecondaryBtn("Contre-passer le règlement");
            _reverseBtn.Click += delegate { ReverseSelectedReglement(); };
            regBtns.Controls.Add(_reverseBtn);
            cardReg.Controls.Add(regBtns);
            AddTitle(cardReg, "Derniers règlements");
            rightRows.Controls.Add(cardReg, 0, 1);
            Controls.Add(right);

            // ================= barre d'outils (haut) =================
            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 88;
            toolbar.Padding = new Padding(12, 8, 12, 2);
            FlowLayoutPanel row2 = new FlowLayoutPanel();
            row2.Dock = DockStyle.Top;
            row2.Height = 40;
            row2.WrapContents = false;
            Label lFrom = MutedWithMargin("Du ");
            _fromPick = Ui.DatePick();
            _fromPick.Width = 104;
            _fromPick.Value = new DateTime(Clock.Now().Year, 1, 1);
            Label lTo = MutedWithMargin("au ");
            _toPick = Ui.DatePick();
            _toPick.Width = 104;
            _toPick.Value = Clock.Now().Date;
            _csvBtn = FlatButton.GhostBtn("Ventes CSV");
            _csvBtn.Click += delegate { ExportSales(); };
            _fecBtn = FlatButton.GhostBtn("FEC");
            _fecBtn.Click += delegate { ExportFec(); };
            _zipBtn = FlatButton.GhostBtn("ZIP des factures du mois");
            _zipBtn.Click += delegate { ExportZip(); };
            row2.Controls.Add(lFrom);
            row2.Controls.Add(_fromPick);
            row2.Controls.Add(lTo);
            row2.Controls.Add(_toPick);
            row2.Controls.Add(_csvBtn);
            row2.Controls.Add(_fecBtn);
            row2.Controls.Add(_zipBtn);
            toolbar.Controls.Add(row2);
            FlowLayoutPanel row1 = new FlowLayoutPanel();
            row1.Dock = DockStyle.Top;
            row1.Height = 40;
            row1.WrapContents = false;
            Label lClient = MutedWithMargin("Cabinet : ");
            _clientCombo = Ui.Combo();
            _clientCombo.Width = 230;
            Label lMonth = MutedWithMargin("Mois facturé : ");
            _monthPick = Ui.DatePick();
            _monthPick.Width = 104;
            _monthPick.Value = Clock.Now().Date;
            _draftBtn = FlatButton.PrimaryBtn("Brouillon du mois");
            _draftBtn.Click += delegate { DraftMonth(); };
            _issueBtn = FlatButton.SecondaryBtn("Émettre la sélection");
            _issueBtn.Click += delegate { IssueSelected(); };
            _creditBtn = FlatButton.SecondaryBtn("Avoir…");
            _creditBtn.Click += delegate { CreditNote(); };
            _payBtn = FlatButton.SecondaryBtn("Règlement…");
            _payBtn.Click += delegate { ShowPaymentDialog(); };
            _printBtn = FlatButton.GhostBtn("Imprimer");
            _printBtn.Click += delegate { PrintInvoice(); };
            _remindBtn = FlatButton.GhostBtn("Relance PDF");
            _remindBtn.Click += delegate { PrintReminder(); };
            row1.Controls.Add(lClient);
            row1.Controls.Add(_clientCombo);
            row1.Controls.Add(lMonth);
            row1.Controls.Add(_monthPick);
            row1.Controls.Add(_draftBtn);
            row1.Controls.Add(_issueBtn);
            row1.Controls.Add(_creditBtn);
            row1.Controls.Add(_payBtn);
            row1.Controls.Add(_printBtn);
            row1.Controls.Add(_remindBtn);
            toolbar.Controls.Add(row1);
            Controls.Add(toolbar);

            RefreshData();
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
            bool inv = Store.Can("billing.invoice");
            _draftBtn.Enabled = inv;
            _issueBtn.Enabled = inv;
            _creditBtn.Enabled = Store.Can("billing.credit");
            bool pay = Store.Can("billing.pay");
            _payBtn.Enabled = pay;
            _reverseBtn.Enabled = pay;
            UpdateTvaLabel();
        }

        // ---------------- facture mensuelle ----------------

        private void DraftMonth()
        {
            CbItem it = _clientCombo.SelectedItem as CbItem;
            if (it == null) { Ui.NotifyError("Sélectionnez un cabinet."); return; }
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
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void IssueSelected()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.NotifyError("Sélectionnez une facture brouillon."); return; }
            if (f.Statut != "brouillon") { Ui.NotifyError("Cette facture est déjà émise : immuable."); return; }
            try
            {
                Store.IssueInvoice(f);
                Ui.Notify("Facture " + f.Numero + " émise — échéance " + FmtDate(f.DateEcheance) + ".");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // ---------------- avoir ----------------

        private void CreditNote()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.NotifyError("Sélectionnez une facture émise."); return; }
            if (f.Statut != "emise" || f.TypeFacture != "facture")
            {
                Ui.NotifyError("Un avoir se prend uniquement sur une facture émise.");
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
                    Ui.NotifyError("Cette facture a déjà été entièrement couverte par des avoirs.");
                    return;
                }
                string defMontant = (maxHt / 100m).ToString("0.00", CultureInfo.GetCultureInfo("fr-FR"));
                string montantS = AskText(this, "Avoir sur " + f.Numero,
                    "Montant HT de l'avoir (€ — max " + defMontant + " €) :", defMontant);
                if (montantS == null) return;
                long cents = Store.ParseDecimalCents(montantS);
                if (cents <= 0) { Ui.NotifyError("Montant de l'avoir invalide."); return; }
                string motif = AskText(this, "Avoir sur " + f.Numero, "Motif de l'avoir :", "");
                if (motif == null || motif.Trim().Length < 3)
                {
                    Ui.NotifyError("Motif de l'avoir obligatoire (3 caractères minimum).");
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
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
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
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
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
            f.Font = new Font("Segoe UI", 9.5f);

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
            auto.AutoSize = true;
            fields.SetColumnSpan(auto, 2);
            fields.Controls.Add(auto, 0, 2);
            f.Controls.Add(fields);

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Bottom;
            btns.Height = 52;
            btns.Padding = new Padding(10, 8, 10, 8);
            btns.FlowDirection = FlowDirection.RightToLeft;
            f.Controls.Add(btns);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                try
                {
                    CbItem it = clientCombo.SelectedItem as CbItem;
                    if (it == null) { Ui.NotifyError("Sélectionnez un cabinet."); return; }
                    long cents = Store.ParseDecimalCents(montant.Text);
                    if (cents <= 0) { Ui.NotifyError("Montant du règlement invalide."); return; }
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
                catch (Exception ex) { Ui.NotifyError(ex.Message); }
            };
            btns.Controls.Add(ok);
            btns.Controls.Add(cancel);
            f.CancelButton = cancel;
            return f;
        }

        private void ReverseSelectedReglement()
        {
            if (_regGrid.SelectedRows.Count == 0) { Ui.NotifyError("Sélectionnez un règlement."); return; }
            Reglement r = _regGrid.SelectedRows[0].Tag as Reglement;
            if (r == null) return;
            if (r.Contrepasse) { Ui.NotifyError("Règlement déjà contre-passé : immuable."); return; }
            try
            {
                string motif = AskText(this, "Contre-passation " + r.Numero,
                    "Motif de la contre-passation (jamais de suppression) :", "");
                if (motif == null || motif.Trim().Length < 3)
                {
                    Ui.NotifyError("Motif obligatoire (3 caractères minimum).");
                    return;
                }
                Store.ReverseReglement(r, motif);
                Ui.Notify("Règlement " + r.Numero + " contre-passé.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // ---------------- impressions ----------------

        private void PrintInvoice()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.NotifyError("Sélectionnez une facture."); return; }
            if (f.Statut != "emise")
            {
                Ui.NotifyError("Brouillon : émettez la facture avant de l'imprimer.");
                return;
            }
            try
            {
                byte[] pdf = BillingDocs.InvoicePdf(f);
                SaveBytes(f.Numero + ".pdf", pdf, "Document PDF|*.pdf");
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void PrintReminder()
        {
            Facture f = SelectedInvoice();
            if (f == null) { Ui.NotifyError("Sélectionnez une facture émise impayée."); return; }
            if (f.Statut != "emise" || f.TypeFacture == "avoir" || Store.InvoiceBalanceCents(f) <= 0)
            {
                Ui.NotifyError("La relance concerne une facture émise non payée.");
                return;
            }
            try
            {
                byte[] pdf = BillingDocs.ReminderPdf(f);
                SaveBytes("relance-" + f.Numero + ".pdf", pdf, "Document PDF|*.pdf");
                Ui.Notify("Courrier de relance enregistré : à envoyer par vos soins.");
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // ---------------- exports comptables ----------------

        private void ExportSales()
        {
            try
            {
                string csv = Store.ExportSalesCsv(_fromPick.Value.Date, _toPick.Value.Date);
                string name = "ventes-" + _fromPick.Value.ToString("yyyy-MM-dd") + "-" +
                    _toPick.Value.ToString("yyyy-MM-dd") + ".csv";
                SaveText(name, csv, "Fichier CSV|*.csv");
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void ExportFec()
        {
            try
            {
                string fec = Store.ExportFec(_fromPick.Value.Date, _toPick.Value.Date);
                string name = "FEC-" + _fromPick.Value.ToString("yyyyMMdd") + "-" +
                    _toPick.Value.ToString("yyyyMMdd") + ".txt";
                if (SaveText(name, fec, "Fichier FEC|*.txt"))
                {
                    Ui.Notify("FEC généré à partir des factures du logiciel : à contrôler avec votre comptable.");
                }
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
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
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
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
            l.AutoSize = false;
            l.Height = 28;
            l.Padding = new Padding(0, 5, 6, 0);
            return l;
        }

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
                catch (Exception ex) { Ui.NotifyError(ex.Message); }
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
                catch (Exception ex) { Ui.NotifyError(ex.Message); }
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
            f.ClientSize = new Size(430, 168);
            f.Font = new Font("Segoe UI", 9.5f);
            TextBox input = Ui.Input();
            input.Dock = DockStyle.Top;
            input.Text = initial ?? "";
            f.Controls.Add(input);
            Label lbl = Ui.Muted(label);
            lbl.Dock = DockStyle.Top;
            lbl.Padding = new Padding(4, 8, 4, 4);
            f.Controls.Add(lbl);
            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Bottom;
            btns.Height = 52;
            btns.Padding = new Padding(10, 8, 10, 8);
            btns.FlowDirection = FlowDirection.RightToLeft;
            f.Controls.Add(btns);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider");
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            btns.Controls.Add(ok);
            btns.Controls.Add(cancel);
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
