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
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(440, 300);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);
            if (lockMode) ControlBox = false;
            KeyPreview = true;

            Label brand = Ui.Caption(AppInfo.ProductName, true, 14f);
            brand.Dock = DockStyle.Top;
            brand.Height = 40;
            brand.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(brand);

            _user = Ui.Combo();
            _user.Dock = DockStyle.Top;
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
            Controls.Add(_user);
            _user.TabIndex = 0;
            Label lu = Ui.Muted("Utilisateur :");
            lu.Dock = DockStyle.Top;
            Controls.Add(lu);

            _pass = Ui.Input();
            _pass.UseSystemPasswordChar = true;
            _pass.Dock = DockStyle.Top;
            _pass.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { TryLogin(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            Controls.Add(_pass);
            _pass.TabIndex = 1;
            Label lp = Ui.Muted("Mot de passe :");
            lp.Dock = DockStyle.Top;
            Controls.Add(lp);

            _error = Ui.Muted("");
            _error.Dock = DockStyle.Top;
            _error.Height = 44;
            _error.ForeColor = Theme.Danger;
            _error.Padding = new Padding(4, 6, 4, 0);
            Controls.Add(_error);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Bottom;
            row.Height = 50;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(10);
            row.BackColor = Theme.Bg;
            Controls.Add(row);
            FlatButton ok = FlatButton.PrimaryBtn("Ouvrir la session");
            ok.Click += delegate { TryLogin(); };
            row.Controls.Add(ok);
            if (!lockMode)
            {
                FlatButton quit = FlatButton.SecondaryBtn("Quitter");
                quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                row.Controls.Add(quit);
            }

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
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(520, 300);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);

            Label msg = Ui.Muted("La clé de ce poste n'est pas lisible (autre ordinateur ou autre session Windows).\r\n" +
                "Saisissez la phrase de récupération de 12 mots notée lors du premier lancement.");
            msg.Dock = DockStyle.Top;
            msg.Height = 60;
            Controls.Add(msg);

            _input = new TextBox();
            _input.Multiline = true;
            _input.Dock = DockStyle.Top;
            _input.Height = 80;
            _input.Font = new Font("Consolas", 11f);
            Controls.Add(_input);

            _error = Ui.Muted("");
            _error.Dock = DockStyle.Top;
            _error.Height = 34;
            _error.ForeColor = Theme.Danger;
            Controls.Add(_error);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Bottom;
            row.Height = 50;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(10);
            Controls.Add(row);
            FlatButton ok = FlatButton.PrimaryBtn("Déverrouiller");
            ok.Click += delegate { TryUnlock(); };
            FlatButton quit = FlatButton.SecondaryBtn("Quitter");
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(quit);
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
            ClientSize = new Size(640, 560);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { NextStep(); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape && _step > 0) { _step--; ShowStep(); e.Handled = true; }
            };

            Label brand = Ui.Caption(AppInfo.ProductName, true, 15f);
            brand.Dock = DockStyle.Top;
            brand.Height = 46;
            brand.Padding = new Padding(16, 12, 0, 0);
            brand.BackColor = Theme.Panel;
            Controls.Add(brand);

            _stepTitle = Ui.Caption("", true, 11.5f);
            _stepTitle.Dock = DockStyle.Top;
            _stepTitle.Height = 34;
            _stepTitle.Padding = new Padding(16, 8, 0, 0);
            _stepTitle.BackColor = Theme.Panel;
            Controls.Add(_stepTitle);

            _body = new Panel();
            _body.Dock = DockStyle.Fill;
            _body.Padding = new Padding(20);
            Controls.Add(_body);

            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Dock = DockStyle.Bottom;
            nav.Height = 54;
            nav.FlowDirection = FlowDirection.RightToLeft;
            nav.Padding = new Padding(12, 10, 12, 6);
            nav.BackColor = Theme.Bg;
            Controls.Add(nav);
            _next = FlatButton.PrimaryBtn("Suivant");
            _next.Click += delegate { NextStep(); };
            _back = FlatButton.SecondaryBtn("Précédent");
            _back.Click += delegate { _step--; ShowStep(); };
            FlatButton quit = FlatButton.DangerBtn("Quitter");
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            nav.Controls.Add(_next);
            nav.Controls.Add(_back);
            nav.Controls.Add(quit);

            ShowStep();
        }

        private void AddField(string label, TextBox box)
        {
            Panel p = Ui.Field(label, box);
            p.Dock = DockStyle.Top;
            _body.Controls.Add(p);
        }

        private void ShowStep()
        {
            _body.Controls.Clear();
            _back.Visible = _step > 0;
            _next.Text = _step == 5 ? "Terminer" : "Suivant";

            if (_step == 0)
            {
                _stepTitle.Text = "Étape 1 sur 6 - Emplacement des données";
                Label intro = Ui.Muted("Bienvenue dans " + AppInfo.ProductName + ", logiciel de gestion de laboratoire de prothèse dentaire.\r\n" +
                    "Licence AGPL-3.0 - logiciel local, hors ligne : aucune donnée ne quitte votre poste.\r\n\r\n" +
                    "Choisissez le dossier des données chiffrées (poste local ou dossier réseau). Ce dossier peut être créé.");
                intro.Dock = DockStyle.Top;
                intro.Height = 110;
                _body.Controls.Add(intro);

                _folder = Ui.Input();
                _folder.Text = Boot.DataFolder;
                AddField("Dossier des données", _folder);
                FlatButton browse = FlatButton.SecondaryBtn("Parcourir…");
                browse.Dock = DockStyle.Top;
                browse.Click += delegate
                {
                    using (FolderBrowserDialog d = new FolderBrowserDialog())
                    {
                        d.Description = "Dossier des données chiffrées";
                        if (d.ShowDialog(this) == DialogResult.OK) _folder.Text = d.SelectedPath;
                    }
                };
                _body.Controls.Add(browse);
                Label lic = Ui.Muted("Les données sont chiffrées (AES-256). Rien n'est envoyé sur Internet.");
                lic.Dock = DockStyle.Bottom;
                _body.Controls.Add(lic);
            }
            else if (_step == 1)
            {
                _stepTitle.Text = "Étape 2 sur 6 - Votre laboratoire";
                _rs = Ui.Input();
                AddField("Raison sociale (obligatoire)", _rs);
                _forme = Ui.Input();
                AddField("Forme juridique (ex. SARL, EI)", _forme);
                _siret = Ui.Input();
                AddField("SIRET", _siret);
                _adresse = Ui.Input();
                AddField("Adresse", _adresse);
                _cp = Ui.Input();
                AddField("Code postal", _cp);
                _ville = Ui.Input();
                AddField("Ville", _ville);
                _tel = Ui.Input();
                AddField("Téléphone", _tel);
                _email = Ui.Input();
                AddField("Email", _email);
                _rs.TabIndex = 0; _forme.TabIndex = 1; _siret.TabIndex = 2;
                _adresse.TabIndex = 3; _cp.TabIndex = 4; _ville.TabIndex = 5;
                _tel.TabIndex = 6; _email.TabIndex = 7;
            }
            else if (_step == 2)
            {
                _stepTitle.Text = "Étape 3 sur 6 - Compte gérant";
                _login = Ui.Input();
                AddField("Identifiant (obligatoire)", _login);
                _displayName = Ui.Input();
                AddField("Nom affiché", _displayName);
                _initials = Ui.Input();
                AddField("Initiales techniques (ex. PL)", _initials);
                _pass1 = Ui.Input();
                _pass1.UseSystemPasswordChar = true;
                _pass1.TextChanged += delegate { UpdateStrength(); };
                AddField("Mot de passe maître (gérant)", _pass1);
                _pass2 = Ui.Input();
                _pass2.UseSystemPasswordChar = true;
                AddField("Confirmez le mot de passe", _pass2);
                _login.TabIndex = 0; _displayName.TabIndex = 1; _initials.TabIndex = 2;
                _pass1.TabIndex = 3; _pass2.TabIndex = 4;
                _strength = Ui.Muted("");
                _strength.Dock = DockStyle.Top;
                _strength.Height = 40;
                _body.Controls.Add(_strength);
            }
            else if (_step == 3)
            {
                _stepTitle.Text = "Étape 4 sur 6 - Phrase de récupération (affichée UNE seule fois)";
                _phrase = new TextBox();
                _phrase.Multiline = true;
                _phrase.ReadOnly = true;
                _phrase.Dock = DockStyle.Top;
                _phrase.Height = 80;
                _phrase.Font = new Font("Consolas", 11f);
                _phrase.Text = _passphrase;
                _body.Controls.Add(_phrase);
                Label warn = Ui.Muted("Notez ces 12 mots sur papier et conservez-les hors de l'ordinateur.\r\n" +
                    "Ils permettent de rouvrir les données si la clé de ce poste est perdue.\r\n" +
                    "Ils ne seront plus jamais affichés par le logiciel.");
                warn.Dock = DockStyle.Top;
                warn.Height = 70;
                warn.ForeColor = Theme.Danger;
                _body.Controls.Add(warn);
                FlatButton copy = FlatButton.SecondaryBtn("Copier dans le presse-papiers");
                copy.Dock = DockStyle.Top;
                copy.Click += delegate { try { Clipboard.SetText(_passphrase); Ui.Notify("Phrase copiée."); } catch { } };
                _body.Controls.Add(copy);
                _noted = new CheckBox();
                _noted.Dock = DockStyle.Top;
                _noted.Text = "J'ai noté la phrase de récupération en lieu sûr";
                _noted.ForeColor = Theme.Text;
                _body.Controls.Add(_noted);
            }
            else if (_step == 4)
            {
                _stepTitle.Text = "Étape 5 sur 6 - Validation de la phrase";
                Label ask = Ui.Muted("Recopiez les mots demandés pour vérifier votre note :");
                ask.Dock = DockStyle.Top;
                _body.Controls.Add(ask);
                _word1 = Ui.Input();
                AddField("Mot n° " + (_idx1 + 1), _word1);
                _word2 = Ui.Input();
                AddField("Mot n° " + (_idx2 + 1), _word2);
            }
            else if (_step == 5)
            {
                _stepTitle.Text = "Étape 6 sur 6 - Options de démarrage";
                _sample = new CheckBox();
                _sample.Text = "Installer le catalogue d'exemple (25 produits courants, prix à 0 € à renseigner)";
                _sample.Checked = true;
                _sample.Dock = DockStyle.Top;
                _sample.ForeColor = Theme.Text;
                _sample.Height = 40;
                _body.Controls.Add(_sample);
                _inbox = Ui.Input();
                _inbox.Text = "";
                AddField("Dossier de réception des scans (facultatif, modifiable plus tard)", _inbox);
                FlatButton browse = FlatButton.SecondaryBtn("Parcourir…");
                browse.Dock = DockStyle.Top;
                browse.Click += delegate
                {
                    using (FolderBrowserDialog d = new FolderBrowserDialog())
                    {
                        d.Description = "Dossier surveillé des scans entrants";
                        if (d.ShowDialog(this) == DialogResult.OK) _inbox.Text = d.SelectedPath;
                    }
                };
                _body.Controls.Add(browse);
                Label fin = Ui.Muted("« Terminer » crée le coffre chiffré, le compte gérant et enregistre les réglages.");
                fin.Dock = DockStyle.Bottom;
                _body.Controls.Add(fin);
            }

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
