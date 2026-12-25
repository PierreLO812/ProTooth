// Établi — AGPL-3.0
// Tests 1.1.0 du chantier données (§3.4) : migrations sans perte (T133),
// audit des montants au centime (T134), chaînes interdites dans les
// documents clients (T138), champs obligatoires MDR et FEC équilibré (T139).
// Les conteneurs de test viennent de tests/fixtures (clés de test
// publiques, données 100 % fictives « Laboratoire Exemple »).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        // --------------------------------------------------------------
        // utilitaires communs
        // --------------------------------------------------------------

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null) return a == b;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // Copie une fixture vers un dossier de travail vierge et la
        // déverrouille avec sa clé de test publique (phrase commitée).
        private static string FxPrepare(string fxDir, string tag)
        {
            string work = Path.Combine(_root, "fx-" + tag + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(work);
            Directory.CreateDirectory(Path.Combine(work, "files"));
            File.Copy(Path.Combine(fxDir, "data.etdb"), Path.Combine(work, "data.etdb"));
            File.Copy(Path.Combine(fxDir, "key.etk"), Path.Combine(work, "key.etk"));
            foreach (string f in Directory.GetFiles(Path.Combine(fxDir, "files")))
                File.Copy(f, Path.Combine(work, "files", Path.GetFileName(f)));
            ResetState(work);
            Vault.MasterKey = null;
            Vault.Unlocked = false;
            string phrase = File.ReadAllText(Path.Combine(fxDir, "passphrase.txt")).Trim();
            Check(Vault.UnlockWithPassphrase(work, phrase),
                "FxPrepare " + tag + " : déverrouillage par la clé de test publique");
            return work;
        }

        // Montant FEC ("153,34") -> centimes (15334), sans perte.
        private static long FecCents(string s)
        {
            decimal d;
            if (!decimal.TryParse(s, NumberStyles.Number, CultureInfo.GetCultureInfo("fr-FR"), out d))
                return 0;
            return (long)(d * 100m);
        }

        private sealed class FecEcriture
        {
            public long Debit = 0;
            public long Credit = 0;
            public List<string[]> Rows = new List<string[]>();
        }

        // Vérifie un texte FEC : 18 colonnes dans l'ordre légal, équilibre
        // débit == crédit au centime par écriture et au total, numérotation
        // continue sans trou, aucune devise étrangère.
        private static void AuditFecText(string fec, string label)
        {
            string[] lines = fec.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            Check(lines.Length >= 2, label + " : le FEC contient un en-tête et des écritures");
            CheckEq(string.Join("|", Store.FecColumns), lines[0].Replace('\t', '|'),
                label + " : 18 colonnes dans l'ordre légal");
            Dictionary<string, FecEcriture> byNum = new Dictionary<string, FecEcriture>();
            List<string> order = new List<string>();
            long totalDebit = 0;
            long totalCredit = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                string[] fl = lines[i].Split('\t');
                CheckEq(18, fl.Length, label + " : ligne " + i + " à 18 champs");
                if (fl.Length != 18) continue;
                FecEcriture e;
                if (!byNum.TryGetValue(fl[2], out e))
                {
                    e = new FecEcriture();
                    byNum[fl[2]] = e;
                    order.Add(fl[2]);
                }
                e.Rows.Add(fl);
                long debit = FecCents(fl[11]);
                long credit = FecCents(fl[12]);
                e.Debit += debit;
                e.Credit += credit;
                totalDebit += debit;
                totalCredit += credit;
                Check(fl[0] == "VT", label + " : journal des ventes VT");
                Check(fl[8].Length > 0, label + " : ligne " + i + " rattachée à une pièce");
                Check(fl[16].Length == 0 && fl[17].Length == 0,
                    label + " : pas de montant en devise (comptabilité en euro)");
            }
            CheckEq(byNum.Count, order.Count, label + " : une écriture par numéro");
            for (int i = 0; i < order.Count; i++)
            {
                CheckEq((i + 1).ToString("00000", CultureInfo.InvariantCulture), order[i],
                    label + " : écriture " + (i + 1) + " numérotée sans trou");
            }
            foreach (KeyValuePair<string, FecEcriture> kv in byNum)
            {
                CheckEq(kv.Value.Debit, kv.Value.Credit,
                    label + " : écriture " + kv.Key + " équilibrée au centime");
            }
            CheckEq(totalDebit, totalCredit, label + " : FEC équilibré au centime (total)");
            Console.WriteLine("  " + label + " : " + byNum.Count + " écritures, débit == crédit == " +
                (totalDebit / 100m).ToString("0.00", CultureInfo.InvariantCulture) + " EUR.");
        }

        // Somme des lignes = totaux de la facture, au centime, arrondi
        // demi-supérieur ligne par ligne.
        private static void AuditFactureSums(Facture f, string label)
        {
            long ht = 0;
            long tva = 0;
            foreach (FactureLigne l in f.Lignes)
            {
                long lineHt = Store.LineTotalHt(l);
                CheckEq(lineHt, l.TotalHtCents, label + " " + f.Numero + " : total de ligne figé identique au recalcul");
                ht += lineHt;
                if (l.RegimeTva != "exonere_261_4_1" && l.RegimeTva != "franchise_293b")
                    tva += Store.TvaOfLine(lineHt, l.TvaBp);
            }
            CheckEq(f.TotalHt, ht, label + " " + f.Numero + " : somme des lignes == total HT");
            CheckEq(f.TotalTva, tva, label + " " + f.Numero + " : TVA recalculée ligne par ligne");
            CheckEq(f.TotalTtc, f.TotalHt + f.TotalTva, label + " " + f.Numero + " : TTC == HT + TVA");
            long byRate = 0;
            foreach (KeyValuePair<string, long> kv in f.TotauxParTaux) byRate += kv.Value;
            CheckEq(f.TotalHt, byRate, label + " " + f.Numero + " : totaux par taux == total HT");
        }

        // Vérifie que le FEC contient, pour chaque facture/avoir, les
        // montants exacts du document au centime (avoir en sens inverse).
        private static void AuditFecAmounts(string fec, List<Facture> factures, string label)
        {
            string[] lines = fec.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (Facture f in factures)
            {
                long ttc = 0;
                long ht = 0;
                long tva = 0;
                bool isAvoir = f.TypeFacture == "avoir";
                for (int i = 1; i < lines.Length; i++)
                {
                    string[] fl = lines[i].Split('\t');
                    if (fl.Length != 18 || fl[8] != f.Numero) continue;
                    // sens comptable : la facture débite le client (411) et
                    // crédite les produits (701) et la TVA (445710) ; l'avoir
                    // inverse chaque sens, d'où des montants négatifs.
                    if (fl[4] == "411000") ttc += FecCents(fl[11]) - FecCents(fl[12]);
                    else if (fl[4] == "701000") ht += FecCents(fl[12]) - FecCents(fl[11]);
                    else if (fl[4] == "445710") tva += FecCents(fl[12]) - FecCents(fl[11]);
                }
                CheckEq((isAvoir ? -1L : 1L) * f.TotalTtc, ttc, label + " " + f.Numero + " : FEC porte le TTC exact au centime");
                CheckEq((isAvoir ? -1L : 1L) * f.TotalHt, ht, label + " " + f.Numero + " : FEC porte le HT exact au centime");
                CheckEq((isAvoir ? -1L : 1L) * f.TotalTva, tva, label + " " + f.Numero + " : FEC porte la TVA exacte au centime");
                if (isAvoir)
                {
                    Check(ttc < 0 && ht < 0, label + " " + f.Numero + " : avoir en sens inverse au FEC");
                }
            }
        }

        private static void AddInvLine(Facture f, string desig, int qte, long pu, int remiseBp, int tvaBp)
        {
            FactureLigne l = new FactureLigne();
            l.Designation = desig;
            l.Quantite = qte;
            l.PrixHtCents = pu;
            l.RemiseBp = remiseBp;
            l.TvaBp = tvaBp;
            l.RegimeTva = "normal";
            f.Lignes.Add(l);
        }

        // --------------------------------------------------------------
        // T133 : migrations 1.0.x -> 1.1.0 sans perte, sauvegarde
        // pré-migration, idempotence, conteneur corrompu intact.
        // --------------------------------------------------------------
        private static void T133MigrationNoLoss()
        {
            string repo = FindRepo();
            string fx100 = Path.Combine(repo, "tests", "fixtures", "v1.0.0");
            string fx104 = Path.Combine(repo, "tests", "fixtures", "v1.0.4");
            Check(Directory.Exists(fx100) && File.Exists(Path.Combine(fx100, "data.etdb")),
                "T133 fixture 1.0.0 présente");
            Check(Directory.Exists(fx104) && File.Exists(Path.Combine(fx104, "data.etdb")),
                "T133 fixture 1.0.4 présente");
            Check(File.Exists(Path.Combine(fx100, "key.etk")) && File.Exists(Path.Combine(fx100, "passphrase.txt")),
                "T133 clé de test publique 1.0.0 commise");
            Check(File.Exists(Path.Combine(fx104, "key.etk")) && File.Exists(Path.Combine(fx104, "passphrase.txt")),
                "T133 clé de test publique 1.0.4 commise");
            if (!Directory.Exists(fx100) || !Directory.Exists(fx104)) return;

            T133OpenFixture(fx100, "v1.0.0", "Cabinet Fixture 1.0.0", 2, 3, 2, 1, 2, 1, 2);
            T133OpenFixture(fx104, "v1.0.4", "Cabinet Exemple Nord", 2, 4, 3, 3, 3, 2, 3);

            // --- clé racine inconnue d'une version antérieure : conservée
            string work = FxPrepare(fx104, "inconnu");
            byte[] raw = File.ReadAllBytes(Path.Combine(work, "data.etdb"));
            byte[] plain;
            Check(AesBox.TryDecrypt(Vault.MasterKey, raw, out plain), "T133 conteneur inconnu lisible");
            string json = Encoding.UTF8.GetString(plain);
            json = json.Substring(0, json.Length - 1) +
                ",\"ChampFuturExemple\":{\"note\":\"donnee inconnue\",\"nombre\":42}}";
            File.WriteAllBytes(Path.Combine(work, "data.etdb"),
                AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(json)));
            Store.Data = new AppData();
            Store.Load();
            Check(Store.Data.UnknownKeys != null && Store.Data.UnknownKeys.ContainsKey("ChampFuturExemple"),
                "T133 clé inconnue d'une version antérieure conservée");
            if (Store.Data.UnknownKeys != null && Store.Data.UnknownKeys.ContainsKey("ChampFuturExemple"))
            {
                CheckEq("{\"note\":\"donnee inconnue\",\"nombre\":42}", Store.Data.UnknownKeys["ChampFuturExemple"],
                    "T133 valeur de la clé inconnue intacte (JSON brut)");
            }
            Store.Save();
            byte[] raw2 = File.ReadAllBytes(Path.Combine(work, "data.etdb"));
            byte[] plain2;
            Check(AesBox.TryDecrypt(Vault.MasterKey, raw2, out plain2), "T133 conteneur réécrit lisible");
            string json2 = Encoding.UTF8.GetString(plain2);
            Check(json2.Contains("ChampFuturExemple") && json2.Contains("donnee inconnue"),
                "T133 clé inconnue réécrite dans le conteneur sauvegardé");
            Store.Data = new AppData();
            Store.Load();
            Check(Store.Data.UnknownKeys != null && Store.Data.UnknownKeys.ContainsKey("ChampFuturExemple"),
                "T133 clé inconnue conservée après ré-ouverture");

            // --- conteneur corrompu : intact, copies conservées, message
            // français, aucun écrasement (sauvegarde pré-migration conservée)
            string workC = FxPrepare(fx104, "corrompu");
            Store.Data = new AppData();
            Store.Load();                                  // migration + sauvegarde pré-migration
            Store.Save();                                  // conteneur 1.1.0 écrit
            Check(Directory.GetFiles(workC, "data.etdb.premigration-*").Length == 1,
                "T133 corrompu : sauvegarde pré-migration présente avant l'essai");
            try { File.Delete(Path.Combine(workC, "data.etdb.bak")); } catch { }
            byte[] broken = (byte[])File.ReadAllBytes(Path.Combine(workC, "data.etdb")).Clone();
            for (int i = 30; i < 90 && i < broken.Length; i++) broken[i] ^= 0x5A;
            File.WriteAllBytes(Path.Combine(workC, "data.etdb"), broken);
            Store.Data = new AppData();
            Store.Load();
            Check(Store.UnreadableContainer, "T133 corrompu : conteneur signalé illisible");
            Check(BytesEqual(broken, File.ReadAllBytes(Path.Combine(workC, "data.etdb"))),
                "T133 corrompu : fichier intact, aucun écrasement");
            Check(Directory.GetFiles(workC, "data.etdb.corrupt-*").Length == 1,
                "T133 corrompu : copie de secours conservée");
            bool alerteFr = false;
            foreach (string a in Store.UiAlerts)
                if (a != null && a.Contains("endommagé")) alerteFr = true;
            Check(alerteFr, "T133 corrompu : message français clair affiché");
            Check(Directory.GetFiles(workC, "data.etdb.premigration-*").Length == 1,
                "T133 corrompu : sauvegarde pré-migration conservée");
            CheckThrows(delegate { Store.Save(); }, "T133 corrompu : écriture refusée sur conteneur illisible");
        }

        // Ouvre une fixture, vérifie la migration sans perte, la sauvegarde
        // pré-migration et l'idempotence.
        private static void T133OpenFixture(string fxDir, string label, string clientZero,
            int clients, int travaux, int patients, int factures, int declarations,
            int reglements, int bons)
        {
            string work = FxPrepare(fxDir, label);
            byte[] raw0 = File.ReadAllBytes(Path.Combine(work, "data.etdb"));
            byte[] plain0;
            Check(AesBox.TryDecrypt(Vault.MasterKey, raw0, out plain0),
                "T133 " + label + " : conteneur d'origine déchiffré par la clé de test");
            string json0 = Encoding.UTF8.GetString(plain0);
            Check(json0.StartsWith("{\"Version\":1,", StringComparison.Ordinal),
                "T133 " + label + " : conteneur écrit au format version 1 (1.0.x)");
            CheckEq((label == "v1.0.0") ? 1 : 2, (int)raw0[3],
                "T133 " + label + " : chiffrement du format d'époque");
            Check(json0.IndexOf("\"UnknownKeys\":") < 0,
                "T133 " + label + " : aucun membre apparu après la 1.0.4");
            AppData before = FastJsonReader.Deserialize<AppData>(json0);
            Check(before != null, "T133 " + label + " : conteneur d'origine lisible avant migration");
            if (before == null) return;

            Store.Data = new AppData();
            Store.Load();
            CheckEq(2, Store.Data.Version, "T133 " + label + " : migré vers la version 2 du conteneur");
            CheckEq(1, Store.UpgradedFromOlder, "T133 " + label + " : provenance 1.0.x signalée");
            string[] pre = Directory.GetFiles(work, "data.etdb.premigration-*");
            Check(pre.Length == 1, "T133 " + label + " : sauvegarde pré-migration créée (copie horodatée)");
            if (pre.Length == 1)
            {
                Check(BytesEqual(raw0, File.ReadAllBytes(pre[0])),
                    "T133 " + label + " : sauvegarde pré-migration identique au conteneur d'origine");
            }
            Check(BytesEqual(raw0, File.ReadAllBytes(Path.Combine(work, "data.etdb"))),
                "T133 " + label + " : conteneur d'origine intact (migration en mémoire seulement)");
            // sans perte : entités relues à l'identique
            CheckEq(clients, Store.Data.Clients.Count, "T133 " + label + " : clients conservés");
            CheckEq(travaux, Store.Data.Travaux.Count, "T133 " + label + " : travaux conservés");
            CheckEq(patients, Store.Data.Patients.Count, "T133 " + label + " : patients conservés");
            CheckEq(factures, Store.Data.Factures.Count, "T133 " + label + " : factures conservées");
            CheckEq(declarations, Store.Data.Declarations.Count, "T133 " + label + " : déclarations conservées");
            CheckEq(reglements, Store.Data.Reglements.Count, "T133 " + label + " : règlements conservés");
            CheckEq(bons, Store.Data.Bons.Count, "T133 " + label + " : bons de livraison conservés");
            int lignesF = 0;
            foreach (Facture f in before.Factures) lignesF += f.Lignes.Count;
            int lignesA = 0;
            foreach (Facture f in Store.Data.Factures) lignesA += f.Lignes.Count;
            CheckEq(lignesF, lignesA, "T133 " + label + " : lignes de facture conservées");
            if (Store.Data.Clients.Count > 0)
                CheckEq(clientZero, Store.Data.Clients[0].Nom, "T133 " + label + " : premier cabinet identique");
            int brokenAt;
            Check(Store.VerifyAuditChain(out brokenAt), "T133 " + label + " : chaîne d'audit intacte après migration");

            // idempotence : enregistrer puis ré-ouvrir ne re-migre pas
            Store.Save();
            Check(Directory.GetFiles(work, "data.etdb.premigration-*").Length == 1,
                "T133 " + label + " : aucune nouvelle sauvegarde pré-migration après enregistrement");
            byte[] raw1 = File.ReadAllBytes(Path.Combine(work, "data.etdb"));
            byte[] plain1;
            Check(AesBox.TryDecrypt(Vault.MasterKey, raw1, out plain1), "T133 " + label + " : conteneur 1.1.0 lisible");
            string json1 = Encoding.UTF8.GetString(plain1);
            Check(json1.StartsWith("{\"Version\":2,", StringComparison.Ordinal),
                "T133 " + label + " : conteneur réécrit au format version 2");
            Store.Data = new AppData();
            Store.UpgradedFromOlder = 0;
            Store.Load();
            CheckEq(2, Store.Data.Version, "T133 " + label + " : ré-ouverture sans re-migration");
            CheckEq(0, Store.UpgradedFromOlder, "T133 " + label + " : aucune provenance signalée à la ré-ouverture");
            CheckEq(clients, Store.Data.Clients.Count, "T133 " + label + " : entités intactes après ré-ouverture");
            Check(Directory.GetFiles(work, "data.etdb.premigration-*").Length == 1,
                "T133 " + label + " : toujours une seule sauvegarde pré-migration");
            CheckNoThrow(delegate { Store.Migrate(1); Store.Migrate(1); },
                "T133 " + label + " : Migrate idempotent (relances sans effet)");
            CheckNoThrow(delegate { Store.Save(); }, "T133 " + label + " : enregistrement après migration");
            CheckEq(2, Store.Data.Version, "T133 " + label + " : version inchangée après Migrate relancé");
        }

        // --------------------------------------------------------------
        // T134 : audit des montants — long/centimes partout, arrondi
        // demi-supérieur documenté, sommes lignes == totaux == FEC au
        // centime, sur les fixtures et sur des conteneurs générés.
        // --------------------------------------------------------------
        private static void T134AmountsAudit()
        {
            string repo = FindRepo();

            // 1) arrondi unique demi-supérieur au centime, cas génants
            CheckEq(6L, Store.TvaOfLine(100, 550), "T134 TVA 5,5 % de 1,00 EUR : 5,5 -> 6 (demi-supérieur)");
            CheckEq(5L, Store.TvaOfLine(90, 550), "T134 TVA 4,95 -> 5 centimes");
            CheckEq(182L, Store.TvaOfLine(3300, 550), "T134 TVA 181,5 -> 182 (cas exactement 0,005)");
            CheckEq(18L, Store.TvaOfLine(333, 550), "T134 TVA 18,315 -> 18");
            CheckEq(1L, Store.TvaOfLine(3, 2000), "T134 TVA 0,6 -> 1");
            CheckEq(19200L, Store.TvaOfLine(96000, 2000), "T134 TVA 20 % exacte au centime");
            FactureLigne rl = new FactureLigne();
            rl.PrixHtCents = 12000;
            rl.Quantite = 1;
            rl.RemiseBp = 500;
            CheckEq(11400L, Store.LineTotalHt(rl), "T134 remise 5 % : 120,00 -> 114,00 EUR");
            FactureLigne rl2 = new FactureLigne();
            rl2.PrixHtCents = 333;
            rl2.Quantite = 3;
            rl2.RemiseBp = 550;
            CheckEq(944L, Store.LineTotalHt(rl2), "T134 remise 5,5 % : 999 - 54,945 arrondi à 55 -> 944");

            // l'arrondi est documenté dans le code de calcul
            string billing = File.ReadAllText(Path.Combine(repo, "src", "StoreBilling.cs"));
            Check(billing.IndexOf("half-up", StringComparison.OrdinalIgnoreCase) >= 0,
                "T134 arrondi demi-supérieur documenté dans le code de facturation");
            string fecSrc = File.ReadAllText(Path.Combine(repo, "src", "Fec.cs"));
            Check(fecSrc.IndexOf("demi-supérieur", StringComparison.OrdinalIgnoreCase) >= 0,
                "T134 arrondi documenté dans le code FEC");

            // 2) source : aucun nombre à virgule flottante dans la couche
            // de calcul et de persistance des montants. L'affichage UI
            // (hauteurs de barres, cellules) peut dessiner en local : un
            // montant calculé, stocké ou exporté, jamais.
            string[] moneyFiles = new string[]
            {
                "Store.cs", "StoreBilling.cs", "Fec.cs", "StoreMdr.cs", "StoreClients.cs",
                "StoreWork.cs", "StoreDelivery.cs", "StoreMaterials.cs", "StoreCatalog.cs",
                "StoreArchive.cs", "StoreImport.cs", "StoreSession.cs", "StoreEvents.cs",
                "Models.cs", "BackupEngine.cs", "Pseudonymizer.cs"
            };
            foreach (string mf in moneyFiles)
            {
                string p = Path.Combine(repo, "src", mf);
                if (!File.Exists(p)) continue;
                string src = File.ReadAllText(p);
                Check(src.IndexOf("double", StringComparison.Ordinal) < 0,
                    "T134 " + mf + " : aucun type double");
                Check(src.IndexOf("float", StringComparison.Ordinal) < 0,
                    "T134 " + mf + " : aucun type float");
            }
            string[] moneyIds = new string[]
            {
                "PrixHtCents", "TotalHt", "TotalTva", "TotalTtc", "MontantCents", "RemiseBp",
                "TvaBp", "TvaOfLine", "LineTotalHt", "IndemniteRecouvrementCents"
            };
            foreach (string srcFile in Directory.GetFiles(Path.Combine(repo, "src"), "*.cs"))
            {
                string[] rows = File.ReadAllLines(srcFile);
                for (int i = 0; i < rows.Length; i++)
                {
                    string row = rows[i];
                    if (row.IndexOf("double", StringComparison.Ordinal) < 0 &&
                        row.IndexOf("float", StringComparison.Ordinal) < 0) continue;
                    foreach (string id in moneyIds)
                    {
                        Check(row.IndexOf(id, StringComparison.Ordinal) < 0,
                            "T134 " + Path.GetFileName(srcFile) + ":" + (i + 1) + " : montant (" +
                            id + ") sur une ligne à virgule flottante");
                    }
                }
            }

            // 3) fixtures : somme des lignes = totaux = FEC, au centime
            T134AuditFixture(Path.Combine(repo, "tests", "fixtures", "v1.0.0"), "v1.0.0",
                new long[] { 14535, 799, 15334 });
            T134AuditFixture(Path.Combine(repo, "tests", "fixtures", "v1.0.4"), "v1.0.4",
                new long[] { 17860, 982, 18842, 96000, 19200, 115200, 48000, 9600, 57600 });

            // 4) conteneur généré : 2 taux de TVA, remise, avoir, règlement
            // partiel ; totaux, FEC et journal CSV d'accord au centime
            Client c = StdSetup();
            Facture f = new Facture();
            f.ClientId = c.Id;
            f.Periode = "2026-03";
            AddInvLine(f, "Couronne exemple A", 2, 3300, 0, 550);     // TVA 363 exacte
            AddInvLine(f, "Couronne exemple B", 1, 15500, 500, 550);  // remise puis 809,875 -> 810
            AddInvLine(f, "Bridge exemple C", 2, 4800, 0, 2000);      // TVA 1920 exacte
            Facture emise = Store.IssueInvoice(f);
            CheckEq(30925L, emise.TotalHt, "T134 conteneur généré : total HT attendu");
            CheckEq(3093L, emise.TotalTva, "T134 conteneur généré : total TVA attendu (363 + 810 + 1920)");
            CheckEq(34018L, emise.TotalTtc, "T134 conteneur généré : total TTC attendu");
            AuditFactureSums(emise, "T134 généré");

            // avoir partiel (une couronne A sur deux)
            List<FactureLigne> avLignes = new List<FactureLigne>();
            FactureLigne av = new FactureLigne();
            av.Designation = emise.Lignes[0].Designation;
            av.Quantite = 1;
            av.PrixHtCents = emise.Lignes[0].PrixHtCents;
            av.RemiseBp = emise.Lignes[0].RemiseBp;
            av.TvaBp = emise.Lignes[0].TvaBp;
            av.RegimeTva = emise.Lignes[0].RegimeTva;
            avLignes.Add(av);
            Facture avoir = Store.CreateCreditNote(emise.Id, avLignes, "Correction exemple T134");
            CheckEq(3300L, avoir.TotalHt, "T134 avoir : HT attendu");
            CheckEq(182L, avoir.TotalTva, "T134 avoir : TVA 181,5 -> 182 (demi-supérieur)");
            CheckEq(3482L, avoir.TotalTtc, "T134 avoir : TTC attendu");
            AuditFactureSums(avoir, "T134 généré");

            // règlement partiel : solde exact au centime
            Reglement r = new Reglement();
            r.ClientId = c.Id;
            r.MontantCents = 10000;
            Imputation im = new Imputation();
            im.FactureId = emise.Id;
            im.MontantCents = 10000;
            r.Imputations.Add(im);
            Store.SaveReglement(r);
            CheckEq("partiel", Store.InvoicePayStatus(emise), "T134 règlement partiel : statut");
            CheckEq(20536L, Store.InvoiceBalanceCents(emise), "T134 solde = TTC - avoir - règlement");

            // FEC : écritures multiples équilibrées, montants exacts
            string fec = Store.ExportFec(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            List<Facture> toutes = new List<Facture>();
            toutes.Add(emise);
            toutes.Add(avoir);
            AuditFecText(fec, "T134 généré FEC");
            AuditFecAmounts(fec, toutes, "T134 généré");

            // journal CSV des ventes : mêmes totaux que le FEC au centime
            string csv = Store.ExportSalesCsv(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            long csvHt = 0;
            long csvTva = 0;
            long csvTtc = 0;
            string[] csvLines = csv.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < csvLines.Length; i++)
            {
                string[] cells = csvLines[i].Split(';');
                if (cells.Length < 6) continue;
                csvHt += FecCents(cells[3]);
                csvTva += FecCents(cells[4]);
                csvTtc += FecCents(cells[5]);
            }
            CheckEq(emise.TotalHt - avoir.TotalHt, csvHt, "T134 CSV : HT net de l'avoir == FEC au centime");
            CheckEq(emise.TotalTva - avoir.TotalTva, csvTva, "T134 CSV : TVA nette == FEC au centime");
            CheckEq(emise.TotalTtc - avoir.TotalTtc, csvTtc, "T134 CSV : TTC net == FEC au centime");
        }

        // Audite toutes les factures d'une fixture et le FEC de son année.
        private static void T134AuditFixture(string fxDir, string label, long[] expected)
        {
            string work = FxPrepare(fxDir, "t134-" + label);
            Store.Data = new AppData();
            Store.Load();
            List<Facture> factures = new List<Facture>();
            foreach (Facture f in Store.Data.Factures) factures.Add(f);
            Check(factures.Count > 0, "T134 " + label + " : la fixture contient des factures");
            foreach (Facture f in factures) AuditFactureSums(f, "T134 " + label);
            factures.Sort(delegate(Facture a, Facture b)
            {
                int cmp = string.CompareOrdinal(a.DateEmission, b.DateEmission);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(a.Numero, b.Numero);
            });
            for (int i = 0; i < factures.Count && i * 3 + 2 < expected.Length; i++)
            {
                CheckEq(expected[i * 3], factures[i].TotalHt, "T134 " + label + " " + factures[i].Numero + " : HT attendu");
                CheckEq(expected[i * 3 + 1], factures[i].TotalTva, "T134 " + label + " " + factures[i].Numero + " : TVA attendue");
                CheckEq(expected[i * 3 + 2], factures[i].TotalTtc, "T134 " + label + " " + factures[i].Numero + " : TTC attendu");
            }
            string fec = Store.ExportFec(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));
            AuditFecText(fec, "T134 " + label + " FEC");
            AuditFecAmounts(fec, factures, "T134 " + label);
            // arrondi documenté : la fixture contient bien un cas demi-supérieur
            bool caseArrondi = false;
            foreach (Facture f in factures)
            {
                foreach (FactureLigne l in f.Lignes)
                {
                    if (l.TvaBp == 550 && l.TotalHtCents == 3135) caseArrondi = true;
                }
            }
            Check(caseArrondi, "T134 " + label + " : cas d'arrondi 172,425 -> 172 présent (fixture)");
        }

        // --------------------------------------------------------------
        // T138 : documents clients — chaînes interdites uniquement en
        // forme d'exclusion assumée, aucun chemin personnel, aucun
        // TODO/FIXME, aucun GUID brut dans un texte client.
        // --------------------------------------------------------------
        private static void T138ClientDocsScan()
        {
            string repo = FindRepo();
            List<string> files = new List<string>();
            files.AddRange(Directory.GetFiles(Path.Combine(repo, "docs"), "*.md", SearchOption.AllDirectories));
            files.Add(Path.Combine(repo, "README.md"));
            files.Add(Path.Combine(repo, "CHANGELOG.md"));
            // documents spécifiquement clients (§3.6) : pas de GUID brut
            List<string> clientDocs = new List<string>();
            clientDocs.Add("README.md");
            clientDocs.Add("CHANGELOG.md");
            clientDocs.Add("guide.md");
            clientDocs.Add("installation.md");
            clientDocs.Add("mdr.md");
            clientDocs.Add("rgpd.md");
            clientDocs.Add("raccourcis.md");

            string[] needles = new string[]
            {
                "keygen", "générateur de licence", "generateur de licence",
                "fabrication de clé", "fabrication de cle", "production de licence",
                "outil de licence", "clé privée de licence", "cle privee de licence",
                "vitale", "sesam", "fse", "lpp", "ccam", "diagnostic automatique",
                "certifié", "certifie mdr", "homologu", "100 % conforme", "100% conforme"
            };
            string[] negations = new string[]
            {
                "pas de", "pas ", "aucun", "sans ", "exclu", "n'établit", "jamais"
            };
            int scanned = 0;
            foreach (string file in files)
            {
                if (!File.Exists(file)) continue;
                scanned++;
                string name = Path.GetFileName(file);
                string all = File.ReadAllText(file);
                bool horsPerimetre = false;
                string[] rows = File.ReadAllLines(file);
                foreach (string row in rows)
                {
                    string trimmed = row.TrimStart();
                    if (trimmed.StartsWith("#", StringComparison.Ordinal))
                    {
                        horsPerimetre = trimmed.ToLowerInvariant().Contains("hors périmètre");
                        continue;
                    }
                    if (horsPerimetre) continue;
                    string low = row.ToLowerInvariant();
                    foreach (string needle in needles)
                    {
                        if (low.Contains(needle))
                        {
                            bool negated = false;
                            foreach (string neg in negations)
                                if (low.Contains(neg)) negated = true;
                            Check(negated, "T138 " + name + " : mention \"" + needle +
                                "\" seulement en exclusion assumée");
                        }
                    }
                    Check(low.IndexOf("todo", StringComparison.Ordinal) < 0,
                        "T138 " + name + " : aucun TODO");
                    Check(low.IndexOf("fixme", StringComparison.Ordinal) < 0,
                        "T138 " + name + " : aucun FIXME");
                }
                // chemins personnels C:\Users\<nom réel>
                foreach (Match m in Regex.Matches(all,
                    @"C:\\Users\\([A-Za-z0-9._-]+)", RegexOptions.IgnoreCase))
                {
                    string u = m.Groups[1].Value;
                    if (!string.Equals(u, "Public", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(u, "utilisateur", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(u, "nom", StringComparison.OrdinalIgnoreCase))
                    {
                        Check(false, "T138 " + name + " : chemin personnel " + m.Value);
                    }
                }
                // GUID brut : interdit dans un texte client
                if (clientDocs.Contains(name))
                {
                    foreach (Match m in Regex.Matches(all,
                        "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}"))
                    {
                        Check(false, "T138 " + name + " : GUID brut dans un texte client (" + m.Value + ")");
                    }
                }
            }
            Check(scanned >= 12, "T138 documents clients et internes tous balayés (" + scanned + ")");
            Console.WriteLine("  T138 : " + scanned +
                " documents balayés localement. Le zip portable et l'installeur ne sont pas accessibles" +
                " localement : non vérifiables ici.");
        }

        // --------------------------------------------------------------
        // T139 : MDR — champs obligatoires avant finalisation, refus avec
        // la liste exacte ; FEC — 18 colonnes, équilibre au centime,
        // numérotation continue.
        // --------------------------------------------------------------
        private static void T139MdrRequiredFieldsAndFec()
        {
            // --- champs obligatoires MDR
            Client c = StdSetup();
            Prescripteur pr = new Prescripteur();
            pr.ClientId = c.Id;
            pr.Nom = "Dr Exemple 139";
            pr.Rpps = "10100000001";
            Store.SavePrescripteur(pr);
            Produit prod = AddProduit("ZIR-139", "Couronne zircone 139", 12000, true, false, 48, "dent");
            Materiau mat = AddMateriau("Zircone 139", "Z139", true);
            Lot lot = AddLot(mat, "LOT-139", "2027-06-30", 1000000);
            Travail t = MkWork(c, prod, "36");
            t.PrescripteurId = pr.Id;
            Store.Save();

            // dossier complet tant qu'aucun matériau tracable n'est renseigné
            List<string> missing = Store.MdrMissingRequiredFields(t);
            CheckEq(0, missing.Count, "T139 dossier complet : liste vide");

            // (a) matériau tracable sans lot, seul
            Store.LinesFor(t.Id)[0].Materiau = "Zircone 139";
            missing = Store.MdrMissingRequiredFields(t);
            CheckEq(1, missing.Count, "T139 matériau sans lot : liste exacte d'un champ");
            if (missing.Count == 1)
                Check(missing[0].Contains("sans lot"), "T139 matériau listé avec la ligne concernée");
            T139CheckRefusal(t, "sans lot");
            Store.UseLot(t.Id, Store.LinesFor(t.Id)[0].Id, lot.Id, 2000, "");
            missing = Store.MdrMissingRequiredFields(t);
            CheckEq(0, missing.Count, "T139 lot affecté : dossier complet");

            // (b) patient manquant, seul
            string patientId = t.PatientId;
            t.PatientId = "patient-inexistant";
            missing = Store.MdrMissingRequiredFields(t);
            CheckEq(1, missing.Count, "T139 patient manquant : liste exacte d'un champ");
            if (missing.Count == 1) Check(missing[0].Contains("patient"), "T139 patient listé nommément");
            T139CheckRefusal(t, "patient");
            t.PatientId = patientId;

            // (c) traceur manquant, seul
            string numero = t.Numero;
            t.Numero = "";
            missing = Store.MdrMissingRequiredFields(t);
            CheckEq(1, missing.Count, "T139 traceur manquant : liste exacte d'un champ");
            if (missing.Count == 1) Check(missing[0].Contains("traceur"), "T139 traceur listé nommément");
            T139CheckRefusal(t, "traceur");
            t.Numero = numero;

            // (d) date manquante, seule
            string dateReception = t.DateReception;
            t.DateReception = "";
            missing = Store.MdrMissingRequiredFields(t);
            CheckEq(1, missing.Count, "T139 date manquante : liste exacte d'un champ");
            if (missing.Count == 1) Check(missing[0].Contains("date"), "T139 date listée nommément");
            T139CheckRefusal(t, "date");
            t.DateReception = dateReception;

            // (e) deux champs manquants : liste exacte de deux
            t.PatientId = "patient-inexistant";
            t.Numero = "";
            missing = Store.MdrMissingRequiredFields(t);
            CheckEq(2, missing.Count, "T139 deux champs manquants : liste exacte de deux");
            T139CheckRefusal(t, "patient");
            T139CheckRefusal(t, "traceur");
            t.PatientId = patientId;
            t.Numero = numero;

            // génération possible, puis refus à la signature aussi
            Declaration prep = Store.GenerateDeclaration(t.Id, "");
            t.DateReception = "";
            T139CheckRefusalSign(prep, "date");
            t.DateReception = dateReception;
            Declaration signed = Store.SignDeclaration(prep, _uGerant);
            Check(signed.Numero.StartsWith("DC-", StringComparison.Ordinal) && signed.PdfSha256.Length == 64,
                "T139 dossier complet : déclaration signée et scellée");

            // --- FEC : écritures multiples, équilibre, numérotation continue
            Facture f1 = new Facture();
            f1.ClientId = c.Id;
            f1.Periode = "2026-03";
            AddInvLine(f1, "Couronne exemple 139-A", 1, 3300, 0, 550);
            AddInvLine(f1, "Bridge exemple 139-B", 2, 4800, 0, 2000);
            Facture e1 = Store.IssueInvoice(f1);
            Facture f2 = new Facture();
            f2.ClientId = c.Id;
            f2.Periode = "2026-03";
            AddInvLine(f2, "Couronne exemple 139-C", 3, 333, 0, 550);
            Facture e2 = Store.IssueInvoice(f2);
            List<FactureLigne> avl = new List<FactureLigne>();
            FactureLigne av2 = new FactureLigne();
            av2.Designation = e2.Lignes[0].Designation;
            av2.Quantite = 1;
            av2.PrixHtCents = e2.Lignes[0].PrixHtCents;
            av2.RemiseBp = e2.Lignes[0].RemiseBp;
            av2.TvaBp = e2.Lignes[0].TvaBp;
            av2.RegimeTva = e2.Lignes[0].RegimeTva;
            avl.Add(av2);
            Facture e3 = Store.CreateCreditNote(e2.Id, avl, "Avoir exemple 139");
            Facture f4 = new Facture();
            f4.ClientId = c.Id;
            f4.Periode = "2026-03";
            AddInvLine(f4, "Attelle exemple 139-D", 1, 3300, 0, 550);
            Facture e4 = Store.IssueInvoice(f4);

            string fec = Store.ExportFec(new DateTime(2026, 1, 1), new DateTime(2026, 12, 31));
            AuditFecText(fec, "T139 FEC");
            List<Facture> set = new List<Facture>();
            set.Add(e1);
            set.Add(e2);
            set.Add(e3);
            set.Add(e4);
            AuditFecAmounts(fec, set, "T139");
            // 4 écritures pour 4 pièces, continues 1..4
            string[] lines = fec.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            HashSet<string> nums = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 1; i < lines.Length; i++)
            {
                string[] fl = lines[i].Split('\t');
                if (fl.Length == 18) nums.Add(fl[2]);
            }
            CheckEq(4, nums.Count, "T139 quatre écritures pour quatre pièces");
            Check(nums.Contains("00001") && nums.Contains("00002") && nums.Contains("00003") && nums.Contains("00004"),
                "T139 numérotation continue 00001..00004 sans trou");
        }

        // Refus de génération : message listant exactement le champ attendu.
        private static void T139CheckRefusal(Travail t, string champ)
        {
            try
            {
                Store.GenerateDeclaration(t.Id, "");
                Check(false, "T139 " + champ + " manquant : génération refusée (aucune exception)");
            }
            catch (Exception ex)
            {
                Check(ex.Message.Contains("champs obligatoires manquants"),
                    "T139 " + champ + " : message listant les champs manquants");
                Check(ex.Message.Contains(champ),
                    "T139 " + champ + " : champ manquant nommé exactement (" + ex.Message + ")");
            }
        }

        // Refus de signature : même liste exacte des champs manquants.
        private static void T139CheckRefusalSign(Declaration prep, string champ)
        {
            try
            {
                Store.SignDeclaration(prep, _uGerant);
                Check(false, "T139 " + champ + " manquant : signature refusée (aucune exception)");
            }
            catch (Exception ex)
            {
                Check(ex.Message.Contains("champs obligatoires manquants"),
                    "T139 " + champ + " : signature refusée avec la liste des champs manquants");
                Check(ex.Message.Contains(champ),
                    "T139 " + champ + " : champ manquant nommé exactement à la signature");
            }
        }
    }
}
