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

                Store.Load();
                LicenseState.Evaluate();

                // connexion (echecs comptes, delai progressif dans Store.Login)
                User user;
                using (LoginForm login = new LoginForm(false))
                {
                    DialogResult r = login.ShowDialog();
                    if (r != DialogResult.OK || login.Authenticated == null) return;
                    user = login.Authenticated;
                }

                // verrou mono-ecrivain : sans le verrou, lecture seule claire
                string lockReason;
                if (NasLock.Acquire(out lockReason))
                {
                    try { BackupEngine.MaybeDaily(); }
                    catch { }
                }
                else
                {
                    Store.Alert("Lecture seule : " + lockReason);
                }

                try
                {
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
}
