// Établi — AGPL-3.0
// Tests v1.1.0 (T131, T132) — §3.1 règle horloge multi-postes :
// T131 : absence réelle vendredi -> lundi (J+3), puis J+10 et J+30 sans activité
//        intermédiaire : aucun ClockAhead (faux positif du lundi corrigé), poste
//        avec historique local jamais bloqué, poste neuf admis dans la tolérance.
// T132 : non-régression N1 (poste fautif J+30 x4), poste fautif seul en premier
//        (alerte claire sur le poste sain, pas d'empoisonnement définitif, phrase
//        de récupération qui nettoie la date future et rétablit l'écriture dans
//        la même session, reprise normale du poste remis à l'heure), M5 recul,
//        et essai épuisé : aucun changement d'horloge ne redonne de jours.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        private sealed class ClockSessionResult
        {
            public bool EvalAhead;
            public bool EvalInconsistent;
            public bool EvalReadOnly;
            public string EvalMode;
            public int EvalDaysLeft;
            public string EvalStatus;
            public bool GotLock;
        }

        // Session complète façon Program.Main (load -> evaluate -> login -> lock ->
        // touch -> save -> release -> logout) sur un poste identifié par son dossier racine.
        private static ClockSessionResult RunClockSession(string dataDir, string stationRoot, MemoryLicenseAnchor memAnchor,
            DateTime nowDt, bool doLogin)
        {
            ClockSessionResult r = new ClockSessionResult();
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
            r.EvalAhead = LicenseState.ClockAhead;
            r.EvalInconsistent = LicenseState.ClockInconsistent;
            r.EvalReadOnly = LicenseState.ReadOnly;
            r.EvalMode = LicenseState.Mode;
            r.EvalDaysLeft = LicenseState.DaysLeft;
            r.EvalStatus = LicenseState.StatusText();

            if (doLogin) Store.Login(_uGerant.Login, Pw);
            string lockReason;
            r.GotLock = NasLock.Acquire(out lockReason);
            if (r.GotLock)
            {
                LicenseState.TouchLastSeen();
                // En expiration normale (lecture seule), Store.Save refuse d'ecrire :
                // on ne sauvegarde que si le poste est reellement inscriptible.
                if (!r.EvalReadOnly) Store.Save();
            }
            NasLock.Release();
            Store.Logout();
            return r;
        }

        private static AppData DecryptContainer(string dataDir)
        {
            byte[] boxed = File.ReadAllBytes(Path.Combine(dataDir, AppInfo.ContainerFile));
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain)) return null;
            return FastJsonReader.Deserialize<AppData>(Encoding.UTF8.GetString(plain));
        }

        // --------------------------------------------------------------
        // T131 (§3.1) : 2 postes en essai, poste 1 travaille le vendredi,
        // poste 2 s'ouvre le lundi (J+3), puis J+10 et J+30 sans activité
        // intermédiaire : aucun blocage. Un poste 3 neuf ouvre aussi le lundi.
        // --------------------------------------------------------------
        private static void T131WeekendAbsenceNotClockAhead()
        {
            string baseDir = Path.Combine(_root, "t131-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir = Path.Combine(baseDir, "shared");
            string root1 = Path.Combine(baseDir, "poste1");
            string root2 = Path.Combine(baseDir, "poste2");
            string root3 = Path.Combine(baseDir, "poste3");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(root1);
            Directory.CreateDirectory(root2);
            Directory.CreateDirectory(root3);

            DateTime vendredi = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
            DateTime lundi = vendredi.AddDays(3);
            DateTime j10 = vendredi.AddDays(10);
            DateTime j30 = vendredi.AddDays(30);

            MemoryLicenseAnchor mem1 = new MemoryLicenseAnchor();
            MemoryLicenseAnchor mem2 = new MemoryLicenseAnchor();
            MemoryLicenseAnchor mem3 = new MemoryLicenseAnchor();

            try
            {
                // Vendredi J0 : poste 1 initialise la base partagée puis travaille.
                InitSharedBaseForN1(dataDir, root1, vendredi);
                ClockSessionResult v1 = RunClockSession(dataDir, root1, mem1, vendredi.AddHours(9), true);
                Check(!v1.EvalAhead, "T131 poste 1 vendredi : pas de ClockAhead");
                CheckEq("trial", v1.EvalMode, "T131 poste 1 vendredi : mode trial");
                CheckEq(14, v1.EvalDaysLeft, "T131 poste 1 vendredi : 14 jours restants");
                Check(v1.GotLock, "T131 poste 1 vendredi : verrou acquis");

                // Vendredi J0 : poste 2 travaille aussi (historique local établi).
                ClockSessionResult v2 = RunClockSession(dataDir, root2, mem2, vendredi.AddHours(11), true);
                Check(!v2.EvalAhead, "T131 poste 2 vendredi : pas de ClockAhead");
                CheckEq("trial", v2.EvalMode, "T131 poste 2 vendredi : mode trial");
                CheckEq(14, v2.EvalDaysLeft, "T131 poste 2 vendredi : 14 jours restants");
                Check(v2.GotLock, "T131 poste 2 vendredi : verrou acquis");

                // Lundi J+3 : poste 3 NEUF ouvre la base (le cas signalé en 1.0.4 :
                // « Horloge en avance » dès le lundi). Tolérance inter-postes : admis.
                ClockSessionResult l3 = RunClockSession(dataDir, root3, mem3, lundi.AddHours(8), true);
                Console.WriteLine("  [T131 poste3 lundi] ClockAhead=" + l3.EvalAhead + " | Mode=" + l3.EvalMode +
                    " | Jours=" + l3.EvalDaysLeft + " | Status=" + l3.EvalStatus);
                Check(!l3.EvalAhead, "T131 poste 3 neuf lundi J+3 : aucun ClockAhead (faux positif du lundi)");
                Check(!l3.EvalInconsistent, "T131 poste 3 neuf lundi J+3 : pas d'incohérence");
                Check(!l3.EvalReadOnly, "T131 poste 3 neuf lundi J+3 : inscriptible");
                CheckEq("trial", l3.EvalMode, "T131 poste 3 neuf lundi J+3 : mode trial");
                CheckEq(11, l3.EvalDaysLeft, "T131 poste 3 neuf lundi J+3 : 11 jours restants");
                Check(l3.GotLock, "T131 poste 3 neuf lundi J+3 : verrou acquis");

                // Lundi J+3 : poste 2 (avec historique local vendredi) rouvre : aucun blocage.
                ClockSessionResult l2 = RunClockSession(dataDir, root2, mem2, lundi.AddHours(9), true);
                Console.WriteLine("  [T131 poste2 lundi] ClockAhead=" + l2.EvalAhead + " | Mode=" + l2.EvalMode +
                    " | Jours=" + l2.EvalDaysLeft + " | Status=" + l2.EvalStatus);
                Check(!l2.EvalAhead, "T131 poste 2 lundi J+3 : aucun ClockAhead");
                Check(!l2.EvalReadOnly, "T131 poste 2 lundi J+3 : inscriptible");
                CheckEq("trial", l2.EvalMode, "T131 poste 2 lundi J+3 : mode trial");
                CheckEq(11, l2.EvalDaysLeft, "T131 poste 2 lundi J+3 : 11 jours restants");
                Check(l2.GotLock, "T131 poste 2 lundi J+3 : verrou acquis");

                // J+10 sans activité intermédiaire : absence réelle, pas une avance.
                ClockSessionResult a2 = RunClockSession(dataDir, root2, mem2, j10.AddHours(9), true);
                Console.WriteLine("  [T131 poste2 J+10] ClockAhead=" + a2.EvalAhead + " | Mode=" + a2.EvalMode +
                    " | Jours=" + a2.EvalDaysLeft + " | Status=" + a2.EvalStatus);
                Check(!a2.EvalAhead, "T131 poste 2 J+10 : aucun ClockAhead");
                Check(!a2.EvalInconsistent, "T131 poste 2 J+10 : pas d'incohérence");
                Check(!a2.EvalReadOnly, "T131 poste 2 J+10 : inscriptible");
                CheckEq("trial", a2.EvalMode, "T131 poste 2 J+10 : mode trial");
                CheckEq(4, a2.EvalDaysLeft, "T131 poste 2 J+10 : 4 jours restants");
                Check(a2.GotLock, "T131 poste 2 J+10 : verrou acquis");

                // J+30 : essai (14) + courtoisie (15) écoulés => expiration NORMALE en
                // lecture seule, jamais un blocage « horloge en avance ».
                ClockSessionResult c2 = RunClockSession(dataDir, root2, mem2, j30.AddHours(9), true);
                Console.WriteLine("  [T131 poste2 J+30] ClockAhead=" + c2.EvalAhead + " | Mode=" + c2.EvalMode +
                    " | Jours=" + c2.EvalDaysLeft + " | Status=" + c2.EvalStatus);
                Check(!c2.EvalAhead, "T131 poste 2 J+30 : aucun ClockAhead (absence != avance)");
                Check(!c2.EvalInconsistent, "T131 poste 2 J+30 : pas d'incohérence d'horloge");
                CheckEq("readonly", c2.EvalMode, "T131 poste 2 J+30 : expiration normale (readonly)");
                Check(c2.EvalStatus.IndexOf("Horloge", StringComparison.OrdinalIgnoreCase) < 0,
                    "T131 poste 2 J+30 : statut sans mention d'horloge (" + c2.EvalStatus + ")");
                Check(c2.GotLock, "T131 poste 2 J+30 : verrou acquis sans faux ClockAhead");

                // Le conteneur partagé ne contient aucune date futuriste.
                AppData dec = DecryptContainer(dataDir);
                Check(dec != null, "T131 conteneur déchiffrable");
                if (dec != null)
                {
                    DateTime tls;
                    Check(!LicenseState.TryParseIsoDate(dec.Settings.TrialLastSeenUtc, out tls) ||
                        tls.Date <= j30.Date,
                        "T131 TrialLastSeenUtc sans date futuriste (" + dec.Settings.TrialLastSeenUtc + ")");
                }
            }
            finally
            {
                Clock.Reset();
                LicenseState.ResetAnchors();
                NasLock.Release();
            }
        }

        // --------------------------------------------------------------
        // T132 (§3.1) : non-régression N1 (poste fautif J+30 x4), cas du
        // poste fautif qui ouvre seul en premier puis poste sain à J0
        // (alerte claire, pas d'empoisonnement définitif, phrase de
        // récupération = nettoyage immédiat et écriture rétablie dans la
        // même session, reprise normale du poste remis à l'heure), M5
        // recul, et essai épuisé : aucun changement d'horloge ne redonne
        // de jours.
        // --------------------------------------------------------------
        private static void T132N1PoisonRecoveryM5AndExhaustedTrial()
        {
            DateTime j0 = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
            DateTime j30 = j0.AddDays(30);

            // ---- 1) Non-régression N1 : poste fautif à J+30 pendant que le poste 2 travaille à J0 (4 lancements)
            string baseDir = Path.Combine(_root, "t132-n1-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir = Path.Combine(baseDir, "shared");
            string rootF = Path.Combine(baseDir, "postefautif");
            string rootS = Path.Combine(baseDir, "postesain");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(rootF);
            Directory.CreateDirectory(rootS);
            InitSharedBaseForN1(dataDir, rootS, j0);
            MemoryLicenseAnchor memF = new MemoryLicenseAnchor();
            try
            {
                for (int launch = 1; launch <= 4; launch++)
                {
                    ClockSessionResult r = RunClockSession(dataDir, rootF, memF, j30.AddHours(launch), true);
                    Check(r.EvalAhead, "T132 N1 lancement " + launch + " : poste fautif J+30 en ClockAhead");
                    Check(r.EvalReadOnly, "T132 N1 lancement " + launch + " : poste fautif en lecture seule");
                    Check(!r.GotLock, "T132 N1 lancement " + launch + " : poste fautif ne prend jamais writer.lock");
                    Check(!File.Exists(NasLock.LockPath), "T132 N1 lancement " + launch + " : aucun fichier writer.lock");
                }
                AppData dec = DecryptContainer(dataDir);
                Check(dec != null, "T132 N1 conteneur déchiffrable");
                if (dec != null)
                {
                    DateTime tls;
                    Check(!LicenseState.TryParseIsoDate(dec.Settings.TrialLastSeenUtc, out tls) ||
                        tls.Date <= j0.AddDays(LicenseState.MaxForwardJumpDays).Date,
                        "T132 N1 TrialLastSeenUtc non avancé (" + dec.Settings.TrialLastSeenUtc + ")");
                }

                // Le poste sain à J0 n'a pas été perturbé.
                ClockSessionResult rs = RunClockSession(dataDir, rootS, new MemoryLicenseAnchor(), j0.AddHours(14), true);
                Check(!rs.EvalAhead, "T132 N1 poste sain à J0 : pas de ClockAhead");
                CheckEq("trial", rs.EvalMode, "T132 N1 poste sain à J0 : mode trial");
                Check(rs.GotLock, "T132 N1 poste sain à J0 : verrou acquis");
            }
            finally
            {
                Clock.Reset();
                LicenseState.ResetAnchors();
                NasLock.Release();
            }

            // ---- 2) Poste fautif (J+30) ouvre SEUL en premier, puis poste sain (J0)
            string baseDir2 = Path.Combine(_root, "t132-c5-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir2 = Path.Combine(baseDir2, "shared");
            string rootP1 = Path.Combine(baseDir2, "poste1fautif");
            string rootP2 = Path.Combine(baseDir2, "poste2sain");
            Directory.CreateDirectory(dataDir2);
            Directory.CreateDirectory(rootP1);
            Directory.CreateDirectory(rootP2);

            string phrase;
            string sidFautif;
            MemoryLicenseAnchor memP1 = new MemoryLicenseAnchor();
            MemoryLicenseAnchor memP2 = new MemoryLicenseAnchor();
            try
            {
                // Le poste 1 (horloge à J+30) initialise seul la base partagée.
                ResetState(dataDir2);
                Boot.RootDir = rootP1;
                Boot.DataFolder = dataDir2;
                Store.DataDir = dataDir2;
                phrase = Vault.CreateNew(dataDir2);
                Clock.Now = delegate { return j30.AddHours(9); };
                AddUsers();
                As(_uGerant);
                Store.Data.Settings.RaisonSociale = "Labo Cas Cinq";
                Store.Data.Settings.TrialStartedAt = j30.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                Store.Data.Settings.TrialLastSeenUtc = j30.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                Store.Save();
                sidFautif = LicenseState.CurrentStationId();

                // Session complète du poste fautif : écrit ses ancres locales à J+30.
                ClockSessionResult rf = RunClockSession(dataDir2, rootP1, memP1, j30.AddHours(10), true);
                Check(!rf.EvalAhead, "T132 cas 5 poste fautif seul : pas de ClockAhead (aucun autre poste)");
                CheckEq("trial", rf.EvalMode, "T132 cas 5 poste fautif seul : mode trial");
                Check(rf.GotLock, "T132 cas 5 poste fautif seul : verrou acquis");

                // Le poste 2 sain (J0) ouvre ensuite : date de début dans le futur =>
                // lecture seule + incohérence + ALERTE claire (vérifier les dates Windows
                // des postes ou utiliser la phrase de récupération).
                Boot.RootDir = rootP2;
                string sidSain = LicenseState.CurrentStationId();
                Check(sidSain != sidFautif, "T132 cas 5 : identifiants de postes distincts");
                ClockSessionResult rp = RunClockSession(dataDir2, rootP2, memP2, j0.AddHours(10), false);
                Console.WriteLine("  [T132 poste sain J0] Mode=" + rp.EvalMode + " | Inconsistent=" + rp.EvalInconsistent +
                    " | AlerteFutur=" + (Store.UiAlerts != null && Store.UiAlerts.Count > 0));
                Check(rp.EvalReadOnly, "T132 cas 5 poste sain : lecture seule (date de début future)");
                Check(rp.EvalInconsistent, "T132 cas 5 poste sain : incohérence d'horloge signalée");
                bool hasFutureAlert = false;
                if (Store.UiAlerts != null)
                {
                    foreach (string a in Store.UiAlerts)
                    {
                        if (a != null && a.IndexOf("située dans le futur", StringComparison.OrdinalIgnoreCase) >= 0)
                            hasFutureAlert = true;
                    }
                }
                Check(hasFutureAlert, "T132 cas 5 : alerte claire (date future, vérifier Windows ou phrase de récupération)");

                // Phrase de récupération sur le poste sain : nettoyage IMMÉDIAT de la
                // date future, écriture rétablie dans la MÊME session, sans perte de données.
                As(_uGerant);
                Boot.RootDir = rootP2;
                Boot.DataFolder = dataDir2;
                Store.DataDir = dataDir2;
                CheckNoThrow(delegate { LicenseState.ResetTrialTracking(phrase); },
                    "T132 cas 5 : ResetTrialTracking nettoie la date future (plus de refus)");
                Check(!LicenseState.ClockAhead, "T132 cas 5 : ClockAhead effacé");
                Check(!LicenseState.ClockInconsistent, "T132 cas 5 : ClockInconsistent effacé");
                Check(!LicenseState.ReadOnly, "T132 cas 5 : écriture rétablie dans la même session");
                CheckEq("trial", LicenseState.Mode, "T132 cas 5 : mode trial");
                CheckEq(14, LicenseState.DaysLeft, "T132 cas 5 : 14 jours, aucune rallonge au-delà de l'honnête");
                CheckEq(j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Store.Data.Settings.TrialStartedAt,
                    "T132 cas 5 : début d'essai nettoyé à J0");
                CheckEq(j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Store.Data.Settings.TrialLastSeenUtc,
                    "T132 cas 5 : LastSeen nettoyé à J0");
                CheckEq("Labo Cas Cinq", Store.Data.Settings.RaisonSociale,
                    "T132 cas 5 : données conservées (raison sociale intacte)");
                Check(Store.Data.Audit.Any(a => a.Action == "license.reset"), "T132 cas 5 : réinitialisation auditée");
                if (Store.Data.Settings.StationClocks != null)
                {
                    Check(!Store.Data.Settings.StationClocks.ContainsKey(sidFautif),
                        "T132 cas 5 : horloge future du poste fautif retirée des horloges de postes");
                }
                bool futureAlertGone = true;
                if (Store.UiAlerts != null)
                {
                    foreach (string a in Store.UiAlerts)
                    {
                        if (a != null && a.IndexOf("située dans le futur", StringComparison.OrdinalIgnoreCase) >= 0)
                            futureAlertGone = false;
                    }
                }
                Check(futureAlertGone, "T132 cas 5 : alerte date future retirée après nettoyage");

                // Une fois le poste 1 remis à l'heure (J0), il repart normalement :
                // son ancre locale J+30 non corroborée est écartée, aucune rallonge.
                ClockSessionResult rfx = RunClockSession(dataDir2, rootP1, memP1, j0.AddHours(2), true);
                Console.WriteLine("  [T132 poste fautif remis à l'heure] ClockAhead=" + rfx.EvalAhead +
                    " | Mode=" + rfx.EvalMode + " | Jours=" + rfx.EvalDaysLeft + " | Status=" + rfx.EvalStatus);
                Check(!rfx.EvalAhead, "T132 poste 1 remis à l'heure : aucun ClockAhead");
                Check(!rfx.EvalInconsistent, "T132 poste 1 remis à l'heure : pas d'incohérence");
                Check(!rfx.EvalReadOnly, "T132 poste 1 remis à l'heure : inscriptible");
                CheckEq("trial", rfx.EvalMode, "T132 poste 1 remis à l'heure : mode trial");
                CheckEq(14, rfx.EvalDaysLeft, "T132 poste 1 remis à l'heure : 14 jours (reprise normale)");
                Check(rfx.GotLock, "T132 poste 1 remis à l'heure : verrou acquis");
            }
            finally
            {
                Clock.Reset();
                LicenseState.ResetAnchors();
                NasLock.Release();
            }

            // ---- 3) M5 : reculer l'horloge ne rallonge jamais l'essai + alerte visible
            string dirM5 = Prepare("t132-m5");
            Vault.CreateNew(dirM5);
            AddUsers();
            As(_uGerant);
            DateTime start = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
            Clock.Now = delegate { return start; };
            Store.Data.Settings.TrialStartedAt = start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Save();
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };
            LicenseState.Evaluate();
            Clock.Now = delegate { return start.AddDays(16); };
            LicenseState.Evaluate();
            Store.Save();
            CheckEq("grace", LicenseState.Mode, "T132 M5 J+16 : courtoisie");
            int daysAt16 = LicenseState.DaysLeft;
            Clock.Now = delegate { return start.AddDays(-30); };
            LicenseState.Evaluate();
            CheckEq("grace", LicenseState.Mode, "T132 M5 J-30 : courtoisie maintenue (essai non rallongé)");
            CheckEq(daysAt16, LicenseState.DaysLeft, "T132 M5 J-30 : jours restants inchangés");
            Check(LicenseState.ClockBehind, "T132 M5 J-30 : alerte horloge en retard active");

            // ---- 4) Essai épuisé : aucun changement d'horloge ne redonne de jours
            Clock.Now = delegate { return start.AddDays(44); };
            LicenseState.Evaluate();
            CheckEq("readonly", LicenseState.Mode, "T132 essai épuisé J+44 : lecture seule");
            CheckEq(0, LicenseState.DaysLeft, "T132 essai épuisé J+44 : 0 jour restant");
            // Recul à J+5 : le consensus conserve la progression, aucun jour regagné.
            Clock.Now = delegate { return start.AddDays(5); };
            LicenseState.Evaluate();
            CheckEq("readonly", LicenseState.Mode, "T132 recul J+5 après épuisement : toujours lecture seule");
            CheckEq(0, LicenseState.DaysLeft, "T132 recul J+5 après épuisement : aucun jour regagné");
            Check(!LicenseState.ClockAhead, "T132 recul J+5 après épuisement : pas de ClockAhead");
            // Avance à J+100 : toujours lecture seule, jamais de nouvel essai.
            Clock.Now = delegate { return start.AddDays(100); };
            LicenseState.Evaluate();
            CheckEq("readonly", LicenseState.Mode, "T132 avance J+100 après épuisement : toujours lecture seule");
            CheckEq(0, LicenseState.DaysLeft, "T132 avance J+100 après épuisement : aucun jour regagné");
        }
    }
}
