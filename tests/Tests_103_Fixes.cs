// Établi — AGPL-3.0
// Tests de non-régression v1.0.3 (T111 à T124 : N1 horloge/verrou, N3 DPI 144 strict & barre latérale,
// durabilité WriteThrough, mode sombre à chaud, honnêteté doc, correctifs UI U1–U10, version 1.0.3).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        // Helper local : réinitialise la base de données partagée + dossiers locaux
        // sans modifier PublicKeyXml ni dépendances.
        private static void InitSharedBaseForN1(string dataDir, string rootA, DateTime j0)
        {
            ResetState(dataDir);
            Boot.RootDir = rootA;
            Boot.DataFolder = dataDir;
            Store.DataDir = dataDir;
            Vault.CreateNew(dataDir);
            Clock.Now = delegate { return j0.AddHours(9); };
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.RaisonSociale = "Labo Test N1";
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Data.Settings.TrialLastSeenUtc = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Save();
            NasLock.Release();
            Store.Logout();
            Clock.Reset();
        }

        private static AppData DecryptContainerFromDisk(string dataDir)
        {
            byte[] boxed = File.ReadAllBytes(Path.Combine(dataDir, AppInfo.ContainerFile));
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain)) return null;
            return FastJsonReader.Deserialize<AppData>(Encoding.UTF8.GetString(plain));
        }

        private static bool TryParseAuditUtc(string raw, out DateTime utcDate)
        {
            utcDate = DateTime.MinValue;
            if (string.IsNullOrEmpty(raw)) return false;
            return DateTime.TryParseExact(raw.Trim(),
                new string[] { "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", "yyyy-MM-dd" },
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out utcDate);
        }

        // --------------------------------------------------------------
        // T111 (N1) : 2 postes, lancements multiples — aucune propagation
        // d'horloge avancée, aucun verrou pris par le poste en avance,
        // aucune écriture future dans le conteneur déchiffré.
        // --------------------------------------------------------------
        private static void T111N1TwoStationsMultiLaunch()
        {
            string baseDir = Path.Combine(_root, "t111-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir = Path.Combine(baseDir, "shared-data");
            string rootA = Path.Combine(baseDir, "poste1-root");
            string rootB = Path.Combine(baseDir, "poste2-root");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(rootA);
            Directory.CreateDirectory(rootB);

            DateTime j0 = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);
            DateTime j30 = j0.AddDays(30); // 16/01/2027
            // 1.0.4 : la base partagée est initialisée depuis le Poste 2 (rootB) à J0,
            // afin que Poste 1 (rootA) à J+30 soit réellement un autre poste en avance (§3.1).
            InitSharedBaseForN1(dataDir, rootB, j0);

            MemoryLicenseAnchor memA = new MemoryLicenseAnchor();
            MemoryLicenseAnchor memB = new MemoryLicenseAnchor();

            // Helper de session complète façon Program.Main (load -> evaluate -> login -> lock -> housekeeping -> close)
            Action<string, MemoryLicenseAnchor, DateTime, string> runStationSession = delegate(string stationRoot, MemoryLicenseAnchor memAnchor, DateTime nowDt, string label)
            {
                Clock.Now = delegate { return nowDt; };
                Boot.RootDir = stationRoot;
                Boot.DataFolder = dataDir;
                Store.DataDir = dataDir;
                Store.WritesBlocked = false;
                Store.WritesBlockedReason = "";
                Vault.UnlockWithDpapi(dataDir);
                Store.Load();
                LicenseState.Anchors = new List<ILicenseAnchor>
                {
                    new ContainerLicenseAnchor(),
                    new StampFileLicenseAnchor(),
                    memAnchor
                };
                LicenseState.Evaluate();
                bool evalAhead = LicenseState.ClockAhead;
                bool evalRo = LicenseState.ReadOnly;
                string evalStatus = LicenseState.StatusText();

                Store.Login(_uGerant.Login, Pw);
                string lockReason;
                bool gotLock = NasLock.Acquire(out lockReason);
                if (gotLock)
                {
                    try { BackupEngine.MaybeDaily(); } catch { }
                }
                LicenseState.TouchLastSeen();
                try
                {
                    if (Store.CurrentUser != null && !Store.UnreadableContainer)
                        Store.SetWorkspace(Store.CurrentUser.Id, new List<string>(), "");
                }
                catch { }
                NasLock.Release();
                Store.Logout();

                Console.WriteLine("  [T111 " + label + "] date=" + nowDt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) +
                    " | ClockAhead=" + evalAhead + " | ReadOnly=" + evalRo +
                    " | AcquiredLock=" + gotLock + " | Status=" + evalStatus);

                if (nowDt.Date >= j30.Date)
                {
                    Check(evalAhead, "T111 " + label + " : ClockAhead doit rester vrai");
                    Check(evalRo, "T111 " + label + " : ReadOnly doit rester vrai");
                    Check(!gotLock, "T111 " + label + " : poste en avance ne doit JAMAIS obtenir writer.lock");
                    Check(!File.Exists(NasLock.LockPath), "T111 " + label + " : writer.lock ne doit pas avoir été créé");
                }
                else
                {
                    Check(!evalAhead, "T111 " + label + " : poste à l'heure n'est pas en avance");
                    Check(!evalRo, "T111 " + label + " : poste à l'heure reste inscriptible");
                    CheckEq("trial", LicenseState.Mode, "T111 " + label + " : mode trial maintenu");
                    Check(gotLock, "T111 " + label + " : poste à l'heure acquiert le verrou");
                }
            };

            try
            {
                // Poste 1 à J+30 : lancement 1 et lancement 2
                runStationSession(rootA, memA, j30.AddHours(10), "Poste1-Lancement1");
                runStationSession(rootA, memA, j30.AddHours(11), "Poste1-Lancement2");

                // Inspection du conteneur déchiffré après 2 lancements du poste fautif
                AppData dec = DecryptContainerFromDisk(dataDir);
                Check(dec != null, "T111 conteneur déchiffrable sur disque");
                if (dec != null)
                {
                    DateTime maxAllowed = j0.AddDays(LicenseState.MaxForwardJumpDays).Date;
                    List<string> futureAudits = new List<string>();
                    foreach (AuditEntry ae in dec.Audit)
                    {
                        DateTime d;
                        if (TryParseAuditUtc(ae.Utc, out d) && d.Date > maxAllowed)
                            futureAudits.Add(ae.Action + "@" + ae.Utc);
                    }
                    Console.WriteLine("  [T111 Conteneur déchiffré] TrialLastSeenUtc=" + dec.Settings.TrialLastSeenUtc +
                        " | Audits futurs=" + (futureAudits.Count == 0 ? "aucun" : string.Join(", ", futureAudits.ToArray())));
                    CheckEq(0, futureAudits.Count, "T111 aucune entrée d'audit future dans le conteneur déchiffré (" + string.Join(", ", futureAudits.ToArray()) + ")");
                    DateTime tls;
                    bool tlsOk = !LicenseState.TryParseIsoDate(dec.Settings.TrialLastSeenUtc, out tls) || tls.Date <= maxAllowed;
                    Check(tlsOk, "T111 TrialLastSeenUtc non avancé dans le futur (" + dec.Settings.TrialLastSeenUtc + ")");
                }

                // Poste 2 à J0 (horloge normale) : doit rester en essai inscriptible
                runStationSession(rootB, memB, j0.AddHours(14), "Poste2-Normal");

                // Poste 1 lancements 3 et 4 à J+30 : même résultat
                runStationSession(rootA, memA, j30.AddHours(15), "Poste1-Lancement3");
                runStationSession(rootA, memA, j30.AddHours(16), "Poste1-Lancement4");

                // Poste 2 vérifie une dernière fois qu'il n'a pas été pollué
                runStationSession(rootB, memB, j0.AddHours(17), "Poste2-Normal-Apres");
            }
            finally
            {
                Clock.Reset();
                LicenseState.ResetAnchors();
                NasLock.Release();
            }
        }

        // --------------------------------------------------------------
        // T112 (N1) : Indices non fiables (audit sans drapeau fiable et
        // File.GetLastWriteTimeUtc futurs) + récupération d'une base 1.0.2 polluée.
        // --------------------------------------------------------------
        private static void T112N1UntrustedHintsAndPolluted102Recovery()
        {
            string baseDir = Path.Combine(_root, "t112-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir = Path.Combine(baseDir, "data");
            string rootA = Path.Combine(baseDir, "posteA");
            string rootB = Path.Combine(baseDir, "posteB");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(rootA);
            Directory.CreateDirectory(rootB);

            DateTime j0 = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);
            DateTime j30 = j0.AddDays(30);
            // 1.0.4 : la base partagée est initialisée depuis posteB (J0) pour qu'un saut
            // de posteA à J+30 représente bien une contradiction inter-postes N1 (§3.1).
            InitSharedBaseForN1(dataDir, rootB, j0);

            try
            {
                // Cas A : Base polluée façon v1.0.2 (audit future non fiable + mtime fichiers dans le futur)
                Clock.Now = delegate { return j0.AddHours(10); };
                Boot.RootDir = rootA;
                Boot.DataFolder = dataDir;
                Store.DataDir = dataDir;
                Vault.UnlockWithDpapi(dataDir);
                Store.Load();

                // Injecte une entrée d'audit future brute (sans TrustedClock) comme le faisait la 1.0.2
                Store.Data.Audit.Add(new AuditEntry
                {
                    Seq = Store.Data.Audit.Count + 1,
                    Utc = j30.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                    UserId = _uGerant.Id,
                    UserName = _uGerant.DisplayName,
                    Action = "auth.login",
                    Cible = "user",
                    EntityId = _uGerant.Id,
                    Detail = "Connexion polluée 1.0.2"
                });
                using (Store.SystemWrite("test.pollute102")) Store.Save();

                // Pousse File.SetLastWriteTimeUtc dans le futur sur data.etdb, key.etk, files/, backups/*.etbak
                DateTime mtimeFuture = j30.AddDays(5);
                Directory.CreateDirectory(Store.FilesDir);
                Directory.CreateDirectory(Store.BackupDir);
                string dummyFile = Path.Combine(Store.FilesDir, "dummy.etf");
                string dummyBak = Path.Combine(Store.BackupDir, "manual-20261217-100000.etbak");
                File.WriteAllBytes(dummyFile, new byte[] { 1, 2, 3 });
                File.WriteAllBytes(dummyBak, new byte[] { 4, 5, 6 });
                File.SetLastWriteTimeUtc(Store.ContainerPath, mtimeFuture);
                File.SetLastWriteTimeUtc(Vault.KeyPathFor(dataDir), mtimeFuture);
                File.SetLastWriteTimeUtc(dummyFile, mtimeFuture);
                File.SetLastWriteTimeUtc(dummyBak, mtimeFuture);

                // Poste A saute à J+30 : les faux indices (mtime + audit non fiable) NE doivent PAS masquer ClockAhead
                Clock.Now = delegate { return j30.AddHours(10); };
                LicenseState.Anchors = new List<ILicenseAnchor>
                {
                    new ContainerLicenseAnchor(),
                    new StampFileLicenseAnchor(),
                    new MemoryLicenseAnchor()
                };
                LicenseState.Evaluate();
                Check(LicenseState.ClockAhead, "T112 audit non fiable et mtime futurs n'empêchent pas la détection ClockAhead");
                Check(LicenseState.ReadOnly, "T112 poste à J+30 passe en lecture seule temporaire");

                // Cas B : Base 1.0.2 déjà polluée (TrialLastSeenUtc = J+30 + auth.login à J+30)
                // ouverte sur poste B à une date normale (J+1) => ne reste pas bloquée et ResetTrialTracking récupère
                Clock.Now = delegate { return j0.AddDays(1).AddHours(10); };
                Boot.RootDir = rootB;
                Boot.DataFolder = dataDir;
                Store.Load();
                Store.Data.Settings.TrialLastSeenUtc = j30.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                using (Store.SystemWrite("test.polluteLastSeen")) Store.Save();

                LicenseState.Anchors = new List<ILicenseAnchor>
                {
                    new ContainerLicenseAnchor(),
                    new StampFileLicenseAnchor(),
                    new MemoryLicenseAnchor()
                };
                LicenseState.Evaluate();
                CheckEq("trial", LicenseState.Mode, "T112 poste sain à J+1 ignore la date future non fiable (mode trial)");
                Check(!LicenseState.ReadOnly, "T112 poste sain à J+1 reste inscriptible");

                // Vérifie que la sortie de secours fonctionne aussi sur base 1.0.2 polluée
                string phrase = Vault.CreateNew(dataDir);
                string reason;
                Check(NasLock.Acquire(out reason), "T112 poste sain acquiert writer.lock (" + reason + ")");
                As(_uGerant);
                LicenseState.ResetTrialTracking(phrase);
                CheckEq(j0.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Store.Data.Settings.TrialLastSeenUtc, "T112 ResetTrialTracking assainit TrialLastSeenUtc pollué");
                CheckEq(j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    Store.Data.Settings.TrialStartedAt, "T112 ResetTrialTracking conserve TrialStartedAt");
            }
            finally
            {
                Clock.Reset();
                LicenseState.ResetAnchors();
                NasLock.Release();
            }
        }

        // --------------------------------------------------------------
        // T113 (N1) : Sortie de secours + conservation M5 (recul & suppression stamp).
        // --------------------------------------------------------------
        private static void T113N1EmergencyResetAndM5()
        {
            string dir = Prepare("t113");
            AddUsers();
            As(_uGerant);
            DateTime j0 = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
            Clock.Now = delegate { return j0; };
            Boot.RootDir = dir;
            Boot.DataFolder = dir;
            string phrase = Vault.CreateNew(dir);
            string lr;
            Check(NasLock.Acquire(out lr), "T113 verrou acquis");
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Save();

            MemoryLicenseAnchor mem = new MemoryLicenseAnchor();
            StampFileLicenseAnchor stamp = new StampFileLicenseAnchor();
            LicenseState.Anchors = new List<ILicenseAnchor> { new ContainerLicenseAnchor(), stamp, mem };

            // Progression normale jusqu'à J+6
            for (int d = 0; d <= 6; d += 2)
            {
                int day = d;
                Clock.Now = delegate { return j0.AddDays(day); };
                LicenseState.Evaluate();
                Store.Save();
            }
            CheckEq("trial", LicenseState.Mode, "T113 J+6 => trial");
            CheckEq(8, LicenseState.DaysLeft, "T113 J+6 => 8 jours restants");

            // Réinitialisation par phrase : conserve début J0, met LastSeen à J+6, audite avec TrustedClock
            int auditBefore = Store.Data.Audit.Count;
            LicenseState.ResetTrialTracking(phrase);
            CheckEq(j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Store.Data.Settings.TrialStartedAt, "T113 début conservé");
            CheckEq(j0.AddDays(6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Store.Data.Settings.TrialLastSeenUtc, "T113 LastSeen cohérent");
            Check(Store.Data.Audit.Count > auditBefore && Store.Data.Audit.Any(a => a.Action == "license.reset"), "T113 reset audité");

            FieldInfo clocksFld = typeof(LabSettings).GetField("StationClocks", BindingFlags.Public | BindingFlags.Instance);
            FieldInfo trustedFld = typeof(AuditEntry).GetField("TrustedClock", BindingFlags.Public | BindingFlags.Instance);
            Check(clocksFld != null && trustedFld != null, "T113 champs N1 (StationClocks et TrustedClock) présents");
            if (clocksFld != null)
            {
                Dictionary<string, string> sc = clocksFld.GetValue(Store.Data.Settings) as Dictionary<string, string>;
                Check(sc != null && sc.Count >= 1, "T113 StationClocks renseigné après reset");
            }
            if (trustedFld != null)
            {
                AuditEntry resetAudit = Store.Data.Audit.LastOrDefault(a => a.Action == "license.reset");
                Check(resetAudit != null && (bool)trustedFld.GetValue(resetAudit), "T113 entrée d'audit license.reset marquée TrustedClock=true");
            }

            // Recul d'horloge à J-30 : M5 conservé (essai NON rallongé)
            Clock.Now = delegate { return j0.AddDays(-30); };
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T113 retour J-30 => reste trial");
            CheckEq(8, LicenseState.DaysLeft, "T113 retour J-30 => toujours 8 jours (essai non rallongé)");

            // Suppression trial.stamp => pas de nouvel essai
            string stampPath = Path.Combine(dir, "trial.stamp");
            if (File.Exists(stampPath)) File.Delete(stampPath);
            LicenseState.Evaluate();
            CheckEq(8, LicenseState.DaysLeft, "T113 suppression trial.stamp => pas de nouvel essai");
        }

        // --------------------------------------------------------------
        // T114 (N1) : Alerte non bloquante « horloge en retard ».
        // --------------------------------------------------------------
        private static void T114N1ClockBehindAlert()
        {
            string dir = Prepare("t114");
            AddUsers();
            As(_uGerant);
            DateTime j0 = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
            Clock.Now = delegate { return j0; };
            Boot.RootDir = dir;
            Boot.DataFolder = dir;
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Save();

            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };

            // Avance fiable jusqu'à J+10
            for (int d = 0; d <= 10; d += 2)
            {
                int day = d;
                Clock.Now = delegate { return j0.AddDays(day); };
                LicenseState.Evaluate();
                Store.Save();
            }
            CheckEq(4, LicenseState.DaysLeft, "T114 J+10 => 4 jours restants");

            // Recul de plus de MaxForwardJumpDays (à J0)
            Clock.Now = delegate { return j0; };
            LicenseState.Evaluate();

            FieldInfo behindFld = typeof(LicenseState).GetField("ClockBehind", BindingFlags.Public | BindingFlags.Static);
            FieldInfo msgFld = typeof(LicenseState).GetField("ClockBehindMessage", BindingFlags.Public | BindingFlags.Static);
            Check(behindFld != null && msgFld != null, "T114 LicenseState.ClockBehind et ClockBehindMessage existent");
            if (behindFld != null && msgFld != null)
            {
                bool behind = (bool)behindFld.GetValue(null);
                string msg = (string)msgFld.GetValue(null) ?? "";
                Check(behind, "T114 ClockBehind activé quand horloge < référence - 2j");
                Check(msg.IndexOf("en retard", StringComparison.OrdinalIgnoreCase) >= 0 &&
                      msg.Contains(j0.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)),
                    "T114 ClockBehindMessage explicite : " + msg);
            }
            Check(!LicenseState.ReadOnly, "T114 ClockBehind non bloquant (inscriptible)");
            CheckEq("trial", LicenseState.Mode, "T114 mode trial conservé malgré horloge en retard");
            CheckEq(4, LicenseState.DaysLeft, "T114 M5 conservé : essai non rallongé (4 jours)");
        }

        // --------------------------------------------------------------
        // T115 (N3) : DPI 150 % strict (144 ±1, échec à 96 DPI, aucune valeur
        // par défaut 144, index.md = DPI mesuré).
        // --------------------------------------------------------------
        private static void T115N3Strict150Dpi()
        {
            string repo = FindRepo();
            string layoutPath = Path.Combine(repo, "tests", "Tests_101_Layout.cs");
            string layoutSrc = File.ReadAllText(layoutPath, Encoding.UTF8);

            // 1) Vérifie l'absence de repli simulé 1.5x dans RunShots150Real et d'initialisation par défaut 144/true
            Check(!layoutSrc.Contains("bool realDpi = sysDpi >= 120;\r\n            float scale = realDpi ? (sysDpi / 96.0f) : 1.5f;") &&
                  !layoutSrc.Contains("float scale = realDpi ? (sysDpi / 96.0f) : 1.5f;"),
                "T115 RunShots150Real ne contient plus de repli simulé 1.5x");
            Check(!layoutSrc.Contains("uint sysDpi150 = 144;") && !layoutSrc.Contains("bool usedReal150 = true;"),
                "T115 RunShots n'initialise plus sysDpi150=144 / usedReal150=true par défaut");

            // 2) Vérifie le validateur strict de DPI 150 % (rejette 96, accepte 143..145)
            MethodInfo valMi = typeof(LayoutAudit).GetMethod("IsStrict150Dpi", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Check(valMi != null, "T115 LayoutAudit.IsStrict150Dpi(uint) présent");
            if (valMi != null)
            {
                CheckEq(false, valMi.Invoke(null, new object[] { (uint)96 }), "T115 validateur rejette 96 DPI");
                CheckEq(false, valMi.Invoke(null, new object[] { (uint)120 }), "T115 validateur rejette 120 DPI");
                CheckEq(true, valMi.Invoke(null, new object[] { (uint)143 }), "T115 validateur accepte 143 DPI");
                CheckEq(true, valMi.Invoke(null, new object[] { (uint)144 }), "T115 validateur accepte 144 DPI");
                CheckEq(true, valMi.Invoke(null, new object[] { (uint)145 }), "T115 validateur accepte 145 DPI");
            }

            // 3) Mesure réelle via sous-processus PerMonitorV2 (--probe-dpi-150)
            MethodInfo probeMi = typeof(LayoutAudit).GetMethod("MeasureReal150DpiViaChild", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Check(probeMi != null, "T115 LayoutAudit.MeasureReal150DpiViaChild présent");
            if (probeMi != null)
            {
                uint measured = (uint)probeMi.Invoke(null, null);
                Console.WriteLine("  [T115] DPI effectif mesuré en enfant PerMonitorV2 : " + measured);
                Check(measured >= 143 && measured <= 145,
                    "T115 capture 150 % réelle à 144 ±1 DPI (obtenu " + measured + ", échec si 96)");
            }
        }

        // --------------------------------------------------------------
        // T116 (N3) : Raccourcis Ctrl+1..9 non tronqués et icônes mises à l'échelle.
        // --------------------------------------------------------------
        private static void T116N3SidebarShortcutsNotTruncated()
        {
            StdSetup();
            float[] scales = new float[] { 1.0f, 1.25f, 1.5f, 2.0f };
            foreach (float sc in scales)
            {
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, false);
                    ApplyTestScale(mf, sc);
                    for (int idx = 1; idx <= 9; idx++)
                    {
                        Button b = null;
                        foreach (string key in new string[] { "today", "works", "prod", "recep", "clients", "catalog", "materials", "delivery", "billing" })
                        {
                            Button cand = FindNamed<Button>(mf, "nav." + key);
                            if (cand != null)
                            {
                                PropertyInfo shProp = cand.GetType().GetProperty("ShortcutHint");
                                string sh = shProp != null ? (shProp.GetValue(cand, null) as string) : "";
                                if (sh == "Ctrl+" + idx) { b = cand; break; }
                            }
                        }
                        Check(b != null, "T116 (" + (int)(sc * 100) + "%) bouton Ctrl+" + idx + " trouvé");
                        if (b == null) continue;

                        MethodInfo layoutMi = b.GetType().GetMethod("ComputeLayoutMetrics",
                            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        Check(layoutMi != null, "T116 SidebarNavButton.ComputeLayoutMetrics présent");
                        if (layoutMi != null)
                        {
                            object[] args = new object[] { 0, Rectangle.Empty, Rectangle.Empty, null };
                            layoutMi.Invoke(b, args);
                            int iconSz = (int)args[0];
                            Rectangle txtR = (Rectangle)args[1];
                            Rectangle hintR = (Rectangle)args[2];
                            Font hintFont = (args[3] as Font) ?? Theme.SmallFont;
                            Size hintNeed = TextRenderer.MeasureText("Ctrl+" + idx, hintFont,
                                new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                            int minIcon = Math.Max(16, (int)Math.Round(16 * sc) - 2);
                            Check(iconSz >= minIcon,
                                "T116 (" + (int)(sc * 100) + "%) Ctrl+" + idx + " icône mise à l'échelle (" + iconSz + " >= " + minIcon + ")");
                            Check(hintR.Width >= hintNeed.Width + 2 && hintR.Left >= txtR.Right,
                                "T116 (" + (int)(sc * 100) + "%) Ctrl+" + idx + " non tronqué (hintR=" + hintR.Width + ", requis=" + (hintNeed.Width + 2) + ")");
                        }
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // T117 : Durabilité AtomicWrite (WriteThrough + Flush(true) + bascule .bak).
        // --------------------------------------------------------------
        private static void T117DurabilityWriteThroughAndBakFallback()
        {
            string repo = FindRepo();
            string storeSrc = File.ReadAllText(Path.Combine(repo, "src", "Store.cs"), Encoding.UTF8);
            int idx = storeSrc.IndexOf("public static void AtomicWrite(", StringComparison.Ordinal);
            Check(idx > 0, "T117 Store.AtomicWrite localisé");
            if (idx > 0)
            {
                string slice = storeSrc.Substring(idx, Math.Min(1200, storeSrc.Length - idx));
                Check(slice.Contains("FileOptions.WriteThrough") && slice.Contains("Flush(true)"),
                    "T117 Store.AtomicWrite utilise FileOptions.WriteThrough et Flush(true)");
            }

            // Bascule automatique sur .bak si data.etdb tronqué
            string dir = Prepare("t117");
            AddUsers();
            As(_uGerant);
            Client c1 = Store.SaveClient(new Client { Nom = "Cabinet Durable V1" });
            Store.Save();
            // Second Save crée data.etdb.bak (contenant V1) et met V2 dans data.etdb
            Client c2 = Store.SaveClient(new Client { Nom = "Cabinet Durable V2" });
            Store.Save();
            Check(File.Exists(Store.ContainerPath + ".bak"), "T117 fichier .bak créé par AtomicWrite");

            // Tronquer data.etdb pour simuler une corruption sur coupure
            File.WriteAllBytes(Store.ContainerPath, new byte[] { 0x01, 0x02, 0x03, 0x04 });
            Store.Load();
            Check(!Store.UnreadableContainer, "T117 Store.Load bascule sur .bak sans erreur fatale");
            Check(Store.Data.Clients.Any(x => x.Id == c1.Id), "T117 données saines V1 restaurées depuis .bak");
        }

        // --------------------------------------------------------------
        // T118 : Mode sombre appliqué à chaud (sans recréer MainForm).
        // --------------------------------------------------------------
        private static void T118HotDarkMode()
        {
            Client cl = StdSetup();
            Produit pr = AddProduit("P118", "Couronne 118", 15000, true, false, 48, "dent");
            Travail tr = MkWork(cl, pr, "11");
            bool prevDark = Theme.IsDark;
            Theme.ApplyTheme("clair");
            try
            {
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, false);
                    mf.NavTo("today");
                    mf.NavTo("works");
                    mf.NavTo("billing");
                    mf.NavTo("settings");
                    mf.OpenWorkTab(tr);
                    mf.NavTo("today");
                    LayoutAudit.ForceLayout(mf);

                    // Bascule à chaud : clair -> sombre
                    Theme.ApplyTheme("sombre");
                    Application.DoEvents();
                    LayoutAudit.ForceLayout(mf);

                    Check(Theme.IsDark, "T118 Theme.IsDark == true après bascule à chaud");
                    Label kpiDue = FindNamed<Label>(mf, "kpi.due.value");
                    Check(kpiDue != null, "T118 KPI due trouvé");
                    if (kpiDue != null)
                    {
                        Check(kpiDue.BackColor.GetBrightness() < 0.35f,
                            "T118 KPI fond sombre à chaud (" + ColorTranslator.ToHtml(kpiDue.BackColor) + ")");
                        double cr = Contrast(kpiDue.ForeColor, kpiDue.BackColor);
                        Check(cr >= 4.5, "T118 KPI contraste AA en sombre à chaud (" + cr.ToString("0.00") + ")");
                    }

                    // Parcours récursif : aucun contrôle non-exempté resté en clair
                    List<Control> stuckLight = new List<Control>();
                    CheckDarkTreeColors(mf, stuckLight);
                    CheckEq(0, stuckLight.Count,
                        "T118 aucun contrôle resté en clair après bascule à chaud (" +
                        string.Join(", ", stuckLight.Take(5).Select(x => x.GetType().Name + ":" + x.Name + "=" + ColorTranslator.ToHtml(x.BackColor)).ToArray()) + ")");

                    // Vérifie aussi l'onglet travail ouvert et les paramètres en sombre
                    mf.OpenWorkTab(tr);
                    LayoutAudit.ForceLayout(mf);
                    List<Control> workStuck = new List<Control>();
                    CheckDarkTreeColors(mf, workStuck);
                    CheckEq(0, workStuck.Count, "T118 fiche travail ouverte passée en sombre à chaud (" + workStuck.Count + ")");

                    mf.NavTo("settings");
                    LayoutAudit.ForceLayout(mf);
                    List<Control> setStuck = new List<Control>();
                    CheckDarkTreeColors(mf, setStuck);
                    CheckEq(0, setStuck.Count, "T118 paramètres passés en sombre à chaud (" + setStuck.Count + ")");

                    // Retour à chaud : sombre -> clair
                    Theme.ApplyTheme("clair");
                    Application.DoEvents();
                    LayoutAudit.ForceLayout(mf);
                    mf.NavTo("today");
                    LayoutAudit.ForceLayout(mf);
                    Check(!Theme.IsDark, "T118 Theme.IsDark == false après retour au clair");
                    if (kpiDue != null)
                    {
                        Check(kpiDue.BackColor.GetBrightness() > 0.7f,
                            "T118 KPI revenu clair à chaud (" + ColorTranslator.ToHtml(kpiDue.BackColor) + ")");
                        double crLight = Contrast(kpiDue.ForeColor, kpiDue.BackColor);
                        Check(crLight >= 4.5, "T118 KPI contraste AA revenu au clair (" + crLight.ToString("0.00") + ")");
                    }
                }
            }
            finally
            {
                Theme.ApplyTheme(prevDark ? "sombre" : "clair");
            }
        }

        private static void CheckDarkTreeColors(Control c, List<Control> bad)
        {
            if (c == null || !c.Visible) return;
            // Exceptions légitimes : visionneuse 3D / bouton / pastille utilisateur
            bool exempt = (c is View3D) || (c is FlatButton) ||
                          c.Name == "header.user" || (c.GetType().Name.IndexOf("Swatch", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!exempt)
            {
                if (c.BackColor != Color.Transparent && c.BackColor.A == 255 && c.BackColor.GetBrightness() > 0.55f)
                    bad.Add(c);
            }
            foreach (Control ch in c.Controls) CheckDarkTreeColors(ch, bad);
        }

        // --------------------------------------------------------------
        // T119 : Honnêteté documentaire (CHANGELOG 1.0.3 + note 1.0.2 + index.md).
        // --------------------------------------------------------------
        private static void T119DocumentHonesty()
        {
            string repo = FindRepo();
            string changelog = File.ReadAllText(Path.Combine(repo, "CHANGELOG.md"), Encoding.UTF8);
            Check(Regex.IsMatch(changelog, @"^##\s+1\.0\.3\b", RegexOptions.Multiline),
                "T119 CHANGELOG.md contient la section 1.0.3");
            Check(changelog.IndexOf("simul", StringComparison.OrdinalIgnoreCase) >= 0 &&
                  changelog.IndexOf("N1", StringComparison.OrdinalIgnoreCase) >= 0,
                "T119 CHANGELOG.md rectifie honnêtement les limites 1.0.2 (N1 partiel, 150 % simulé)");

            string indexPath = Path.Combine(repo, "docs", "qa-screens", "index.md");
            Check(File.Exists(indexPath), "T119 docs/qa-screens/index.md existe");
            if (File.Exists(indexPath))
            {
                string idx = File.ReadAllText(indexPath, Encoding.UTF8).Replace("\r\n", "\n");
                MatchCollection rows150 = Regex.Matches(idx, @"^\|[^\n]*-150\.png[^\n]*\|$", RegexOptions.Multiline);
                Check(rows150.Count > 0, "T119 index.md liste les captures 150 %");
                foreach (Match m in rows150)
                {
                    string line = m.Value;
                    bool claimsRealOr144 = line.IndexOf("144 DPI", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           line.IndexOf("réel", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (claimsRealOr144)
                    {
                        Check(line.Contains("144 DPI") || line.Contains("143 DPI") || line.Contains("145 DPI"),
                            "T119 index.md n'affirme pas 'réel' sans DPI mesuré 144 : " + line);
                    }
                }
                // 1.0.4 : le répertoire courant des captures dans index.md est 1.0.4/ et CHANGELOG 1.0.4 reste honnête
                Check(idx.Contains("1.0.4/") && !idx.Contains("# Captures d'écrans QA — Établi 1.0.2"),
                    "T119 docs/qa-screens/index.md mis à jour pour 1.0.4");
            }
        }

        // --------------------------------------------------------------
        // T120 : Petits défauts UI (U1 titre fiche travail, U2 colonne Par,
        //        U3 barre outils Facturation 1 ligne & boutons & colonnes, U8 barre état).
        // --------------------------------------------------------------
        private static void T120SmallUiFixes_U1_U2_U3_U8()
        {
            Client cl = StdSetup();
            Produit pr = AddProduit("P120", "Couronne 120", 15000, true, false, 48, "dent");
            Travail tr = MkWork(cl, pr, "11");
            // U2 : fichier ajouté par _uGerant + fichier avec ParUser inconnu
            string tmpPdf = Path.Combine(_root, "u2-test.pdf");
            File.WriteAllBytes(tmpPdf, Encoding.ASCII.GetBytes("%PDF-1.4\n"));
            As(_uGerant);
            Store.ImportFile(tmpPdf, tr.Id, "autre", "u2-test.pdf");
            Store.Data.Fichiers.Add(new FichierRef
            {
                Id = Store.NewId(),
                TravailId = tr.Id,
                Nom = "scan-externe.stl",
                Type = "stl",
                Version = 1,
                TailleOctets = 1024,
                Utc = Clock.Iso(),
                ParUser = "unknown-guid-9999"
            });

            // U1 : titre complet "Travail TR-2026-00001" sur une ligne à 100 % et 150 %
            foreach (float sc in new float[] { 1.0f, 1.5f })
            {
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, false);
                    mf.OpenWorkTab(tr);
                    ApplyTestScale(mf, sc);
                    Label hdr = FindNamed<Label>(mf, "header.title");
                    Check(hdr != null, "T120 U1 header.title présent @" + (int)(sc * 100));
                    if (hdr != null)
                    {
                        Check(hdr.Text.Contains(tr.Numero), "T120 U1 titre contient " + tr.Numero + " (" + hdr.Text + ")");
                        Size need = TextRenderer.MeasureText(hdr.Text, hdr.Font,
                            new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                        int availW = hdr.Width - hdr.Padding.Horizontal;
                        Check(availW >= need.Width,
                            "T120 U1 @" + (int)(sc * 100) + "% titre tient sans coupure (" + availW + " >= " + need.Width + ")");
                        int maxSingleLineH = (int)Math.Ceiling(need.Height * 1.9);
                        Check(hdr.Height <= maxSingleLineH,
                            "T120 U1 @" + (int)(sc * 100) + "% titre sur une seule ligne (h=" + hdr.Height + " <= " + maxSingleLineH + ")");
                    }
                }
            }

            // U2 : colonne Par affiche DisplayName / initiales ou "—" (jamais le GUID brut)
            using (WorkFilesPanel fp = new WorkFilesPanel(tr.Id))
            using (Control host = LayoutAudit.HostControl(fp, 1.0f, false))
            {
                DataGridView g = FindControlOfType<DataGridView>(fp);
                Check(g != null && g.Rows.Count >= 2, "T120 U2 grille fichiers peuplée (" + (g != null ? g.Rows.Count : 0) + ")");
                if (g != null && g.Rows.Count >= 2)
                {
                    string parKnown = "";
                    string parUnknown = "";
                    foreach (DataGridViewRow row in g.Rows)
                    {
                        string nom = Convert.ToString(row.Cells[0].Value);
                        if (nom == "u2-test.pdf") parKnown = Convert.ToString(row.Cells[5].Value);
                        else if (nom == "scan-externe.stl") parUnknown = Convert.ToString(row.Cells[5].Value);
                    }
                    Check(parKnown == _uGerant.DisplayName || parKnown == _uGerant.TechnicianInitials,
                        "T120 U2 colonne Par affiche le nom ou initiales (" + parKnown + ")");
                    Check(!parKnown.Contains(_uGerant.Id), "T120 U2 colonne Par ne montre pas le GUID brut");
                    CheckEq("—", parUnknown, "T120 U2 utilisateur inconnu affiche '—' (" + parUnknown + ")");
                }
            }

            // U3 : Facturation — barre d'outils sur 1 ligne à 1280w (100% et 150%), GhostBtn bordé, colonnes lisibles
            foreach (float sc in new float[] { 1.0f, 1.5f })
            {
                using (BillingPage bp = new BillingPage())
                using (Control host = LayoutAudit.HostControl(bp, sc, false))
                {
                    int w = (int)Math.Round(1080 * sc); // zone contenu dans fenêtre ~1280 de large (avec sidebar ~200)
                    host.Size = new Size(w, (int)Math.Round(720 * sc));
                    LayoutAudit.ForceLayout(host);
                    List<FlatButton> btns = new List<FlatButton>();
                    CollectControls(bp, btns);
                    List<FlatButton> topBtns = new List<FlatButton>();
                    foreach (FlatButton fb in btns)
                    {
                        if (!fb.Visible || fb.Text == "Contre-passer le règlement") continue;
                        if (LayoutAudit.RelativeLocation(fb, bp).Y < (int)Math.Round(120 * sc))
                            topBtns.Add(fb);
                    }
                    Check(topBtns.Count >= 3, "T120 U3 boutons barre outils Facturation trouvés @" + (int)(sc * 100));
                    if (topBtns.Count >= 2)
                    {
                        int minTop = topBtns.Min(b => LayoutAudit.RelativeLocation(b, bp).Y);
                        int maxTop = topBtns.Max(b => LayoutAudit.RelativeLocation(b, bp).Y);
                        Check(Math.Abs(maxTop - minTop) <= (int)Math.Round(10 * sc),
                            "T120 U3 @" + (int)(sc * 100) + "% barre outils Facturation sur une seule ligne (deltaY=" + (maxTop - minTop) + ")");
                    }
                }
            }
            using (FlatButton ghost = FlatButton.GhostBtn("Exporter"))
            {
                Color bck, fore, bdr;
                ghost.ResolveColors(false, false, true, out bck, out fore, out bdr);
                Check(bdr != bck && bdr != Color.Transparent,
                    "T120 U3 GhostBtn a une bordure visible distincte du fond");
            }

            // U8 : barre d'état "Horloge en avance (jj/mm/aaaa) - lecture seule"
            bool savedAhead = LicenseState.ClockAhead;
            string savedDate = LicenseState.ClockAheadDateStr;
            try
            {
                LicenseState.ClockAhead = true;
                LicenseState.ClockAheadDateStr = "16/01/2027";
                string st = LicenseState.StatusText();
                CheckEq("Horloge en avance (16/01/2027) - lecture seule", st, "T120 U8 libellé complet avec 'lecture seule'");
            }
            finally
            {
                LicenseState.ClockAhead = savedAhead;
                LicenseState.ClockAheadDateStr = savedDate;
            }
        }

        // --------------------------------------------------------------
        // T121 : U4 Kanban stylé, U5 icônes KPI, U6 états vides & boutons
        //        désactivés, U9 onglets dessinés au thème.
        // --------------------------------------------------------------
        private static void T121SmallUiFixes_U4_U5_U6_U9()
        {
            Client cl = StdSetup();
            Produit pr = AddProduit("P121", "Couronne 121", 15000, true, false, 48, "dent");
            Travail tr = MkWork(cl, pr, "11");

            // U4 : Production Kanban stylé + _stNom / _stPays encadrés UiFieldBox
            using (ProductionPage pp = new ProductionPage())
            using (Control host = LayoutAudit.HostControl(pp, 1.0f, false))
            {
                List<ListBox> lbs = new List<ListBox>();
                CollectControls(pp, lbs);
                Check(lbs.Count >= 5, "T121 U4 5 colonnes Kanban présentes");
                foreach (ListBox lb in lbs)
                {
                    Check(lb.DrawMode == DrawMode.OwnerDrawFixed || lb.Parent is CardPanel,
                        "T121 U4 colonne Kanban stylée (" + lb.AccessibleName + ")");
                }
                FieldInfo fNom = typeof(ProductionPage).GetField("_stNom", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo fPays = typeof(ProductionPage).GetField("_stPays", BindingFlags.Instance | BindingFlags.NonPublic);
                TextBox stNom = fNom != null ? fNom.GetValue(pp) as TextBox : null;
                TextBox stPays = fPays != null ? fPays.GetValue(pp) as TextBox : null;
                Check(stNom != null && stNom.Parent is UiFieldBox, "T121 U4 _stNom encadré par UiFieldBox");
                Check(stPays != null && stPays.Parent is UiFieldBox, "T121 U4 _stPays encadré par UiFieldBox");
            }

            // U5 : Icône GDI+ visible sur chaque carte KPI d'Aujourd'hui
            using (TodayPage tp = new TodayPage())
            using (Control host = LayoutAudit.HostControl(tp, 1.0f, false))
            {
                TableLayoutPanel kpiRow = FindNamed<TableLayoutPanel>(tp, "today.kpi");
                Check(kpiRow != null && kpiRow.Controls.Count == 4, "T121 U5 4 cartes KPI présentes");
                if (kpiRow != null)
                {
                    for (int i = 0; i < kpiRow.Controls.Count; i++)
                    {
                        Control card = kpiRow.Controls[i];
                        bool hasIconPaint = false;
                        using (Bitmap bmp = new Bitmap(Math.Max(16, card.Width), Math.Max(16, card.Height)))
                        {
                            card.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                            // Inspecte la bande droite (icône KPI à droite de l'en-tête) pour pixels non-Panel
                            int diff = 0;
                            for (int y = 6; y < Math.Min(32, bmp.Height - 4); y++)
                            {
                                for (int x = Math.Max(0, bmp.Width - 40); x < bmp.Width - 6; x++)
                                {
                                    Color px = bmp.GetPixel(x, y);
                                    if (Math.Abs(px.R - Theme.Panel.R) + Math.Abs(px.G - Theme.Panel.G) + Math.Abs(px.B - Theme.Panel.B) > 25)
                                        diff++;
                                }
                            }
                            hasIconPaint = diff >= 8;
                        }
                        Check(hasIconPaint, "T121 U5 carte KPI #" + i + " affiche une icône GDI+");
                    }
                }
            }

            // U6 : États vides avec phrase courte + CTA sur chaque liste vide + boutons désactivés sans sélection
            Prepare("t121-empty");
            AddUsers();
            As(_uGerant);
            UserControl[] emptyPages = new UserControl[]
            {
                new WorkListPage(),
                new ReceptionPage(),
                new ClientsPage(),
                new DeliveryPage(),
                new BillingPage(),
                new MaterialsPage(),
                new CatalogPage()
            };
            foreach (UserControl pg in emptyPages)
            {
                using (pg)
                using (Control host = LayoutAudit.HostControl(pg, 1.0f, false))
                {
                    List<EmptyStatePanel> empties = new List<EmptyStatePanel>();
                    CollectControls(pg, empties);
                    bool anyVisible = empties.Any(e => e.Visible);
                    Check(anyVisible, "T121 U6 " + pg.GetType().Name + " affiche un EmptyStatePanel quand la liste est vide");
                }
            }
            using (ReceptionPage rp = new ReceptionPage())
            using (Control host = LayoutAudit.HostControl(rp, 1.0f, false))
            {
                List<FlatButton> btns = new List<FlatButton>();
                CollectControls(rp, btns);
                FlatButton createBtn = btns.FirstOrDefault(b => b.Text.IndexOf("Créer un travail depuis ce fichier", StringComparison.OrdinalIgnoreCase) >= 0);
                Check(createBtn != null && !createBtn.Enabled, "T121 U6 Réception : 'Créer un travail depuis ce fichier' désactivé sans sélection");
            }

            // U9 : Onglets dessinés au thème (clair et sombre)
            bool prevDark = Theme.IsDark;
            try
            {
                Theme.ApplyTheme("sombre");
                using (SettingsPage sp = new SettingsPage())
                using (Control host = LayoutAudit.HostControl(sp, 1.0f, false))
                {
                    TabControl tc = FindTabControl(sp);
                    Check(tc != null, "T121 U9 SettingsPage TabControl trouvé");
                    if (tc != null)
                    {
                        using (Bitmap bmp = new Bitmap(Math.Max(60, tc.Width), Math.Max(40, tc.Height)))
                        {
                            tc.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                            // Échantillonne la bande d'en-tête des onglets (droite de la barre d'onglets)
                            Color stripPx = bmp.GetPixel(bmp.Width - 12, 10);
                            Check(stripPx.GetBrightness() < 0.35f,
                                "T121 U9 SettingsPage barre d'onglets sombre en thème sombre (" + ColorTranslator.ToHtml(stripPx) + ")");
                        }
                    }
                }
                using (WorkForm wf = new WorkForm(tr != null ? tr.Id : ""))
                {
                    TabControl tc = FindTabControl(wf);
                    Check(tc != null && tc.GetType() != typeof(TabControl),
                        "T121 U9 WorkForm utilise le contrôle d'onglets thématisé (" + (tc != null ? tc.GetType().Name : "null") + ")");
                }
            }
            finally
            {
                Theme.ApplyTheme(prevDark ? "sombre" : "clair");
            }
        }

        // --------------------------------------------------------------
        // T122 (U7) : Erreurs bloquantes / refus d'écriture en dialogue modal, pas en toast.
        // --------------------------------------------------------------
        private static void T122ModalErrors_U7()
        {
            StdSetup();
            bool prevSup = Ui.SuppressDialogs;
            Ui.SuppressDialogs = true;
            try
            {
                FieldInfo modalFld = typeof(Ui).GetField("LastModalErrorMessage", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                Check(modalFld != null, "T122 U7 Ui.LastModalErrorMessage présent pour tracer les dialogues modaux");
                if (modalFld != null) modalFld.SetValue(null, "");
                Ui.LastErrorMessage = "";

                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, false);
                    mf.OpenWorkByNumero("TR-INTROUVABLE-9999");
                }
                string lastModal = modalFld != null ? ((string)modalFld.GetValue(null) ?? "") : "";
                Check(lastModal.IndexOf("introuvable", StringComparison.OrdinalIgnoreCase) >= 0,
                    "T122 U7 erreur bloquante (OpenWorkByNumero introuvable) passe par Ui.Error modal (eu: '" + lastModal + "')");

                // Vérifie qu'aucun catch (Exception ex) dans MainForm / BillingUi / SettingsUi / ClientsUi / FilesUi / WorkForm n'appelle Ui.NotifyError
                string repo = FindRepo();
                string[] checkFiles = new string[] { "MainForm.cs", "BillingUi.cs", "SettingsUi.cs", "ClientsUi.cs", "FilesUi.cs", "WorkForm.cs", "DeliveryUi.cs", "MaterialsUi.cs", "CatalogUi.cs", "ProductionUi.cs", "WorkUi.cs", "ExchangeUi.cs", "QuickEntryUi.cs" };
                int badCatches = 0;
                foreach (string fn in checkFiles)
                {
                    string txt = File.ReadAllText(Path.Combine(repo, "src", fn), Encoding.UTF8);
                    MatchCollection ms = Regex.Matches(txt, @"catch\s*\([^)]*\)\s*\{[^}]*Ui\s*\.\s*NotifyError\s*\(");
                    badCatches += ms.Count;
                }
                CheckEq(0, badCatches, "T122 U7 aucun catch d'erreur bloquante n'utilise Ui.NotifyError (" + badCatches + " restants)");
            }
            finally
            {
                Ui.SuppressDialogs = prevSup;
            }
        }

        // --------------------------------------------------------------
        // T123 (U10) : Contraste barre d'état en sombre >= 4,5:1 + dernière carte
        //        d'Aujourd'hui non masquée par la barre d'état.
        // --------------------------------------------------------------
        private static void T123TodayAndStatusContrast_U10()
        {
            StdSetup();
            bool prevDark = Theme.IsDark;
            try
            {
                Theme.ApplyTheme("sombre");
                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, false);
                    mf.NavTo("today");
                    LayoutAudit.ForceLayout(mf);

                    Control statusBar = FindNamed<Control>(mf, "main.statusbar");
                    Check(statusBar != null, "T123 main.statusbar présente");
                    if (statusBar != null)
                    {
                        foreach (Control ch in statusBar.Controls)
                        {
                            Label lbl = ch as Label;
                            if (lbl == null || string.IsNullOrEmpty(lbl.Text)) continue;
                            double r = Contrast(lbl.ForeColor, statusBar.BackColor);
                            Check(r >= 4.5, "T123 U10 contraste barre d'état sombre '" + lbl.Text + "' >= 4.5:1 (eu " + r.ToString("0.00") + ")");
                        }
                    }

                    // Vérifie que la carte "État du poste" d'Aujourd'hui est entièrement visible au-dessus de la barre d'état (100% et 150%)
                    foreach (float sc in new float[] { 1.0f, 1.5f })
                    {
                        using (MainForm mf2 = new MainForm())
                        {
                            LayoutAudit.PrepareForm(mf2, false);
                            mf2.NavTo("today");
                            ApplyTestScale(mf2, sc);
                            TableLayoutPanel grid = FindNamed<TableLayoutPanel>(mf2, "today.grid");
                            Check(grid != null, "T123 today.grid présent @" + (int)(sc * 100));
                            if (grid != null)
                            {
                                Control lastCard = grid.Controls.Count > 0 ? grid.Controls[grid.Controls.Count - 1] : null;
                                Check(lastCard != null, "T123 carte État du poste trouvée");
                                if (lastCard != null)
                                {
                                    int cardBottom = lastCard.Bottom + lastCard.Margin.Bottom;
                                    Check(cardBottom <= grid.ClientSize.Height,
                                        "T123 U10 @" + (int)(sc * 100) + "% État du poste entièrement visible sans défilement/masquage (" + cardBottom + " <= " + grid.ClientSize.Height + ")");
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                Theme.ApplyTheme(prevDark ? "sombre" : "clair");
            }
        }

        // --------------------------------------------------------------
        // T124 : Version et workflow CI (3 exécutions, strict DPI).
        // 1.0.4 : version cible mise à jour de 1.0.3 à 1.0.4.
        // 1.1.0 : version cible mise à jour de 1.0.4 à 1.1.0 (convention du dépôt).
        // --------------------------------------------------------------
        private static void T124VersionAndWorkflow103()
        {
            CheckEq("1.1.0", AppInfo.Version, "T124 AppInfo.Version == 1.1.0"); // 1.1.0
            string repo = FindRepo();
            string asm = File.ReadAllText(Path.Combine(repo, "src", "AssemblyInfo.cs"), Encoding.UTF8);
            Check(asm.Contains("1.1.0"), "T124 AssemblyInfo.cs contient 1.1.0"); // 1.1.0
            string iss = File.ReadAllText(Path.Combine(repo, "installer", "Etabli.iss"), Encoding.UTF8);
            Check(iss.Contains("1.1.0"), "T124 installer/Etabli.iss contient 1.1.0"); // 1.1.0

            string wf = File.ReadAllText(Path.Combine(repo, ".github", "workflows", "build.yml"), Encoding.UTF8);
            Check(wf.Contains("Etabli.Tests.exe"), "T124 workflow publie Etabli.Tests.exe");
            Check(wf.Contains("SHA256SUMS.txt"), "T124 workflow publie SHA256SUMS.txt");
            Check(wf.Contains("portable.zip"), "T124 workflow publie l'archive portable");
            Check(wf.Contains("1..3"), "T124 workflow exécute la suite 3 fois");
            Check(!wf.Contains("continue-on-error: true"), "T124 workflow sans continue-on-error: true");
            Check(wf.IndexOf("144", StringComparison.Ordinal) >= 0, "T124 workflow vérifie ou configure 144 DPI");
        }
    }
}
