// Établi — AGPL-3.0
// Parametres : laboratoire, utilisateurs, sauvegardes, licence, journal
// d'audit, RGPD, archives, import de reprise, a propos.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Etabli
{
    public class SettingsPage : UserControl
    {
        private UiTabControl _tabs;
        private Dictionary<string, TextBox> _lab = new Dictionary<string, TextBox>();
        private DataGridView _usersGrid, _auditGrid, _backupsGrid, _sitesGrid;
        private List<User> _userList = new List<User>();
        private List<BackupInfo> _backupList = new List<BackupInfo>();
        private TextBox _auditFilter;
        private ComboBox _themeCombo;
        private bool _loadingTheme;

        public SettingsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            Label settingsSub;
            Panel top = Ui.PageHeader("Paramètres", "", out settingsSub);

            _tabs = new UiTabControl();
            _tabs.Name = "settings.tabs";
            _tabs.Dock = DockStyle.Fill;
            _tabs.Font = Theme.BodyFont;

            BuildLabTab();
            BuildUsersTab();
            BuildBackupTab();
            BuildLicenseTab();
            BuildAuditTab();
            BuildRgpdTab();
            BuildArchiveTab();
            BuildImportTab();
            BuildAtelierTab();
            BuildAboutTab();

            Ui.Stack(this, _tabs, new Control[] { top }, null);

            RefreshData();
        }

        // ---------------- laboratoire ----------------

        private void BuildLabTab()
        {
            TabPage tp = new TabPage("Laboratoire");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.AutoScroll = true;
            body.Padding = new Padding(20, 14, 20, 14);
            body.BackColor = Theme.Bg;

            FlowLayoutPanel saveBar = new FlowLayoutPanel();
            saveBar.Dock = DockStyle.Bottom;
            saveBar.Height = 52;
            saveBar.Padding = new Padding(12, 8, 12, 8);
            saveBar.FlowDirection = FlowDirection.RightToLeft;
            saveBar.BackColor = Theme.Bg;
            FlatButton save = FlatButton.PrimaryBtn("Enregistrer");
            save.Click += delegate { SaveLab(); };
            saveBar.Controls.Add(save);
            Ui.Stack(tp, body, null, new Control[] { saveBar });

            List<Control> rows = new List<Control>();
            _themeCombo = Ui.Combo();
            _themeCombo.Name = "settings.theme";
            _themeCombo.AccessibleName = "Apparence (thème du poste)";
            _themeCombo.Items.Add("Clair");
            _themeCombo.Items.Add("Sombre");
            _themeCombo.Items.Add("Système (Windows)");
            _themeCombo.SelectedIndexChanged += delegate
            {
                if (_loadingTheme) return;
                string mode = "clair";
                if (_themeCombo.SelectedIndex == 1) mode = "sombre";
                else if (_themeCombo.SelectedIndex == 2) mode = "systeme";
                Theme.SaveUserPref(mode, Theme.SidebarCollapsed);
            };
            rows.Add(Ui.Field("Apparence (thème du poste)", _themeCombo));
            rows.Add(MakeLabField("Raison sociale", "RaisonSociale"));
            rows.Add(MakeLabField("Forme juridique", "FormeJuridique"));
            rows.Add(MakeLabField("Capital (si société)", "Capital"));
            rows.Add(MakeLabField("SIRET", "Siret"));
            rows.Add(MakeLabField("Adresse", "Adresse"));
            rows.Add(MakeLabField("Code postal", "CodePostal"));
            rows.Add(MakeLabField("Ville", "Ville"));
            rows.Add(MakeLabField("Téléphone", "Telephone"));
            rows.Add(MakeLabField("Email", "Email"));
            rows.Add(MakeLabField("N° d'activité ANSM (simple rappel affiché sur la déclaration)", "NumeroAnsm"));
            rows.Add(MakeLabField("Date de déclaration ANSM (yyyy-mm-dd)", "DateDeclarationAnsm"));
            rows.Add(MakeLabField("Responsable MDR (identifiant utilisateur)", "ResponsableMdr"));
            rows.Add(MakeLabField("Dossier de réception des scans (inbox)", "DossierInbox"));
            rows.Add(MakeLabField("Régime TVA par défaut (exonere_261_4_1|normal|franchise_293b)", "RegimeTvaDefaut"));
            rows.Add(MakeLabField("Texte des pénalités de retard", "TextePenalitesRetard"));
            rows.Add(MakeLabField("Indemnité de recouvrement (€)", "IndemniteEur"));
            rows.Add(MakeLabField("Escompte (texte)", "EscompteTexte"));
            rows.Add(MakeLabField("Catégorie d'opération par défaut", "CategorieOperationDefaut"));
            rows.Add(MakeLabField("Conservation par défaut (années, 10 ou 15 si implantable)", "ConservationAnsDefaut"));
            rows.Add(MakeLabField("Confidentialité patient : code | nom", "ConfidentialitePatient"));
            rows.Add(MakeLabField("Délai de paiement par défaut (jours)", "JoursPaiementDefaut"));
            rows.Add(MakeLabField("Verrouillage de session après (minutes, 0 = jamais)", "SessionLockMinutes"));
            rows.Add(MakeLabField("Archivage des travaux livrés depuis (mois)", "ArchiveApresMois"));
            rows.Add(MakeLabField("Dossier des sauvegardes (vide = dossier données/backups)", "BackupFolder"));
            rows.Add(MakeLabField("Fichiers inbox après import : deplacer | supprimer", "InboxMoveMode"));

            Label sitesTitle = Ui.Caption("Sites de fabrication (alimentent la déclaration de conformité)", true, 10f);
            sitesTitle.Padding = new Padding(0, 12, 0, 4);
            rows.Add(sitesTitle);
            _sitesGrid = new DataGridView();
            UiGrid.Setup(_sitesGrid);
            _sitesGrid.Height = 140;
            _sitesGrid.Columns.Add("n", "Nom");
            _sitesGrid.Columns.Add("a", "Adresse");
            _sitesGrid.Columns.Add("p", "Pays");
            _sitesGrid.AllowUserToAddRows = true;
            _sitesGrid.AllowUserToDeleteRows = true;
            _sitesGrid.ReadOnly = false;
            _sitesGrid.Columns[2].ReadOnly = false;
            rows.Add(_sitesGrid);

            Ui.Form(body, rows.ToArray());
        }

        private Panel MakeLabField(string label, string key)
        {
            TextBox box = Ui.Input();
            _lab[key] = box;
            return Ui.Field(label, box);
        }

        private void SaveLab()
        {
            try
            {
                Store.EnsureCan("settings.write");
                LabSettings s = Store.Data.Settings;
                s.RaisonSociale = _lab["RaisonSociale"].Text.Trim();
                s.FormeJuridique = _lab["FormeJuridique"].Text.Trim();
                s.Capital = _lab["Capital"].Text.Trim();
                s.Siret = _lab["Siret"].Text.Trim();
                s.Adresse = _lab["Adresse"].Text.Trim();
                s.CodePostal = _lab["CodePostal"].Text.Trim();
                s.Ville = _lab["Ville"].Text.Trim();
                s.Telephone = _lab["Telephone"].Text.Trim();
                s.Email = _lab["Email"].Text.Trim();
                s.NumeroAnsm = _lab["NumeroAnsm"].Text.Trim();
                s.DateDeclarationAnsm = _lab["DateDeclarationAnsm"].Text.Trim();
                s.ResponsableMdr = _lab["ResponsableMdr"].Text.Trim();
                s.DossierInbox = _lab["DossierInbox"].Text.Trim();
                s.RegimeTvaDefaut = _lab["RegimeTvaDefaut"].Text.Trim();
                s.TextePenalitesRetard = _lab["TextePenalitesRetard"].Text.Trim();
                s.EscompteTexte = _lab["EscompteTexte"].Text.Trim();
                s.CategorieOperationDefaut = _lab["CategorieOperationDefaut"].Text.Trim();
                s.ConfidentialitePatient = _lab["ConfidentialitePatient"].Text.Trim();
                s.BackupFolder = _lab["BackupFolder"].Text.Trim();
                s.InboxMoveMode = _lab["InboxMoveMode"].Text.Trim();
                int indem;
                int.TryParse(_lab["IndemniteEur"].Text.Trim(), out indem);
                s.IndemniteRecouvrementCents = (indem <= 0 ? 40 : indem) * 100;
                int cons;
                if (int.TryParse(_lab["ConservationAnsDefaut"].Text.Trim(), out cons) && cons >= 1) s.ConservationAnsDefaut = cons;
                int jours;
                if (int.TryParse(_lab["JoursPaiementDefaut"].Text.Trim(), out jours)) s.JoursPaiementDefaut = jours;
                int lockMin;
                if (int.TryParse(_lab["SessionLockMinutes"].Text.Trim(), out lockMin)) s.SessionLockMinutes = lockMin;
                int arch;
                if (int.TryParse(_lab["ArchiveApresMois"].Text.Trim(), out arch) && arch >= 1) s.ArchiveApresMois = arch;

                // sites de fabrication depuis la grille
                List<SiteFab> sites = new List<SiteFab>();
                foreach (DataGridViewRow row in _sitesGrid.Rows)
                {
                    if (row.IsNewRow) continue;
                    string nom = Convert.ToString(row.Cells[0].Value);
                    if (string.IsNullOrEmpty(nom)) continue;
                    SiteFab sf = new SiteFab();
                    sf.Nom = nom.Trim();
                    sf.Adresse = Convert.ToString(row.Cells[1].Value) ?? "";
                    sf.Pays = (Convert.ToString(row.Cells[2].Value) ?? "").Trim();
                    if (sf.Pays.Length == 0) sf.Pays = "France";
                    sites.Add(sf);
                }
                s.SitesFabrication = sites;

                Store.Audit("settings.write", "settings", "", "Paramètres du laboratoire enregistrés.");
                Store.Save();
                Ui.Notify("Paramètres enregistrés.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshData();
        }

        // ---------------- utilisateurs ----------------

        private void BuildUsersTab()
        {
            TabPage tp = new TabPage("Utilisateurs");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            _usersGrid = new DataGridView();
            UiGrid.Setup(_usersGrid);
            _usersGrid.Columns.Add("l", "Identifiant");
            _usersGrid.Columns.Add("n", "Nom affiché");
            _usersGrid.Columns.Add("r", "Rôle");
            _usersGrid.Columns.Add("i", "Initiales");
            _usersGrid.Columns.Add("a", "Actif");

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(8, 6, 8, 6);
            FlatButton add = FlatButton.PrimaryBtn("Nouvel utilisateur…");
            add.Click += delegate { AddUser(); };
            FlatButton pass = FlatButton.SecondaryBtn("Changer le mot de passe…");
            pass.Click += delegate { ChangePassword(); };
            FlatButton deact = FlatButton.DangerBtn("Désactiver…");
            deact.Click += delegate { DeactivateSelected(); };
            FlatButton mypass = FlatButton.GhostBtn("Mon mot de passe…");
            mypass.Click += delegate { ChangeMyPassword(); };
            bar.Controls.Add(add);
            bar.Controls.Add(pass);
            bar.Controls.Add(deact);
            bar.Controls.Add(mypass);
            Ui.Stack(tp, _usersGrid, new Control[] { bar }, null);
        }

        private void AddUser()
        {
            using (Form f = BuildAddUserDialog())
            {
                f.ShowDialog(this);
            }
            RefreshData();
        }

        internal Form BuildAddUserDialog()
        {
            Form f = new TvForm();
            f.Text = "Nouvel utilisateur";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.BackColor = Theme.Bg;
            f.ClientSize = new Size(480, 480);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.AutoScroll = true;
            body.Padding = new Padding(16, 12, 16, 8);

            TextBox login = Ui.Input();
            login.Name = "settings.user.login";
            TextBox name = Ui.Input();
            name.Name = "settings.user.name";
            ComboBox role = Ui.Combo();
            role.Name = "settings.user.role";
            role.Items.Add("technicien");
            role.Items.Add("secretariat");
            role.Items.Add("lecture");
            role.Items.Add("gerant");
            role.SelectedIndex = 0;
            TextBox initials = Ui.Input();
            initials.Name = "settings.user.initials";
            TextBox p1 = Ui.Input();
            p1.Name = "settings.user.pass1";
            p1.UseSystemPasswordChar = true;
            TextBox p2 = Ui.Input();
            p2.Name = "settings.user.pass2";
            p2.UseSystemPasswordChar = true;
            Label strength = Ui.Muted("");
            strength.Name = "settings.user.strength";
            p1.TextChanged += delegate
            {
                string issue = Store.PasswordIssue(p1.Text);
                strength.Text = issue.Length == 0 ? "Robustesse : suffisante." : issue;
                strength.ForeColor = issue.Length == 0 ? Theme.OkText : Theme.DangerText;
            };
            Ui.Form(body,
                Ui.Field("Identifiant :", login),
                Ui.Field("Nom affiché :", name),
                Ui.Field("Rôle :", role),
                Ui.Field("Initiales :", initials),
                Ui.Field("Mot de passe :", p1),
                Ui.Field("Confirmation :", p2),
                strength);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Bottom;
            row.Height = 50;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(10, 8, 10, 8);
            row.BackColor = Theme.Bg;
            FlatButton ok = FlatButton.PrimaryBtn("Créer");
            ok.Name = "settings.user.ok";
            ok.Click += delegate
            {
                try
                {
                    if (p1.Text != p2.Text) throw new Exception("Les mots de passe ne correspondent pas.");
                    Store.CreateUser(login.Text.Trim(), name.Text.Trim(), role.Text, p1.Text, initials.Text.Trim().ToUpperInvariant());
                    Ui.Notify("Utilisateur créé.");
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                }
                catch (Exception ex) { Ui.Error(f, ex.Message); }
            };
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Name = "settings.user.cancel";
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(cancel);
            Ui.Stack(f, body, null, new Control[] { row });
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            return f;
        }

        private void ChangePassword()
        {
            User u = SelectedUser();
            if (u == null) return;
            string p1 = WorkForm.PromptText(this, "Changer le mot de passe", "Nouveau mot de passe pour " + u.DisplayName + " :");
            if (p1 == null) return;
            try
            {
                Store.SaveUserPassword(u, p1);
                Ui.Notify("Mot de passe changé.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }

        private void ChangeMyPassword()
        {
            if (Store.CurrentUser == null) return;
            using (Form f = BuildChangeOwnPasswordDialog())
            {
                f.ShowDialog(this);
            }
        }

        internal Form BuildChangeOwnPasswordDialog()
        {
            Form f = new TvForm();
            f.Text = "Mon mot de passe";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.BackColor = Theme.Bg;
            f.ClientSize = new Size(460, 340);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.AutoScroll = true;
            body.Padding = new Padding(16, 12, 16, 8);

            TextBox cur = Ui.Input();
            cur.Name = "settings.mypass.current";
            cur.UseSystemPasswordChar = true;
            TextBox p1 = Ui.Input();
            p1.Name = "settings.mypass.new";
            p1.UseSystemPasswordChar = true;
            TextBox p2 = Ui.Input();
            p2.Name = "settings.mypass.confirm";
            p2.UseSystemPasswordChar = true;

            Label strength = Ui.Muted("8 caractères minimum (minuscules, majuscules, chiffres).");
            strength.Name = "settings.mypass.strength";
            Label err = Ui.Muted("");
            err.Name = "settings.mypass.error";
            err.ForeColor = Theme.DangerText;
            err.AutoSize = true;

            p1.TextChanged += delegate
            {
                string issue = Store.PasswordIssue(p1.Text);
                strength.Text = issue.Length == 0 ? "Robustesse : suffisante." : issue;
                strength.ForeColor = issue.Length == 0 ? Theme.OkText : Theme.DangerText;
                err.Text = "";
            };

            Ui.Form(body,
                Ui.Field("Mot de passe actuel :", cur),
                Ui.Field("Nouveau mot de passe :", p1),
                Ui.Field("Confirmation :", p2),
                strength,
                err);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Bottom;
            row.Height = 50;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(10, 8, 10, 8);
            row.BackColor = Theme.Bg;
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Name = "settings.mypass.ok";
            ok.Click += delegate
            {
                try
                {
                    Store.ChangeOwnPassword(cur.Text, p1.Text, p2.Text);
                    Ui.Notify("Mot de passe changé.");
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                }
                catch (Exception ex)
                {
                    err.Text = ex.Message;
                }
            };
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Name = "settings.mypass.cancel";
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(cancel);
            Ui.Stack(f, body, null, new Control[] { row });
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            return f;
        }

        private void DeactivateSelected()
        {
            User u = SelectedUser();
            if (u == null) return;
            if (u.Id == Store.CurrentUser.Id) { Ui.Error(this, "Impossible de désactiver votre propre compte."); return; }
            if (!Ui.ConfirmTyped(this, "Désactiver l'utilisateur ?", "L'utilisateur " + u.DisplayName +
                " ne pourra plus ouvrir de session. Ses travaux et audits sont conservés.", u.DisplayName)) return;
            try
            {
                Store.DeactivateUser(u);
                Ui.Notify("Utilisateur désactivé.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshData();
        }

        private User SelectedUser()
        {
            if (_usersGrid.CurrentRow == null) { Ui.Error(this, "Sélectionnez un utilisateur."); return null; }
            return _userList[_usersGrid.CurrentRow.Index];
        }

        // ---------------- sauvegardes ----------------

        private void BuildBackupTab()
        {
            TabPage tp = new TabPage("Sauvegardes");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            _backupsGrid = new DataGridView();
            _backupsGrid.Name = "settings.backups.grid";
            UiGrid.Setup(_backupsGrid);
            _backupsGrid.Columns.Add("n", "Fichier");
            _backupsGrid.Columns.Add("k", "Type");
            _backupsGrid.Columns.Add("d", "Date");
            _backupsGrid.Columns.Add("s", "Taille");

            FlowLayoutPanel bar = Ui.Toolbar();
            FlatButton create = FlatButton.PrimaryBtn("Sauvegarder maintenant");
            create.Name = "settings.backup.now";
            create.Click += delegate
            {
                try
                {
                    string p = BackupEngine.CreateBackup(BackupFolder(), "manuel");
                    Ui.Notify("Sauvegarde chiffrée créée : " + Path.GetFileName(p));
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
                RefreshData();
            };
            _restoreBtn = FlatButton.SecondaryBtn("Restaurer…");
            _restoreBtn.Name = "settings.backup.restore";
            _restoreBtn.Click += delegate { RestoreSelected(); };
            // 1.1.0 : §3.4 — export d'une sauvegarde vers un dossier choisi (clé USB, disque externe).
            FlatButton export = FlatButton.SecondaryBtn("Exporter une sauvegarde vers…");
            export.Name = "settings.backup.export";
            export.Click += delegate { ExportSelected(); };
            bar.Controls.Add(create);
            bar.Controls.Add(_restoreBtn);
            bar.Controls.Add(export);

            Label hint = Ui.Muted("Rotation 7 quotidiennes / 4 hebdo / 12 mensuelles. Les sauvegardes sont chiffrées (conteneur + fichiers + archives). " +
                "Toutes les sauvegardes restent locales : aucune n'est envoyée sur Internet.");
            hint.AutoSize = true;
            hint.Padding = new Padding(8, 4, 8, 6);
            Ui.Stack(tp, _backupsGrid, new Control[] { bar }, new Control[] { hint });
        }

        private FlatButton _restoreBtn;
        private ToolTip _restoreTip = new ToolTip();

        private string BackupFolder()
        {
            string f = Store.Data.Settings.BackupFolder;
            if (string.IsNullOrEmpty(f)) return Store.BackupDir;
            return f;
        }

        private void RestoreSelected()
        {
            string why;
            if (!BackupEngine.CanRestore(out why)) { Ui.Error(this, why); return; }
            if (_backupsGrid.CurrentRow == null) { Ui.Error(this, "Sélectionnez une sauvegarde."); return; }
            BackupInfo b = _backupList[_backupsGrid.CurrentRow.Index];
            // 1.1.0 : §3.4 — confirmation tapée obligatoire (refus si le texte est
            // inexact) et instantané de sécurité créé automatiquement avant
            // toute restauration (voir BackupEngine.Restore).
            if (!Ui.ConfirmTyped(this, "Restaurer la sauvegarde ?",
                "La restauration remplace les données actuelles par la sauvegarde " + Path.GetFileName(b.Path) + ".\r\n" +
                "Un instantané de l'état actuel est créé automatiquement avant l'opération.\r\n" +
                "Fermez les autres postes avant de continuer.", "CONFIRMER")) return;
            try
            {
                BackupEngine.Restore(b.Path);
                Ui.Notify("Restauration terminée : les données ont été rechargées.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshData();
        }

        // 1.1.0 : §3.4 — copie horodatée d'une sauvegarde vers un dossier choisi
        // (clé USB, disque externe). Tout reste local : aucun envoi sur Internet.
        internal static string ExportBackupCopy(string sourcePath, string targetFolder)
        {
            if (string.IsNullOrEmpty(targetFolder))
                throw new Exception("Choisissez un dossier d'export.");
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
                throw new Exception("Sauvegarde introuvable sur le disque.");
            Directory.CreateDirectory(targetFolder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string dest = Path.Combine(targetFolder, "etabli-sauvegarde-" + stamp + AppInfo.BackupExt);
            int dup = 2;
            while (File.Exists(dest))
            {
                dest = Path.Combine(targetFolder, "etabli-sauvegarde-" + stamp + "-" + dup + AppInfo.BackupExt);
                dup++;
            }
            File.Copy(sourcePath, dest, false);
            return dest;
        }

        private void ExportSelected()
        {
            if (_backupsGrid.CurrentRow == null) { Ui.Error(this, "Sélectionnez une sauvegarde à exporter."); return; }
            BackupInfo b = _backupList[_backupsGrid.CurrentRow.Index];
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "Dossier d'export de la sauvegarde (clé USB, disque externe)";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string dest = ExportBackupCopy(b.Path, d.SelectedPath);
                    Ui.Notify(this, "Sauvegarde exportée : " + Path.GetFileName(dest) + ".");
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }

        // ---------------- licence ----------------

        private TextBox _licBox;

        // 1.1.0 : §3.3 — état exact affiché dans l'onglet Licence, calculé
        // depuis l'état licence (essai, courtoisie, lecture seule, active).
        internal static string LicenseStatusText()
        {
            if (LicenseState.ClockAhead || LicenseState.ClockInconsistent)
                return LicenseState.StatusText();
            switch (LicenseState.Mode)
            {
                case "licensed":
                    if (LicenseState.Current != null)
                    {
                        DateTime expiry;
                        if (LicenseState.TryParseIsoDate(LicenseState.Current.Expiry, out expiry))
                        {
                            string cabinet = LicenseState.Current.Cabinet == null ? "" : LicenseState.Current.Cabinet.Trim();
                            return "Licence active jusqu'au " + expiry.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) +
                                (cabinet.Length > 0 ? " - " + cabinet : "");
                        }
                    }
                    return "Licence active";
                case "trial":
                    {
                        int n = LicenseState.DaysLeft;
                        return "Essai : " + n + (n > 1 ? " jours restants" : " jour restant");
                    }
                case "grace":
                    {
                        int n = LicenseState.DaysLeft;
                        return "Période de courtoisie : " + n + (n > 1 ? " jours" : " jour");
                    }
                default:
                    return "Lecture seule - vos données restent consultables et exportables";
            }
        }

        // Traduit le motif technique du refus en message français clair,
        // sans jargon (§3.3 : erreurs précises, aucune exception brute).
        private static string FriendlyLicenseError()
        {
            string e = LicenseCrypto.LastError == null ? "" : LicenseCrypto.LastError;
            if (e.Length == 0)
                return "Fichier de licence refusé. Utilisez le fichier fourni par l'éditeur, sans le modifier.";
            if (e.IndexOf("incomplet", StringComparison.Ordinal) >= 0)
                return "Le fichier de licence est incomplet ou illisible : copiez ou importez le fichier fourni par l'éditeur, sans le modifier.";
            if (e.IndexOf("illisible", StringComparison.Ordinal) >= 0 || e.IndexOf("En-tête", StringComparison.Ordinal) >= 0)
                return "Ce fichier est illisible : ce n'est pas un fichier de licence Établi valide.";
            if (e.IndexOf("Signature", StringComparison.Ordinal) >= 0)
                return "Signature invalide : cette licence n'a pas été émise pour ce logiciel. Demandez un fichier neuf à l'éditeur.";
            if (e == LicenseCrypto.NoKeyMessage)
                return "Cette version ne peut pas vérifier les licences : contactez le support de l'éditeur.";
            if (e.IndexOf("Clé de vérification", StringComparison.Ordinal) >= 0)
                return "Cette version ne peut pas vérifier les licences : contactez le support de l'éditeur.";
            return "Fichier de licence refusé. Utilisez le fichier fourni par l'éditeur, sans le modifier.";
        }

        // 1.1.0 : §3.3 — validation UNIQUE des deux voies d'activation
        // (contenu collé ou fichier .etlic importé). Aucune duplication.
        // verifyKeyXml : uniquement pour les tests automatisés (clé de test) ;
        // null => clé de vérification du logiciel.
        internal static string ActivateLicenseContent(string content, string verifyKeyXml)
        {
            string key = verifyKeyXml != null ? verifyKeyXml : LicenseCrypto.PublicKeyXml;
            if (content == null) content = "";
            content = content.Trim();
            if (content.Length == 0)
                throw new Exception("Collez ou importez d'abord le contenu du fichier de licence.");
            LicenseInfo info = LicenseCrypto.ParseAndVerify(content, key);
            if (info == null)
                throw new Exception(FriendlyLicenseError());
            DateTime expiry;
            if (!LicenseState.TryParseIsoDate(info.Expiry, out expiry))
                throw new Exception("La date de validité de cette licence est illisible. Demandez un nouveau fichier à l'éditeur.");
            if (expiry.Date < Clock.Now().Date)
                throw new Exception("Cette licence a expiré le " + expiry.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) +
                    ". Contactez l'éditeur pour la renouveler.");
            string lab = Store.Data.Settings.RaisonSociale == null ? "" : Store.Data.Settings.RaisonSociale.Trim();
            string cabinet = info.Cabinet == null ? "" : info.Cabinet.Trim();
            if (lab.Length > 0 && cabinet.Length > 0 && Store.Normalize(lab) != Store.Normalize(cabinet))
                throw new Exception("Cette licence a été émise pour un autre cabinet (« " + cabinet +
                    " »). Elle ne peut pas être activée pour ce laboratoire.");
            File.WriteAllText(LicenseState.LicensePath, content, Encoding.UTF8);
            LicenseState.Evaluate(key);
            return cabinet;
        }

        // Active le contenu de la zone de collage : même validation que la voie
        // d'import de fichier (les deux boutons passent par ActivateLicenseContent).
        internal void PerformActivate(string verifyKeyXml)
        {
            try
            {
                string cabinet = ActivateLicenseContent(_licBox.Text, verifyKeyXml);
                _licBox.Text = "";
                Ui.Notify(this, "Licence activée" + (cabinet.Length > 0 ? " : " + cabinet : "") + ".");
                RefreshData();
                MainForm mf = FindForm() as MainForm;
                if (mf != null) mf.UpdateStatus();
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }

        private void BuildLicenseTab()
        {
            TabPage tp = new TabPage("Licence");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(24);
            body.AutoScroll = true;
            body.BackColor = Theme.Bg;
            tp.Controls.Add(body);

            Label stateCap = Ui.Muted("État de la licence :");
            stateCap.AutoSize = true;

            Label status = Ui.Caption("", true, 12f);
            status.AutoSize = true;
            status.Name = "licStatus";

            Label price = Ui.Muted("Tarif : " + AppInfo.PriceText + ". Après l'essai et la période de courtoisie, " +
                "le logiciel passe en lecture seule : vos données et vos exports restent toujours accessibles.");
            price.AutoSize = true;
            price.Name = "licPrice";

            // Voie (a) : coller le contenu d'un fichier .etlic.
            Label pasteLbl = Ui.Muted("Collez ici le contenu du fichier de licence (.etlic) reçu de l'éditeur, ou importez directement le fichier ci-dessous :");
            pasteLbl.AutoSize = true;
            pasteLbl.Padding = new Padding(0, 4, 0, 2);
            _licBox = new TextBox();
            _licBox.Name = "settings.license.input";
            _licBox.Multiline = true;
            _licBox.Height = 110;
            _licBox.Font = Theme.MonoFont;
            _licBox.BackColor = Theme.Panel;
            _licBox.ForeColor = Theme.Text;
            _licBox.BorderStyle = BorderStyle.FixedSingle;

            // Voie (b) : importer le fichier .etlic. Les deux voies sont
            // côte à côte et aboutissent à la même validation
            // (ActivateLicenseContent, aucune duplication de logique).
            FlowLayoutPanel paths = Ui.Toolbar();
            paths.Padding = new Padding(0, 6, 0, 0);
            FlatButton activate = FlatButton.PrimaryBtn("Activer");
            activate.Name = "settings.license.activate";
            activate.Click += delegate { PerformActivate(null); };
            FlatButton fromFile = FlatButton.SecondaryBtn("Importer un fichier .etlic…");
            fromFile.Name = "settings.license.importfile";
            fromFile.Click += delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Filter = "Licence Établi (*.etlic;*.txt)|*.etlic;*.txt|Tous les fichiers (*.*)|*.*";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        _licBox.Text = File.ReadAllText(d.FileName, Encoding.UTF8);
                    }
                    catch (Exception)
                    {
                        Ui.Error(this, "Le fichier de licence est illisible : vérifiez que vous avez bien reçu le fichier .etlic de l'éditeur.");
                        return;
                    }
                    PerformActivate(null);
                }
            };
            paths.Controls.Add(activate);
            paths.Controls.Add(fromFile);

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(0, 10, 0, 0);
            FlatButton buy = FlatButton.PrimaryBtn("Acheter une licence");
            buy.Name = "settings.license.buy";
            buy.Visible = PublisherContact.BuyUrl.Length > 0;
            buy.Click += delegate { Shell.Open(PublisherContact.BuyUrl); };
            FlatButton support = FlatButton.SecondaryBtn("Contacter le support");
            support.Name = "settings.license.support";
            support.Visible = PublisherContact.SupportEmail.Length > 0;
            support.Click += delegate { Shell.Open("mailto:" + PublisherContact.SupportEmail); };
            FlatButton resetDates = FlatButton.SecondaryBtn("Réinitialiser le suivi de dates…");
            resetDates.Name = "settings.license.resetDates";
            resetDates.Visible = Store.CurrentUser != null && Store.CurrentUser.Role == "gerant";
            resetDates.Click += delegate { PromptResetTrialTracking(); };
            bar.Controls.Add(buy);
            bar.Controls.Add(support);
            bar.Controls.Add(resetDates);

            if (!string.IsNullOrEmpty(LicenseState.SharedClockWarning))
            {
                Label warn = Ui.Muted(LicenseState.SharedClockWarning);
                warn.ForeColor = Theme.WarnText;
                warn.AutoSize = true;
                Ui.Form(body, stateCap, status, price, pasteLbl, _licBox, paths, warn, bar);
            }
            else
            {
                Ui.Form(body, stateCap, status, price, pasteLbl, _licBox, paths, bar);
            }
        }

        private void PromptResetTrialTracking()
        {
            if (PromptResetTrialTracking(this)) RefreshData();
        }

        public static bool PromptResetTrialTracking(Control owner)
        {
            string phrase = WorkForm.PromptText(owner, "Phrase de récupération",
                "Saisissez la phrase de récupération de 12 mots :");
            if (string.IsNullOrEmpty(phrase)) return false;
            try
            {
                LicenseState.ResetTrialTracking(phrase);
                Ui.Notify("Suivi de dates réinitialisé.");
                MainForm mf = owner != null ? (owner.FindForm() as MainForm) : null;
                if (mf != null) mf.UpdateStatus();
                return true;
            }
            catch (Exception ex)
            {
                Ui.Error(owner, ex.Message);
                return false;
            }
        }

        // ---------------- audit ----------------

        private void BuildAuditTab()
        {
            TabPage tp = new TabPage("Journal d'audit");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            _auditGrid = new DataGridView();
            _auditGrid.Name = "settings.audit.grid";
            UiGrid.Setup(_auditGrid);
            _auditGrid.Columns.Add("d", "Date");
            _auditGrid.Columns.Add("u", "Utilisateur");
            _auditGrid.Columns.Add("a", "Action");
            _auditGrid.Columns.Add("c", "Cible");
            _auditGrid.Columns.Add("x", "Détail");
            _auditGrid.Columns.Add("h", "Hash");

            FlowLayoutPanel bar = Ui.Toolbar();
            Label l = Ui.Muted("Filtre :");
            l.AutoSize = true;
            l.Margin = new Padding(0, 8, 4, 0);
            _auditFilter = Ui.Input();
            _auditFilter.Width = 240;
            Ui.SetPlaceholder(_auditFilter, "Filtrer l'audit…");
            _auditFilter.TextChanged += delegate { FillAudit(); };
            FlatButton verify = FlatButton.SecondaryBtn("Vérifier la chaîne");
            verify.Click += delegate
            {
                int brokenAt;
                if (Store.VerifyAuditChain(out brokenAt)) Ui.Notify("Chaîne d'audit intacte (" + Store.Data.Audit.Count + " entrées).");
                else Ui.Error(this, "Chaîne rompue à l'entrée n° " + brokenAt + ".");
            };
            FlatButton export = FlatButton.GhostBtn("Exporter (CSV)…");
            export.Click += delegate { ExportAudit(); };
            bar.Controls.Add(l);
            bar.Controls.Add(_auditFilter);
            bar.Controls.Add(verify);
            bar.Controls.Add(export);

            Ui.Stack(tp, _auditGrid, new Control[] { bar }, null);
        }

        private void FillAudit()
        {
            _auditGrid.Rows.Clear();
            string term = Store.Normalize(_auditFilter.Text.Trim());
            List<AuditEntry> entries = Store.Data.Audit;
            for (int i = entries.Count - 1; i >= 0 && _auditGrid.Rows.Count < 2000; i--)
            {
                AuditEntry a = entries[i];
                if (term.Length > 0 &&
                    !Store.Normalize(a.Action).Contains(term) &&
                    !Store.Normalize(a.Detail).Contains(term) &&
                    !Store.Normalize(a.UserName).Contains(term) &&
                    !Store.Normalize(a.Cible).Contains(term)) continue;
                _auditGrid.Rows.Add(UiGrid.DateFr(a.Utc), a.UserName, a.Action, a.Cible, a.Detail, a.Hash.Substring(0, Math.Min(12, a.Hash.Length)) + "…");
            }
        }

        private void ExportAudit()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.FileName = "audit-" + Clock.Today() + ".csv";
                d.Filter = "CSV (*.csv)|*.csv";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.Append("Seq;Utc;Utilisateur;Action;Cible;Entite;Detail;Hash\r\n");
                foreach (AuditEntry a in Store.Data.Audit)
                {
                    sb.Append(a.Seq + ";" + a.Utc + ";" + Store.CsvQuote(a.UserName) + ";" + a.Action + ";" + a.Cible + ";" +
                        a.EntityId + ";" + Store.CsvQuote(a.Detail) + ";" + a.Hash + "\r\n");
                }
                File.WriteAllText(d.FileName, sb.ToString(), Encoding.UTF8);
                Ui.Notify("Journal exporté (sortie volontaire).");
                Shell.Open(d.FileName);
            }
        }

        // ---------------- RGPD ----------------

        private void BuildRgpdTab()
        {
            TabPage tp = new TabPage("RGPD");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(24);
            body.AutoScroll = true;
            body.BackColor = Theme.Bg;
            tp.Controls.Add(body);

            Label intro = Ui.Muted("Export des données d'un patient et anonymisation. L'anonymisation est refusée tant que la " +
                "durée de conservation MDR d'un de ses travaux n'est pas écoulée (l'obligation légale prime). " +
                "Ce logiciel n'héberge aucune donnée de santé à distance : tout reste sur vos postes et sauvegardes. " +
                "À valider avec votre conseil juridique ou votre fédération (UNPPD).");
            intro.AutoSize = true;

            TextBox patient = Ui.Input();
            patient.Name = "settings.rgpd.patient";

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(0, 6, 0, 0);
            FlatButton export = FlatButton.PrimaryBtn("Exporter le dossier du patient (CSV + pièces déchiffrées)…");
            export.Click += delegate { ExportPatientDossier(patient.Text.Trim()); };
            FlatButton anonym = FlatButton.DangerBtn("Anonymiser le patient…");
            anonym.Click += delegate { AnonymizePatient(patient.Text.Trim()); };
            bar.Controls.Add(export);
            bar.Controls.Add(anonym);

            FlowLayoutPanel purgeBar = Ui.Toolbar();
            purgeBar.Padding = new Padding(0, 8, 0, 0);
            FlatButton purge = FlatButton.SecondaryBtn("Purger les données MDR arrivées à échéance…");
            purge.Click += delegate
            {
                if (!Ui.ConfirmTyped(this, "Purger les données expirées ?",
                    "Les travaux dont la durée de conservation est écoulée seront supprimés définitivement (jamais les factures). " +
                    "Confirmation par saisie de : PURGER", "PURGER")) return;
                try
                {
                    int n = Store.PurgeExpiredWorkData();
                    Ui.Notify(n + " travail(x) purgé(s).");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            purgeBar.Controls.Add(purge);

            Ui.Form(body, intro, Ui.Field("Code ou nom du patient :", patient), bar, purgeBar);
        }

        private void ExportPatientDossier(string term)
        {
            if (term.Length == 0) { Ui.Error(this, "Indiquez un code (ex. P-00123) ou un nom."); return; }
            Patient p = null;
            foreach (Patient x in Store.Data.Patients)
            {
                if (string.Equals(x.Code, term, StringComparison.OrdinalIgnoreCase) ||
                    Store.Normalize(x.Nom) == Store.Normalize(term)) { p = x; break; }
            }
            if (p == null) { Ui.Error(this, "Patient introuvable."); return; }
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "Dossier d'export du dossier patient (contenu non chiffré)";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string zip = Pseudonymizer.ExportPatient(p.Id, d.SelectedPath);
                    Ui.Notify("Export créé : " + zip);
                    Shell.Open(d.SelectedPath);
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            }
        }

        private void AnonymizePatient(string term)
        {
            if (term.Length == 0) { Ui.Error(this, "Indiquez un code (ex. P-00123) ou un nom."); return; }
            Patient p = null;
            foreach (Patient x in Store.Data.Patients)
            {
                if (string.Equals(x.Code, term, StringComparison.OrdinalIgnoreCase) ||
                    Store.Normalize(x.Nom) == Store.Normalize(term)) { p = x; break; }
            }
            if (p == null) { Ui.Error(this, "Patient introuvable."); return; }
            if (!Ui.Confirm(this, "Anonymiser le patient ?", "Le nom, le prénom et les initiales de " +
                (p.Nom.Length > 0 ? p.Nom : p.Code) + " seront effacés. Le code patient (non nominatif) est conservé.", true)) return;
            try
            {
                Pseudonymizer.PseudonymizePatient(p.Id);
                Ui.Notify("Patient anonymisé.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }

        // ---------------- archives ----------------

        private void BuildArchiveTab()
        {
            TabPage tp = new TabPage("Archives");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(24);
            body.AutoScroll = true;
            body.BackColor = Theme.Bg;
            tp.Controls.Add(body);

            Label intro = Ui.Muted("Clôture annuelle : les travaux livrés depuis plus de " + Store.Data.Settings.ArchiveApresMois +
                " mois et facturés sont déplacés vers archive-AAAA.etdb (chiffré, lecture seule). " +
                "Ils restent consultables et imprimables, la recherche et les rappels de lots les couvrent toujours. " +
                "Opération atomique : en cas d'interruption rien ne change.");
            intro.AutoSize = true;

            TextBox year = Ui.Input();
            year.Text = (Clock.Now().Year - 1).ToString();

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(0, 6, 0, 0);
            FlatButton dry = FlatButton.SecondaryBtn("Simuler (rien n'écrit)");
            dry.Click += delegate
            {
                try
                {
                    int y = int.Parse(year.Text.Trim());
                    int n = Store.RunAnnualArchive(y, true);
                    Ui.Notify("Simulation : " + n + " travail(x) seraient archivés.");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            FlatButton run = FlatButton.PrimaryBtn("Archiver maintenant…");
            run.Click += delegate
            {
                try
                {
                    int y = int.Parse(year.Text.Trim());
                    if (!Ui.Confirm(this, "Lancer l'archivage " + y + " ?", "Les travaux éligibles seront déplacés vers l'archive annuelle (opération atomique).", false)) return;
                    int n = Store.RunAnnualArchive(y, false);
                    Ui.Notify(n + " travail(x) archivé(s).");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(dry);
            bar.Controls.Add(run);

            Ui.Form(body, intro, Ui.Field("Année à archiver (les travaux livrés cette année-là) :", year), bar);
        }

        // ---------------- import de reprise ----------------

        private void BuildImportTab()
        {
            TabPage tp = new TabPage("Import de reprise");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(20);
            body.AutoScroll = true;
            body.BackColor = Theme.Bg;
            tp.Controls.Add(body);

            Label intro = Ui.Muted("Import CSV (séparateur ; ou ,, UTF-8 ou ANSI, décimales à la virgule). " +
                "Aperçu sans écriture d'abord : aucune ligne en erreur, sinon rien n'est importé (tout-ou-rien).");
            intro.AutoSize = true;

            ComboBox kind = Ui.Combo();
            kind.Items.Add("clients");
            kind.Items.Add("prescripteurs");
            kind.Items.Add("catalogue");
            kind.Items.Add("materiaux");
            kind.Items.Add("lots");
            kind.SelectedIndex = 0;

            Label chosenLbl = Ui.Muted("Aucun fichier sélectionné.");
            chosenLbl.AutoSize = true;

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(0, 6, 0, 0);
            FlatButton pick = FlatButton.SecondaryBtn("Choisir un fichier CSV…");
            TextBox preview = new TextBox();
            pick.Click += delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Filter = "CSV (*.csv;*.txt)|*.csv;*.txt|Tous les fichiers (*.*)|*.*";
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        preview.Tag = Store.ReadTextSmart(d.FileName);
                        preview.Text = d.FileName;
                        chosenLbl.Text = "Fichier : " + Path.GetFileName(d.FileName);
                    }
                    catch (Exception ex) { Ui.Error(this, ex.Message); }
                }
            };

            FlatButton run = FlatButton.PrimaryBtn("Aperçu / Importer…");
            run.Click += delegate
            {
                string text = preview.Tag as string;
                if (text == null) { Ui.Error(this, "Choisissez d'abord un fichier CSV."); return; }
                try
                {
                    ImportPreview p = Store.ParseImportCsv(kind.Text, text);
                    if (p.Invalid > 0)
                    {
                        Ui.Error(this, p.Invalid + " ligne(s) en erreur sur " + p.Rows.Count + " :\r\n\r\n" + p.ErrorReport() +
                            "\r\nAucune écriture effectuée.");
                        return;
                    }
                    if (!Ui.Confirm(this, "Importer " + p.Valid + " ligne(s) ?", kind.Text + " : l'import est atomique et audité.", false)) return;
                    int n = Store.ApplyImport(kind.Text, p);
                    Ui.Notify(n + " ligne(s) importée(s).");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(pick);
            bar.Controls.Add(run);

            Ui.Form(body, intro, Ui.Field("Type de données à importer :", kind), chosenLbl, bar);
        }

        // ---------------- pointage atelier ----------------

        private void BuildAtelierTab()
        {
            TabPage tp = new TabPage("Atelier");
            tp.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tp);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(24);
            body.AutoScroll = true;
            body.BackColor = Theme.Bg;
            tp.Controls.Add(body);

            Label intro = Ui.Muted("Pointage atelier (postes légers) : chaque technicien reçoit un PIN à 4 chiffres. " +
                "Le fichier de jumelage atelier.etpair est importé une fois sur le poste d'atelier (Etabli.exe --atelier). " +
                "Les pointages sont validés puis appliqués ici toutes les 30 s.");
            intro.AutoSize = true;

            _atelierGrid = new DataGridView();
            _atelierGrid.Name = "settings.atelier.grid";
            UiGrid.Setup(_atelierGrid);
            _atelierGrid.Height = 180;
            _atelierGrid.Columns.Add("u", "Utilisateur");
            _atelierGrid.Columns.Add("i", "Initiales");
            _atelierGrid.Columns.Add("p", "PIN défini");
            _atelierGrid.Columns.Add("a", "Actif");

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(0, 6, 0, 0);
            FlatButton setPin = FlatButton.SecondaryBtn("Définir le PIN du technicien sélectionné…");
            setPin.Click += delegate
            {
                User u = SelectedTech(_atelierGrid, _atelierUsers);
                if (u == null) return;
                string pin = WorkForm.PromptText(this, "PIN d'atelier", "PIN à 4 chiffres pour " + u.DisplayName + " :");
                if (pin == null) return;
                try
                {
                    Store.SetAtelierPin(u.Id, pin.Trim());
                    Ui.Notify("PIN défini.");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
                RefreshData();
            };
            FlatButton revoke = FlatButton.DangerBtn("Révoquer l'opérateur…");
            revoke.Click += delegate
            {
                User u = SelectedTech(_atelierGrid, _atelierUsers);
                if (u == null) return;
                if (!Ui.Confirm(this, "Révoquer " + u.DisplayName + " ?", "Ses pointages seront refusés. Refaites ensuite le jumelage des postes d'atelier.", true)) return;
                try
                {
                    Store.DeactivateAtelierOperator(u.Id);
                    Ui.Notify("Opérateur révoqué.");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
                RefreshData();
            };
            FlatButton export = FlatButton.PrimaryBtn("Exporter le fichier de jumelage…");
            export.Click += delegate
            {
                try { Store.EnsureCan("settings.write"); }
                catch (Exception ex) { Ui.Error(this, ex.Message); return; }
                string p1 = WorkForm.PromptText(this, "Jumelage", "Phrase de protection du fichier (8 caractères minimum) :");
                if (p1 == null || p1.Trim().Length < 8) { Ui.Error(this, "Phrase trop courte."); return; }
                string p2 = WorkForm.PromptText(this, "Jumelage", "Confirmez la phrase :");
                if (p2 == null || p1 != p2) { Ui.Error(this, "Les phrases ne correspondent pas."); return; }
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.Filter = "Fichier de jumelage (*.etpair)|*.etpair";
                    d.FileName = "atelier" + Atelier.PairExt;
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    try
                    {
                        Atelier.BuildPairingFile(p1, d.FileName);
                        Store.Audit("atelier.pairing", "atelier", "", "Fichier de jumelage atelier exporté : " + Path.GetFileName(d.FileName) + ".");
                        Store.Save();
                        Ui.Notify("Jumelage exporté. Importez-le sur le poste d'atelier (Etabli.exe --atelier).");
                        Shell.Open(Path.GetDirectoryName(d.FileName));
                    }
                    catch (Exception ex) { Ui.Error(this, ex.Message); }
                }
            };
            bar.Controls.Add(setPin);
            bar.Controls.Add(revoke);
            bar.Controls.Add(export);

            Ui.Form(body, intro, _atelierGrid, bar);
        }

        private DataGridView _atelierGrid;
        private List<User> _atelierUsers = new List<User>();

        private User SelectedTech(DataGridView grid, List<User> list)
        {
            if (grid.CurrentRow == null) { Ui.Error(this, "Sélectionnez un technicien."); return null; }
            return list[grid.CurrentRow.Index];
        }

        // ---------------- a propos ----------------

        private void BuildAboutTab()
        {
            // 1.1.0 : §3.5 — contenu déplacé dans src/AboutUi.cs (version, éditeur,
            // texte complet AGPL-3.0, lien vers les sources, mention Internet).
            AboutUi.BuildAboutTab(_tabs);
        }

        // ---------------- rafraichissement ----------------

        public void RefreshData()
        {
            if (_themeCombo != null)
            {
                _loadingTheme = true;
                try
                {
                    if (Theme.Mode == "sombre") _themeCombo.SelectedIndex = 1;
                    else if (Theme.Mode == "systeme") _themeCombo.SelectedIndex = 2;
                    else _themeCombo.SelectedIndex = 0;
                }
                finally { _loadingTheme = false; }
            }
            LabSettings s = Store.Data.Settings;
            _lab["RaisonSociale"].Text = s.RaisonSociale;
            _lab["FormeJuridique"].Text = s.FormeJuridique;
            _lab["Capital"].Text = s.Capital;
            _lab["Siret"].Text = s.Siret;
            _lab["Adresse"].Text = s.Adresse;
            _lab["CodePostal"].Text = s.CodePostal;
            _lab["Ville"].Text = s.Ville;
            _lab["Telephone"].Text = s.Telephone;
            _lab["Email"].Text = s.Email;
            _lab["NumeroAnsm"].Text = s.NumeroAnsm;
            _lab["DateDeclarationAnsm"].Text = s.DateDeclarationAnsm;
            _lab["ResponsableMdr"].Text = s.ResponsableMdr;
            _lab["DossierInbox"].Text = s.DossierInbox;
            _lab["RegimeTvaDefaut"].Text = s.RegimeTvaDefaut;
            _lab["TextePenalitesRetard"].Text = s.TextePenalitesRetard;
            _lab["IndemniteEur"].Text = (s.IndemniteRecouvrementCents / 100).ToString();
            _lab["EscompteTexte"].Text = s.EscompteTexte;
            _lab["CategorieOperationDefaut"].Text = s.CategorieOperationDefaut;
            _lab["ConservationAnsDefaut"].Text = s.ConservationAnsDefaut.ToString();
            _lab["ConfidentialitePatient"].Text = s.ConfidentialitePatient;
            _lab["JoursPaiementDefaut"].Text = s.JoursPaiementDefaut.ToString();
            _lab["SessionLockMinutes"].Text = s.SessionLockMinutes.ToString();
            _lab["ArchiveApresMois"].Text = s.ArchiveApresMois.ToString();
            _lab["BackupFolder"].Text = s.BackupFolder;
            _lab["InboxMoveMode"].Text = s.InboxMoveMode;

            _sitesGrid.Rows.Clear();
            foreach (SiteFab sf in s.SitesFabrication)
            {
                _sitesGrid.Rows.Add(sf.Nom, sf.Adresse, sf.Pays);
            }

            _userList = new List<User>();
            _usersGrid.Rows.Clear();
            foreach (User u in Store.Data.Users)
            {
                _userList.Add(u);
                _usersGrid.Rows.Add(u.Login, u.DisplayName, Store.RoleLabel(u.Role), u.TechnicianInitials, u.Actif ? "oui" : "non");
            }

            _backupList = new List<BackupInfo>();
            _backupsGrid.Rows.Clear();
            try
            {
                List<BackupInfo> backups = BackupEngine.ListBackups(BackupFolder());
                backups.Reverse();
                foreach (BackupInfo b in backups)
                {
                    _backupList.Add(b);
                    _backupsGrid.Rows.Add(Path.GetFileName(b.Path), b.Kind, b.Date.ToString("dd/MM/yyyy HH:mm"), ReceptionPage.HumanSize(b.Size));
                }
            }
            catch { }
            if (_restoreBtn != null)
            {
                string whyRestore;
                bool canRestore = BackupEngine.CanRestore(out whyRestore);
                _restoreBtn.Enabled = canRestore;
                _restoreTip.SetToolTip(_restoreBtn, canRestore ? "Restaurer la sauvegarde sélectionnée" : whyRestore);
            }

            Control[] found = _tabs.Controls.Find("licStatus", true);
            if (found.Length > 0 && found[0] is Label)
            {
                Label l = (Label)found[0];
                // 1.1.0 : §3.3 — état exact en français (essai, courtoisie,
                // lecture seule, licence active avec date et cabinet).
                l.Text = LicenseStatusText();
                l.ForeColor = LicenseState.ReadOnly ? Theme.DangerText : Theme.OkText;
            }

            _atelierUsers = new List<User>();
            _atelierGrid.Rows.Clear();
            foreach (User u in Store.Data.Users)
            {
                if (u.Role != "technicien" || !u.Actif) continue;
                _atelierUsers.Add(u);
                AtelierOperator op = null;
                foreach (AtelierOperator o in Store.Data.AtelierOperators)
                {
                    if (o.UserId == u.Id) { op = o; break; }
                }
                _atelierGrid.Rows.Add(u.DisplayName, u.TechnicianInitials,
                    op != null && op.PinHash.Length > 0 ? "oui" : "non",
                    op == null || op.Actif ? "oui" : "non");
            }

            FillAudit();
        }
    }

    // 1.1.0 : §3.3 — dialogue UNIQUE d'entrée en période de courtoisie ou en
    // lecture seule, réutilisé partout (jamais un dialogue par écran), affiché
    // une seule fois par session. « Entrer ma licence » ouvre l'onglet Licence ;
    // le lien discret « Phrase de récupération » couvre le cas d'une horloge
    // modifiée. Aucun bandeau permanent : l'état reste visible dans la barre
    // et via les alertes « État du poste ».
    internal static class LicenseNotice
    {
        private static bool _shownThisSession;

        internal static void ResetForTest() { _shownThisSession = false; }

        public static void ShowOnce(IWin32Window owner)
        {
            if (_shownThisSession) return;
            bool grace = LicenseState.Mode == "grace" && !LicenseState.ReadOnly;
            bool readOnly = LicenseState.ReadOnly || LicenseState.Mode == "readonly";
            if (!grace && !readOnly) return;
            _shownThisSession = true;
            if (Ui.SuppressDialogs) return;

            int n = LicenseState.DaysLeft;
            string jours = n + (n > 1 ? " jours" : " jour");
            string title;
            string message;
            string alert;
            if (grace)
            {
                title = "Période de courtoisie";
                if (LicenseState.Current != null)
                {
                    message = "Votre licence a expiré. Il reste " + jours + " de courtoisie pour la renouveler.";
                    alert = "Licence expirée : période de courtoisie, " + jours + " pour renouveler.";
                }
                else
                {
                    message = "Votre période d'essai est terminée. Il reste " + jours +
                        " de courtoisie avant le passage en lecture seule.";
                    alert = "Essai terminé : période de courtoisie, " + jours + " avant la lecture seule.";
                }
            }
            else
            {
                title = "Lecture seule";
                message = "Votre licence n'est plus active. Le logiciel passe en lecture seule : " +
                    "vos données restent consultables et exportables.";
                alert = "Licence non active : lecture seule (données consultables et exportables).";
            }
            // Alerte visible en permanence dans « État du poste » (mécanisme Store.Alert).
            Store.Alert(alert);

            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.BackColor = Theme.Bg;
            f.Font = Theme.BodyFont;
            f.ClientSize = new Size(560, 280);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(20, 14, 20, 8);
            body.BackColor = Theme.Bg;

            Label title2 = Ui.Caption(title, true, 13f);
            title2.AutoSize = true;
            Label msg = Ui.Muted(message);
            msg.AutoSize = true;
            msg.ForeColor = Theme.Text;

            LinkLabel recovery = new LinkLabel();
            recovery.Name = "licensenotice.recovery";
            recovery.Text = "Phrase de récupération (en cas d'horloge modifiée)";
            recovery.AutoSize = true;
            recovery.Font = Theme.SmallFont;
            recovery.ForeColor = Theme.Muted;
            recovery.LinkColor = Theme.Muted;
            recovery.VisitedLinkColor = Theme.Muted;
            recovery.Padding = new Padding(0, 10, 0, 0);
            recovery.Click += delegate { SettingsPage.PromptResetTrialTracking(f); };

            Ui.Form(body, title2, msg, recovery);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Dock = DockStyle.Bottom;
            row.Height = 54;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(12, 8, 12, 8);
            row.BackColor = Theme.Bg;
            FlatButton enter = FlatButton.PrimaryBtn("Entrer ma licence");
            enter.Name = "licensenotice.enter";
            enter.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            FlatButton cont = FlatButton.SecondaryBtn(grace ? "Continuer" : "Continuer en lecture seule");
            cont.Name = "licensenotice.continue";
            cont.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            row.Controls.Add(enter);
            row.Controls.Add(cont);
            Ui.Stack(f, body, null, new Control[] { row });
            f.CancelButton = cont;

            DialogResult r = f.ShowDialog(owner);
            if (r == DialogResult.OK)
            {
                MainForm mf = owner as MainForm;
                if (mf == null && owner is Control) mf = ((Control)owner).FindForm() as MainForm;
                if (mf != null) mf.OpenLicenseTab();
            }
        }
    }
}
