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

        // --------------------------------------------------------------
        // T66 (M7 + m1/m2 crypto) : key.etk jamais reecrit au deverrouillage,
        // DPAPI local par poste, normalisation de phrase, fixtures 1.0.0,
        // tirage uniforme par rejet, sous-cles AES/HMAC distinctes.
        // --------------------------------------------------------------
        private static void T66VaultStationKeyM7()
        {
            string baseDir = Prepare("t66");
            string sharedData = Path.Combine(baseDir, "shared-nas");
            string station1 = Path.Combine(baseDir, "station1");
            string station2 = Path.Combine(baseDir, "station2");
            Directory.CreateDirectory(sharedData);
            Directory.CreateDirectory(station1);
            Directory.CreateDirectory(station2);

            // Poste 1 cree le coffre
            Boot.RootDir = station1;
            string phrase = Vault.CreateNew(sharedData);
            string keyPath = Vault.KeyPathFor(sharedData);
            byte[] keyBefore = File.ReadAllBytes(keyPath);

            // Poste 2 (simule un autre compte Windows : on altere le blob DPAPI partage
            // dans key.etk pour qu'il ne soit plus dechiffrable, et on passe key.etk en lecture seule)
            byte[] foreignKey = (byte[])keyBefore.Clone();
            int dpapiOffset = 5 + 1 + 16 + 4;
            foreignKey[dpapiOffset] ^= 0xFF;
            File.WriteAllBytes(keyPath, foreignKey);
            byte[] keySnapshot = File.ReadAllBytes(keyPath);

            Boot.RootDir = station2;
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            // Sans phrase, DPAPI doit echouer avant le 1er deverrouillage sur P2
            Check(!Vault.UnlockWithDpapi(sharedData), "T66 P2 ne peut pas ouvrir sans phrase tant qu'aucun blob local n'existe");

            // Deverrouillage par phrase en MAJUSCULES + espaces doubles + accents
            string messy = "  " + phrase.ToUpperInvariant().Replace(" ", "   ") + "  ";
            Check(Vault.UnlockWithPassphrase(sharedData, messy), "T66 phrase en MAJUSCULES + espaces doubles acceptee");
            byte[] keyAfter = File.ReadAllBytes(keyPath);
            Check(Pbkdf2.FixedTimeEquals(keySnapshot, keyAfter), "T66 key.etk octet pour octet inchange apres deverrouillage P2");

            // Phrase erronee refusee
            Check(!Vault.UnlockWithPassphrase(sharedData, "mot faux qui ne marche pas du tout ici non jamais rien"),
                "T66 phrase erronee refusee");

            // Poste 2 se redeverrouille ensuite SANS phrase (via station-*.dpapi local)
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            Check(Vault.UnlockWithDpapi(sharedData), "T66 P2 se deverrouille ensuite sans phrase (blob local)");
            Check(Directory.GetFiles(station2, "station-*.dpapi").Length == 1, "T66 fichier station-*.dpapi cree dans Boot.RootDir de P2");

            // Poste 1 se deverrouille aussi SANS phrase (via son propre blob local cree a CreateNew)
            Boot.RootDir = station1;
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            Check(Vault.UnlockWithDpapi(sharedData), "T66 P1 se deverrouille ensuite sans phrase (blob local P1)");
            byte[] keyAfterP1 = File.ReadAllBytes(keyPath);
            Check(Pbkdf2.FixedTimeEquals(keySnapshot, keyAfterP1), "T66 key.etk toujours inchange apres P1");

            // Fixtures v1.0.0 : relecture key.etk + data.etdb + piece + sauvegarde
            string fxDir = Path.Combine(FindRepo(), "tests", "fixtures", "v1.0.0");
            Check(Directory.Exists(fxDir), "T66 dossier fixtures v1.0.0 present");
            if (Directory.Exists(fxDir))
            {
                string fxWork = Path.Combine(baseDir, "fx-copy");
                Directory.CreateDirectory(fxWork);
                Directory.CreateDirectory(Path.Combine(fxWork, "files"));
                File.Copy(Path.Combine(fxDir, "key.etk"), Path.Combine(fxWork, "key.etk"));
                File.Copy(Path.Combine(fxDir, "data.etdb"), Path.Combine(fxWork, "data.etdb"));
                string[] fxFiles = Directory.GetFiles(Path.Combine(fxDir, "files"));
                foreach (string fpath in fxFiles)
                    File.Copy(fpath, Path.Combine(fxWork, "files", Path.GetFileName(fpath)));
                string fxPhrase = File.ReadAllText(Path.Combine(fxDir, "passphrase.txt")).Trim();

                Boot.RootDir = Path.Combine(baseDir, "fx-station");
                Directory.CreateDirectory(Boot.RootDir);
                Store.DataDir = fxWork;
                Vault.MasterKey = null;
                Vault.Unlocked = false;
                Check(Vault.UnlockWithPassphrase(fxWork, fxPhrase), "T66 deverrouillage fixture key.etk v1.0.0");
                Store.Data = new AppData();
                Store.Load();
                Check(Store.Data.Clients.Count >= 1 && Store.Data.Clients[0].Nom == "Cabinet Fixture 1.0.0",
                    "T66 relecture conteneur data.etdb v1.0.0");
                Check(fxFiles.Length >= 1, "T66 au moins une piece fixture v1.0.0");
                if (fxFiles.Length >= 1)
                {
                    byte[] filePlain = AesBox.Decrypt(Vault.MasterKey, File.ReadAllBytes(Path.Combine(fxWork, "files", Path.GetFileName(fxFiles[0]))));
                    Check(Encoding.UTF8.GetString(filePlain).Contains("Contenu chiffre en v1.0.0"),
                        "T66 relecture piece chiffree v1.0.0");
                }
                // Sauvegarde v1.0.0 (format ETARCH1 chiffre AesBox v1)
                byte[] bkRaw = File.ReadAllBytes(Path.Combine(fxDir, "backup.etbak"));
                CheckEq((byte)1, bkRaw[3], "T66 fixture backup v1.0.0 est bien en format AesBox v1");
                byte[] bkPlain = AesBox.Decrypt(Vault.MasterKey, bkRaw);
                Check(bkPlain.Length > 7 && Encoding.ASCII.GetString(bkPlain, 0, 7) == "ETARCH1",
                    "T66 dechiffrement sauvegarde v1.0.0 (ETARCH1)");
            }

            // Sous-cles AES / HMAC distinctes : un nouveau chiffrement doit utiliser version 2 (header[3] == 2)
            byte[] encK, macK;
            AesBox.DeriveSubkeys(_masterKey, out encK, out macK);
            Check(!Pbkdf2.FixedTimeEquals(encK, macK), "T66 sous-cles AES et HMAC distinctes");
            Check(!Pbkdf2.FixedTimeEquals(encK, _masterKey) && !Pbkdf2.FixedTimeEquals(macK, _masterKey),
                "T66 sous-cles distinctes de la cle maitresse");
            CheckEq("etoile ble chene", Vault.NormalizePassphrase("  ÉTOILE   BLÉ\tCHÊNE "),
                "T66 normalisation accents/casse/espaces");
            byte[] boxed = AesBox.Encrypt(_masterKey, Encoding.UTF8.GetBytes("test sous-cles"));
            CheckEq((byte)2, boxed[3], "T66 AesBox.Encrypt ecrit en-tete version 2 (sous-cles separees)");
            byte[] plainOut;
            Check(AesBox.TryDecrypt(_masterKey, boxed, out plainOut) && Encoding.UTF8.GetString(plainOut) == "test sous-cles",
                "T66 AesBox.TryDecrypt relit version 2");

            // Distribution uniforme des mots (m1 : rejet vs modulo 232)
            // Sur 232 000 mots tires (19 334 phrases), chaque mot a esperance 1000.
            // Avec % 232, les 24 premiers mots ont esperance ~1875 (chi2 > 18 000 !) ;
            // avec tirage par rejet, chi2 ~ 231 (seuil tres large < 400).
            Dictionary<string, int> counts = new Dictionary<string, int>();
            int phrases = 19334; // 232 008 mots
            for (int i = 0; i < phrases; i++)
            {
                string[] ws = Vault.GeneratePassphrase().Split(' ');
                foreach (string w in ws)
                {
                    int c;
                    counts.TryGetValue(w, out c);
                    counts[w] = c + 1;
                }
            }
            double expected = (phrases * 12.0) / counts.Count;
            double chi2 = 0.0;
            foreach (KeyValuePair<string, int> kv in counts)
            {
                double diff = kv.Value - expected;
                chi2 += (diff * diff) / expected;
            }
            Check(counts.Count >= 232 && chi2 < 450.0,
                "T66 distribution uniforme des mots par rejet (chi2=" + chi2.ToString("F1", CultureInfo.InvariantCulture) + ", mots=" + counts.Count + ")");
        }

        // --------------------------------------------------------------
        // T73 (m5, m7, m9) : Boot.Save atomique (sans suppression prealable),
        // DefaultRootDir avec Path.Combine, option --root, CenterScreen.
        // --------------------------------------------------------------
        private static void T73BootAndCliM5M7()
        {
            string dir = Prepare("t73");
            Boot.RootDir = dir;
            Boot.DataFolder = Path.Combine(dir, "d1");
            Boot.Save();
            Check(File.Exists(Boot.CfgPath), "T73 boot.cfg cree");
            // m5 : Boot.Save ne doit jamais appeler File.Delete(CfgPath) avant Move/Replace
            string storeSrc = File.ReadAllText(Path.Combine(FindRepo(), "src", "Store.cs"));
            Check(!storeSrc.Contains("File.Delete(CfgPath)"), "T73 (m5) Boot.Save ne supprime pas CfgPath avant remplacement");
            // 2e ecriture atomique : boot.cfg existe et contient la nouvelle valeur
            Boot.DataFolder = Path.Combine(dir, "d2");
            Boot.Save();
            Check(File.Exists(Boot.CfgPath), "T73 boot.cfg existe apres 2e Save");
            string content = File.ReadAllText(Boot.CfgPath);
            Check(content.Contains("d2"), "T73 boot.cfg mis a jour");
            // m7 : DefaultRootDir utilise Path.Combine
            string appInfoSrc = File.ReadAllText(Path.Combine(FindRepo(), "src", "AppInfo.cs"));
            Check(appInfoSrc.Contains("Path.Combine("), "T73 (m7) AppInfo.DefaultRootDir utilise Path.Combine");
            string def = AppInfo.DefaultRootDir();
            Check(!def.Contains("\\\\") && def.EndsWith(AppInfo.DataFolderName, StringComparison.OrdinalIgnoreCase),
                "T73 DefaultRootDir propre (" + def + ")");
            // m7 : parsing --root (espaces, guillemets, dossier inexistant cree)
            string spaced = Path.Combine(dir, "mon dossier espace");
            CheckEq(spaced, Boot.ParseRootArg(new string[] { "--root", spaced }), "T73 --root avec espaces");
            CheckEq(spaced, Boot.ParseRootArg(new string[] { "--root=\"" + spaced + "\"" }), "T73 --root= avec guillemets");
            string newRoot = Path.Combine(dir, "sous dossier", "nouveau root");
            Check(!Directory.Exists(newRoot), "T73 dossier inexistant avant ApplyRootArg");
            Check(Boot.ApplyRootArg(new string[] { "--root", newRoot }), "T73 ApplyRootArg retourne true");
            Check(Directory.Exists(newRoot), "T73 ApplyRootArg cree le dossier inexistant");
            CheckEq(Path.GetFullPath(newRoot), Boot.RootDir, "T73 Boot.RootDir fixe par --root");
            Check(!Boot.ApplyRootArg(new string[] { "--atelier" }), "T73 sans --root retourne false");

            // m9 : LoginForm et PassphrasePrompt en CenterScreen (pas CenterParent sans parent)
            AddUsers();
            using (LoginForm lf = new LoginForm(false))
                CheckEq(FormStartPosition.CenterScreen, lf.StartPosition, "T73 (m9) LoginForm.StartPosition == CenterScreen");
            using (PassphrasePrompt pp = new PassphrasePrompt())
                CheckEq(FormStartPosition.CenterScreen, pp.StartPosition, "T73 (m9) PassphrasePrompt.StartPosition == CenterScreen");
        }
    }
}
