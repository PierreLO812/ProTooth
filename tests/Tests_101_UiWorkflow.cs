// Établi v1.0.1 — Parcours graphique en processus sans focus (§6.1) :
// T77 : Assistant 6 étapes -> Connexion -> 12 onglets MainForm (LayoutAudit + grilles > 60 px)
// T78 : Bout en bout UI/Store (client, produit, matériau/lot, travail, MDR, BL, facture, avoir, sauvegarde, restauration B5, FEC)
// T79 : Aller-retour .dentpack signé entre deux profils indépendants (deux Boot.RootDir) + anti-rejeu M11
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Etabli;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        private static T FindNamed<T>(Control root, string name) where T : Control
        {
            Control[] hits = root.Controls.Find(name, true);
            if (hits.Length == 0) return null;
            return hits[0] as T;
        }

        // T77 : Pilotage en processus de l'assistant complet (6 étapes) via Controls.Find + PerformClick,
        // puis connexion via LoginForm, puis ouverture et audit des 12 onglets de MainForm.
        private static void T77UiWizardLoginAnd12Tabs()
        {
            string dir = Path.Combine(_root, "t77-ui-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dir);
            string savedRoot = Boot.RootDir;
            string savedData = Boot.DataFolder;
            string savedStoreDir = Store.DataDir;
            bool prevSuppress = Ui.SuppressDialogs;
            Ui.SuppressDialogs = true;
            try
            {
                ResetState(dir);
                Store.Data = new AppData();
                Store.CurrentUser = null;
                Vault.Unlocked = false;
                Vault.MasterKey = null;

                string dataDir = Path.Combine(dir, "donnees");
                string phrase = "";
                using (FirstRunWizard wiz = new FirstRunWizard())
                {
                    LayoutAudit.PrepareForm(wiz, false);

                    // Etape 1 : dossier
                    TextBox folder = FindNamed<TextBox>(wiz, "wiz.folder");
                    Button next = FindNamed<Button>(wiz, "wiz.next");
                    Check(folder != null && next != null, "T77 etape 1 controles trouves");
                    folder.Text = dataDir;
                    next.PerformClick();

                    // Etape 2 : laboratoire
                    TextBox rs = FindNamed<TextBox>(wiz, "wiz.rs");
                    TextBox forme = FindNamed<TextBox>(wiz, "wiz.forme");
                    TextBox siret = FindNamed<TextBox>(wiz, "wiz.siret");
                    TextBox ville = FindNamed<TextBox>(wiz, "wiz.ville");
                    Check(rs != null && forme != null && siret != null && ville != null, "T77 etape 2 controles trouves");
                    rs.Text = "Labo Parcours UI";
                    forme.Text = "SARL";
                    siret.Text = "12345678900011";
                    ville.Text = "Lyon";
                    next.PerformClick();

                    // Etape 3 : compte gerant
                    TextBox login = FindNamed<TextBox>(wiz, "wiz.login");
                    TextBox disp = FindNamed<TextBox>(wiz, "wiz.display");
                    TextBox init = FindNamed<TextBox>(wiz, "wiz.initials");
                    TextBox p1 = FindNamed<TextBox>(wiz, "wiz.pass1");
                    TextBox p2 = FindNamed<TextBox>(wiz, "wiz.pass2");
                    Check(login != null && disp != null && p1 != null && p2 != null, "T77 etape 3 controles trouves");
                    login.Text = "gerant";
                    disp.Text = "Pierre Gérant";
                    if (init != null) init.Text = "PG";
                    p1.Text = "Etabli-2026-Fort!";
                    p2.Text = "Etabli-2026-Fort!";
                    next.PerformClick();

                    // Etape 4 : phrase de recuperation
                    TextBox phraseBox = FindNamed<TextBox>(wiz, "wiz.phrase");
                    CheckBox noted = FindNamed<CheckBox>(wiz, "wiz.noted");
                    Check(phraseBox != null && noted != null, "T77 etape 4 controles trouves");
                    phrase = Vault.NormalizePassphrase(phraseBox.Text);
                    string[] words = phrase.Split(' ');
                    Check(words.Length == 12, "T77 etape 4 phrase 12 mots");
                    noted.Checked = true;
                    next.PerformClick();

                    // Etape 5 : verification 2 mots
                    TextBox w1 = FindNamed<TextBox>(wiz, "wiz.word1");
                    TextBox w2 = FindNamed<TextBox>(wiz, "wiz.word2");
                    Check(w1 != null && w2 != null, "T77 etape 5 controles trouves");
                    List<Control> motLabels = new List<Control>();
                    FindLabelsContaining(wiz, "Mot n°", motLabels);
                    List<int> indices = new List<int>();
                    foreach (Control c in motLabels)
                    {
                        Match m = Regex.Match(c.Text, @"Mot n°\s*(\d+)");
                        if (m.Success) indices.Add(int.Parse(m.Groups[1].Value) - 1);
                    }
                    Check(indices.Count >= 2, "T77 etape 5 deux indices lus depuis les libelles");
                    if (indices.Count >= 2)
                    {
                        // Trier par position verticale pour faire correspondre w1 puis w2
                        List<KeyValuePair<int, int>> pairs = new List<KeyValuePair<int, int>>();
                        foreach (Control c in motLabels)
                        {
                            Match m = Regex.Match(c.Text, @"Mot n°\s*(\d+)");
                            if (m.Success)
                                pairs.Add(new KeyValuePair<int, int>(LayoutAudit.RelativeLocation(c, wiz).Y, int.Parse(m.Groups[1].Value) - 1));
                        }
                        pairs.Sort(delegate(KeyValuePair<int, int> a, KeyValuePair<int, int> b) { return a.Key.CompareTo(b.Key); });
                        w1.Text = words[pairs[0].Value];
                        w2.Text = words[pairs[1].Value];
                    }
                    next.PerformClick();

                    // Etape 6 : catalogue d'exemple + Terminer
                    CheckBox sample = FindNamed<CheckBox>(wiz, "wiz.sample");
                    Check(sample != null, "T77 etape 6 controle wiz.sample trouve");
                    sample.Checked = true;
                    next.PerformClick();

                    Check(wiz.Done, "T77 assistant termine avec succes (wiz.Done == true)");
                }

                Check(File.Exists(Path.Combine(dir, "boot.cfg")), "T77 boot.cfg cree");
                Check(File.Exists(Path.Combine(dataDir, AppInfo.ContainerFile)), "T77 data.etdb cree");
                Check(File.Exists(Path.Combine(dataDir, AppInfo.KeyFile)), "T77 key.etk cree");
                Check(Store.Data != null && Store.Data.Produits.Count > 0, "T77 catalogue d'exemple installe");

                // Connexion via LoginForm
                Store.CurrentUser = null;
                using (LoginForm lf = new LoginForm(false))
                {
                    LayoutAudit.PrepareForm(lf, false);
                    ComboBox userCb = FindNamed<ComboBox>(lf, "login.user");
                    TextBox passTb = FindNamed<TextBox>(lf, "login.pass");
                    Button okBtn = FindNamed<Button>(lf, "login.ok");
                    Check(userCb != null && passTb != null && okBtn != null, "T77 LoginForm controles trouves");
                    if (userCb.Items.Count > 0) userCb.SelectedIndex = 0;
                    passTb.Text = "Etabli-2026-Fort!";
                    okBtn.PerformClick();
                    Check(lf.Authenticated != null && lf.Authenticated.Login == "gerant", "T77 connexion gerant reussie via LoginForm");
                    Store.CurrentUser = lf.Authenticated;
                }

                // Ouverture des 12 onglets de MainForm + audit layout + grilles > 60 px
                string[] navKeys = new string[]
                {
                    "today", "works", "prod", "recep", "clients", "catalog",
                    "materials", "delivery", "billing", "stats", "exchange", "settings"
                };
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, false);
                    foreach (string key in navKeys)
                    {
                        Button navBtn = FindNamed<Button>(mf, "nav." + key);
                        Check(navBtn != null, "T77 bouton nav." + key + " present");
                        if (navBtn != null) navBtn.PerformClick();
                        LayoutAudit.ForceLayout(mf);
                        List<string> iss = LayoutAudit.Audit(mf, "T77-MainForm-" + key);
                        Check(iss.Count == 0, "T77 onglet " + key + " layout propre" + (iss.Count > 0 ? " -> " + string.Join(" | ", iss.Take(3).ToArray()) : ""));
                    }
                }
            }
            finally
            {
                Ui.SuppressDialogs = prevSuppress;
                try { NasLock.Release(); } catch { }
                Boot.RootDir = savedRoot;
                Boot.DataFolder = savedData;
                Store.DataDir = savedStoreDir;
            }
        }

        // T78 : Parcours complet metier + UI (client, produit, materiau+lot, travail, MDR, BL,
        // facture, avoir, sauvegarde, restauration en direct B5, export FEC).
        private static void T78EndToEndUiWorkflow()
        {
            Client c = StdSetup();
            Store.Data.Settings.RaisonSociale = "Labo Workflow 101";
            Store.Data.Settings.Ville = "Nantes";
            Store.Data.Settings.Siret = "12345678900011";
            Store.Data.Settings.NumeroAnsm = "ANSM-78";
            Store.Data.Settings.ResponsableMdr = "Gérant Test";

            Produit prod = AddProduit("ZIR-78", "Couronne zircone 78", 15000, true, false, 48, "dent");
            Materiau mat = AddMateriau("Zircone 78", "Z78", true);
            Lot lot = AddLot(mat, "LOT-78-A", "2028-12-31", 100000);

            Travail t = MkWork(c, prod, "36,37");
            LigneTravail ln = Store.LinesFor(t.Id)[0];
            CheckEq(2, ln.Quantite, "T78 m1 quantite par dent = 2");

            Store.GenerateTasks(t.Id);
            Store.UseLot(t.Id, ln.Id, lot.Id, 2000, "test");

            // Signature MDR
            Declaration prep = Store.GenerateDeclaration(t.Id, "");
            User signer = Store.CheckMdrSigner(_uGerant.Login, Pw);
            Declaration signed = Store.SignDeclaration(prep, signer);
            Check(signed.SigneUtc.Length > 0 && signed.PdfSha256.Length == 64, "T78 declaration MDR signee");

            // BL + livraison
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            BonLivraison bl = Store.CreateBonLivraison(c.Id, new List<string> { t.Id });
            Store.DeliverBon(bl, "remis");

            // Verifier DeliveryPage (U11)
            using (DeliveryPage dp = new DeliveryPage())
            using (Control host = LayoutAudit.HostControl(dp, false))
            {
                DataGridView g = FindNamed<DataGridView>(dp, "delivery.grid");
                Check(g != null && g.Rows.Count >= 1, "T78 U11 DeliveryPage affiche le BL livre");
            }

            // Facture + avoir
            Facture fa = Store.DraftMonthlyInvoice(c.Id, Clock.Now().ToString("yyyy-MM"));
            Store.IssueInvoice(fa);
            CheckEq(30000L, fa.TotalHt, "T78 facture 2 dents = 300 EUR HT");

            Facture av = Store.CreateCreditNote(fa.Id, new List<FactureLigne>
            {
                new FactureLigne
                {
                    Designation = "Avoir partiel T78",
                    Quantite = 1,
                    PrixHtCents = 5000,
                    TvaBp = fa.Lignes[0].TvaBp,
                    RegimeTva = fa.Lignes[0].RegimeTva,
                    MentionTva = fa.Lignes[0].MentionTva
                }
            }, "Remise");
            Check(av.TypeFacture == "avoir" && av.TotalHt == 5000, "T78 avoir cree");

            // Verifier WorkForm desactive ajout/retrait sur travail facture (m2)
            using (WorkForm wf = new WorkForm(t.Id))
            using (Control host = LayoutAudit.HostControl(wf, false))
            {
                Button addBtn = FindNamed<Button>(wf, "workform.addLine");
                Button delBtn = FindNamed<Button>(wf, "workform.delLine");
                Check(addBtn != null && !addBtn.Enabled && delBtn != null && !delBtn.Enabled, "T78 m2 boutons ligne desactives sur travail facture");
            }

            // Export FEC equilibre (M1)
            string fecText = Store.ExportFec(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            string[] fecLines = fecText.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            long sumD = 0, sumC = 0;
            for (int i = 1; i < fecLines.Length; i++)
            {
                string[] cols = fecLines[i].Split('\t');
                sumD += (long)Math.Round(decimal.Parse(cols[11].Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) * 100m);
                sumC += (long)Math.Round(decimal.Parse(cols[12].Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) * 100m);
            }
            Check(fecLines.Length >= 5 && sumD == sumC && sumD > 0, "T78 FEC equilibre Debit=" + sumD + " Credit=" + sumC);

            // Sauvegarde + mutation + restauration en direct sans redemarrage (B5)
            string lockReason;
            NasLock.Acquire(out lockReason);
            string bakDir = Path.Combine(Store.DataDir, "backups");
            string bakPath = BackupEngine.CreateBackup(bakDir, "manuel");
            Check(File.Exists(bakPath), "T78 sauvegarde chiffree creee");

            Client extra = new Client();
            extra.Nom = "Cabinet Temporaire Avant Restauration";
            Store.SaveClient(extra);
            Check(Store.Data.Clients.Any(x => x.Nom == extra.Nom), "T78 client supplementaire present avant restauration");

            BackupEngine.Restore(bakPath);
            Check(!Store.Data.Clients.Any(x => x.Nom == extra.Nom), "T78 B5 restauration en direct recharge l'etat sauvegarde");
            Check(Store.Data.Factures.Any(x => x.Numero == fa.Numero), "T78 B5 facture d'origine intacte apres restauration");
            NasLock.Release();
        }

        // T79 : Aller-retour .dentpack signe entre deux profils independants (deux Boot.RootDir) + anti-rejeu M11.
        private static void T79DentpackRoundTripTwoProfiles()
        {
            string dirA = Prepare("t79-profA");
            string dirB = Path.Combine(_root, "t79-profB-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dirB);

            // ---- Profil A (laboratoire/emetteur 1) ----
            ResetState(dirA);
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.RaisonSociale = "Labo Profil A";
            Store.Data.Settings.Siret = "11111111100011";
            ExchangeIdentity idA = Store.EnsureIdentity("Labo Profil A", "11111111100011");
            string privA = Vault.DecryptString(idA.PrivateKeyCipher);
            string keyAJson = Store.ExportDentkey();
            Store.Save();

            // Profil A signe un bon de travail (.dentpack workorder) destine au Profil B
            byte[] pkgAtoBBytes = MakeWorkorder(
                "79000001-0000-4000-8000-000000000001", "workorder",
                "79000001-0000-4000-8000-000000000001", "Labo Profil A",
                idA.Fingerprint, privA, idA.PublicKeyXml,
                "P-79A", "Patient Aller", "2026-06-15", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "Commande A vers B");
            string packAtoB = Path.Combine(_root, "t79-a-to-b" + AppInfo.PackageExt);
            File.WriteAllBytes(packAtoB, pkgAtoBBytes);
            Check(File.Exists(packAtoB), "T79 paquet workorder A->B cree");

            // ---- Profil B (laboratoire 2, Boot.RootDir independant) ----
            ResetState(dirB);
            AddUsers();
            As(_uGerant);
            Client cB = new Client { Nom = "Labo Profil A" };
            Store.SaveClient(cB);
            Store.SaveKnownClientKey(cB, keyAJson);
            ExchangeIdentity idB = Store.EnsureIdentity("Labo Profil B", "22222222200022");
            string privB = Vault.DecryptString(idB.PrivateKeyCipher);
            string keyBJson = Store.ExportDentkey();

            Store.DentImportResult imp1 = Store.ImportDentpack(packAtoB, "", null);
            Check(imp1 != null && imp1.Error.Length == 0 && imp1.CreatedWork != null,
                "T79 profil B importe et verifie le paquet signe de A" + (imp1 != null && imp1.Error.Length > 0 ? " (" + imp1.Error + ")" : ""));

            // Anti-rejeu M11 : re-importer le meme paquet sur B doit echouer
            Store.DentImportResult replay = Store.ImportDentpack(packAtoB, "", null);
            Check(replay != null && replay.Error.Length > 0, "T79 M11 rejeu du meme .dentpack refuse par B");

            // Profil B produit un paquet statut signe + un bon retour workorder vers A
            string packStatus = Path.Combine(_root, "t79-status-b" + AppInfo.PackageExt);
            if (imp1 != null && imp1.CreatedWork != null)
                Store.ExportStatusPackage(imp1.CreatedWork, "en_cours", "Prêt pour essayage vendredi", packStatus);
            Check(File.Exists(packStatus) && new FileInfo(packStatus).Length > 100, "T79 paquet statut signe B->A cree");

            byte[] pkgBtoABytes = MakeWorkorder(
                "79000002-0000-4000-8000-000000000002", "workorder",
                "79000002-0000-4000-8000-000000000002", "Labo Profil B",
                idB.Fingerprint, privB, idB.PublicKeyXml,
                "P-79B", "Patient Retour", "2026-06-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "Retour B vers A");
            string packBtoA = Path.Combine(_root, "t79-b-to-a" + AppInfo.PackageExt);
            File.WriteAllBytes(packBtoA, pkgBtoABytes);

            // ---- Retour sur Profil A (rechargement de son Boot.RootDir independant) ----
            ResetState(dirA);
            Store.Load();
            Store.CurrentUser = Store.Data.Users.First(u => u.Role == "gerant");
            Client cA2 = new Client { Nom = "Labo Profil B" };
            Store.SaveClient(cA2);
            Store.SaveKnownClientKey(cA2, keyBJson);
            Store.DentImportResult imp2 = Store.ImportDentpack(packBtoA, "", null);
            Check(imp2 != null && imp2.Error.Length == 0 && imp2.CreatedWork != null,
                "T79 profil A importe et verifie le paquet retour signe de B" + (imp2 != null && imp2.Error.Length > 0 ? " (" + imp2.Error + ")" : ""));
            Store.DentImportResult replay2 = Store.ImportDentpack(packBtoA, "", null);
            Check(replay2 != null && replay2.Error.Length > 0, "T79 M11 rejeu refuse aussi sur profil A");
        }
    }
}
