// Établi — AGPL-3.0
// Connexion (compteur d'echecs, delai progressif), deverrouillage par
// phrase de recuperation, assistant de premier lancement (fiche labo,
// mot de passe maitre avec jauge, phrase de recuperation 12 mots
// montree une fois puis validee par retapage de 2 mots, dossier de
// donnees, catalogue d'exemple, premier utilisateur).
using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace Etabli
{
    // ------------------------------------------------------------------
    // Connexion / deverrouillage de session.
    // ------------------------------------------------------------------
    public class LoginForm : TvForm
    {
        private ComboBox _user;
        private TextBox _pass;
        private Label _error;
        private bool _lockMode;
        private System.Collections.Generic.List<User> _users;

        public User Authenticated;

        // lockMode = true : verrouillage de session (pas de sortie sans
        // re-authentification).
        public LoginForm(bool lockMode)
        {
            _lockMode = lockMode;
            Text = lockMode ? "Session verrouillée - " + AppInfo.ProductName : "Connexion - " + AppInfo.ProductName;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(460, 320);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);
            if (lockMode) ControlBox = false;
            KeyPreview = true;

            Label brand = new Label();
            brand.Text = AppInfo.ProductName;
            brand.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            brand.ForeColor = Theme.Text;
            brand.BackColor = Theme.Panel;
            brand.AutoSize = false;
            brand.Height = 46;
            brand.TextAlign = ContentAlignment.MiddleCenter;

            Panel body = new Panel();
            body.Padding = new Padding(20, 14, 20, 8);
            body.BackColor = Theme.Bg;

            _user = Ui.Combo();
            _user.Name = "login.user";
            _users = new System.Collections.Generic.List<User>();
            foreach (User u in Store.Data.Users)
            {
                if (u.Actif)
                {
                    _users.Add(u);
                    _user.Items.Add(u.DisplayName + " (" + u.Login + ")");
                }
            }
            if (Store.CurrentUser != null)
            {
                for (int i = 0; i < _users.Count; i++)
                {
                    if (_users[i].Id == Store.CurrentUser.Id) _user.SelectedIndex = i;
                }
            }
            if (_user.SelectedIndex < 0 && _user.Items.Count > 0) _user.SelectedIndex = 0;
            _user.TabIndex = 0;

            _pass = Ui.Input();
            _pass.Name = "login.pass";
            _pass.UseSystemPasswordChar = true;
            _pass.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { TryLogin(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            _pass.TabIndex = 1;

            _error = new Label();
            _error.Text = "";
            _error.AutoSize = false;
            _error.Height = 40;
            _error.Font = new Font("Segoe UI", 9f);
            _error.ForeColor = Theme.Danger;
            _error.Padding = new Padding(0, 6, 0, 0);

            Ui.Form(body,
                Ui.Field("Utilisateur", _user),
                Ui.Field("Mot de passe", _pass),
                _error);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Height = 52;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(12, 8, 12, 8);
            row.BackColor = Theme.Bg;
            FlatButton ok = FlatButton.PrimaryBtn("Ouvrir la session");
            ok.Name = "login.ok";
            ok.Click += delegate { TryLogin(); };
            row.Controls.Add(ok);
            if (!lockMode)
            {
                FlatButton quit = FlatButton.SecondaryBtn("Quitter");
                quit.Name = "login.quit";
                quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                row.Controls.Add(quit);
            }

            Ui.Stack(this, body, new Control[] { brand }, new Control[] { row });

            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && !_lockMode) { DialogResult = DialogResult.Cancel; Close(); } };
            ActiveControl = _pass;
        }

        private void TryLogin()
        {
            if (_user.SelectedIndex < 0 || _user.SelectedIndex >= _users.Count)
            {
                _error.Text = "Aucun utilisateur sélectionné.";
                return;
            }
            User u = _users[_user.SelectedIndex];
            try
            {
                User connected = Store.Login(u.Login, _pass.Text);
                Authenticated = connected;
                _pass.Text = "";
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _error.Text = ex.Message;
                _pass.SelectAll();
                _pass.Focus();
            }
        }
    }

    // ------------------------------------------------------------------
    // Deverrouillage par phrase de recuperation (12 mots) quand DPAPI
    // n'est pas disponible (autre poste, autre compte).
    // ------------------------------------------------------------------
    public class PassphrasePrompt : TvForm
    {
        private TextBox _input;
        private Label _error;

        public bool Unlocked;

        public PassphrasePrompt()
        {
            Text = "Récupération - " + AppInfo.ProductName;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(540, 320);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);

            Panel body = new Panel();
            body.Padding = new Padding(20, 16, 20, 8);
            body.BackColor = Theme.Bg;

            Label msg = new Label();
            msg.Text = "La clé de ce poste n'est pas lisible (autre ordinateur ou autre session Windows).\r\n" +
                "Saisissez la phrase de récupération de 12 mots notée lors du premier lancement.";
            msg.AutoSize = false;
            msg.Height = 64;
            msg.Font = new Font("Segoe UI", 9.5f);
            msg.ForeColor = Theme.Muted;

            _input = new TextBox();
            _input.Name = "passphrase.input";
            _input.Multiline = true;
            _input.Height = 84;
            _input.Font = new Font("Consolas", 11f);
            _input.BorderStyle = BorderStyle.FixedSingle;

            _error = new Label();
            _error.Text = "";
            _error.AutoSize = false;
            _error.Height = 36;
            _error.Font = new Font("Segoe UI", 9f);
            _error.ForeColor = Theme.Danger;
            _error.Padding = new Padding(0, 6, 0, 0);

            Ui.Form(body, msg, _input, _error);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Height = 52;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(12, 8, 12, 8);
            row.BackColor = Theme.Bg;
            FlatButton ok = FlatButton.PrimaryBtn("Déverrouiller");
            ok.Name = "passphrase.ok";
            ok.Click += delegate { TryUnlock(); };
            FlatButton quit = FlatButton.SecondaryBtn("Quitter");
            quit.Name = "passphrase.quit";
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(quit);

            Ui.Stack(this, body, null, new Control[] { row });
            ActiveControl = _input;
        }

        private void TryUnlock()
        {
            if (Vault.UnlockWithPassphrase(Store.DataDir, _input.Text))
            {
                Unlocked = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _error.Text = "Phrase incorrecte.";
                _input.SelectAll();
            }
        }
    }

    // ------------------------------------------------------------------
    // Assistant de premier lancement.
    // ------------------------------------------------------------------
    public class FirstRunWizard : TvForm
    {
        private int _step = 0;
        private Panel _body;
        private Label _stepTitle;
        private FlatButton _next, _back;

        // etape 0 : dossier
        private TextBox _folder;
        // etape 1 : laboratoire
        private TextBox _rs, _forme, _siret, _adresse, _cp, _ville, _tel, _email;
        // etape 2 : gerant
        private TextBox _login, _displayName, _pass1, _pass2, _initials;
        private Label _strength;
        // etape 3 : passphrase
        private TextBox _phrase;
        private CheckBox _noted;
        private string _passphrase;
        // etape 4 : validation
        private TextBox _word1, _word2;
        private int _idx1, _idx2;
        // etape 5 : options
        private CheckBox _sample;
        private TextBox _inbox;

        public bool Done;

        public FirstRunWizard()
        {
            Text = "Premier lancement - " + AppInfo.ProductName;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(680, 580);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { NextStep(); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape && _step > 0) { _step--; ShowStep(); e.Handled = true; }
            };

            Label brand = new Label();
            brand.Text = AppInfo.ProductName;
            brand.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            brand.ForeColor = Theme.Text;
            brand.AutoSize = false;
            brand.Height = 44;
            brand.Padding = new Padding(20, 10, 20, 0);
            brand.BackColor = Theme.Panel;
            brand.TextAlign = ContentAlignment.MiddleLeft;

            _stepTitle = new Label();
            _stepTitle.Text = "";
            _stepTitle.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            _stepTitle.ForeColor = Theme.PrimaryDark;
            _stepTitle.AutoSize = false;
            _stepTitle.Height = 34;
            _stepTitle.Padding = new Padding(20, 2, 20, 6);
            _stepTitle.BackColor = Theme.Panel;
            _stepTitle.TextAlign = ContentAlignment.MiddleLeft;

            _body = new Panel();
            _body.Padding = new Padding(24, 16, 24, 12);
            _body.BackColor = Theme.Bg;
            _body.AutoScroll = true;

            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Height = 56;
            nav.FlowDirection = FlowDirection.RightToLeft;
            nav.Padding = new Padding(16, 10, 16, 8);
            nav.BackColor = Theme.Bg;
            _next = FlatButton.PrimaryBtn("Suivant");
            _next.Name = "wiz.next";
            _next.Click += delegate { NextStep(); };
            _back = FlatButton.SecondaryBtn("Précédent");
            _back.Name = "wiz.back";
            _back.Click += delegate { _step--; ShowStep(); };
            FlatButton quit = FlatButton.DangerBtn("Quitter");
            quit.Name = "wiz.quit";
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            nav.Controls.Add(_next);
            nav.Controls.Add(_back);
            nav.Controls.Add(quit);

            Ui.Stack(this, _body, new Control[] { brand, _stepTitle }, new Control[] { nav });

            ShowStep();
        }

        private static Panel TwoColRow(Control left, Control right)
        {
            TableLayoutPanel row = new TableLayoutPanel();
            row.ColumnCount = 2;
            row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.Height = Math.Max(left.Height, right.Height);
            row.Margin = new Padding(0);
            row.Padding = new Padding(0);
            left.Dock = DockStyle.Fill;
            left.Margin = new Padding(0, 0, 8, 0);
            right.Dock = DockStyle.Fill;
            right.Margin = new Padding(8, 0, 0, 0);
            row.Controls.Add(left, 0, 0);
            row.Controls.Add(right, 1, 0);
            return row;
        }

        private void ShowStep()
        {
            _body.SuspendLayout();
            _body.Controls.Clear();
            _back.Visible = _step > 0;
            _next.Text = _step == 5 ? "Terminer" : "Suivant";
            _next.FitToText();

            if (_step == 0)
            {
                _stepTitle.Text = "Étape 1 sur 6 - Emplacement des données";
                Label intro = new Label();
                intro.Text = "Bienvenue dans " + AppInfo.ProductName + ", logiciel de gestion de laboratoire de prothèse dentaire.\r\n" +
                    "Licence AGPL-3.0 — logiciel local, hors ligne : aucune donnée ne quitte votre poste.\r\n\r\n" +
                    "Choisissez le dossier des données chiffrées (poste local ou dossier réseau). Ce dossier peut être créé.";
                intro.AutoSize = false;
                intro.Height = 96;
                intro.Font = new Font("Segoe UI", 9.5f);
                intro.ForeColor = Theme.Muted;

                _folder = Ui.Input();
                _folder.Name = "wiz.folder";
                _folder.Text = Boot.DataFolder;
                FlatButton browse = FlatButton.SecondaryBtn("Parcourir…");
                browse.Name = "wiz.browse";
                browse.Click += delegate
                {
                    using (FolderBrowserDialog d = new FolderBrowserDialog())
                    {
                        d.Description = "Dossier des données chiffrées";
                        if (d.ShowDialog(this) == DialogResult.OK) _folder.Text = d.SelectedPath;
                    }
                };
                Panel folderRow = Ui.FieldWithButton("Dossier des données", _folder, browse);

                Label lic = new Label();
                lic.Text = "Les données sont protégées par chiffrement AES-256. Rien n'est envoyé sur Internet.";
                lic.AutoSize = false;
                lic.Height = 36;
                lic.Font = new Font("Segoe UI", 9f);
                lic.ForeColor = Theme.Muted;
                lic.TextAlign = ContentAlignment.BottomLeft;

                Ui.Stack(_body, null, new Control[] { intro, folderRow }, new Control[] { lic });
            }
            else if (_step == 1)
            {
                _stepTitle.Text = "Étape 2 sur 6 - Votre laboratoire";
                _rs = Ui.Input(); _rs.Name = "wiz.rs";
                _forme = Ui.Input(); _forme.Name = "wiz.forme";
                _siret = Ui.Input(); _siret.Name = "wiz.siret";
                _adresse = Ui.Input(); _adresse.Name = "wiz.adresse";
                _cp = Ui.Input(); _cp.Name = "wiz.cp";
                _ville = Ui.Input(); _ville.Name = "wiz.ville";
                _tel = Ui.Input(); _tel.Name = "wiz.tel";
                _email = Ui.Input(); _email.Name = "wiz.email";

                _rs.TabIndex = 0; _forme.TabIndex = 1; _siret.TabIndex = 2;
                _adresse.TabIndex = 3; _cp.TabIndex = 4; _ville.TabIndex = 5;
                _tel.TabIndex = 6; _email.TabIndex = 7;

                Label addrHint = Ui.Muted("Adresse, code postal et ville sont requis avant la signature de la première déclaration MDR.");
                addrHint.Padding = new Padding(0, 4, 0, 0);
                Ui.Form(_body,
                    TwoColRow(Ui.Field("Raison sociale (obligatoire)", _rs), Ui.Field("Forme juridique (ex. SARL, EI)", _forme)),
                    Ui.Field("SIRET", _siret),
                    Ui.Field("Adresse", _adresse),
                    TwoColRow(Ui.Field("Code postal", _cp), Ui.Field("Ville", _ville)),
                    TwoColRow(Ui.Field("Téléphone", _tel), Ui.Field("Email", _email)),
                    addrHint);
            }
            else if (_step == 2)
            {
                _stepTitle.Text = "Étape 3 sur 6 - Compte gérant";
                _login = Ui.Input(); _login.Name = "wiz.login";
                _displayName = Ui.Input(); _displayName.Name = "wiz.display";
                _initials = Ui.Input(); _initials.Name = "wiz.initials";
                _pass1 = Ui.Input(); _pass1.Name = "wiz.pass1";
                _pass1.UseSystemPasswordChar = true;
                _pass1.TextChanged += delegate { UpdateStrength(); };
                _pass2 = Ui.Input(); _pass2.Name = "wiz.pass2";
                _pass2.UseSystemPasswordChar = true;

                _login.TabIndex = 0; _displayName.TabIndex = 1; _initials.TabIndex = 2;
                _pass1.TabIndex = 3; _pass2.TabIndex = 4;

                _strength = new Label();
                _strength.Name = "wiz.strength";
                _strength.Text = "";
                _strength.AutoSize = false;
                _strength.Height = 40;
                _strength.Font = new Font("Segoe UI", 9f);
                _strength.ForeColor = Theme.Muted;
                _strength.Padding = new Padding(0, 4, 0, 0);

                Ui.Form(_body,
                    TwoColRow(Ui.Field("Identifiant (obligatoire)", _login), Ui.Field("Nom affiché", _displayName)),
                    Ui.Field("Initiales techniques (ex. PL)", _initials),
                    Ui.Field("Mot de passe maître (gérant)", _pass1),
                    Ui.Field("Confirmez le mot de passe", _pass2),
                    _strength);
            }
            else if (_step == 3)
            {
                _stepTitle.Text = "Étape 4 sur 6 - Phrase de récupération (affichée UNE seule fois)";
                Label warn = new Label();
                warn.Text = "Notez ces 12 mots sur papier et conservez-les hors de l'ordinateur.\r\n" +
                    "Ils permettent de rouvrir les données si la clé de ce poste est perdue.\r\n" +
                    "Ils ne seront plus jamais affichés par le logiciel.";
                warn.AutoSize = false;
                warn.Height = 68;
                warn.Font = new Font("Segoe UI", 9.5f);
                warn.ForeColor = Theme.Danger;

                _phrase = new TextBox();
                _phrase.Name = "wiz.phrase";
                _phrase.Multiline = true;
                _phrase.ReadOnly = true;
                _phrase.Height = 84;
                _phrase.Font = new Font("Consolas", 11f);
                _phrase.BorderStyle = BorderStyle.FixedSingle;
                _phrase.Text = _passphrase ?? "";

                FlowLayoutPanel copyRow = new FlowLayoutPanel();
                copyRow.Height = 46;
                copyRow.Padding = new Padding(0, 8, 0, 4);
                copyRow.FlowDirection = FlowDirection.LeftToRight;
                FlatButton copy = FlatButton.SecondaryBtn("Copier dans le presse-papiers");
                copy.Name = "wiz.copy";
                copy.Click += delegate { try { Clipboard.SetText(_passphrase); Ui.Notify("Phrase copiée."); } catch { } };
                copyRow.Controls.Add(copy);

                _noted = new CheckBox();
                _noted.Name = "wiz.noted";
                _noted.Text = "J'ai noté la phrase de récupération en lieu sûr";
                _noted.ForeColor = Theme.Text;
                _noted.AutoSize = true;
                _noted.Margin = new Padding(0, 6, 0, 4);

                Ui.Form(_body, warn, _phrase, copyRow, _noted);
            }
            else if (_step == 4)
            {
                _stepTitle.Text = "Étape 5 sur 6 - Validation de la phrase";
                Label ask = new Label();
                ask.Text = "Recopiez les mots demandés pour vérifier votre note :";
                ask.AutoSize = false;
                ask.Height = 32;
                ask.Font = new Font("Segoe UI", 9.5f);
                ask.ForeColor = Theme.Muted;

                _word1 = Ui.Input(); _word1.Name = "wiz.word1";
                _word2 = Ui.Input(); _word2.Name = "wiz.word2";

                Ui.Form(_body,
                    ask,
                    Ui.Field("Mot n° " + (_idx1 + 1), _word1),
                    Ui.Field("Mot n° " + (_idx2 + 1), _word2));
            }
            else if (_step == 5)
            {
                _stepTitle.Text = "Étape 6 sur 6 - Options de démarrage";
                _inbox = Ui.Input();
                _inbox.Name = "wiz.inbox";
                _inbox.Text = "";
                FlatButton browse = FlatButton.SecondaryBtn("Parcourir…");
                browse.Name = "wiz.inboxBrowse";
                browse.Click += delegate
                {
                    using (FolderBrowserDialog d = new FolderBrowserDialog())
                    {
                        d.Description = "Dossier surveillé des scans entrants";
                        if (d.ShowDialog(this) == DialogResult.OK) _inbox.Text = d.SelectedPath;
                    }
                };
                Panel inboxRow = Ui.FieldWithButton("Dossier de réception des scans (facultatif, modifiable plus tard)", _inbox, browse);

                _sample = new CheckBox();
                _sample.Name = "wiz.sample";
                _sample.Text = "Installer le catalogue d'exemple (25 produits courants, prix à 0 € à renseigner)";
                _sample.Checked = true;
                _sample.ForeColor = Theme.Text;
                _sample.AutoSize = true;
                _sample.Margin = new Padding(0, 8, 0, 4);

                Label fin = Ui.Muted("« Terminer » crée le coffre chiffré, le compte gérant et enregistre les réglages.");
                fin.Padding = new Padding(0, 12, 0, 0);

                Ui.Form(_body, inboxRow, _sample, fin);
            }

            _body.ResumeLayout(true);

            // focus clavier deterministe (parcours sans souris)
            if (_step == 0 && _folder != null) ActiveControl = _folder;
            else if (_step == 1 && _rs != null) ActiveControl = _rs;
            else if (_step == 2 && _login != null) ActiveControl = _login;
            else if (_step == 3 && _noted != null) ActiveControl = _noted;
            else if (_step == 4 && _word1 != null) ActiveControl = _word1;
            else if (_step == 5 && _sample != null) ActiveControl = _sample;
        }

        private void UpdateStrength()
        {
            string issue = Store.PasswordIssue(_pass1.Text);
            if (issue.Length == 0) _strength.ForeColor = Theme.Ok;
            else _strength.ForeColor = Theme.Danger;
            _strength.Text = issue.Length == 0 ? "Robustesse : suffisante." : "Robustesse : " + issue;
        }

        private bool StepValid()
        {
            if (_step == 0)
            {
                string f = _folder.Text.Trim();
                if (f.Length == 0) { Ui.NotifyError("Choisissez un dossier de données."); return false; }
                try
                {
                    if (!Directory.Exists(f)) Directory.CreateDirectory(f);
                    string probe = Path.Combine(f, ".etabli-probe");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                }
                catch (Exception ex)
                {
                    Ui.NotifyError("Dossier inaccessible : " + ex.Message);
                    return false;
                }
                return true;
            }
            if (_step == 1)
            {
                if (_rs.Text.Trim().Length < 2) { Ui.NotifyError("La raison sociale est obligatoire."); return false; }
                return true;
            }
            if (_step == 2)
            {
                if (_login.Text.Trim().Length < 2) { Ui.NotifyError("Identifiant obligatoire."); return false; }
                if (_pass1.Text != _pass2.Text) { Ui.NotifyError("Les mots de passe ne correspondent pas."); return false; }
                string issue = Store.PasswordIssue(_pass1.Text);
                if (issue.Length > 0) { Ui.NotifyError("Mot de passe trop faible : " + issue); return false; }
                return true;
            }
            if (_step == 3)
            {
                if (_noted == null || !_noted.Checked) { Ui.NotifyError("Cochez la case après avoir noté la phrase."); return false; }
                return true;
            }
            if (_step == 4)
            {
                string[] words = Vault.NormalizePassphrase(_passphrase).Split(' ');
                string w1 = _word1.Text.Trim().ToLowerInvariant();
                string w2 = _word2.Text.Trim().ToLowerInvariant();
                if (w1 != words[_idx1] || w2 != words[_idx2])
                {
                    Ui.NotifyError("Mots incorrects : recopiez-les depuis votre note.");
                    return false;
                }
                return true;
            }
            return true;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (!Done) Vault.DiscardPending();
        }

        private void NextStep()
        {
            if (!StepValid()) return;
            if (_step == 5) { Finish(); return; }

            if (_step == 0)
            {
                // Prepare la cle maitresse et la phrase EN MEMOIRE sans rien ecrire (B3).
                if (string.IsNullOrEmpty(_passphrase))
                {
                    try
                    {
                        _passphrase = Vault.Prepare();
                    }
                    catch (Exception ex)
                    {
                        Ui.NotifyError("Impossible de préparer le coffre : " + ex.Message);
                        return;
                    }
                    // deux mots au hasard pour la validation
                    byte[] rnd = new byte[2];
                    using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(rnd);
                    _idx1 = rnd[0] % 6;
                    do { _idx2 = (rnd[1] % 6) + 6; } while (_idx2 == _idx1);
                }
            }
            if (_step == 3 && _idx1 == _idx2)
            {
                _idx2 = (_idx1 + 7) % 12;
            }
            _step++;
            ShowStep();
        }

        private void Finish()
        {
            try
            {
                if (Store.Data == null) Store.Data = new AppData();
                string f = _folder.Text.Trim();
                Store.Data.Settings.RaisonSociale = _rs.Text.Trim();
                Store.Data.Settings.FormeJuridique = _forme.Text.Trim();
                Store.Data.Settings.Siret = _siret.Text.Trim();
                Store.Data.Settings.Adresse = _adresse.Text.Trim();
                Store.Data.Settings.CodePostal = _cp.Text.Trim();
                Store.Data.Settings.Ville = _ville.Text.Trim();
                Store.Data.Settings.Telephone = _tel.Text.Trim();
                Store.Data.Settings.Email = _email.Text.Trim();
                Store.Data.Settings.DossierInbox = _inbox.Text.Trim();
                if (string.IsNullOrEmpty(Store.Data.Settings.TrialStartedAt))
                    Store.Data.Settings.TrialStartedAt = Clock.Today();

                string init = _initials.Text.Trim().ToUpperInvariant();
                User gerant = null;
                if (Store.Data.Users.Count == 0)
                {
                    string login = _login.Text.Trim();
                    string disp = _displayName.Text.Trim().Length > 0 ? _displayName.Text.Trim() : login;
                    gerant = Store.CreateInitialUser(login, disp, _pass1.Text, init, false);
                }
                else
                {
                    foreach (User u in Store.Data.Users)
                    {
                        if (u.Role == "gerant") { gerant = u; break; }
                    }
                    if (gerant == null) gerant = Store.Data.Users[0];
                    if (init.Length > 0) gerant.TechnicianInitials = init;
                }
                Store.CurrentUser = gerant;

                if (_sample != null && _sample.Checked) Store.InstallSampleCatalog(false);

                // Ecrit boot.cfg et key.etk uniquement maintenant, juste avant le premier Save() (B3).
                Boot.DataFolder = f;
                Boot.Save();
                Store.DataDir = f;
                if (Vault.HasPending) Vault.Commit(f);

                LicenseState.Evaluate();
                Store.Save();
                Ui.Notify("Configuration terminée. Bienvenue dans " + AppInfo.ProductName + ".");
                Done = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                try { CrashLog.Write(ex); } catch { }
                if (_next != null) _next.Enabled = true;
                Ui.Error(this, "Échec de la configuration : " + ex.Message);
            }
        }
    }
}
