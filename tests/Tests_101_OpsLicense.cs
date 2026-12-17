// Établi v1.0.1 — Tests de non-regression Domaine E (B5, M3, M4, M5, M6, M8, M9, M11, m6, m8)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Etabli;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        // --------------------------------------------------------------
        // T59 (B5) : Restauration coherente memoire==disque, conservation
        // des blobs restaures ET archives, echec pre-snapshot, archive forgee.
        // --------------------------------------------------------------
        private static void T59BackupRestoreB5()
        {
            Client c = StdSetup();
            string dir = Store.DataDir;
            string lr;
            NasLock.Acquire(out lr);
            Produit prod = AddProduit("ZIR-59", "Couronne 59", 10000, false, false, 48, "dent");

            // 1) Travail ancien qui sera cloture/archive avec une piece jointe
            Clock.Now = delegate { return new DateTime(2024, 6, 15, 10, 0, 0); };
            Travail tArch = MkWork(c, prod, "36");
            byte[] archBlobPlain = Encoding.UTF8.GetBytes("PIECE-ARCHIVEE-B5-2024");
            FichierRef fArch = Store.ImportFileBytes("ordonnance-2024.txt", archBlobPlain, tArch.Id, "autre");
            Store.SetWorkStatus(tArch.Id, "planifie", "");
            Store.SetWorkStatus(tArch.Id, "en_cours", "");
            Store.SetWorkStatus(tArch.Id, "controle", "");
            Store.SetWorkStatus(tArch.Id, "pret", "");
            BonLivraison blArch = Store.CreateBonLivraison(c.Id, new List<string> { tArch.Id });
            Store.DeliverBon(blArch, "");
            Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2024-06"));
            // Cloture annuelle 2024 en 2026
            Clock.Now = delegate { return FixedNow; };
            int archivedCount = Store.RunAnnualArchive(2024, false);
            Check(archivedCount == 1, "T59 1 travail archive en 2024");

            // 2) Travail courant avec piece jointe avant sauvegarde A
            Travail tCur = MkWork(c, prod, "16");
            byte[] curBlobPlain = Encoding.UTF8.GetBytes("PIECE-COURANTE-B5-A");
            FichierRef fCur = Store.ImportFileBytes("plan-A.txt", curBlobPlain, tCur.Id, "autre");
            int clientsAtA = Store.Data.Clients.Count;
            int worksAtA = Store.Data.Travaux.Count;

            string backupDir = Path.Combine(dir, "bk");
            Store.Data.Settings.BackupFolder = backupDir;
            Store.Save();
            string bkA = BackupEngine.CreateBackup(backupDir, "manual");
            int backupsBeforeRestore = BackupEngine.ListBackups(backupDir).Count;

            // 3) Modifications apres sauvegarde A (client + travail + fichier supplementaires)
            Client c2 = new Client { Nom = "Cabinet Apres A" };
            Store.SaveClient(c2);
            Travail tAfter = MkWork(c2, prod, "26");
            Store.ImportFileBytes("apres-A.txt", Encoding.UTF8.GetBytes("APRES-A"), tAfter.Id, "autre");
            CheckEq(clientsAtA + 1, Store.Data.Clients.Count, "T59 client ajoute apres A");

            // 4) Restauration de A
            BackupEngine.Restore(bkA);
            CheckEq(clientsAtA, Store.Data.Clients.Count, "T59 apres Restore memoire == A (clients)");
            CheckEq(worksAtA, Store.Data.Travaux.Count, "T59 apres Restore memoire == A (travaux)");
            Check(Store.CurrentUser != null && Store.CurrentUser.Id == _uGerant.Id, "T59 CurrentUser re-associe par Id");
            Check(BackupEngine.ListBackups(backupDir).Count > backupsBeforeRestore, "T59 instantane pre-restauration cree");

            // 5) Simule la fermeture (SetWorkspace + Save) : ne doit PAS reecrire l'ancien etat
            Store.SetWorkspace(_uGerant.Id, new List<string> { tCur.Id }, "");
            Store.Save();

            // Recharge depuis le disque
            Store.Data = new AppData();
            Store.Load();
            CheckEq(clientsAtA, Store.Data.Clients.Count, "T59 apres fermeture et rechargement : etat == A");
            CheckEq(worksAtA, Store.Data.Travaux.Count, "T59 travaux == A apres rechargement");
            int brokenAt;
            Check(Store.VerifyAuditChain(out brokenAt), "T59 chaine d'audit intacte apres restauration");

            // 6) Tous les blobs (courant ET archive) existent et se dechiffrent
            string curPath = Path.Combine(Store.FilesDir, fCur.StorageKey);
            string archPath = Path.Combine(Store.FilesDir, fArch.StorageKey);
            Check(File.Exists(curPath), "T59 blob courant existe apres Restore + Sweep");
            Check(File.Exists(archPath), "T59 blob archive existe apres Restore + Sweep");
            if (File.Exists(curPath))
            {
                byte[] dec;
                Check(AesBox.TryDecrypt(Vault.MasterKey, File.ReadAllBytes(curPath), out dec) &&
                      Encoding.UTF8.GetString(dec) == "PIECE-COURANTE-B5-A",
                    "T59 blob courant se dechiffre correctement");
            }
            if (File.Exists(archPath))
            {
                byte[] dec;
                Check(AesBox.TryDecrypt(Vault.MasterKey, File.ReadAllBytes(archPath), out dec) &&
                      Encoding.UTF8.GetString(dec) == "PIECE-ARCHIVEE-B5-2024",
                    "T59 blob archive se dechiffre correctement");
            }

            // 7) SweepOrphanFiles ne supprime jamais un blob archive ni un orphelin recent (< 24h)
            string recentOrphan = Path.Combine(Store.FilesDir, "recent-orphan-b5.bin");
            File.WriteAllBytes(recentOrphan, new byte[] { 1, 2, 3 });
            Store.SweepOrphanFiles();
            Check(File.Exists(archPath), "T59 SweepOrphanFiles conserve le blob d'archive");
            Check(File.Exists(recentOrphan), "T59 SweepOrphanFiles conserve un orphelin < 24h");

            // 8) Archive forgee (path traversal files/..\evil.txt) refusee
            string forgedPath = Path.Combine(dir, "forged" + AppInfo.BackupExt);
            using (MemoryStream ms = new MemoryStream())
            {
                using (BinaryWriter w = new BinaryWriter(ms, Encoding.UTF8))
                {
                    w.Write(Encoding.ASCII.GetBytes("ETARCH1"));
                    w.Write(2);
                    byte[] n1 = Encoding.UTF8.GetBytes("data");
                    byte[] d1 = File.ReadAllBytes(Store.ContainerPath);
                    w.Write((ushort)n1.Length); w.Write(n1); w.Write(d1.Length); w.Write(d1);
                    byte[] n2 = Encoding.UTF8.GetBytes(@"files/..\evil.txt");
                    byte[] d2 = Encoding.UTF8.GetBytes("pwn");
                    w.Write((ushort)n2.Length); w.Write(n2); w.Write(d2.Length); w.Write(d2);
                }
                File.WriteAllBytes(forgedPath, AesBox.Encrypt(Vault.MasterKey, ms.ToArray()));
            }
            CheckThrows(delegate { BackupEngine.Restore(forgedPath); }, "T59 archive forgee (files/..\\evil.txt) refusee");
            Check(!File.Exists(Path.Combine(Store.DataDir, "evil.txt")), "T59 aucun fichier ecrit hors files/");

            // 9) Echec force de l'instantane pre-restauration => restauration refusee, rien modifie
            Client cBeforeFail = new Client { Nom = "Client Avant Echec Snapshot" };
            Store.SaveClient(cBeforeFail);
            string blocker = Path.Combine(dir, "snap-blocker");
            File.WriteAllBytes(blocker, new byte[] { 42 });
            Store.Data.Settings.BackupFolder = Path.Combine(blocker, "cannot-create");
            Store.Save();
            byte[] containerBefore = File.ReadAllBytes(Store.ContainerPath);
            CheckThrows(delegate { BackupEngine.Restore(bkA); }, "T59 echec instantane pre-restauration refuse Restore");
            Check(Pbkdf2.FixedTimeEquals(containerBefore, File.ReadAllBytes(Store.ContainerPath)),
                "T59 conteneur inchange si pre-snapshot echoue");
        }

        // --------------------------------------------------------------
        // T62 (M3) : Controle d'acces sur BackupEngine.Restore
        // --------------------------------------------------------------
        private static void T62RestoreAccessM3()
        {
            string dir = Prepare("t62");
            AddUsers();
            As(_uGerant);
            string lr;
            NasLock.Acquire(out lr);

            Client c = new Client { Nom = "Cabinet M3" };
            Store.SaveClient(c);
            string bkDir = Path.Combine(dir, "bk");
            Store.Data.Settings.BackupFolder = bkDir;
            Store.Save();
            string bk = BackupEngine.CreateBackup(bkDir, "manual");

            Client c2 = new Client { Nom = "Cabinet M3 Plus" };
            Store.SaveClient(c2);
            byte[] beforeBytes = File.ReadAllBytes(Store.ContainerPath);

            // 1) Poste lecteur (verrou tenu par une autre machine) => refuse, octets inchanges
            NasLock.Release();
            Store.WritesBlocked = true;
            Store.WritesBlockedReason = "verrou tenu par POSTE-AUTRE";
            LockInfo other = new LockInfo
            {
                Machine = "POSTE-AUTRE",
                User = "admin",
                Pid = 99999,
                Token = "other-tok",
                HeartbeatUtc = DateTime.UtcNow
            };
            File.WriteAllText(NasLock.LockPath, other.ToJson(), Encoding.UTF8);
            CheckThrows(delegate { BackupEngine.Restore(bk); }, "T62 poste lecteur ne peut pas restaurer");
            Check(Pbkdf2.FixedTimeEquals(beforeBytes, File.ReadAllBytes(Store.ContainerPath)),
                "T62 aucun octet modifie par poste lecteur");

            // Retour en mode ecrivain
            File.Delete(NasLock.LockPath);
            Store.WritesBlocked = false;
            Store.WritesBlockedReason = "";
            NasLock.Acquire(out lr);

            // 2) Roles non gerants refuses
            As(_uSec);
            CheckThrows(delegate { BackupEngine.Restore(bk); }, "T62 secretariat ne peut pas restaurer");
            As(_uTech);
            CheckThrows(delegate { BackupEngine.Restore(bk); }, "T62 technicien ne peut pas restaurer");
            As(_uLec);
            CheckThrows(delegate { BackupEngine.Restore(bk); }, "T62 lecture ne peut pas restaurer");

            // 3) Licence en lecture seule + gerant + ecrivain => permis (spec §9)
            As(_uGerant);
            LicenseState.Mode = "readonly";
            LicenseState.ReadOnly = true;
            CheckNoThrow(delegate { BackupEngine.Restore(bk); }, "T62 gerant ecrivain en lecture seule licence => Restore OK");
            CheckEq(1, Store.Data.Clients.Count, "T62 donnees bien restaurees en lecture seule licence");
            LicenseState.ReadOnly = false;
        }

        // --------------------------------------------------------------
        // T63 (M4 + m8) : Essai 14j + courtoisie 15j + lecture seule + pluriels
        // --------------------------------------------------------------
        private static void T63TrialGraceAndPluralM4m8()
        {
            string dir = Prepare("t63");
            AddUsers();
            As(_uGerant);
            DateTime start = new DateTime(2026, 3, 1, 9, 0, 0);
            Clock.Now = delegate { return start; };
            Store.Data.Settings.TrialStartedAt = "";
            string stampPath = Path.Combine(Boot.RootDir, "trial.stamp");
            if (File.Exists(stampPath)) File.Delete(stampPath);
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T63 jour 0 => trial");
            CheckEq(14, LicenseState.DaysLeft, "T63 jour 0 => 14 jours");
            Check(!LicenseState.ReadOnly, "T63 jour 0 => ecriture autorisee");
            Check(LicenseState.StatusText().Contains("14 jours restants"), "T63 (m8) pluriel 14 jours restants");

            // 1.0.3 : avance progressive par pas <= MaxForwardJumpDays (2j) : depuis le retrait de
            // File.GetLastWriteTimeUtc (N1), un saut direct > 2j sans indice intermédiaire est signalé ClockAhead.
            for (int d = 2; d < 13; d += 2)
            {
                int step = d;
                Clock.Now = delegate { return start.AddDays(step); };
                LicenseState.Evaluate();
            }

            // Jour 13 => dernier jour d'essai (1 jour restant)
            Clock.Now = delegate { return start.AddDays(13); };
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T63 jour 13 => trial");
            CheckEq(1, LicenseState.DaysLeft, "T63 jour 13 => 1 jour restant");
            Check(LicenseState.StatusText().Contains("1 jour restant") && !LicenseState.StatusText().Contains("1 jours"),
                "T63 (m8) singulier 1 jour restant : " + LicenseState.StatusText());

            // Jour 14 => debut courtoisie (15 jours)
            Clock.Now = delegate { return start.AddDays(14); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T63 jour 14 => grace");
            CheckEq(15, LicenseState.DaysLeft, "T63 jour 14 => 15 jours de courtoisie");
            Check(!LicenseState.ReadOnly, "T63 jour 14 => ecriture complete en courtoisie");
            Check(LicenseState.StatusText().Contains("15 jours restants"), "T63 (m8) courtoisie 15 jours restants");

            // Jour 15 => 14 jours de courtoisie
            Clock.Now = delegate { return start.AddDays(15); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T63 jour 15 => grace");
            CheckEq(14, LicenseState.DaysLeft, "T63 jour 15 => 14 jours de courtoisie");

            // 1.0.3 : avance progressive 15 -> 28 par pas <= MaxForwardJumpDays (2j)
            for (int d = 17; d < 28; d += 2)
            {
                int step = d;
                Clock.Now = delegate { return start.AddDays(step); };
                LicenseState.Evaluate();
            }

            // Jour 28 => 1 jour de courtoisie
            Clock.Now = delegate { return start.AddDays(28); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T63 jour 28 => grace");
            CheckEq(1, LicenseState.DaysLeft, "T63 jour 28 => 1 jour de courtoisie");
            Check(LicenseState.StatusText().Contains("1 jour restant") && !LicenseState.StatusText().Contains("1 jours"),
                "T63 (m8) courtoisie singulier : " + LicenseState.StatusText());

            // Jour 29 => dernier jour de courtoisie (0 jour restant, encore grace)
            Clock.Now = delegate { return start.AddDays(29); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T63 jour 29 => dernier jour de courtoisie");
            Check(!LicenseState.ReadOnly, "T63 jour 29 => encore ecriture");

            // Jour 30 => lecture seule
            Clock.Now = delegate { return start.AddDays(30); };
            LicenseState.Evaluate();
            CheckEq("readonly", LicenseState.Mode, "T63 jour 30 => readonly");
            Check(LicenseState.ReadOnly, "T63 jour 30 => ReadOnly=true");

            // Jour 31 => lecture seule
            Clock.Now = delegate { return start.AddDays(31); };
            LicenseState.Evaluate();
            CheckEq("readonly", LicenseState.Mode, "T63 jour 31 => readonly");
            Check(LicenseState.ReadOnly, "T63 jour 31 => ReadOnly=true");
        }

        // --------------------------------------------------------------
        // T64 (M5) : Anti-recul d'horloge et ancres d'essai
        // --------------------------------------------------------------
        private static void T64ClockRollbackM5()
        {
            string dir = Prepare("t64");
            AddUsers();
            As(_uGerant);
            DateTime start = new DateTime(2026, 3, 1, 9, 0, 0);
            Clock.Now = delegate { return start; };
            Store.Data.Settings.TrialStartedAt = start.ToString("yyyy-MM-dd");
            Store.Save();
            LicenseState.Evaluate();

            // 1.0.3 : avance progressive par pas <= MaxForwardJumpDays (2j) jusqu'au jour 18 (N1 sans mtime fichier)
            for (int d = 2; d < 18; d += 2)
            {
                int step = d;
                Clock.Now = delegate { return start.AddDays(step); };
                LicenseState.Evaluate();
            }

            // Avance en courtoisie (jour 18)
            Clock.Now = delegate { return start.AddDays(18); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T64 jour 18 => grace");

            // Recul d'horloge de 20 jours : doit rester en courtoisie (LastSeen garde jour 18)
            Clock.Now = delegate { return start.AddDays(-2); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T64 recul horloge 20j => mode inchange (grace)");

            // Retour au jour 18 puis suppression du champ dans le conteneur seul => pas de reset
            Clock.Now = delegate { return start.AddDays(18); };
            Store.Data.Settings.TrialStartedAt = "";
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T64 suppression date conteneur seul => essai non relance");

            // Test 3 ancres injectables (conteneur + stamp + 3e ancre simulant registre)
            MemoryLicenseAnchor a1 = new MemoryLicenseAnchor();
            MemoryLicenseAnchor a2 = new MemoryLicenseAnchor();
            MemoryLicenseAnchor a3 = new MemoryLicenseAnchor();
            LicenseState.Anchors = new List<ILicenseAnchor> { a1, a2, a3 };
            Clock.Now = delegate { return start; };
            LicenseState.Evaluate();
            Clock.Now = delegate { return start.AddDays(18); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T64 3 ancres : jour 18 => grace");
            // Effacer ancre 1 + ancre 2 : l'ancre 3 empeche le reset
            a1.Write("");
            a2.Write("");
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T64 3 ancres : suppression 2 ancres sur 3 => essai non relance");
            // Effacer les 3 ancres => nouvel essai (limite hors ligne assumee)
            a1.Write("");
            a2.Write("");
            a3.Write("");
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T64 3 ancres : suppression des 3 ancres => nouvel essai");
            LicenseState.Anchors = LicenseState.CreateLocalAnchorsForTest();

            // Debut d'essai dans le futur de plus d'un jour => lecture seule + Horloge systeme incoherente
            string dir2 = Prepare("t64-fut");
            AddUsers();
            As(_uGerant);
            Clock.Now = delegate { return start; };
            Store.Data.Settings.TrialStartedAt = start.AddDays(5).ToString("yyyy-MM-dd");
            LicenseState.Evaluate();
            Check(LicenseState.ReadOnly, "T64 debut essai futur > 1j => ReadOnly");
            Check(LicenseState.StatusText().Contains("Horloge système incohérente"),
                "T64 message Horloge systeme incoherente : " + LicenseState.StatusText());
        }

        // --------------------------------------------------------------
        // T65 (M6) : Store.Save() leve ReadOnlyException en lecture seule licence
        // --------------------------------------------------------------
        private static void T65SaveReadOnlyM6()
        {
            Client c = StdSetup();
            string dir = Store.DataDir;
            Produit prod = AddProduit("ZIR-65", "Couronne 65", 9000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36");
            Materiau mat = AddMateriau("Zircone 65", "Z65", true);
            Lot lot = AddLot(mat, "LOT-65", "2027-12-31", 10000);
            Store.Save();

            byte[] before = File.ReadAllBytes(Store.ContainerPath);
            LicenseState.Mode = "readonly";
            LicenseState.ReadOnly = true;

            // Direct Store.Save() doit lever ReadOnlyException
            bool threwRo = false;
            try { Store.Save(); }
            catch (ReadOnlyException) { threwRo = true; }
            catch { }
            Check(threwRo, "T65 Store.Save() direct leve ReadOnlyException en lecture seule licence");

            // Operations metier doivent toutes lever et ne pas modifier le fichier
            CheckThrows(delegate { Store.SaveClient(new Client { Nom = "Refuse M6" }); }, "T65 SaveClient refuse");
            CheckThrows(delegate { MkWork(c, prod, "16"); }, "T65 CreateWork refuse");
            CheckThrows(delegate { Store.DraftMonthlyInvoice(c.Id, "2026-03"); }, "T65 DraftMonthlyInvoice refuse");
            CheckThrows(delegate { Store.AdjustStock(lot, 1000, "entree", ""); }, "T65 AdjustStock refuse");
            CheckThrows(delegate
            {
                Store.Data.Settings.RaisonSociale = "Modifie";
                Store.Save();
            }, "T65 reglage direct + Save() refuse");
            CheckThrows(delegate
            {
                string pairPath = Path.Combine(dir, "test.etpair");
                Atelier.BuildPairingFile("MotDePasse-Pair-1", pairPath);
                Store.Audit("atelier.pairing", "atelier", "", "Export");
                Store.Save();
            }, "T65 appairage atelier + Save() refuse en lecture seule licence");
            Check(Pbkdf2.FixedTimeEquals(before, File.ReadAllBytes(Store.ContainerPath)),
                "T65 aucun octet du conteneur modifie par les ecritures refusees");

            // Operations autorisees en lecture seule licence :
            // 1) SetWorkspace (fermeture app)
            CheckNoThrow(delegate { Store.SetWorkspace(_uGerant.Id, new List<string> { t.Id }, ""); },
                "T65 SetWorkspace permis en lecture seule licence");
            // 2) Changement de son propre mot de passe
            CheckNoThrow(delegate { Store.SaveUserPassword(_uGerant, "Nouveau-Mdp-M6-2026"); },
                "T65 changement propre mot de passe permis en lecture seule licence");
            // 3) Sauvegarde
            CheckNoThrow(delegate { BackupEngine.CreateBackup(Path.Combine(dir, "bk-ro"), "manual"); },
                "T65 CreateBackup permis en lecture seule licence");
            // 4) Echec de connexion (compteur d'echecs)
            CheckThrowsMsg(delegate { Store.Login(_uGerant.Login, "MauvaisMdp-1"); }, "incorrect",
                "T65 Login echec compteur persiste sans ReadOnlyException");

            LicenseState.ReadOnly = false;
        }

        // --------------------------------------------------------------
        // T67 (M8) : Verrou mono-ecrivain atomique, meme machine PID vivant,
        // concurrence 8 threads.
        // --------------------------------------------------------------
        private static void T67NasLockM8()
        {
            string dir = Prepare("t67");
            AddUsers();
            As(_uGerant);
            NasLock.Release();

            // 1) Verrou frais d'un PID vivant (processus courant), meme machine, jeton different => refus
            LockInfo liveSame = new LockInfo
            {
                Machine = Environment.MachineName,
                User = "autre-session",
                Pid = Process.GetCurrentProcess().Id,
                Token = "autre-token-m8",
                HeartbeatUtc = DateTime.UtcNow
            };
            File.WriteAllText(NasLock.LockPath, liveSame.ToJson(), Encoding.UTF8);
            string reason;
            bool okLive = NasLock.Acquire(out reason);
            Check(!okLive, "T67 verrou frais meme machine PID vivant => refus");
            Check(reason.Contains("autre session") || reason.Contains("déjà ouvert"),
                "T67 motif explicite meme machine : " + reason);
            NasLock.Release();

            // 2) Verrou meme machine avec PID inexistant => reprise
            LockInfo deadSame = new LockInfo
            {
                Machine = Environment.MachineName,
                User = "mort",
                Pid = 999998,
                Token = "dead-token-m8",
                HeartbeatUtc = DateTime.UtcNow
            };
            File.WriteAllText(NasLock.LockPath, deadSame.ToJson(), Encoding.UTF8);
            bool okDead = NasLock.Acquire(out reason);
            Check(okDead, "T67 PID inexistant meme machine => reprise : " + reason);
            NasLock.Release();

            // 3) Autre machine fraiche => refus
            LockInfo freshOther = new LockInfo
            {
                Machine = "POSTE-DISTANT-M8",
                User = "marie",
                Pid = 1234,
                Token = "other-fresh",
                HeartbeatUtc = DateTime.UtcNow
            };
            File.WriteAllText(NasLock.LockPath, freshOther.ToJson(), Encoding.UTF8);
            bool okOtherFresh = NasLock.Acquire(out reason);
            Check(!okOtherFresh, "T67 autre machine fraiche => refus");
            NasLock.Release();

            // 4) Autre machine perimee (> 2 min) => reprise
            LockInfo staleOther = new LockInfo
            {
                Machine = "POSTE-DISTANT-M8",
                User = "marie",
                Pid = 1234,
                Token = "other-stale",
                HeartbeatUtc = DateTime.UtcNow.AddMinutes(-5)
            };
            File.WriteAllText(NasLock.LockPath, staleOther.ToJson(), Encoding.UTF8);
            bool okOtherStale = NasLock.Acquire(out reason);
            Check(okOtherStale, "T67 autre machine perimee (>2 min) => reprise : " + reason);
            NasLock.Release();

            // 5) 8 threads en concurrence (8 jetons distincts) sur un dossier vierge => exactement 1 succes
            if (File.Exists(NasLock.LockPath)) File.Delete(NasLock.LockPath);
            int wins = 0;
            ManualResetEventSlim go = new ManualResetEventSlim(false);
            Thread[] threads = new Thread[8];
            for (int i = 0; i < 8; i++)
            {
                string tok = "thr-" + i + "-" + Guid.NewGuid().ToString("N");
                threads[i] = new Thread(delegate()
                {
                    go.Wait();
                    string r;
                    if (NasLock.AcquireForToken(tok, out r))
                        Interlocked.Increment(ref wins);
                });
                threads[i].Start();
            }
            go.Set();
            for (int i = 0; i < 8; i++) threads[i].Join();
            CheckEq(1, wins, "T67 8 threads concurrents => exactement 1 succes");
            if (File.Exists(NasLock.LockPath)) File.Delete(NasLock.LockPath);
            NasLock.IsWriter = false;
        }

        // --------------------------------------------------------------
        // T68 (M9) : Conteneur illisible sans sauvegarde => UnreadableContainer,
        // pas d'ecrasement, une seule copie .corrupt-, liste des candidats.
        // --------------------------------------------------------------
        private static void T68CorruptContainerM9()
        {
            string dir = Prepare("t68");
            AddUsers();
            As(_uGerant);
            string lr;
            NasLock.Acquire(out lr);
            Client c = new Client { Nom = "Cabinet M9" };
            Store.SaveClient(c);
            Store.Save();

            // Supprimer .bak et corrompre data.etdb sans aucune sauvegarde
            string bak = Store.ContainerPath + ".bak";
            if (File.Exists(bak)) File.Delete(bak);
            byte[] corrupt = Encoding.UTF8.GetBytes("DONNEES-CORROMPUES-M9-1234567890");
            File.WriteAllBytes(Store.ContainerPath, corrupt);

            Store.Load();
            Check(Store.UnreadableContainer, "T68 UnreadableContainer = true meme sans sauvegarde");
            // Une seule copie .corrupt-
            int corruptCopies1 = Directory.GetFiles(dir, AppInfo.ContainerFile + ".corrupt-*").Length;
            CheckEq(1, corruptCopies1, "T68 une copie .corrupt- creee");
            // Un second Load ne duplique pas la copie .corrupt-
            Store.Load();
            int corruptCopies2 = Directory.GetFiles(dir, AppInfo.ContainerFile + ".corrupt-*").Length;
            CheckEq(1, corruptCopies2, "T68 .corrupt- creee une seule fois");
            // Save() refuse / n'ecrase pas
            CheckThrows(delegate { Store.Save(); }, "T68 Save() leve quand UnreadableContainer");
            Check(Pbkdf2.FixedTimeEquals(corrupt, File.ReadAllBytes(Store.ContainerPath)),
                "T68 octets de data.etdb inchanges");
            NasLock.Release();

            // Avec une sauvegarde : restauration retablit un etat coherent
            string dir2 = Prepare("t68-rec");
            AddUsers();
            As(_uGerant);
            NasLock.Acquire(out lr);
            Client cRec = new Client { Nom = "Cabinet Rec M9" };
            Store.SaveClient(cRec);
            string bk = BackupEngine.CreateBackup(Store.BackupDir, "manual");
            if (File.Exists(Store.ContainerPath + ".bak")) File.Delete(Store.ContainerPath + ".bak");
            File.WriteAllBytes(Store.ContainerPath, corrupt);
            Store.Load();
            Check(Store.UnreadableContainer, "T68 avec sauvegarde : UnreadableContainer = true");
            List<RecoveryCandidate> cands = Store.ListRecoveryCandidates();
            Check(cands.Any(rc => !rc.IsContainerFile && rc.Path == bk), "T68 ListRecoveryCandidates inclut la sauvegarde");
            BackupEngine.Restore(bk);
            Check(!Store.UnreadableContainer, "T68 apres Restore : UnreadableContainer = false");
            CheckEq(1, Store.Data.Clients.Count, "T68 client retrouve apres restauration");
            NasLock.Release();
        }

        // --------------------------------------------------------------
        // T70 (M11) : Anti-rejeu .dentpack ne bloque pas un paquet refuse
        // --------------------------------------------------------------
        private static void T70DentpackReplayM11()
        {
            string dir = Prepare("t70");
            AddUsers();
            As(_uGerant);
            Store.EnsureIdentity("Labo T70", "12345678900070");
            Produit prod = AddProduit("COUR-ZIR-T70", "Couronne 70", 12000, true, false, 48, "dent");
            prod.Aliases.Add("zir");
            Store.SaveProduit(prod);

            string priv1, pub1, fp1;
            MakeCabinetKey(out priv1, out pub1, out fp1);
            string priv2, pub2, fp2;
            MakeCabinetKey(out priv2, out pub2, out fp2);

            Client c = new Client { Nom = "Cabinet T70" };
            Store.SaveClient(c);
            Store.SaveKnownClientKey(c, DentkeyJson("Cabinet T70", pub1, fp1));

            // Cas 1 : paquet signe par nouvelle cle (cle changee) => refuse, puis approbation => re-import OK
            byte[] pkgKeyChanged = MakeWorkorder("70000001-0000-4000-8000-000000000001", "workorder",
                "70000001-0000-4000-8000-000000000001", "Cabinet T70", fp2, priv2, pub2,
                "P-70001", "Patient T70", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "test key change");
            string p1 = ImportPath(dir, "keychg.dentpack", pkgKeyChanged);
            Store.DentImportResult r1 = Store.ImportDentpack(p1, "", null);
            Check(r1.KeyChanged && r1.Error.Length > 0, "T70 cle changee refusee et journalisee refuse");
            // Le gerant valide la nouvelle cle du cabinet puis re-importe le meme paquet
            Store.SaveKnownClientKey(c, DentkeyJson("Cabinet T70", pub2, fp2));
            Store.DentImportResult r1Trust = Store.ImportDentpack(p1, "", null);
            Check(r1Trust.Error.Length == 0 && r1Trust.CreatedWork != null,
                "T70 apres approbation cle : re-import OK (" + r1Trust.Error + ")");
            // Re-import du meme paquet deja importe => anti-rejeu
            Store.DentImportResult r1Replay = Store.ImportDentpack(p1, "", null);
            Check(r1Replay.Error.Contains("déjà importé"), "T70 paquet reellement importe => anti-rejeu");

            // Cas 2 : paquet refuse (cabinet inconnu -> confiance sans clientId, ou produit inconnu qui loggue "refuse")
            string priv3, pub3, fp3;
            MakeCabinetKey(out priv3, out pub3, out fp3);
            byte[] pkgUnknown = MakeWorkorder("70000002-0000-4000-8000-000000000002", "workorder",
                "70000002-0000-4000-8000-000000000002", "Cabinet Nouveau T70", fp3, priv3, pub3,
                "P-70002", "Patient Inconnu", "2026-03-20", "2027-01-01T00:00:00Z",
                StdLines(), new List<KeyValuePair<string, byte[]>>(), "test unknown");
            string p2 = ImportPath(dir, "unk.dentpack", pkgUnknown);
            // Simule un refus enregistre dans Echanges (comme apres erreur ApplyWorkorder ou refus cle)
            Store.Data.Echanges.Add(new EchangePaquet
            {
                Id = Store.NewId(),
                Sens = "in",
                PackageId = "70000002-0000-4000-8000-000000000002",
                Kind = "workorder",
                FingerprintCle = fp3,
                Resultat = "refuse",
                Utc = Store.NowISO()
            });
            Client cNew = new Client { Nom = "Cabinet Nouveau T70" };
            Store.SaveClient(cNew);
            Store.SaveKnownClientKey(cNew, DentkeyJson("Cabinet Nouveau T70", pub3, fp3));
            Store.DentImportResult r2 = Store.ImportDentpack(p2, "", null);
            Check(r2.Error.Length == 0 && r2.CreatedWork != null,
                "T70 paquet precedemment refuse est re-importable (" + r2.Error + ")");
            // Re-import apres succes => refuse par anti-rejeu
            Store.DentImportResult r2Replay = Store.ImportDentpack(p2, "", null);
            Check(r2Replay.Error.Contains("déjà importé"), "T70 re-import apres succes => deja importe");
        }

        // --------------------------------------------------------------
        // T73b (m6) : CrashLog — mention prudente, machine pseudonymisee,
        // message tronque a 300 car., pas de &attach= dans mailto:
        // --------------------------------------------------------------
        private static void T73CrashLogM6()
        {
            string dir = Prepare("t73-crash");
            string longMsg = "DONNEE-PATIENT-TEST-" + new string('X', 450);
            string logPath = CrashLog.Write(new Exception(longMsg));
            Check(logPath != null && File.Exists(logPath), "T73b CrashLog cree un fichier");
            string txt = File.ReadAllText(logPath, Encoding.UTF8);
            Check(!txt.ToLowerInvariant().Contains("aucune donnee patient") &&
                  !txt.ToLowerInvariant().Contains("aucune donnée patient"),
                "T73b (m6) plus d'affirmation 'aucune donnee patient' dans le log");
            Check(txt.Contains("relisez-le avant envoi"), "T73b (m6) avertissement de relecture present");
            Check(!txt.Contains("Machine     : " + Environment.MachineName + "\r") &&
                  !txt.Contains("Machine     : " + Environment.MachineName + "\n"),
                "T73b (m6) MachineName pseudonymise dans le journal");
            Check(!txt.Contains(longMsg), "T73b (m6) Exception.Message tronque aux 300 premiers caracteres");

            // Verifier dans Ops.cs source que &attach= a ete retire
            string opsSrc = File.ReadAllText(Path.Combine(FindRepo(), "src", "Ops.cs"), Encoding.UTF8);
            Check(!opsSrc.Contains("&attach="), "T73b (m6) pas de parametre &attach= non standard dans Ops.cs");
            Check(!opsSrc.Contains("sans aucune donnee patient") && !opsSrc.Contains("sans donnee patient"),
                "T73b (m6) plus d'affirmation 'sans donnee patient' dans Ops.cs");
        }
    }
}
