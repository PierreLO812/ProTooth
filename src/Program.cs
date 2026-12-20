// Établi — AGPL-3.0
// Point d'entree : mutex mono-instance, mode atelier (--atelier),
// assistant de premier lancement, deverrouillage du coffre (DPAPI ou
// phrase de recuperation), chargement du conteneur, licence, connexion,
// verrou mono-ecrivain, sauvegarde de fermeture.
using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Etabli
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool atelier = false;
            foreach (string a in args)
            {
                if (a == "--atelier") atelier = true;
            }
            bool customRoot = Boot.ApplyRootArg(args);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            CrashLog.Install();
            Boot.Load();
            Theme.LoadUserPref();

            string mutexSuffix = "";
            if (customRoot && !string.IsNullOrEmpty(Boot.RootDir))
            {
                mutexSuffix = "." + Store.Sha256Hex(System.Text.Encoding.UTF8.GetBytes(
                    Path.GetFullPath(Boot.RootDir).TrimEnd('\\', '/').ToLowerInvariant())).Substring(0, 12);
            }

            if (atelier)
            {
                // poste d'atelier : jamais le conteneur, jamais le coffre
                bool atelierCreated;
                using (Mutex mx = new Mutex(true, AppInfo.Mutex + ".Atelier" + mutexSuffix, out atelierCreated))
                {
                    if (!atelierCreated)
                    {
                        MessageBox.Show("Un poste d'atelier est déjà ouvert sur ce poste.",
                            AppInfo.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    Application.Run(new AtelierForm());
                }
                return;
            }

            bool createdNew;
            using (Mutex mx = new Mutex(true, AppInfo.Mutex + mutexSuffix, out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show(AppInfo.ProductName + " est déjà ouvert sur ce poste.",
                        AppInfo.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                Store.DataDir = Boot.DataFolder;

                BootStartupState state = Boot.StartupState(Store.DataDir);
                if (state == BootStartupState.IncompleteInstall)
                {
                    DialogResult r = MessageBox.Show(
                        "Installation inachevée détectée dans :\n" + Store.DataDir + "\n\n" +
                        "La clé de démarrage existante sera conservée sous un nom d'archive (aucune suppression) " +
                        "puis l'assistant de premier lancement va redémarrer.\n\n" +
                        "Souhaitez-vous recommencer l'assistant ?",
                        AppInfo.ProductName + " — Installation inachevée",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (r != DialogResult.Yes) return;
                    Boot.ArchiveIncompleteKey(Store.DataDir);
                    state = BootStartupState.Wizard;
                }

                // premier lancement : assistant (coffre + phrase + gerant)
                if (state == BootStartupState.Wizard)
                {
                    using (FirstRunWizard wizard = new FirstRunWizard())
                    {
                        wizard.ShowDialog();
                        if (!wizard.Done) return;
                    }
                }
                else
                {
                    if (!File.Exists(Vault.KeyPathFor(Store.DataDir)))
                    {
                        MessageBox.Show(
                            "Des données chiffrées (" + AppInfo.ContainerFile + ") existent dans :\n" + Store.DataDir + "\n" +
                            "mais le fichier de clé (" + AppInfo.KeyFile + ") est introuvable.\n\n" +
                            "Restaurez " + AppInfo.KeyFile + " depuis une sauvegarde avant de relancer " + AppInfo.ProductName + ".",
                            AppInfo.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    // deverrouillage : DPAPI du poste, sinon phrase de recuperation
                    if (!Vault.UnlockWithDpapi(Store.DataDir))
                    {
                        bool unlocked = false;
                        while (!unlocked)
                        {
                            using (PassphrasePrompt prompt = new PassphrasePrompt())
                            {
                                DialogResult r = prompt.ShowDialog();
                                if (r != DialogResult.OK) return;
                                unlocked = prompt.Unlocked;
                            }
                        }
                    }
                }

                Store.ClearAlerts();
                Store.Load();
                if (Store.UnreadableContainer)
                {
                    using (RecoveryDialog rec = new RecoveryDialog())
                    {
                        if (rec.ShowDialog() != DialogResult.OK || Store.UnreadableContainer)
                            return;
                    }
                }
                using (Store.ReadOnlyProbe())
                {
                    LicenseState.Evaluate();
                }

                // verrou mono-ecrivain : acquis avant la connexion pour qu'un poste
                // lecteur n'ecrive jamais dans data.etdb lors du login (§3.4.1)
                string lockReason;
                if (LicenseState.ClockAhead)
                {
                    Store.Alert(LicenseState.ClockAheadMessage);
                }
                else if (!NasLock.Acquire(out lockReason))
                {
                    Store.WritesBlocked = true;
                    Store.WritesBlockedReason = lockReason;
                    Store.Alert("Lecture seule : verrou détenu par un autre poste (" + lockReason + ").");
                }

                try
                {
                    // connexion (echecs comptes, delai progressif dans Store.Login)
                    using (LoginForm login = new LoginForm(false))
                    {
                        DialogResult r = login.ShowDialog();
                        if (r != DialogResult.OK || login.Authenticated == null) return;
                    }

                    if (!LicenseState.ClockAhead && NasLock.IsWriter)
                    {
                        NasLock.RefreshOwner();
                        LicenseState.TouchLastSeen();
                        try { BackupEngine.MaybeDaily(); }
                        catch { }
                    }

                    Application.Run(new MainForm());
                }
                finally
                {
                    try { BackupEngine.OnExit(); }
                    catch { }
                    try { NasLock.Release(); }
                    catch { }
                    try { Store.CleanupTempFiles(); }
                    catch { }
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // Ecran de recuperation M9 : affiche si data.etdb est illisible.
    // Ne tente aucune ecriture tant que l'utilisateur n'a pas explicitement
    // choisi une sauvegarde ou une copie a restaurer.
    // ------------------------------------------------------------------
    public class RecoveryDialog : TvForm
    {
        private DataGridView _grid;
        private System.Collections.Generic.List<RecoveryCandidate> _items;
        private FlatButton _restoreBtn;

        public RecoveryDialog()
        {
            Text = AppInfo.ProductName + " — Récupération des données";
            ClientSize = new System.Drawing.Size(760, 440);
            MinimumSize = new System.Drawing.Size(640, 380);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            Icon = AppIcon.Load();

            Panel root = new Panel();
            root.Dock = DockStyle.Fill;
            root.Padding = new Padding(20);
            Controls.Add(root);

            Label title = Ui.Caption("Le fichier de données est illisible ou altéré", true, 13f);
            title.ForeColor = Theme.Danger;
            title.Dock = DockStyle.Top;
            title.Height = 32;

            Label intro = Ui.Muted(
                "Le conteneur " + AppInfo.ContainerFile + " n'a pas pu être ouvert. " +
                "Aucune donnée n'a été écrasée ; une copie de sauvegarde du fichier endommagé a été conservée dans le dossier de données. " +
                "Choisissez ci-dessous une sauvegarde ou une copie saine à restaurer, ou quittez pour intervenir manuellement.");
            intro.Dock = DockStyle.Top;
            intro.Height = 68;

            _grid = new DataGridView();
            UiGrid.Setup(_grid);
            _grid.Dock = DockStyle.Fill;
            _grid.Columns.Add("n", "Fichier");
            _grid.Columns.Add("k", "Origine");
            _grid.Columns.Add("d", "Date");
            _grid.Columns.Add("s", "Taille");

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 48;
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(0, 8, 0, 0);

            FlatButton quit = FlatButton.SecondaryBtn("Quitter");
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            _restoreBtn = FlatButton.PrimaryBtn("Restaurer celui-ci");
            _restoreBtn.Click += delegate { RestoreSelected(); };

            FlatButton browse = FlatButton.SecondaryBtn("Choisir un autre fichier…");
            browse.Click += delegate { RestoreFromFile(); };

            bar.Controls.Add(quit);
            bar.Controls.Add(_restoreBtn);
            bar.Controls.Add(browse);

            root.Controls.Add(_grid);
            root.Controls.Add(intro);
            root.Controls.Add(title);
            root.Controls.Add(bar);

            CancelButton = quit;
            LoadCandidates();
        }

        private void LoadCandidates()
        {
            _items = Store.ListRecoveryCandidates();
            _grid.Rows.Clear();
            foreach (RecoveryCandidate c in _items)
            {
                _grid.Rows.Add(Path.GetFileName(c.Path), c.Kind, c.Date.ToString("dd/MM/yyyy HH:mm"), ReceptionPage.HumanSize(c.Size));
            }
            _restoreBtn.Enabled = _items.Count > 0;
        }

        private void RestoreSelected()
        {
            if (_grid.CurrentRow == null || _grid.CurrentRow.Index < 0 || _grid.CurrentRow.Index >= _items.Count)
            {
                Ui.Error(this, "Sélectionnez un fichier à restaurer.");
                return;
            }
            RecoveryCandidate c = _items[_grid.CurrentRow.Index];
            string fname = Path.GetFileName(c.Path);
            if (!Ui.Confirm(this, "Restaurer " + fname + " ?",
                "Cette opération remplace " + AppInfo.ContainerFile + " par le fichier sélectionné (" + c.Kind + ").", false))
                return;
            try
            {
                if (!c.IsContainerFile) BackupEngine.Restore(c.Path);
                else BackupEngine.RestoreContainerFile(c.Path);
                if (Store.UnreadableContainer)
                {
                    Ui.Error(this, "Le fichier restauré n'a pas pu être relu.");
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }

        private void RestoreFromFile()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Sauvegardes et conteneurs (*" + AppInfo.BackupExt + ";*.etdb;*.bak)|*" + AppInfo.BackupExt + ";*.etdb;*.bak|Tous les fichiers (*.*)|*.*";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    if (d.FileName.EndsWith(AppInfo.BackupExt, StringComparison.OrdinalIgnoreCase))
                        BackupEngine.Restore(d.FileName);
                    else
                        BackupEngine.RestoreContainerFile(d.FileName);
                    if (Store.UnreadableContainer)
                    {
                        Ui.Error(this, "Le fichier sélectionné n'a pas pu être relu.");
                        return;
                    }
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }
    }
}
