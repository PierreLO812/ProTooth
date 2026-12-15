// Établi — AGPL-3.0
// Tests de non-regression v1.0.1 — Domaine B (coffre, assistant, demarrage, crypto).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        // --------------------------------------------------------------
        // T55 (B1) : PasswordIssue renvoie toujours une chaine non nulle
        // ("" quand valide), FirstRunWizard et Parametres ne levent pas
        // NullReferenceException sur un mot de passe fort.
        // --------------------------------------------------------------
        private static void T55PasswordIssueB1()
        {
            string dir = Prepare("t55");
            // (a) non nul pour toutes les entrees ; valide => ""
            string[] samples = new string[] { null, "", "abc", "abcdefgh", "Abcdefg1", "Fictif-Labo-2026!" };
            foreach (string s in samples)
            {
                string issue = Store.PasswordIssue(s);
                Check(issue != null, "T55 PasswordIssue(" + (s ?? "<null>") + ") non null");
            }
            CheckEq("", Store.PasswordIssue("Abcdefg1"), "T55 Abcdefg1 valide => chaine vide");
            CheckEq("", Store.PasswordIssue("Fictif-Labo-2026!"), "T55 Fictif-Labo-2026! valide => chaine vide");
            Check(Store.PasswordIssue("abc").Length > 0, "T55 abc refuse");
            Check(Store.PasswordIssue("abcdefgh").Length > 0, "T55 abcdefgh refuse");

            // (b) FirstRunWizard : saisie mot de passe fort a l'etape 3 (index 2)
            using (FirstRunWizard wiz = new FirstRunWizard())
            {
                BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                FieldInfo stepField = typeof(FirstRunWizard).GetField("_step", flags);
                MethodInfo showStep = typeof(FirstRunWizard).GetMethod("ShowStep", flags);
                stepField.SetValue(wiz, 2);
                showStep.Invoke(wiz, null);
                TextBox pass1 = (TextBox)typeof(FirstRunWizard).GetField("_pass1", flags).GetValue(wiz);
                Label strength = (Label)typeof(FirstRunWizard).GetField("_strength", flags).GetValue(wiz);
                CheckNoThrow(delegate { pass1.Text = "Fictif-Labo-2026!"; }, "T55 FirstRunWizard mot de passe fort sans exception");
                Check(strength.Text != null && strength.Text.IndexOf("suffisante", StringComparison.OrdinalIgnoreCase) >= 0,
                    "T55 FirstRunWizard etiquette 'suffisante' (" + strength.Text + ")");
                CheckNoThrow(delegate { pass1.Text = "abc"; }, "T55 FirstRunWizard mot de passe faible sans exception");
                Check(strength.ForeColor == Theme.Danger, "T55 FirstRunWizard faible en rouge");
                pass1.Text = "Fictif-Labo-2026!";
                Check(strength.ForeColor == Theme.Ok, "T55 FirstRunWizard fort en vert");
            }

            // (c) Parametres > mot de passe (dialogue d'ajout d'utilisateur)
            using (SettingsPage sp = new SettingsPage())
            using (Form dlg = sp.BuildAddUserDialog())
            {
                Control[] foundP1 = dlg.Controls.Find("settings.user.pass1", true);
                Control[] foundSt = dlg.Controls.Find("settings.user.strength", true);
                Check(foundP1.Length == 1 && foundSt.Length == 1, "T55 dialogue Parametres mot de passe trouve");
                TextBox p1 = (TextBox)foundP1[0];
                Label st = (Label)foundSt[0];
                CheckNoThrow(delegate { p1.Text = "Fictif-Labo-2026!"; }, "T55 Parametres mot de passe fort sans exception");
                Check(st.Text.IndexOf("suffisante", StringComparison.OrdinalIgnoreCase) >= 0 && st.ForeColor == Theme.Ok,
                    "T55 Parametres etiquette suffisante en vert (" + st.Text + ")");
                CheckNoThrow(delegate { p1.Text = "court"; }, "T55 Parametres mot de passe faible sans exception");
                Check(st.ForeColor == Theme.Danger, "T55 Parametres faible en rouge");
            }

            // (d) CreateInitialUser / SaveUserPassword / CreateUser
            User g = null;
            CheckNoThrow(delegate { g = Store.CreateInitialUser("gerant", "Gerant Test", "Fictif-Labo-2026!"); },
                "T55 CreateInitialUser accepte mot de passe fort");
            Check(g != null, "T55 gerant cree");
            Store.CurrentUser = g;
            CheckNoThrow(delegate { Store.SaveUserPassword(g, "Autre-Fort-2026!"); },
                "T55 SaveUserPassword accepte mot de passe fort");
            CheckNoThrow(delegate { Store.CreateUser("sec1", "Secretaire", "secretariat", "Secretaire-2026!", "SC"); },
                "T55 CreateUser accepte mot de passe fort");
            CheckThrows(delegate { Store.CreateUser("sec2", "Sec2", "secretariat", "faible", "S2"); },
                "T55 CreateUser refuse mot de passe faible");
        }

        // --------------------------------------------------------------
        // T56 (B2) : assistant complet 6 etapes (mot de passe fort,
        // catalogue d'exemple coché, initiales, re-entrance de Finish).
        // --------------------------------------------------------------
        private static void T56WizardCompleteB2()
        {
            string dir = Prepare("t56");
            string dataDir = Path.Combine(dir, "data");
            Directory.CreateDirectory(dataDir);
            Boot.RootDir = dir;
            Boot.DataFolder = dataDir;
            Store.DataDir = dataDir;
            Vault.KeyFilePath = Path.Combine(dataDir, AppInfo.KeyFile);
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            Store.Data = new AppData();
            Store.CurrentUser = null;

            bool prevSuppress = Ui.SuppressDialogs;
            Ui.SuppressDialogs = true;
            Ui.LastErrorMessage = "";
            Clock.Now = delegate { return DateTime.Now; };
            try
            {
                using (FirstRunWizard wiz = new FirstRunWizard())
                {
                    BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance;
                    MethodInfo nextStep = typeof(FirstRunWizard).GetMethod("NextStep", f);
                    MethodInfo finishMethod = typeof(FirstRunWizard).GetMethod("Finish", f);

                    // Etape 1 (index 0) : dossier des donnees
                    ((TextBox)typeof(FirstRunWizard).GetField("_folder", f).GetValue(wiz)).Text = dataDir;
                    nextStep.Invoke(wiz, null);
                    // Etape 2 (index 1) : labo
                    ((TextBox)typeof(FirstRunWizard).GetField("_rs", f).GetValue(wiz)).Text = "Labo Test B2";
                    ((TextBox)typeof(FirstRunWizard).GetField("_ville", f).GetValue(wiz)).Text = "Lyon";
                    nextStep.Invoke(wiz, null);
                    // Etape 3 (index 2) : gerant + initiales + mot de passe fort
                    ((TextBox)typeof(FirstRunWizard).GetField("_login", f).GetValue(wiz)).Text = "gerant";
                    ((TextBox)typeof(FirstRunWizard).GetField("_displayName", f).GetValue(wiz)).Text = "Pierre Labo";
                    ((TextBox)typeof(FirstRunWizard).GetField("_initials", f).GetValue(wiz)).Text = "pl";
                    ((TextBox)typeof(FirstRunWizard).GetField("_pass1", f).GetValue(wiz)).Text = "Fictif-Labo-2026!";
                    ((TextBox)typeof(FirstRunWizard).GetField("_pass2", f).GetValue(wiz)).Text = "Fictif-Labo-2026!";
                    nextStep.Invoke(wiz, null);
                    // Etape 4 (index 3) : phrase notee
                    string phrase = (string)typeof(FirstRunWizard).GetField("_passphrase", f).GetValue(wiz);
                    Check(!string.IsNullOrEmpty(phrase), "T56 phrase generee");
                    ((CheckBox)typeof(FirstRunWizard).GetField("_noted", f).GetValue(wiz)).Checked = true;
                    nextStep.Invoke(wiz, null);
                    // Etape 5 (index 4) : 2 mots de validation
                    int idx1 = (int)typeof(FirstRunWizard).GetField("_idx1", f).GetValue(wiz);
                    int idx2 = (int)typeof(FirstRunWizard).GetField("_idx2", f).GetValue(wiz);
                    string[] words = Vault.NormalizePassphrase(phrase).Split(' ');
                    ((TextBox)typeof(FirstRunWizard).GetField("_word1", f).GetValue(wiz)).Text = words[idx1];
                    ((TextBox)typeof(FirstRunWizard).GetField("_word2", f).GetValue(wiz)).Text = words[idx2];
                    nextStep.Invoke(wiz, null);
                    // Etape 6 (index 5) : catalogue d'exemple coche -> Terminer
                    ((CheckBox)typeof(FirstRunWizard).GetField("_sample", f).GetValue(wiz)).Checked = true;
                    nextStep.Invoke(wiz, null);

                    Check(wiz.Done, "T56 Done == true (erreur: " + Ui.LastErrorMessage + ")");
                    CheckEq("", Ui.LastErrorMessage, "T56 aucune erreur a Finish");
                    CheckEq(1, Store.Data.Users.Count, "T56 1 utilisateur cree");
                    Check(Store.Data.Users.Count == 1 && Store.Data.Users[0].Role == "gerant", "T56 role gerant");
                    Check(Store.Data.Users.Count == 1 && Store.Data.Users[0].TechnicianInitials == "PL",
                        "T56 initiales PL persistees");
                    CheckEq(25, Store.Data.Produits.Count, "T56 25 produits du catalogue d'exemple");
                    int brokenAt;
                    Check(Store.VerifyAuditChain(out brokenAt), "T56 chaine d'audit valide");
                    Check(File.Exists(Path.Combine(dataDir, AppInfo.KeyFile)), "T56 key.etk present");
                    Check(File.Exists(Path.Combine(dataDir, AppInfo.ContainerFile)), "T56 data.etdb present");
                    Check(File.Exists(Boot.CfgPath), "T56 boot.cfg present");

                    // Rechargement complet depuis le disque : retrouve initiales + 25 produits
                    Store.Data = new AppData();
                    Store.Load();
                    CheckEq(1, Store.Data.Users.Count, "T56 1 utilisateur apres rechargement");
                    Check(Store.Data.Users.Count == 1 && Store.Data.Users[0].TechnicianInitials == "PL",
                        "T56 initiales PL retrouvees apres rechargement");
                    CheckEq(25, Store.Data.Produits.Count, "T56 25 produits retrouves apres rechargement");

                    // Variante : 2e appel de Finish (re-entrance) sans exception ni erreur
                    Ui.LastErrorMessage = "";
                    finishMethod.Invoke(wiz, null);
                    CheckEq("", Ui.LastErrorMessage, "T56 2e appel Finish re-entrant sans erreur");
                    CheckEq(1, Store.Data.Users.Count, "T56 toujours 1 seul utilisateur apres 2e Finish");
                }
            }
            finally
            {
                Clock.Now = delegate { return FixedNow; };
                Ui.SuppressDialogs = prevSuppress;
            }
        }

        // --------------------------------------------------------------
        // T57 (B3) : quitter l'assistant avant Finish ne cree aucun
        // fichier dans le dossier de donnees (key.etk differe a Finish).
        // --------------------------------------------------------------
        private static void T57VaultDeferredB3()
        {
            bool prevSuppress = Ui.SuppressDialogs;
            Ui.SuppressDialogs = true;
            try
            {
                // Quitter a chaque etape 0..4 => dossier de donnees strictement vide
                for (int stopStep = 0; stopStep <= 4; stopStep++)
                {
                    string dir = Prepare("t57-s" + stopStep);
                    string dataDir = Path.Combine(dir, "data");
                    Directory.CreateDirectory(dataDir);
                    Boot.RootDir = dir;
                    Boot.DataFolder = dataDir;
                    Store.DataDir = dataDir;
                    Vault.KeyFilePath = Path.Combine(dataDir, AppInfo.KeyFile);
                    Vault.MasterKey = null;
                    Vault.Unlocked = false;
                    Store.Data = new AppData();
                    Store.CurrentUser = null;

                    using (FirstRunWizard wiz = new FirstRunWizard())
                    {
                        BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance;
                        MethodInfo nextStep = typeof(FirstRunWizard).GetMethod("NextStep", f);
                        ((TextBox)typeof(FirstRunWizard).GetField("_folder", f).GetValue(wiz)).Text = dataDir;
                        if (stopStep >= 1)
                        {
                            nextStep.Invoke(wiz, null);
                            ((TextBox)typeof(FirstRunWizard).GetField("_rs", f).GetValue(wiz)).Text = "Labo Aband";
                        }
                        if (stopStep >= 2)
                        {
                            nextStep.Invoke(wiz, null);
                            ((TextBox)typeof(FirstRunWizard).GetField("_login", f).GetValue(wiz)).Text = "gerant";
                            ((TextBox)typeof(FirstRunWizard).GetField("_pass1", f).GetValue(wiz)).Text = "Fictif-Labo-2026!";
                            ((TextBox)typeof(FirstRunWizard).GetField("_pass2", f).GetValue(wiz)).Text = "Fictif-Labo-2026!";
                        }
                        if (stopStep >= 3)
                        {
                            nextStep.Invoke(wiz, null);
                            ((CheckBox)typeof(FirstRunWizard).GetField("_noted", f).GetValue(wiz)).Checked = true;
                        }
                        if (stopStep >= 4)
                        {
                            nextStep.Invoke(wiz, null);
                        }
                    }
                    string[] created = Directory.GetFiles(dataDir);
                    CheckEq(0, created.Length, "T57 abandon etape " + stopStep + " : aucun fichier dans dataDir (trouve: " + string.Join(", ", created) + ")");
                }

                // 6 situations Boot.StartupState(dir)
                // (1) dossier vide => Wizard
                string d1 = Prepare("t57-empty");
                CheckEq(BootStartupState.Wizard, Boot.StartupState(d1), "T57 (1) dossier vide => Wizard");

                // (2) key.etk seul => IncompleteInstall + renommage sans suppression
                string d2 = Prepare("t57-keyonly");
                Vault.CreateNew(d2);
                byte[] origKeyBytes = File.ReadAllBytes(Vault.KeyPathFor(d2));
                CheckEq(BootStartupState.IncompleteInstall, Boot.StartupState(d2), "T57 (2) key.etk seul => IncompleteInstall");
                string archived = Boot.ArchiveIncompleteKey(d2);
                Check(!string.IsNullOrEmpty(archived) && File.Exists(archived), "T57 archive key.etk.inachevee creee");
                Check(archived.Contains("key.etk.inachevee-"), "T57 nom d'archive key.etk.inachevee-*");
                CheckEq(origKeyBytes.Length, File.ReadAllBytes(archived).Length, "T57 ancien fichier key.etk integralement conserve");
                CheckEq(BootStartupState.Wizard, Boot.StartupState(d2), "T57 apres archivage => Wizard");

                // (3) key.etk + conteneur lisible sans utilisateur => IncompleteInstall
                string d3 = Prepare("t57-nouser");
                Vault.CreateNew(d3);
                Store.Data = new AppData();
                Store.Save();
                CheckEq(BootStartupState.IncompleteInstall, Boot.StartupState(d3), "T57 (3) key.etk + conteneur sans utilisateur => IncompleteInstall");

                // (4) key.etk + conteneur lisible avec utilisateur => Unlock (jamais IncompleteInstall)
                string d4 = Prepare("t57-withuser");
                Vault.CreateNew(d4);
                Store.Data = new AppData();
                AddUsers();
                Store.Save();
                CheckEq(BootStartupState.Unlock, Boot.StartupState(d4), "T57 (4) key.etk + conteneur avec utilisateur => Unlock");

                // (5) conteneur sans cle => Unlock (ne propose jamais d'ecraser)
                string d5 = Prepare("t57-nokey");
                File.WriteAllBytes(Path.Combine(d5, AppInfo.ContainerFile), new byte[] { 1, 2, 3, 4 });
                CheckEq(BootStartupState.Unlock, Boot.StartupState(d5), "T57 (5) conteneur sans cle => Unlock");

                // (6) cle corrompue + conteneur => Unlock (ne peut pas prouver 0 utilisateur) ; cle corrompue seule => IncompleteInstall
                string d6a = Prepare("t57-badkey-db");
                File.WriteAllBytes(Vault.KeyPathFor(d6a), new byte[] { 9, 9, 9, 9 });
                File.WriteAllBytes(Path.Combine(d6a, AppInfo.ContainerFile), new byte[] { 1, 2, 3, 4 });
                CheckEq(BootStartupState.Unlock, Boot.StartupState(d6a), "T57 (6a) cle corrompue + conteneur => Unlock");

                string d6b = Prepare("t57-badkey-only");
                File.WriteAllBytes(Vault.KeyPathFor(d6b), new byte[] { 9, 9, 9, 9 });
                CheckEq(BootStartupState.IncompleteInstall, Boot.StartupState(d6b), "T57 (6b) cle corrompue seule => IncompleteInstall");
            }
            finally
            {
                Ui.SuppressDialogs = prevSuppress;
            }
        }
    }
}
