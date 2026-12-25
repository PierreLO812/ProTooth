// Établi — AGPL-3.0
// Générateur des conteneurs fictifs de tests/fixtures (procédure complète
// dans tests/fixtures/README.md) :
//  - v1.0.0 : format conteneur version 1, chiffrement ET1 version 1, tel
//    que produit par Établi 1.0.0 ;
//  - v1.0.4 : format conteneur version 1, chiffrement ET1 version 2, tel
//    que produit par Établi 1.0.4.
// Les données sont 100 % fictives (« Laboratoire Exemple »). Les clés sont
// des clés de TEST publiques, commitées avec les conteneurs : elles ne
// protègent aucune donnée réelle. Les identifiants (GUID) sont générés à
// chaque exécution : relancer l'outil produit un conteneur équivalent.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Etabli.Fixtures
{
    public static class GenFixture
    {
        // Horloge injectable : dates fictives déterministes (septembre à
        // novembre 2025).
        private static DateTime _now = new DateTime(2025, 9, 2, 9, 0, 0);

        // Clé de TEST publique du conteneur v1.0.4 : octets (3 + 7*i) mod 256.
        // Aucune donnée réelle n'est protégée par cette clé.
        private static readonly byte[] Master104 = BuildMaster104();

        // Phrase de TEST publique du conteneur v1.0.4.
        private const string Passphrase104 =
            "laboratoire exemple cle de test publique conteneur fictif sans donnee reelle";

        private static byte[] BuildMaster104()
        {
            byte[] m = new byte[32];
            for (int i = 0; i < 32; i++) m[i] = (byte)((3 + 7 * i) & 0xFF);
            return m;
        }

        public static int Main(string[] args)
        {
            try
            {
                string repo = FindRepo();
                string fx100 = Path.Combine(repo, "tests", "fixtures", "v1.0.0");
                string fx104 = Path.Combine(repo, "tests", "fixtures", "v1.0.4");
                BuildV100(fx100);
                BuildV104(fx104);
                Console.WriteLine("Conteneurs fictifs regeneres :");
                Console.WriteLine("  " + Path.Combine(fx100, "data.etdb"));
                Console.WriteLine("  " + Path.Combine(fx104, "data.etdb"));
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("ECHEC generation : " + ex.Message);
                return 1;
            }
        }

        private static string FindRepo()
        {
            string dir = Environment.CurrentDirectory;
            for (int i = 0; i < 8; i++)
            {
                if (File.Exists(Path.Combine(dir, "build.cmd")) && Directory.Exists(Path.Combine(dir, "src"))) return dir;
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            throw new Exception("dossier du depot introuvable (lancer depuis la racine du depot)");
        }

        // ------------------------------------------------------------------
        // v1.0.0 : conteneur ET1 version 1, même clé de test que la fixture
        // historique (key.etk + passphrase.txt inchangés).
        // ------------------------------------------------------------------
        private static void BuildV100(string fxDir)
        {
            if (!Directory.Exists(fxDir))
                throw new Exception("dossier fixture v1.0.0 introuvable : " + fxDir);
            string workDir = NewWorkDir("v100");
            SetupEnv(workDir);
            string phrase = File.ReadAllText(Path.Combine(fxDir, "passphrase.txt")).Trim();
            if (!Vault.UnlockWithPassphrase(fxDir, phrase))
                throw new Exception("deverrouillage de la clé de test v1.0.0 impossible");

            LabSettings s = Store.Data.Settings;
            s.RaisonSociale = "Laboratoire Exemple";
            s.FormeJuridique = "SARL";
            s.Adresse = "12 rue des Exemples";
            s.CodePostal = "75011";
            s.Ville = "Paris";
            s.Siret = "12345678901234";
            s.MentionsLegales = "Laboratoire Exemple - SARL - RCS Paris";
            User gerant = Store.CreateInitialUser("gerant", "Gérant Exemple", "Exemple-2025-A", "GE", true);
            Store.CurrentUser = gerant;
            s.ResponsableMdr = gerant.Id;

            // pièce historique déjà chiffrée dans files\ (conservée telle quelle)
            FichierRef old = new FichierRef();
            old.Id = "1159b8c7-cac2-4ee6-9b15-8e067a711d88";
            old.Nom = "fixture-100.txt";
            old.Type = "autre";
            old.TailleOctets = 31;
            old.Sha256 = "8109d52b631c1f322715c2636bdca8600e666bde323a9555127e0eb6a08695f6";
            old.Version = 1;
            old.StorageKey = "d63d4af14a0f42ee8b79866532e3fafe";
            old.Utc = "2025-09-02T07:00:00Z";
            old.ParUser = gerant.Id;
            Store.Data.Fichiers.Add(old);

            Client c1 = new Client();
            c1.Nom = "Cabinet Fixture 1.0.0";
            c1.AdresseFacturation = "1 avenue des Cabinets";
            c1.AdresseLivraison = "1 avenue des Cabinets";
            c1.CodePostal = "69003";
            c1.Ville = "Lyon";
            c1.RemiseBp = 500;
            c1.JoursPaiement = 30;
            Store.SaveClient(c1);
            Client c2 = new Client();
            c2.Nom = "Cabinet Exemple Sud";
            c2.AdresseFacturation = "3 quai des Exemples";
            c2.AdresseLivraison = "3 quai des Exemples";
            c2.CodePostal = "13001";
            c2.Ville = "Marseille";
            c2.JoursPaiement = 45;
            Store.SaveClient(c2);

            Patient p1 = new Patient();
            p1.Nom = "Exemple";
            p1.Prenom = "Une";
            p1.ClientId = c1.Id;
            Store.SavePatient(p1);
            Patient p2 = new Patient();
            p2.Nom = "Exemple";
            p2.Prenom = "Deux";
            p2.ClientId = c2.Id;
            Store.SavePatient(p2);

            Prescripteur pr = new Prescripteur();
            pr.ClientId = c1.Id;
            pr.Nom = "Dr Exemple";
            pr.Rpps = "10100000001";
            Store.SavePrescripteur(pr);

            Produit couronne = AddProd("CER-EX-100", "Couronne céramique exemple", 12000, 550);
            Produit attelle = AddProd("ATT-EX-100", "Attelle de contention exemple", 3300, 550);
            Produit bridge = AddProd("BRG-EX-100", "Bridge exemple", 45000, 2000);

            // travail 1 : couronne livrée et déclarée (septembre 2025)
            Travail t1 = MkWork(c1, p1, pr, couronne, "36", "Teinte A2 exemple.");
            Store.SetWorkStatus(t1.Id, "planifie", "");
            Store.SetWorkStatus(t1.Id, "en_cours", "");
            Store.SetWorkStatus(t1.Id, "controle", "");
            Store.SetWorkStatus(t1.Id, "pret", "");
            Declaration d1 = Store.SignDeclaration(Store.GenerateDeclaration(t1.Id, ""), gerant);
            RenameStorageKey(d1.PdfFileId, "ff00000000000000000000000000ee01");
            _now = new DateTime(2025, 9, 18, 10, 0, 0);
            List<string> ids1 = new List<string>();
            ids1.Add(t1.Id);
            Store.DeliverBon(Store.CreateBonLivraison(c1.Id, ids1), "");

            // travail 2 : bridge en cours (non livré)
            _now = new DateTime(2025, 9, 8, 9, 0, 0);
            Travail t2 = MkWork(c2, p2, pr, bridge, "36,37", "");
            Store.SetWorkStatus(t2.Id, "planifie", "");
            Store.SetWorkStatus(t2.Id, "en_cours", "");

            // travail 3 : attelle livrée (TVA 5,5 % : 181,5 centimes -> 182)
            _now = new DateTime(2025, 9, 5, 9, 0, 0);
            Travail t3 = MkWork(c1, p1, pr, attelle, "21", "");
            Store.SetWorkStatus(t3.Id, "planifie", "");
            Store.SetWorkStatus(t3.Id, "en_cours", "");
            Store.SetWorkStatus(t3.Id, "controle", "");
            Store.SetWorkStatus(t3.Id, "pret", "");
            Declaration d3 = Store.SignDeclaration(Store.GenerateDeclaration(t3.Id, ""), gerant);
            RenameStorageKey(d3.PdfFileId, "ff00000000000000000000000000ee02");
            _now = new DateTime(2025, 9, 22, 10, 0, 0);
            List<string> ids3 = new List<string>();
            ids3.Add(t3.Id);
            Store.DeliverBon(Store.CreateBonLivraison(c1.Id, ids3), "");

            // facture mensuelle septembre : remise client 5 %, TVA 5,5 %
            _now = new DateTime(2025, 9, 30, 11, 0, 0);
            Facture f1 = Store.IssueInvoice(Store.DraftMonthlyInvoice(c1.Id, "2025-09"));

            // règlement partiel fictif
            _now = new DateTime(2025, 10, 15, 9, 0, 0);
            Reglement r1 = new Reglement();
            r1.ClientId = c1.Id;
            r1.MontantCents = 5000;
            r1.Date = "2025-10-15";
            r1.Mode = "virement";
            r1.Reference = "VIR-EX-001";
            Imputation im1 = new Imputation();
            im1.FactureId = f1.Id;
            im1.MontantCents = 5000;
            r1.Imputations.Add(im1);
            Store.SaveReglement(r1);

            CheckChain("v1.0.0");
            string json = SerializeV1Format();
            File.WriteAllBytes(Path.Combine(fxDir, "data.etdb"),
                EncryptV1(Vault.MasterKey, Encoding.UTF8.GetBytes(json)));
            CopyPieces(workDir, fxDir);
            VerifyContainer(fxDir, Vault.MasterKey);
            Console.WriteLine("v1.0.0 regenere : " + json.Length + " octets JSON, chiffrement ET1 version 1.");
        }

        // ------------------------------------------------------------------
        // v1.0.4 : conteneur ET1 version 2, clé de test publique dédiée,
        // données plus riches (2 taux de TVA, remise, avoir, règlements,
        // matériaux tracés, déclarations signées).
        // ------------------------------------------------------------------
        private static void BuildV104(string fxDir)
        {
            Directory.CreateDirectory(fxDir);
            Directory.CreateDirectory(Path.Combine(fxDir, "files"));
            string workDir = NewWorkDir("v104");
            SetupEnv(workDir);
            Vault.MasterKey = Master104;
            Vault.Unlocked = true;
            Vault.UnlockedWithPassphrase = false;

            LabSettings s = Store.Data.Settings;
            s.RaisonSociale = "Laboratoire Exemple";
            s.FormeJuridique = "SARL";
            s.Adresse = "12 rue des Exemples";
            s.CodePostal = "75011";
            s.Ville = "Paris";
            s.Siret = "12345678901234";
            s.MentionsLegales = "Laboratoire Exemple - SARL - RCS Paris";
            s.NumeroAnsm = "ANSM-EX-2025-00001";
            User gerant = Store.CreateInitialUser("gerant", "Gérant Exemple", "Exemple-2025-A", "GE", true);
            Store.CurrentUser = gerant;
            s.ResponsableMdr = gerant.Id;
            Store.CreateUser("secretariat", "Secrétariat Exemple", "secretariat", "Exemple-2025-B", "SE");

            Store.ImportFileBytes("fixture-104.txt",
                Encoding.UTF8.GetBytes("Contenu chiffre en v1.0.4 - laboratoire fictif."), "", "autre");

            Client cNord = new Client();
            cNord.Nom = "Cabinet Exemple Nord";
            cNord.AdresseFacturation = "5 rue du Nord";
            cNord.AdresseLivraison = "5 rue du Nord";
            cNord.CodePostal = "75009";
            cNord.Ville = "Paris";
            cNord.RemiseBp = 500;
            cNord.JoursPaiement = 30;
            Store.SaveClient(cNord);
            Client cSud = new Client();
            cSud.Nom = "Cabinet Exemple Sud";
            cSud.AdresseFacturation = "8 avenue du Sud";
            cSud.AdresseLivraison = "8 avenue du Sud";
            cSud.CodePostal = "69002";
            cSud.Ville = "Lyon";
            cSud.JoursPaiement = 45;
            Store.SaveClient(cSud);

            Patient p1 = new Patient();
            p1.Nom = "Exemple";
            p1.Prenom = "Une";
            p1.ClientId = cNord.Id;
            Store.SavePatient(p1);
            Patient p2 = new Patient();
            p2.Nom = "Exemple";
            p2.Prenom = "Deux";
            p2.ClientId = cNord.Id;
            Store.SavePatient(p2);
            Patient p3 = new Patient();
            p3.Nom = "Exemple";
            p3.Prenom = "Trois";
            p3.ClientId = cSud.Id;
            Store.SavePatient(p3);

            Prescripteur pr1 = new Prescripteur();
            pr1.ClientId = cNord.Id;
            pr1.Nom = "Dr Exemple Nord";
            pr1.Rpps = "10100000002";
            Store.SavePrescripteur(pr1);
            Prescripteur pr2 = new Prescripteur();
            pr2.ClientId = cSud.Id;
            pr2.Nom = "Dr Exemple Sud";
            pr2.Rpps = "10100000003";
            Store.SavePrescripteur(pr2);

            Produit couronne = AddProd("CER-EX-104", "Couronne zircone exemple", 15500, 550);
            Produit attelle = AddProd("ATT-EX-104", "Attelle de contention exemple", 3300, 550);
            Produit bridge = AddProd("BRG-EX-104", "bridge céramo-métallique exemple", 48000, 2000);

            Materiau zircone = AddMat("Zircone exemple", "ZIR-EX", "ZirconEx SAS");
            Materiau ceramique = AddMat("Céramique exemple", "CER-EX", "CeramEx SAS");
            Lot lotZir = AddLot(zircone, "LOT-EX-Z01", "2027-06-30", 500000);
            Lot lotCer = AddLot(ceramique, "LOT-EX-C01", "2027-09-30", 800000);

            // septembre 2025, client Nord : couronne (5,5 %, tracée) + attelle
            Travail t1 = MkWork(cNord, p1, pr1, couronne, "36", "Teinte A2 exemple.");
            Store.LinesFor(t1.Id)[0].Materiau = zircone.Libelle;
            Store.SetWorkStatus(t1.Id, "planifie", "");
            Store.SetWorkStatus(t1.Id, "en_cours", "");
            Store.SetWorkStatus(t1.Id, "controle", "");
            Store.SetWorkStatus(t1.Id, "pret", "");
            Store.UseLot(t1.Id, Store.LinesFor(t1.Id)[0].Id, lotZir.Id, 2000, "");
            Store.SignDeclaration(Store.GenerateDeclaration(t1.Id, ""), gerant);
            _now = new DateTime(2025, 9, 18, 10, 0, 0);
            List<string> ids1 = new List<string>();
            ids1.Add(t1.Id);
            Store.DeliverBon(Store.CreateBonLivraison(cNord.Id, ids1), "");

            _now = new DateTime(2025, 9, 5, 9, 0, 0);
            Travail t3 = MkWork(cNord, p2, pr1, attelle, "21", "");
            Store.SetWorkStatus(t3.Id, "planifie", "");
            Store.SetWorkStatus(t3.Id, "en_cours", "");
            Store.SetWorkStatus(t3.Id, "controle", "");
            Store.SetWorkStatus(t3.Id, "pret", "");
            Store.SignDeclaration(Store.GenerateDeclaration(t3.Id, ""), gerant);
            _now = new DateTime(2025, 9, 22, 10, 0, 0);
            List<string> ids3 = new List<string>();
            ids3.Add(t3.Id);
            Store.DeliverBon(Store.CreateBonLivraison(cNord.Id, ids3), "");

            _now = new DateTime(2025, 9, 30, 11, 0, 0);
            Facture f1 = Store.IssueInvoice(Store.DraftMonthlyInvoice(cNord.Id, "2025-09"));

            // octobre 2025, client Sud : bridge (20 %, tracé)
            _now = new DateTime(2025, 10, 2, 9, 0, 0);
            Travail t2 = MkWork(cSud, p3, pr2, bridge, "36,37", "");
            Store.LinesFor(t2.Id)[0].Materiau = ceramique.Libelle;
            Store.SetWorkStatus(t2.Id, "planifie", "");
            Store.SetWorkStatus(t2.Id, "en_cours", "");
            Store.SetWorkStatus(t2.Id, "controle", "");
            Store.SetWorkStatus(t2.Id, "pret", "");
            Store.UseLot(t2.Id, Store.LinesFor(t2.Id)[0].Id, lotCer.Id, 3000, "");
            Store.SignDeclaration(Store.GenerateDeclaration(t2.Id, ""), gerant);
            _now = new DateTime(2025, 10, 10, 10, 0, 0);
            List<string> ids2 = new List<string>();
            ids2.Add(t2.Id);
            Store.DeliverBon(Store.CreateBonLivraison(cSud.Id, ids2), "");
            _now = new DateTime(2025, 10, 31, 11, 0, 0);
            Facture f2 = Store.IssueInvoice(Store.DraftMonthlyInvoice(cSud.Id, "2025-10"));

            // travail 4 en cours (non livré)
            _now = new DateTime(2025, 10, 20, 9, 0, 0);
            Travail t4 = MkWork(cSud, p3, pr2, couronne, "46", "");
            Store.SetWorkStatus(t4.Id, "planifie", "");
            Store.SetWorkStatus(t4.Id, "en_cours", "");

            // avoir partiel sur le bridge (une dent sur deux)
            _now = new DateTime(2025, 11, 5, 9, 0, 0);
            List<FactureLigne> avLignes = new List<FactureLigne>();
            FactureLigne src = f2.Lignes[0];
            FactureLigne av = new FactureLigne();
            av.Designation = src.Designation;
            av.Quantite = 1;
            av.PrixHtCents = src.PrixHtCents;
            av.RemiseBp = src.RemiseBp;
            av.TvaBp = src.TvaBp;
            av.RegimeTva = src.RegimeTva;
            av.MentionTva = src.MentionTva;
            av.BlNumero = src.BlNumero;
            av.TravailNumero = src.TravailNumero;
            avLignes.Add(av);
            Store.CreateCreditNote(f2.Id, avLignes, "Erreur de teinte exemple");

            // règlements : partiel sur chaque facture
            _now = new DateTime(2025, 10, 15, 9, 0, 0);
            Reglement r1 = new Reglement();
            r1.ClientId = cNord.Id;
            r1.MontantCents = 6000;
            r1.Date = "2025-10-15";
            r1.Mode = "virement";
            r1.Reference = "VIR-EX-101";
            Imputation im1 = new Imputation();
            im1.FactureId = f1.Id;
            im1.MontantCents = 6000;
            r1.Imputations.Add(im1);
            Store.SaveReglement(r1);
            _now = new DateTime(2025, 11, 20, 9, 0, 0);
            Reglement r2 = new Reglement();
            r2.ClientId = cSud.Id;
            r2.MontantCents = 40000;
            r2.Date = "2025-11-20";
            r2.Mode = "cheque";
            r2.Reference = "CHQ-EX-102";
            Imputation im2 = new Imputation();
            im2.FactureId = f2.Id;
            im2.MontantCents = 40000;
            r2.Imputations.Add(im2);
            Store.SaveReglement(r2);

            CheckChain("v1.0.4");
            string json = SerializeV1Format();
            File.WriteAllBytes(Path.Combine(fxDir, "data.etdb"),
                AesBox.Encrypt(Master104, Encoding.UTF8.GetBytes(json)));
            WriteKeyFile(fxDir, Master104, Passphrase104);
            File.WriteAllText(Path.Combine(fxDir, "passphrase.txt"), Passphrase104 + "\r\n");
            CopyPieces(workDir, fxDir);
            if (!Vault.VerifyPassphrase(fxDir, Passphrase104))
                throw new Exception("verification de la clé de test v1.0.4 impossible");
            VerifyContainer(fxDir, Master104);
            Console.WriteLine("v1.0.4 regenere : " + json.Length + " octets JSON, chiffrement ET1 version 2.");
        }

        // ------------------------------------------------------------------
        // utilitaires
        // ------------------------------------------------------------------

        private static Produit AddProd(string code, string libelle, long prixCents, int tvaBp)
        {
            Produit p = new Produit();
            p.Code = code;
            p.Libelle = libelle;
            p.Famille = "fixe";
            p.PrixHtCents = prixCents;
            p.TvaBp = tvaBp;
            p.RegimeTva = "normal";
            p.DispositifSurMesure = true;
            p.Implantable = false;
            p.DureeStdHeures = 48;
            p.UnitePar = "dent";
            return Store.SaveProduit(p);
        }

        private static Materiau AddMat(string libelle, string reference, string fabricant)
        {
            Materiau m = new Materiau();
            m.Fabricant = fabricant;
            m.Reference = reference;
            m.Libelle = libelle;
            m.MarquageCe = true;
            m.Traceable = true;
            m.Unite = "g";
            m.SeuilMilli = 1000;
            m.Alias.Add(reference);
            return Store.SaveMateriau(m);
        }

        private static Lot AddLot(Materiau m, string numero, string peremption, long quantiteMilli)
        {
            Lot l = new Lot();
            l.MateriauId = m.Id;
            l.Numero = numero;
            l.PeremptionDate = peremption;
            l.QuantiteMilli = quantiteMilli;
            return Store.SaveLot(l);
        }

        private static Travail MkWork(Client c, Patient p, Prescripteur pr, Produit prod,
            string dents, string instructions)
        {
            List<LigneTravail> lignes = new List<LigneTravail>();
            LigneTravail l = new LigneTravail();
            l.ProduitId = prod.Id;
            l.Dents = dents;
            lignes.Add(l);
            return Store.CreateWork(c.Id, p.Id, pr != null ? pr.Id : "", lignes, _now, instructions, "manuel");
        }

        private static void RenameStorageKey(string fileId, string newKey)
        {
            FichierRef f = null;
            foreach (FichierRef x in Store.Data.Fichiers)
                if (x.Id == fileId) f = x;
            if (f == null) return;
            string oldPath = Store.FilePath(f);
            string newPath = Path.Combine(Path.GetDirectoryName(oldPath), newKey);
            if (File.Exists(oldPath)) File.Move(oldPath, newPath);
            f.StorageKey = newKey;
        }

        private static void CheckChain(string label)
        {
            int brokenAt;
            if (!Store.VerifyAuditChain(out brokenAt))
                throw new Exception("chaine d'audit cassee (" + label + ", seq " + brokenAt + ")");
        }

        // JSON au format 1.0.x : Version 1 et aucun membre apparu après la
        // 1.0.4 (UnknownKeys).
        private static string SerializeV1Format()
        {
            int version = Store.Data.Version;
            Store.Data.Version = 1;
            string json = FastJsonWriter.Serialize(Store.Data);
            Store.Data.Version = version;
            json = json.Replace(",\"UnknownKeys\":{}", "").Replace(",\"UnknownKeys\":null", "");
            return json;
        }

        private static string NewWorkDir(string name)
        {
            string dir = Path.Combine(Path.GetTempPath(),
                "etabli-genfixture-" + name + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(Path.Combine(dir, "files"));
            return dir;
        }

        private static void SetupEnv(string workDir)
        {
            _now = new DateTime(2025, 9, 2, 9, 0, 0);
            Clock.Now = delegate { return _now; };
            string root = Path.Combine(Path.GetTempPath(), "etabli-genfixture-root");
            Directory.CreateDirectory(root);
            Boot.RootDir = root;
            Boot.DataFolder = workDir;
            Store.DataDir = workDir;
            Vault.KeyFilePath = Path.Combine(workDir, AppInfo.KeyFile);
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            Vault.UnlockedWithPassphrase = false;
            Store.Data = new AppData();
            Store.CurrentUser = null;
            Store.WritesBlocked = false;
            Store.WritesBlockedReason = "";
            Store.UnreadableContainer = false;
            Store.UpgradedFromOlder = 0;
            LicenseState.ReadOnly = false;
            LicenseState.ClockAhead = false;
            LicenseState.ClockAheadMessage = "";
            LicenseState.ClockInconsistent = false;
            LicenseState.Mode = "trial";
            LicenseState.Current = null;
            NasLock.IsWriter = false;
            if (Store.UiAlerts != null) Store.UiAlerts.Clear();
        }

        // Copie les pièces chiffrées créées pendant la génération.
        private static void CopyPieces(string workDir, string fxDir)
        {
            string src = Path.Combine(workDir, "files");
            string dst = Path.Combine(fxDir, "files");
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(src))
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        }

        // Relit le conteneur écrit pour vérifier qu'il est bien decryptable.
        private static void VerifyContainer(string fxDir, byte[] master)
        {
            byte[] boxed = File.ReadAllBytes(Path.Combine(fxDir, "data.etdb"));
            byte[] plain;
            if (!AesBox.TryDecrypt(master, boxed, out plain))
                throw new Exception("conteneur illisible apres generation : " + fxDir);
            AppData d = FastJsonReader.Deserialize<AppData>(Encoding.UTF8.GetString(plain));
            if (d == null || d.Clients.Count == 0)
                throw new Exception("conteneur invalide apres generation : " + fxDir);
        }

        // Chiffrement ET1 version 1, tel qu'écrit par Établi 1.0.0 (une
        // seule clé pour l'AES et le HMAC). IV fixe : conteneur de test,
        // procédure reproductible octet par octet.
        private static byte[] EncryptV1(byte[] key, byte[] plain)
        {
            byte[] iv = new byte[16];
            for (int i = 0; i < 16; i++) iv[i] = (byte)(i + 1);
            byte[] ct;
            using (AesCryptoServiceProvider aes = new AesCryptoServiceProvider())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key;
                aes.IV = iv;
                using (ICryptoTransform enc = aes.CreateEncryptor())
                    ct = enc.TransformFinalBlock(plain, 0, plain.Length);
            }
            byte[] boxed = new byte[52 + ct.Length];
            boxed[0] = (byte)'E';
            boxed[1] = (byte)'T';
            boxed[2] = (byte)'1';
            boxed[3] = 1;
            Buffer.BlockCopy(iv, 0, boxed, 4, 16);
            Buffer.BlockCopy(ct, 0, boxed, 20, ct.Length);
            using (HMACSHA256 mac = new HMACSHA256(key))
            {
                byte[] h = mac.ComputeHash(boxed, 0, 20 + ct.Length);
                Buffer.BlockCopy(h, 0, boxed, 20 + ct.Length, 32);
            }
            return boxed;
        }

        // key.etk au format ETKEY version 1 (voir src/Crypto.cs) : blob
        // DPAPI local (facultatif hors du poste générateur) + phrase de
        // récupération. Ne protège que des données de test.
        private static void WriteKeyFile(string dir, byte[] master, string passphrase)
        {
            byte[] entropy = new byte[16];
            for (int i = 0; i < 16; i++) entropy[i] = (byte)(0xA0 + i);
            byte[] dpapi = ProtectedData.Protect(master, entropy, DataProtectionScope.CurrentUser);
            byte[] passSalt = new byte[16];
            for (int i = 0; i < 16; i++) passSalt[i] = (byte)(0x50 + i);
            byte[] passKey = Pbkdf2.Derive(Vault.NormalizePassphrase(passphrase), passSalt,
                Pbkdf2.Iterations, 32);
            byte[] passBlob = AesBox.Encrypt(passKey, master);
            byte[] checkBlob = AesBox.Encrypt(master, Encoding.UTF8.GetBytes("ET-KEY-CHECK"));
            string path = Path.Combine(dir, AppInfo.KeyFile);
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write(new byte[] { (byte)'E', (byte)'T', (byte)'K', (byte)'E', (byte)'Y' });
                w.Write((byte)1);
                w.Write(entropy);
                w.Write(dpapi.Length);
                w.Write(dpapi);
                w.Write(passSalt);
                w.Write(Pbkdf2.Iterations);
                w.Write(passBlob.Length);
                w.Write(passBlob);
                w.Write(checkBlob.Length);
                w.Write(checkBlob);
            }
        }
    }
}
