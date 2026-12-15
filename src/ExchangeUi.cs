// Établi — AGPL-3.0
// Échange signé avec les cabinets (M14) : identité RSA-2048 (.dentkey),
// export du paquet de conformité et des statuts (.dentpack, scellé si la
// clé du cabinet est connue), import avec confiance TOFU (empreinte
// comparée à voix haute), journal des échanges. Aucun compte, aucun
// serveur : le fichier voyage par e-mail, clé USB ou dossier partagé.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Etabli
{
    public class ExchangePage : UserControl
    {
        public event Action<Travail> OpenWork;

        private Label _idInfo;
        private Label _idFp;
        private FlatButton _genBtn;
        private FlatButton _exportKeyBtn;
        private FlatButton _regenBtn;
        private DataGridView _histGrid;
        private TextBox _workNum;
        private Label _workInfo;
        private ComboBox _clientCombo;
        private FlatButton _conformBtn;
        private FlatButton _statusBtn;
        private FlatButton _keyBtn;
        private FlatButton _importBtn;
        private Travail _work;

        private static readonly string[] StatusLabels = new string[]
        {
            "reçu", "en production", "au contrôle", "prêt", "livré"
        };

        public ExchangePage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);

            // ================= deux colonnes =================
            TableLayoutPanel cols = new TableLayoutPanel();
            cols.Dock = DockStyle.Fill;
            cols.ColumnCount = 2;
            cols.RowCount = 1;
            cols.Padding = new Padding(12, 12, 12, 12);
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            cols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            Controls.Add(cols);

            // ---- colonne gauche : identité + journal ----
            TableLayoutPanel left = new TableLayoutPanel();
            left.Dock = DockStyle.Fill;
            left.ColumnCount = 1;
            left.RowCount = 2;
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 168F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.Padding = new Padding(0, 0, 8, 0);
            cols.Controls.Add(left, 0, 0);

            // ---- carte identité ----
            Panel cardId = Ui.Card();
            cardId.Dock = DockStyle.Fill;
            cardId.Padding = new Padding(12, 10, 12, 10);
            _idFp = Ui.Caption("", true, 9.5f);
            _idFp.Dock = DockStyle.Top;
            _idFp.AutoSize = false;
            _idFp.Height = 42;
            _idFp.ForeColor = Theme.PrimaryDark;
            cardId.Controls.Add(_idFp);
            _idInfo = Ui.Muted("");
            _idInfo.Dock = DockStyle.Top;
            _idInfo.AutoSize = false;
            _idInfo.Height = 42;
            cardId.Controls.Add(_idInfo);
            FlowLayoutPanel idBtns = new FlowLayoutPanel();
            idBtns.Dock = DockStyle.Bottom;
            idBtns.Height = 42;
            idBtns.Padding = new Padding(0, 8, 0, 0);
            _genBtn = FlatButton.PrimaryBtn("Générer l'identité");
            _genBtn.Click += delegate { GenerateIdentity(); };
            _exportKeyBtn = FlatButton.SecondaryBtn("Exporter la clé (.dentkey)");
            _exportKeyBtn.Click += delegate { ExportDentkey(); };
            _regenBtn = FlatButton.DangerBtn("Régénérer");
            _regenBtn.Click += delegate { RegenerateIdentity(); };
            idBtns.Controls.Add(_genBtn);
            idBtns.Controls.Add(_exportKeyBtn);
            idBtns.Controls.Add(_regenBtn);
            cardId.Controls.Add(idBtns);
            AddTitle(cardId, "Mon identité d'échange");
            left.Controls.Add(cardId, 0, 0);

            // ---- carte journal des échanges ----
            Panel cardHist = Ui.Card();
            cardHist.Dock = DockStyle.Fill;
            cardHist.Padding = new Padding(12, 10, 12, 10);
            _histGrid = NewGrid();
            _histGrid.Dock = DockStyle.Fill;
            _histGrid.Columns.Add("Date", "Date");
            _histGrid.Columns.Add("Sens", "Sens");
            _histGrid.Columns.Add("Kind", "Type");
            _histGrid.Columns.Add("Resultat", "Résultat");
            _histGrid.Columns.Add("Fp", "Empreinte");
            _histGrid.Columns.Add("Travail", "Travail");
            cardHist.Controls.Add(_histGrid);
            AddTitle(cardHist, "Journal des échanges");
            left.Controls.Add(cardHist, 0, 1);

            // ---- colonne droite : export / import ----
            TableLayoutPanel right = new TableLayoutPanel();
            right.Dock = DockStyle.Fill;
            right.ColumnCount = 1;
            right.RowCount = 2;
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 56F));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 44F));
            right.Padding = new Padding(8, 0, 0, 0);
            cols.Controls.Add(right, 1, 0);

            // ---- carte envoi ----
            Panel cardSend = Ui.Card();
            cardSend.Dock = DockStyle.Fill;
            cardSend.Padding = new Padding(12, 10, 12, 10);
            TableLayoutPanel sendFields = new TableLayoutPanel();
            sendFields.Dock = DockStyle.Fill;
            sendFields.ColumnCount = 2;
            sendFields.RowCount = 2;
            sendFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            sendFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            sendFields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            sendFields.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _workNum = Ui.Input();
            _workNum.TextChanged += delegate { ValidateWork(); };
            sendFields.Controls.Add(Ui.Field("N° de travail :", _workNum), 0, 0);
            _clientCombo = Ui.Combo();
            sendFields.Controls.Add(Ui.Field("Cabinet (clé de confiance) :", _clientCombo), 1, 0);
            _workInfo = Ui.Muted("");
            _workInfo.Dock = DockStyle.Fill;
            _workInfo.AutoSize = false;
            _workInfo.TextAlign = ContentAlignment.TopLeft;
            sendFields.SetColumnSpan(_workInfo, 2);
            sendFields.Controls.Add(_workInfo, 0, 1);
            cardSend.Controls.Add(sendFields);
            FlowLayoutPanel sendBtns = new FlowLayoutPanel();
            sendBtns.Dock = DockStyle.Bottom;
            sendBtns.Height = 44;
            sendBtns.Padding = new Padding(0, 8, 0, 0);
            _conformBtn = FlatButton.PrimaryBtn("Paquet conformité");
            _conformBtn.Click += delegate { ExportConformity(); };
            _statusBtn = FlatButton.SecondaryBtn("Paquet statut");
            _statusBtn.Click += delegate { ExportStatus(); };
            _keyBtn = FlatButton.SecondaryBtn("Clé du cabinet (.dentkey)");
            _keyBtn.Click += delegate { ImportClientKey(); };
            sendBtns.Controls.Add(_conformBtn);
            sendBtns.Controls.Add(_statusBtn);
            sendBtns.Controls.Add(_keyBtn);
            cardSend.Controls.Add(sendBtns);
            AddTitle(cardSend, "Envoyer au cabinet");
            right.Controls.Add(cardSend, 0, 0);

            // ---- carte import ----
            Panel cardImp = Ui.Card();
            cardImp.Dock = DockStyle.Fill;
            cardImp.Padding = new Padding(12, 10, 12, 10);
            Label impInfo = Ui.Muted(
                "Import d'un bon de travail signé reçu d'un cabinet (.dentpack).\r\n" +
                "Vérifications : signature RSA, empreinte SHA-256 de chaque fichier, " +
                "expiration, anti-rejeu. Au premier contact, l'empreinte de l'émetteur " +
                "vous est présentée : comparez-la avec celle donnée par le cabinet " +
                "(par téléphone) avant de faire confiance. Une clé différente de celle " +
                "enregistrée déclenche une alerte bloquante.");
            impInfo.Dock = DockStyle.Fill;
            impInfo.AutoSize = false;
            impInfo.TextAlign = ContentAlignment.TopLeft;
            cardImp.Controls.Add(impInfo);
            FlowLayoutPanel impBtns = new FlowLayoutPanel();
            impBtns.Dock = DockStyle.Bottom;
            impBtns.Height = 44;
            impBtns.Padding = new Padding(0, 8, 0, 0);
            _importBtn = FlatButton.PrimaryBtn("Importer un paquet (.dentpack)…");
            _importBtn.Click += delegate { ImportPackage(); };
            impBtns.Controls.Add(_importBtn);
            cardImp.Controls.Add(impBtns);
            AddTitle(cardImp, "Importer un paquet reçu");
            right.Controls.Add(cardImp, 0, 1);

            RefreshData();
        }

        // Recharge tout depuis le Store (appelé aussi par la coque).
        public void RefreshData()
        {
            ExchangeIdentity id = Store.Data.Identity;
            if (id != null && id.PublicKeyXml.Length > 0)
            {
                _idInfo.Text = "Nom : " + id.Name + "  —  SIRET : " +
                    (id.Siret.Length > 0 ? id.Siret : "non renseigné") + "  —  générée le " + FmtDate(id.CreatedAt);
                _idFp.Text = "Empreinte : " + Store.FormatFingerprint(id.Fingerprint);
                _genBtn.Visible = false;
            }
            else
            {
                _idInfo.Text = "Aucune identité d'échange générée. Générez-la puis communiquez " +
                    "l'empreinte et la clé publique aux cabinets.";
                _idFp.Text = "";
                _genBtn.Visible = true;
            }
            _exportKeyBtn.Enabled = id != null && id.PublicKeyXml.Length > 0;
            _regenBtn.Enabled = Store.Can("settings.write") && id != null && id.PublicKeyXml.Length > 0;

            _histGrid.Rows.Clear();
            foreach (EchangePaquet e in Store.Data.Echanges.OrderByDescending(x => x.Utc))
            {
                string travail = "";
                Travail t = Store.GetTravail(e.TravailId);
                if (t != null) travail = t.Numero;
                int i = _histGrid.Rows.Add(FmtDateTime(e.Utc),
                    e.Sens == "in" ? "Reçu" : "Envoyé",
                    KindLabel(e.Kind), ResultLabel(e.Resultat),
                    Store.FormatFingerprint(e.FingerprintCle).Length > 19
                        ? Store.FormatFingerprint(e.FingerprintCle).Substring(0, 19) + "…"
                        : Store.FormatFingerprint(e.FingerprintCle),
                    travail);
                _histGrid.Rows[i].Tag = e;
            }

            FillClientCombo();
            ValidateWork();
            bool exp = Store.Can("exchange.export");
            _conformBtn.Enabled = exp && _work != null;
            _statusBtn.Enabled = exp && _work != null;
            _keyBtn.Enabled = Store.Can("exchange.import") && _clientCombo.SelectedItem != null;
            _importBtn.Enabled = Store.Can("exchange.import");
        }

        // ---------------- identité d'échange ----------------

        private void GenerateIdentity()
        {
            try
            {
                ExchangeIdentity id = Store.EnsureIdentity(Store.Data.Settings.RaisonSociale, Store.Data.Settings.Siret);
                Ui.Notify("Identité d'échange générée — empreinte " + Store.FormatFingerprint(id.Fingerprint));
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void RegenerateIdentity()
        {
            ExchangeIdentity id = Store.Data.Identity;
            string name = id != null ? id.Name : Store.Data.Settings.RaisonSociale;
            string old = id != null ? Store.FormatFingerprint(id.Fingerprint) : "aucune";
            string msg = "Régénérer l'identité d'échange ?\r\n\r\n" +
                "L'ancienne empreinte (" + old + ") cessera d'être reconnue par les cabinets : " +
                "toute la confiance TOFU devra être réétablie avec chacun d'eux.";
            if (!Ui.Confirm(this, "Régénérer l'identité", msg, true)) return;
            try
            {
                ExchangeIdentity nid = Store.RegenerateIdentity(name, Store.Data.Settings.Siret);
                Ui.Notify("Nouvelle identité générée — empreinte " + Store.FormatFingerprint(nid.Fingerprint));
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void ExportDentkey()
        {
            try
            {
                string json = Store.ExportDentkey();
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.FileName = "etabli-" + SafeName(Store.Data.Settings.RaisonSociale) + AppInfo.KeyExt;
                    d.Filter = "Clé publique dentkey|*.dentkey";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    File.WriteAllText(d.FileName, json, new System.Text.UTF8Encoding(false));
                    Ui.Notify("Clé publique enregistrée : " + d.FileName +
                        " — communiquez-la aux cabinets avec l'empreinte (à voix haute, par téléphone).");
                }
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // ---------------- envoi vers le cabinet ----------------

        private void ValidateWork()
        {
            _work = null;
            string s = _workNum.Text.Trim();
            if (s.Length == 0) { _workInfo.Text = ""; return; }
            _work = Store.GetTravailByNumero(s);
            if (_work == null)
            {
                _workInfo.Text = "Travail introuvable.";
                return;
            }
            Declaration d = Store.LatestDeclaration(_work.Id);
            _workInfo.Text = Store.ClientName(_work.ClientId) + " — statut : " + _work.Statut +
                (d != null ? " — déclaration " + d.Numero : " — sans déclaration signée");
            SelectComboByVal(_clientCombo, _work.ClientId);
        }

        private void ExportConformity()
        {
            if (_work == null) { Ui.NotifyError("Chargez d'abord un travail."); return; }
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.FileName = "conformite-" + _work.Numero + AppInfo.PackageExt;
                d.Filter = "Paquet dentpack|*.dentpack";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Store.ExportConformityPackage(_work, d.FileName);
                    Client c = Store.GetClient(_work.ClientId);
                    bool scelle = c != null && c.KeyFingerprint.Length > 0 && Store.ReadKnownClientKey(c) != null;
                    Ui.Notify("Paquet de conformité enregistré : " + d.FileName +
                        (scelle ? " (scellé pour le cabinet)" : ""));
                }
                catch (Exception ex) { Ui.NotifyError(ex.Message); }
            }
        }

        private void ExportStatus()
        {
            if (_work == null) { Ui.NotifyError("Chargez d'abord un travail."); return; }
            try
            {
                string[] r = ShowStatusDialog();
                if (r == null) return;
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.FileName = "statut-" + _work.Numero + AppInfo.PackageExt;
                    d.Filter = "Paquet dentpack|*.dentpack";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    Store.ExportStatusPackage(_work, r[0], r[1], d.FileName);
                    Ui.Notify("Paquet de statut enregistré : " + d.FileName);
                }
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // Retourne [statut, message] ou null si annulé.
        private string[] ShowStatusDialog()
        {
            Form f = new TvForm();
            f.Text = "Envoyer un statut — " + _work.Numero;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(470, 300);
            f.Font = new Font("Segoe UI", 9.5f);

            TableLayoutPanel fields = new TableLayoutPanel();
            fields.Dock = DockStyle.Fill;
            fields.ColumnCount = 1;
            fields.RowCount = 3;
            fields.Padding = new Padding(12, 12, 12, 0);
            for (int i = 0; i < 3; i++) fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ComboBox statusCombo = Ui.Combo();
            foreach (string s in StatusLabels) statusCombo.Items.Add(s);
            statusCombo.SelectedIndex = 0;
            fields.Controls.Add(Ui.Field("Statut à transmettre :", statusCombo), 0, 0);
            TextBox msgBox = new TextBox();
            msgBox.Multiline = true;
            msgBox.Height = 90;
            msgBox.Font = new Font("Segoe UI", 10f);
            msgBox.BorderStyle = BorderStyle.FixedSingle;
            fields.Controls.Add(Ui.Field("Message (500 caractères max) :", msgBox), 0, 1);
            Label hint = Ui.Muted("Le paquet signé est enregistré chez vous : Établi ne l'envoie pas " +
                "(e-mail, clé USB ou dossier partagé, à vos soins).");
            hint.Dock = DockStyle.Top;
            hint.Padding = new Padding(0, 8, 0, 0);
            fields.Controls.Add(hint, 0, 2);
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
            string statusLocal = "";
            string messageLocal = "";
            ok.Click += delegate
            {
                statusLocal = (string)statusCombo.SelectedItem;
                messageLocal = msgBox.Text;
                if (messageLocal.Length > 500) { Ui.NotifyError("Message trop long (500 caractères maximum)."); return; }
                f.DialogResult = DialogResult.OK;
                f.Close();
            };
            btns.Controls.Add(ok);
            btns.Controls.Add(cancel);
            f.CancelButton = cancel;
            if (f.ShowDialog(this) != DialogResult.OK) return null;
            return new string[] { statusLocal, messageLocal };
        }

        private void ImportClientKey()
        {
            CbItem it = _clientCombo.SelectedItem as CbItem;
            if (it == null) { Ui.NotifyError("Sélectionnez le cabinet concerné."); return; }
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Clé publique dentkey|*.dentkey";
                d.Title = "Clé publique du cabinet (.dentkey)";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Client c = Store.GetClient((string)it.Val);
                    Store.SaveKnownClientKey(c, File.ReadAllText(d.FileName));
                    Ui.Notify("Clé de confiance enregistrée pour " + c.Nom + " — empreinte " +
                        Store.FormatFingerprint(c.KeyFingerprint) +
                        ". Les paquets conformité seront scellés pour ce cabinet.");
                    RefreshData();
                }
                catch (Exception ex) { Ui.NotifyError(ex.Message); }
            }
        }

        // ---------------- import d'un paquet (TOFU) ----------------

        private void ImportPackage()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Paquet dentpack|*.dentpack";
                d.Title = "Paquet reçu d'un cabinet (.dentpack)";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                ImportFlow(d.FileName);
            }
        }

        private void ImportFlow(string path)
        {
            Store.DentImportResult res;
            try { res = Store.ImportDentpack(path, "", null); }
            catch (Exception ex) { Ui.NotifyError(ex.Message); return; }

            // clé modifiée pour un cabinet connu : alerte bloquante, le gérant
            // peut enregistrer la nouvelle clé (motif : vérification faite).
            if (res.Error.Length > 0 && res.KeyChanged && Store.Can("settings.write"))
            {
                if (ResolveKeyChange(res))
                {
                    try { res = Store.ImportDentpack(path, "", null); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); return; }
                }
            }

            // premier contact : TOFU — décision explicite de confiance.
            if (res.Error.Length == 0 && res.NeedTrust)
            {
                string clientId = ShowTofuDialog(res);
                if (clientId != null)
                {
                    try { res = Store.ImportDentpack(path, "trust", clientId); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); return; }
                }
                else
                {
                    Ui.Notify("Import refusé : l'émetteur n'a pas été déclaré de confiance.");
                    return;
                }
            }

            if (res.Error.Length > 0)
            {
                Ui.Error(this, res.Error);
                RefreshData();
                return;
            }
            if (res.CreatedWork != null)
            {
                Ui.Notify("Travail " + res.CreatedWork.Numero + " synchronisé depuis le paquet.");
                if (OpenWork != null) OpenWork(res.CreatedWork);
            }
            else
            {
                Ui.Notify("Paquet importé.");
            }
            RefreshData();
        }

        // Alerte « clé modifiée » : enregistrement de la nouvelle empreinte
        // réservé au gérant, après vérification auprès du cabinet.
        private bool ResolveKeyChange(Store.DentImportResult res)
        {
            string msg = res.Error + "\r\n\r\nSi vous avez vérifié auprès du cabinet que ce changement " +
                "de clé est légitime, vous pouvez enregistrer la nouvelle empreinte (gérant, action auditée). " +
                "Sinon, refusez : le paquet peut être une usurpation.";
            if (!Ui.Confirm(this, "CLÉ MODIFIÉE — risque d'usurpation", msg, true)) return false;
            string clientId = ShowTofuDialog(res);
            if (clientId == null) return false;
            try
            {
                Store.SaveClientKeyFingerprint(Store.GetClient(clientId), res.SenderFingerprint);
                Ui.Notify("Nouvelle empreinte enregistrée pour " + Store.ClientName(clientId) + ".");
                return true;
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); return false; }
        }

        // Boîte de confiance TOFU : empreinte à comparer à voix haute,
        // rattachement à un cabinet existant. Retourne l'id du client
        // rattache, ou null si refus.
        private string ShowTofuDialog(Store.DentImportResult res)
        {
            Form f = new TvForm();
            f.Text = "Nouvel émetteur — vérification de l'empreinte";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(540, 330);
            f.Font = new Font("Segoe UI", 9.5f);

            TableLayoutPanel fields = new TableLayoutPanel();
            fields.Dock = DockStyle.Fill;
            fields.ColumnCount = 1;
            fields.RowCount = 4;
            fields.Padding = new Padding(14, 12, 14, 0);
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label info = Ui.Caption("Cabinet : " + res.SenderName +
                (res.SenderSiret.Length > 0 ? "  —  SIRET : " + res.SenderSiret : ""), true, 10f);
            info.Dock = DockStyle.Top;
            fields.Controls.Add(info, 0, 0);
            Label fp = Ui.Caption(Store.FormatFingerprint(res.SenderFingerprint), true, 11f);
            fp.Dock = DockStyle.Top;
            fp.AutoSize = false;
            fp.Height = 48;
            fp.ForeColor = Theme.PrimaryDark;
            fields.Controls.Add(fp, 0, 1);
            Label warn = Ui.Muted("Comparez cette empreinte avec celle donnée par le cabinet " +
                "(à voix haute, par téléphone) avant de faire confiance. Rattachez ensuite " +
                "l'émetteur à la fiche du cabinet concerné.");
            warn.Dock = DockStyle.Top;
            warn.AutoSize = false;
            warn.Height = 52;
            fields.Controls.Add(warn, 0, 2);
            ComboBox clientCombo = Ui.Combo();
            foreach (Client c in Store.Data.Clients.OrderBy(x => x.Nom))
                clientCombo.Items.Add(new CbItem(c.Nom, c.Id));
            if (res.SuggestedClientId.Length > 0)
            {
                CbItem pre = SelectByVal(clientCombo, res.SuggestedClientId);
                if (pre != null) clientCombo.SelectedItem = pre;
            }
            if (clientCombo.SelectedItem == null && clientCombo.Items.Count > 0) clientCombo.SelectedIndex = 0;
            fields.Controls.Add(Ui.Field("Rattacher au cabinet :", clientCombo), 0, 3);
            f.Controls.Add(fields);

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Bottom;
            btns.Height = 54;
            btns.Padding = new Padding(10, 8, 10, 8);
            btns.FlowDirection = FlowDirection.RightToLeft;
            f.Controls.Add(btns);
            FlatButton refuse = FlatButton.SecondaryBtn("Refuser");
            refuse.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton trust = FlatButton.PrimaryBtn("Faire confiance et rattacher");
            string chosen = null;
            trust.Click += delegate
            {
                CbItem it = clientCombo.SelectedItem as CbItem;
                if (it == null) { Ui.NotifyError("Sélectionnez le cabinet."); return; }
                chosen = (string)it.Val;
                f.DialogResult = DialogResult.OK;
                f.Close();
            };
            btns.Controls.Add(trust);
            btns.Controls.Add(refuse);
            f.CancelButton = refuse;
            if (f.ShowDialog(this) != DialogResult.OK) return null;
            return chosen;
        }

        // ---------------- aides ----------------

        private void FillClientCombo()
        {
            string keep = null;
            CbItem cur = _clientCombo.SelectedItem as CbItem;
            if (cur != null) keep = cur.Val as string;
            _clientCombo.Items.Clear();
            foreach (Client c in Store.Data.Clients.Where(x => x.Actif).OrderBy(x => x.Nom))
            {
                CbItem it = new CbItem(c.Nom, c.Id);
                _clientCombo.Items.Add(it);
                if (keep != null && (string)it.Val == keep) _clientCombo.SelectedItem = it;
                if (c.KeyFingerprint.Length > 0) it.Text = it.Text + "  (clé connue)";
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

        private static void SelectComboByVal(ComboBox combo, string val)
        {
            CbItem it = SelectByVal(combo, val);
            if (it != null) combo.SelectedItem = it;
        }

        private static string KindLabel(string kind)
        {
            if (kind == "workorder") return "Bon de travail";
            if (kind == "conformity") return "Conformité";
            if (kind == "status") return "Statut";
            return kind;
        }

        private static string ResultLabel(string r)
        {
            if (r == "importe") return "importé";
            if (r == "refuse") return "refusé";
            if (r == "exporte") return "exporté";
            return r;
        }

        private static string FmtDate(string iso)
        {
            DateTime d;
            if (DateTime.TryParse(iso, out d)) return d.ToString("dd/MM/yyyy");
            return iso ?? "";
        }

        private static string FmtDateTime(string iso)
        {
            DateTime d;
            if (DateTime.TryParse(iso, out d)) return d.ToString("dd/MM/yy HH:mm");
            return iso ?? "";
        }

        private static string SafeName(string s)
        {
            string r = (s ?? "").Replace('/', '-').Replace('\\', '-').Replace(':', '-');
            foreach (char c in Path.GetInvalidFileNameChars()) r = r.Replace(c, '-');
            return r;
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
