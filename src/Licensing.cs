// Licence hors-ligne : fichier signe RSA (SHA-256), essai de 14 jours,
// delai de courtoisie de 15 jours après expiration, puis mode lecture
// seule -- jamais de verrouillage des données, l'export reste possible.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Etabli
{
    public class LicenseInfo
    {
        public string LicenseId = "";
        public string Cabinet = "";
        public string Plan = "standard";
        public string Expiry = "";        // yyyy-MM-dd
        public string IssuedAt = "";
    }

    // Ancre de suivi d'essai / dernier instant vu (M5). Injectable pour les tests.
    public interface ILicenseAnchor
    {
        string Read();
        void Write(string payload);
    }

    internal sealed class MemoryLicenseAnchor : ILicenseAnchor
    {
        private string _value = "";
        public string Read() { return _value; }
        public void Write(string payload) { _value = payload ?? ""; }
    }

    internal sealed class ContainerLicenseAnchor : ILicenseAnchor
    {
        public string Read()
        {
            if (Store.Data == null || Store.Data.Settings == null) return "";
            string s = Store.Data.Settings.TrialStartedAt ?? "";
            string l = Store.Data.Settings.TrialLastSeenUtc ?? "";
            if (s.Length == 0 && l.Length == 0) return "";
            return "TRIAL|" + s + "|" + l;
        }

        public void Write(string payload)
        {
            if (LicenseState.ClockAhead || Store.IsReadOnlyProbe) return;
            if (Store.Data == null || Store.Data.Settings == null) return;
            if (Store.WritesBlocked || Store.UnreadableContainer || NasLock.HasActiveOtherWriter()) return;
            string s, l;
            bool suspect;
            LicenseState.SplitAnchorPayload(payload, out s, out l, out suspect);
            // N1 : ne jamais propager une date marquee suspecte dans le conteneur partage
            if (suspect) return;
            bool changed = false;
            if (!string.IsNullOrEmpty(s) && Store.Data.Settings.TrialStartedAt != s)
            {
                Store.Data.Settings.TrialStartedAt = s;
                changed = true;
            }
            if (!string.IsNullOrEmpty(l) && Store.Data.Settings.TrialLastSeenUtc != l)
            {
                Store.Data.Settings.TrialLastSeenUtc = l;
                changed = true;
            }
            if (!string.IsNullOrEmpty(l))
            {
                if (Store.Data.Settings.StationClocks == null)
                    Store.Data.Settings.StationClocks = new Dictionary<string, string>();
                string sid = LicenseState.CurrentStationId();
                string prev;
                if (!Store.Data.Settings.StationClocks.TryGetValue(sid, out prev) || string.CompareOrdinal(prev ?? "", l) < 0)
                {
                    Store.Data.Settings.StationClocks[sid] = l;
                    changed = true;
                }
            }
            if (changed && Vault.Unlocked && !Store.WritesBlocked && !Store.UnreadableContainer && !LicenseState.ClockAhead && !Store.IsReadOnlyProbe)
            {
                try { using (Store.SystemWrite("license.anchors")) Store.Save(); }
                catch { }
            }
        }
    }

    internal sealed class StampFileLicenseAnchor : ILicenseAnchor
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Etabli-Trial");

        public string Read()
        {
            try
            {
                if (string.IsNullOrEmpty(Boot.RootDir)) return "";
                string stamp = Path.Combine(Boot.RootDir, "trial.stamp");
                if (!File.Exists(stamp)) return "";
                byte[] blob = File.ReadAllBytes(stamp);
                byte[] plain = ProtectedData.Unprotect(blob, Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(plain);
            }
            catch { return ""; }
        }

        public void Write(string payload)
        {
            try
            {
                if (string.IsNullOrEmpty(Boot.RootDir)) return;
                if (!Directory.Exists(Boot.RootDir)) Directory.CreateDirectory(Boot.RootDir);
                byte[] plain = Encoding.UTF8.GetBytes(payload ?? "");
                byte[] blob = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
                string path = Path.Combine(Boot.RootDir, "trial.stamp");
                string tmp = path + ".tmp";
                File.WriteAllBytes(tmp, blob);
                if (File.Exists(path))
                {
                    try { File.Replace(tmp, path, null); }
                    catch { File.Copy(tmp, path, true); try { File.Delete(tmp); } catch { } }
                }
                else File.Move(tmp, path);
            }
            catch { }
        }
    }

    internal sealed class RegistryLicenseAnchor : ILicenseAnchor
    {
        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Etabli-Trial-Reg");
        private const string SubKey = @"Software\Etabli";
        private const string ValueName = "T";

        public string Read()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SubKey, false))
                {
                    if (key == null) return "";
                    byte[] blob = key.GetValue(ValueName) as byte[];
                    if (blob == null || blob.Length == 0) return "";
                    byte[] plain = ProtectedData.Unprotect(blob, Entropy, DataProtectionScope.CurrentUser);
                    return Encoding.UTF8.GetString(plain);
                }
            }
            catch { return ""; }
        }

        public void Write(string payload)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SubKey))
                {
                    if (key == null) return;
                    byte[] plain = Encoding.UTF8.GetBytes(payload ?? "");
                    byte[] blob = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
                    key.SetValue(ValueName, blob, RegistryValueKind.Binary);
                }
            }
            catch { }
        }
    }

    public static class LicenseState
    {
        public const int TrialDays = 14;
        public const int GraceDays = 15;
        public const int MaxForwardJumpDays = 2;
        // 1.1.0 (§3.1) : tolerance inter-postes pour qualifier une avance d'horloge.
        // Une date passee d'un autre poste ne prouve aucune avance : seul un poste
        // sans historique local plausible (jamais passe ou ancres suspectes) peut etre
        // bloque, et seulement au-dela de cette tolerance (couvre un week-end + jours
        // feries sans faux positif, quitte a bloquer les sauts francs importants).
        public const int InterStationAheadDays = 7;

        // Mode : licensed | trial | grace | readonly
        public static string Mode = "trial";
        public static int DaysLeft = TrialDays;
        public static bool ReadOnly = false;
        public static bool ClockInconsistent = false;
        public static bool ClockAhead = false;
        public static string ClockAheadMessage = "";
        public static string ClockAheadDateStr = "";
        public static bool ClockBehind = false;
        public static string ClockBehindMessage = "";
        public static string SharedClockWarning = "";
        public static LicenseInfo Current = null;

        public static string CurrentStationId()
        {
            string root = !string.IsNullOrEmpty(Boot.RootDir) ? Boot.RootDir : AppInfo.DefaultRootDir();
            string raw = (Environment.MachineName ?? "") + "|" + (root ?? "").TrimEnd('\\', '/').ToLowerInvariant();
            return Store.Sha256Hex(Encoding.UTF8.GetBytes(raw)).Substring(0, 16);
        }

        public static List<ILicenseAnchor> Anchors = CreateDefaultAnchors();

        public const string LicenseFileName = AppInfo.LicenseFile;

        public static string LicensePath { get { return Path.Combine(Store.DataDir, LicenseFileName); } }

        public static List<ILicenseAnchor> CreateDefaultAnchors()
        {
            List<ILicenseAnchor> list = new List<ILicenseAnchor>();
            list.Add(new ContainerLicenseAnchor());
            list.Add(new StampFileLicenseAnchor());
            list.Add(new RegistryLicenseAnchor());
            return list;
        }

        internal static List<ILicenseAnchor> CreateLocalAnchorsForTest()
        {
            List<ILicenseAnchor> list = new List<ILicenseAnchor>();
            list.Add(new ContainerLicenseAnchor());
            list.Add(new StampFileLicenseAnchor());
            list.Add(new MemoryLicenseAnchor());
            return list;
        }

        public static void ResetAnchors()
        {
            Anchors = CreateDefaultAnchors();
        }

        private static string JoursRestants(int n)
        {
            return n <= 1 ? (n + " jour restant") : (n + " jours restants");
        }

        public static string StatusText()
        {
            if (ClockAhead)
            {
                if (!string.IsNullOrEmpty(ClockAheadDateStr))
                    return "Horloge en avance (" + ClockAheadDateStr + ") - lecture seule";
                return "Horloge en avance - lecture seule";
            }
            if (ClockInconsistent)
                return "Horloge système incohérente - lecture seule";
            switch (Mode)
            {
                case "licensed":
                    return Current != null ? ("Licence active (exp. " + Current.Expiry + ")") : "Licence active";
                case "trial":
                    return "Essai : " + JoursRestants(DaysLeft);
                case "grace":
                    return "Délai de courtoisie : " + JoursRestants(DaysLeft);
                default:
                    return "Lecture seule : licence expirée";
            }
        }

        public static string StatusDetail()
        {
            if (ClockAhead && !string.IsNullOrEmpty(ClockAheadMessage))
                return ClockAheadMessage;
            if (ClockInconsistent)
                return "Horloge système incohérente - mode lecture seule (données et export accessibles).";
            switch (Mode)
            {
                case "licensed":
                    return Current != null
                        ? ("Licence valide (" + Current.Cabinet + ", plan " + Current.Plan + ", expire le " + Current.Expiry + ")")
                        : "Licence valide";
                case "trial":
                    return "Période d'essai - " + JoursRestants(DaysLeft) + " (toutes fonctions actives).";
                case "grace":
                    if (Current != null)
                        return "Licence expirée - délai de courtoisie " + JoursRestants(DaysLeft);
                    return "Essai terminé - délai de courtoisie " + JoursRestants(DaysLeft);
                default:
                    return "Licence expirée - mode lecture seule (données et export accessibles).";
            }
        }

        internal static bool TryParseIsoDate(string s, out DateTime d)
        {
            d = DateTime.MinValue;
            if (string.IsNullOrEmpty(s)) return false;
            return DateTime.TryParseExact(s.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        }

        internal static void SplitAnchorPayload(string payload, out string startStr, out string lastSeenStr)
        {
            bool suspect;
            SplitAnchorPayload(payload, out startStr, out lastSeenStr, out suspect);
        }

        internal static void SplitAnchorPayload(string payload, out string startStr, out string lastSeenStr, out bool suspect)
        {
            startStr = "";
            lastSeenStr = "";
            suspect = false;
            if (string.IsNullOrEmpty(payload)) return;
            if (!payload.StartsWith("TRIAL|", StringComparison.Ordinal)) return;
            string[] parts = payload.Split('|');
            if (parts.Length >= 2) startStr = parts[1].Trim();
            if (parts.Length >= 3) lastSeenStr = parts[2].Trim();
            if (parts.Length >= 4 && string.Equals(parts[3].Trim(), "SUSPECT", StringComparison.OrdinalIgnoreCase))
                suspect = true;
        }

        // Collecte les dates fiables non-ancres (TrustedClock / StationClocks).
        // otherStationMaxIndex ne considere que les entrees d'un AUTRE poste (StationId != CurrentStationId())
        // posterieures au dernier license.reset, afin qu'une absence reelle sur un poste unique ne soit
        // jamais prise pour une avance frauduleuse d'horloge (v1.0.4).
        private static void CollectNonAnchorDataIndex(out DateTime? maxDataIndex, out DateTime? otherStationMaxIndex)
        {
            maxDataIndex = null;
            otherStationMaxIndex = null;
            string currentSid = CurrentStationId();
            // N1 : ne JAMAIS faire confiance a File.GetLastWriteTimeUtc ni aux audits sans drapeau TrustedClock
            if (Store.Data != null && Store.Data.Audit != null)
            {
                int lastResetIdx = -1;
                for (int i = Store.Data.Audit.Count - 1; i >= 0; i--)
                {
                    AuditEntry ae = Store.Data.Audit[i];
                    if (ae != null && ae.TrustedClock && ae.Action == "license.reset")
                    {
                        lastResetIdx = i;
                        break;
                    }
                }
                for (int i = 0; i < Store.Data.Audit.Count; i++)
                {
                    AuditEntry ae = Store.Data.Audit[i];
                    if (ae == null || !ae.TrustedClock || string.IsNullOrEmpty(ae.Utc)) continue;
                    DateTime d;
                    if (DateTime.TryParseExact(ae.Utc.Trim(),
                        new string[] { "yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", "yyyy-MM-dd" },
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d))
                    {
                        if (maxDataIndex == null || d.Date > maxDataIndex.Value)
                            maxDataIndex = d.Date;
                        if (i >= lastResetIdx && !string.IsNullOrEmpty(ae.StationId) && ae.StationId != currentSid)
                        {
                            if (otherStationMaxIndex == null || d.Date > otherStationMaxIndex.Value)
                                otherStationMaxIndex = d.Date;
                        }
                    }
                }
            }
            if (Store.Data != null && Store.Data.Settings != null && Store.Data.Settings.StationClocks != null)
            {
                foreach (KeyValuePair<string, string> kv in Store.Data.Settings.StationClocks)
                {
                    DateTime sc;
                    if (TryParseIsoDate(kv.Value, out sc))
                    {
                        if (maxDataIndex == null || sc.Date > maxDataIndex.Value)
                            maxDataIndex = sc.Date;
                        if (!string.IsNullOrEmpty(kv.Key) && kv.Key != currentSid)
                        {
                            if (otherStationMaxIndex == null || sc.Date > otherStationMaxIndex.Value)
                                otherStationMaxIndex = sc.Date;
                        }
                    }
                }
            }
        }

        private static void ReadAnchorsConsensus(DateTime clockToday, out DateTime? earliestStart,
            out DateTime? plausibleLocalLastSeen, out DateTime? sharedLastSeen,
            out DateTime? maxDataIndex, out DateTime? otherStationMaxIndex, out bool sharedOutOfBounds,
            out DateTime? rawSharedLastSeen)
        {
            earliestStart = null;
            plausibleLocalLastSeen = null;
            sharedLastSeen = null;
            rawSharedLastSeen = null;
            sharedOutOfBounds = false;
            CollectNonAnchorDataIndex(out maxDataIndex, out otherStationMaxIndex);

            // 0) 1.1.0 : lecture brute de l'ancre partagee d'abord ; sa date sert de temoin
            // de corroboration aux ancres locales (meme marquee |SUSPECT, la date brute reste lue).
            ILicenseAnchor sharedAnchor = null;
            if (Anchors != null)
            {
                foreach (ILicenseAnchor anchor in Anchors)
                {
                    if (anchor is ContainerLicenseAnchor) { sharedAnchor = anchor; break; }
                }
            }
            if (sharedAnchor != null)
            {
                string sraw = "";
                try { sraw = sharedAnchor.Read(); } catch { sraw = ""; }
                string ss, sl;
                bool ssusp;
                SplitAnchorPayload(sraw, out ss, out sl, out ssusp);
                DateTime ds;
                if (TryParseIsoDate(ss, out ds))
                {
                    if (earliestStart == null || ds.Date < earliestStart.Value)
                        earliestStart = ds.Date;
                }
                DateTime dl;
                if (TryParseIsoDate(sl, out dl))
                    rawSharedLastSeen = dl.Date;
            }

            // 1) Ancres locales : toute ancre locale sans marque |SUSPECT est prise en
            // compte pour le recul (M5). Les marques |SUSPECT heritees d'une version
            // anterieure ne bloquent jamais un poste sain.
            // 1.1.0 : une ancre locale situee dans le futur de l'horloge locale n'est
            // plausible que si les donnees partagees la corroborent (poste remis a
            // l'heure apres une avance : l'ancre future est ecartee, sans rallonge).
            if (Anchors != null)
            {
                foreach (ILicenseAnchor anchor in Anchors)
                {
                    if (anchor == null || anchor is ContainerLicenseAnchor) continue;
                    string raw = "";
                    try { raw = anchor.Read(); } catch { raw = ""; }
                    string startStr, lastStr;
                    bool suspect;
                    SplitAnchorPayload(raw, out startStr, out lastStr, out suspect);
                    DateTime dse;
                    if (TryParseIsoDate(startStr, out dse))
                    {
                        if (earliestStart == null || dse.Date < earliestStart.Value)
                            earliestStart = dse.Date;
                    }
                    DateTime dle;
                    if (TryParseIsoDate(lastStr, out dle) && !suspect)
                    {
                        bool futureUncorroborated = dle.Date > clockToday.AddDays(MaxForwardJumpDays)
                            && (rawSharedLastSeen == null || dle.Date > rawSharedLastSeen.Value.AddDays(MaxForwardJumpDays));
                        if (!futureUncorroborated)
                        {
                            if (plausibleLocalLastSeen == null || dle.Date > plausibleLocalLastSeen.Value)
                                plausibleLocalLastSeen = dle.Date;
                        }
                    }
                }
            }

            // 2) Ancre partagee : hors bornes si elle depasse de > MaxForwardJumpDays
            // l'horloge locale ET les donnees fiables ET les ancres locales plausibles.
            // 1.1.0 : sinon, une ancre partagee situee dans le futur de l'horloge locale
            // est ecartee du consensus (alerte seulement) : elle ne doit ni bloquer ce
            // poste, ni rallonger son essai, ni propager une date d'un poste en avance.
            if (rawSharedLastSeen.HasValue)
            {
                DateTime dl = rawSharedLastSeen.Value;
                bool aheadClock = dl > clockToday.AddDays(MaxForwardJumpDays);
                bool aheadData = maxDataIndex == null || dl > maxDataIndex.Value.AddDays(MaxForwardJumpDays);
                bool aheadLocal = plausibleLocalLastSeen == null || dl > plausibleLocalLastSeen.Value.AddDays(MaxForwardJumpDays);
                if (aheadClock && aheadData && aheadLocal)
                {
                    sharedOutOfBounds = true;
                }
                else if (!aheadClock)
                {
                    sharedLastSeen = dl;
                }
            }
        }

        private static void WriteLocalAnchors(DateTime? start, DateTime lastSeen, bool suspect)
        {
            if (Anchors == null) return;
            string s = start.HasValue ? start.Value.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
            string l = lastSeen.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string payload = "TRIAL|" + s + "|" + l + (suspect ? "|SUSPECT" : "");
            foreach (ILicenseAnchor anchor in Anchors)
            {
                if (anchor == null || anchor is ContainerLicenseAnchor) continue;
                try { anchor.Write(payload); } catch { }
            }
        }

        private static void WriteAnchors(DateTime? start, DateTime lastSeen, DateTime? otherStationIndex, bool allowShared)
        {
            if (Anchors == null) return;
            string s = start.HasValue ? start.Value.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
            string l = lastSeen.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            bool exceedSharedLimit = otherStationIndex.HasValue && lastSeen.Date > otherStationIndex.Value.AddDays(MaxForwardJumpDays + 1);
            bool canWriteShared = allowShared && !exceedSharedLimit && !ClockAhead && !Store.WritesBlocked && !Store.IsReadOnlyProbe && !NasLock.HasActiveOtherWriter();
            string localPayload = "TRIAL|" + s + "|" + l;
            foreach (ILicenseAnchor anchor in Anchors)
            {
                if (anchor == null) continue;
                if (anchor is ContainerLicenseAnchor)
                {
                    if (!canWriteShared) continue;
                }
                try { anchor.Write(localPayload); } catch { }
            }
        }

        private static LicenseInfo ReadVerifiedLicense(string publicKeyXml, out DateTime expiry)
        {
            expiry = DateTime.MinValue;
            string content = null;
            try { if (File.Exists(LicensePath)) content = File.ReadAllText(LicensePath, Encoding.UTF8); } catch { }
            if (content == null) return null;
            LicenseInfo info = LicenseCrypto.ParseAndVerify(content, publicKeyXml);
            if (info == null || !TryParseIsoDate(info.Expiry, out expiry)) return null;
            return info;
        }

        // Met a jour LastSeen (appele par le minuteur 30s de MainForm, M5).
        public static void TouchLastSeen()
        {
            try
            {
                if (ClockAhead) return;
                DateTime clockToday = Clock.Now().Date;
                DateTime? earliestStart, localSeen, sharedSeen, maxDataIndex, otherStationMaxIndex, rawSharedSeen;
                bool sharedOut;
                ReadAnchorsConsensus(clockToday, out earliestStart, out localSeen, out sharedSeen, out maxDataIndex, out otherStationMaxIndex, out sharedOut, out rawSharedSeen);
                DateTime dummyExpiry;
                bool hasValidLicense = ReadVerifiedLicense(null, out dummyExpiry) != null;
                // 1.1.0 (§3.1) : avance qualifiee uniquement pour un poste sans historique
                // local plausible, et au-dela de la tolerance inter-postes.
                bool interStationAhead = !hasValidLicense
                    && otherStationMaxIndex.HasValue
                    && !localSeen.HasValue
                    && clockToday > otherStationMaxIndex.Value.AddDays(InterStationAheadDays);
                if (interStationAhead)
                {
                    WriteLocalAnchors(earliestStart, clockToday, true);
                    return;
                }
                DateTime effective = clockToday;
                if (localSeen.HasValue && localSeen.Value > effective) effective = localSeen.Value;
                if (sharedSeen.HasValue && sharedSeen.Value > effective) effective = sharedSeen.Value;
                WriteAnchors(earliestStart, effective, hasValidLicense ? null : otherStationMaxIndex, !sharedOut);
            }
            catch { }
        }

        // A appeler après le chargement du coffre/des données.
        // publicKeyXml : uniquement pour les tests automatises (cle de test).
        public static void Evaluate(string publicKeyXml = null)
        {
            ReadOnly = false;
            ClockInconsistent = false;
            ClockAhead = false;
            ClockAheadMessage = "";
            ClockAheadDateStr = "";
            ClockBehind = false;
            ClockBehindMessage = "";
            SharedClockWarning = "";
            Current = null;

            DateTime clockToday = Clock.Now().Date;
            DateTime? earliestStart, plausibleLocalSeen, sharedSeen, maxDataIndex, otherStationMaxIndex, rawSharedSeen;
            bool sharedOutOfBounds;
            ReadAnchorsConsensus(clockToday, out earliestStart, out plausibleLocalSeen, out sharedSeen, out maxDataIndex, out otherStationMaxIndex, out sharedOutOfBounds, out rawSharedSeen);

            if (sharedOutOfBounds)
            {
                SharedClockWarning = "Une date incohérente a été détectée dans les données partagées (horloge d'un poste probablement avancée).";
                Store.Alert(SharedClockWarning);
            }
            else
            {
                Store.RemoveAlertsContaining("données partagées");
            }

            // Indice de reference fiable (donnees fiables + valeur partagee plausible + ancres locales plausibles)
            DateTime? refIndex = maxDataIndex;
            if (sharedSeen.HasValue && (refIndex == null || sharedSeen.Value > refIndex.Value))
                refIndex = sharedSeen.Value;
            if (plausibleLocalSeen.HasValue && (refIndex == null || plausibleLocalSeen.Value > refIndex.Value))
                refIndex = plausibleLocalSeen.Value;

            // Avertissement non bloquant si l'horloge locale semble en retard sur la reference fiable (ou date version)
            DateTime? behindRef = refIndex;
            DateTime relFloor;
            if (TryParseIsoDate(AppInfo.ReleaseDate, out relFloor))
            {
                if (behindRef == null || relFloor.Date > behindRef.Value) behindRef = relFloor.Date;
            }
            if (behindRef.HasValue && clockToday < behindRef.Value.AddDays(-MaxForwardJumpDays))
            {
                ClockBehind = true;
                ClockBehindMessage = "L'horloge de ce poste semble en retard (" +
                    clockToday.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) +
                    "). Vérifiez la date et l'heure de Windows.";
                Store.Alert(ClockBehindMessage);
            }
            else
            {
                Store.RemoveAlertsContaining("semble en retard");
            }

            // Point 4 : consensus = max(horloge locale, ancres locales plausibles, ancre partagee plausible)
            DateTime today = clockToday;
            if (plausibleLocalSeen.HasValue && plausibleLocalSeen.Value > today)
                today = plausibleLocalSeen.Value;
            if (sharedSeen.HasValue && sharedSeen.Value > today)
                today = sharedSeen.Value;

            // M5 : si un debut d'essai lu est dans le futur de plus d'un jour => lecture seule
            if (earliestStart.HasValue && earliestStart.Value.Date > today.AddDays(1))
            {
                Mode = "readonly";
                DaysLeft = 0;
                ReadOnly = true;
                ClockInconsistent = true;
                // 1.1.0 (§3.1 cas 5) : alerte claire pour le poste sain qui ouvre une base
                // initialisee par un poste en avance : verifier les dates Windows des postes
                // ou utiliser la phrase de recuperation (nettoyage immediat, meme session).
                string m5Date = earliestStart.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                string m5Msg = "La date de début d'essai enregistrée (" + m5Date +
                    ") est située dans le futur. Vérifiez la date et l'heure de Windows de chaque poste, ou utilisez la phrase de récupération (Paramètres, gérant).";
                Store.Alert(m5Msg);
                return;
            }
            Store.RemoveAlertsContaining("située dans le futur");

            // 1) Licence payee valide : prioritaire, jamais bloquee par ClockAhead (§3.1)
            DateTime expiry;
            LicenseInfo info = ReadVerifiedLicense(publicKeyXml, out expiry);
            if (info != null)
            {
                Store.RemoveAlertsContaining("semble en avance");
                WriteAnchors(earliestStart, today, null, !sharedOutOfBounds);
                if (expiry.Date >= today)
                {
                    Current = info;
                    Mode = "licensed";
                    DaysLeft = (int)(expiry.Date - today).TotalDays;
                    return;
                }
                int since = (int)(today - expiry.Date).TotalDays;
                if (since <= GraceDays)
                {
                    Current = info;
                    Mode = "grace";
                    DaysLeft = Math.Max(0, GraceDays - since);
                    return;
                }
                // licence authentique mais perimee depuis longtemps :
                // lecture seule definitive, jamais de nouvel essai.
                Mode = "readonly";
                DaysLeft = 0;
                ReadOnly = true;
                return;
            }

            // 2) Non licencie / essai : ClockAhead uniquement si preuve d'un decalage
            // inter-postes reel (§3.1, 1.1.0) : ce poste n'a AUCUN historique local
            // plausible (jamais passe ou ancres marquees suspectes) ET son horloge
            // depasse de plus d'InterStationAheadDays la derniere ecriture fiable
            // d'un autre poste. Un poste avec historique local n'est jamais bloque
            // par une date passee : une date passee ne prouve aucune avance.
            bool interStationAhead = otherStationMaxIndex.HasValue
                && !plausibleLocalSeen.HasValue
                && clockToday > otherStationMaxIndex.Value.AddDays(InterStationAheadDays);
            if (interStationAhead)
            {
                Mode = "readonly";
                DaysLeft = 0;
                ReadOnly = true;
                ClockInconsistent = true;
                ClockAhead = true;
                ClockAheadDateStr = clockToday.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                ClockAheadMessage = "L'horloge de ce poste semble en avance (" + ClockAheadDateStr +
                    "). Corrigez la date et l'heure de Windows puis relancez Établi.";
                Store.Alert(ClockAheadMessage);
                // Ecrit localement comme suspect ; n'ecrit jamais dans le conteneur partage
                WriteLocalAnchors(earliestStart, clockToday, true);
                return;
            }
            Store.RemoveAlertsContaining("semble en avance");

            // 3) Pas de licence valide : essai 14j puis courtoisie 15j puis lecture seule (M4, M5)
            DateTime start = earliestStart.HasValue ? earliestStart.Value.Date : today;
            WriteAnchors(start, today, otherStationMaxIndex, !sharedOutOfBounds);

            int used = (int)(today - start).TotalDays;
            if (used < 0) used = 0;
            if (used < TrialDays)
            {
                Mode = "trial";
                DaysLeft = TrialDays - used;
            }
            else
            {
                int sinceTrialEnd = used - TrialDays;
                if (sinceTrialEnd <= GraceDays)
                {
                    Mode = "grace";
                    DaysLeft = Math.Max(0, GraceDays - sinceTrialEnd);
                }
                else
                {
                    Mode = "readonly";
                    DaysLeft = 0;
                    ReadOnly = true;
                }
            }
        }

        // Point 6 (N1) : Sortie de secours, disponible pour le gerant (y compris depuis ClockAhead).
        // Acquiet le verrou d'ecriture si libre, conserve la date de debut la plus ancienne (M5),
        // nettoie les marques ClockAhead / StationClocks divergentes, audite l'operation et
        // restaure l'ecriture dans la meme session sans redemarrage (§3.2).
        public static void ResetTrialTracking(string recoveryPassphrase)
        {
            if (Store.CurrentUser == null || Store.CurrentUser.Role != "gerant")
                throw new Exception("Seul le gérant peut réinitialiser le suivi de dates.");
            if (Store.UnreadableContainer)
                throw new Exception("Action impossible : le conteneur de données est illisible.");
            if (!NasLock.IsWriter && NasLock.HasActiveOtherWriter())
                throw new Exception("Action impossible sans le verrou d'écriture sur le dossier partagé.");
            if (!NasLock.IsWriter && Store.WritesBlocked && !ClockAhead)
                throw new Exception("Action impossible sans le verrou d'écriture sur le dossier partagé.");
            if (string.IsNullOrEmpty(Store.DataDir) || !Vault.VerifyPassphrase(Store.DataDir, recoveryPassphrase))
                throw new Exception("Phrase de récupération incorrecte.");

            DateTime clockToday = Clock.Now().Date;
            DateTime? earliestStart = null;
            if (Store.Data != null && Store.Data.Settings != null)
            {
                DateTime ds;
                if (TryParseIsoDate(Store.Data.Settings.TrialStartedAt, out ds))
                    earliestStart = ds.Date;
            }
            if (Anchors != null)
            {
                foreach (ILicenseAnchor a in Anchors)
                {
                    if (a == null) continue;
                    string s, l;
                    bool susp;
                    try { SplitAnchorPayload(a.Read(), out s, out l, out susp); }
                    catch { continue; }
                    DateTime ds;
                    if (TryParseIsoDate(s, out ds))
                    {
                        if (earliestStart == null || ds.Date < earliestStart.Value) earliestStart = ds.Date;
                    }
                }
            }
            // 1.1.0 (§3.1 cas 5) : une date de debut d'essai situee dans le futur (base
            // initialisee par un poste en avance) est NETTOYEE au lieu d'etre refusee :
            // on conserve le debut le plus ancien seulement s'il reste plausible pour
            // l'horloge actuelle, sinon la date du jour (aucune rallonge legitime).
            DateTime keptStart = earliestStart.HasValue ? earliestStart.Value : clockToday;
            if (keptStart > clockToday.AddDays(MaxForwardJumpDays))
                keptStart = clockToday;

            if (!NasLock.IsWriter)
            {
                bool prevAhead = ClockAhead;
                bool prevInconsistent = ClockInconsistent;
                string prevMsg = ClockAheadMessage;
                string prevDate = ClockAheadDateStr;
                ClockAhead = false;
                ClockInconsistent = false;
                string lockReason;
                if (!NasLock.Acquire(out lockReason))
                {
                    ClockAhead = prevAhead;
                    ClockInconsistent = prevInconsistent;
                    ClockAheadMessage = prevMsg;
                    ClockAheadDateStr = prevDate;
                    throw new Exception("Action impossible sans le verrou d'écriture sur le dossier partagé (" + lockReason + ").");
                }
            }

            ClockAhead = false;
            ClockInconsistent = false;
            ClockAheadMessage = "";
            ClockAheadDateStr = "";
            ReadOnly = false;
            Store.WritesBlocked = false;
            Store.WritesBlockedReason = "";

            string sIso = keptStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string todayIso = clockToday.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string payload = "TRIAL|" + sIso + "|" + todayIso;

            if (Store.Data != null && Store.Data.Settings != null)
            {
                Store.Data.Settings.TrialStartedAt = sIso;
                Store.Data.Settings.TrialLastSeenUtc = todayIso;
                Dictionary<string, string> cleaned = new Dictionary<string, string>();
                if (Store.Data.Settings.StationClocks != null)
                {
                    foreach (KeyValuePair<string, string> kv in Store.Data.Settings.StationClocks)
                    {
                        DateTime sc;
                        if (TryParseIsoDate(kv.Value, out sc) &&
                            Math.Abs((sc.Date - clockToday).TotalDays) <= MaxForwardJumpDays)
                            cleaned[kv.Key] = kv.Value;
                    }
                }
                cleaned[CurrentStationId()] = todayIso;
                Store.Data.Settings.StationClocks = cleaned;
            }
            Store.Audit("license.reset", "settings", "trial",
                "Réinitialisation du suivi de dates par " + Store.CurrentUser.DisplayName + " (horloge " + todayIso + ", début retenu " + sIso + ").");
            using (Store.SystemWrite("license.reset"))
            {
                Store.Save();
            }
            if (Anchors != null)
            {
                foreach (ILicenseAnchor a in Anchors)
                {
                    if (a == null || a is ContainerLicenseAnchor) continue;
                    try { a.Write(payload); } catch { }
                }
            }
            Store.RemoveAlertsContaining("semble en avance");
            Store.RemoveAlertsContaining("données partagées");
            Store.RemoveAlertsContaining("verrou");
            Evaluate();
        }

        // Installe un fichier de licence (contenu colle ou fichier).
        public static string Install(string content)
        {
            LicenseInfo info = LicenseCrypto.ParseAndVerify(content);
            if (info == null)
                throw new Exception("Fichier de licence invalide ou falsifié. Vérifiez que vous avez copié le fichier intégralement.");
            DateTime expiry;
            if (!TryParseIsoDate(info.Expiry, out expiry))
                throw new Exception("Date d'expiration illisible dans la licence.");
            File.WriteAllText(LicensePath, content.Trim(), Encoding.UTF8);
            Evaluate();
            return info.Cabinet;
        }
    }

    // Vérification RSA-SHA256 des licences. La clé publique de vérification est intégrée au logiciel ;
    // les fichiers de licence sont émis et signés par l'éditeur (hors de l'application et hors de ce dépôt).
    public static class LicenseCrypto
    {
        // Cle publique de verification des licences, fournie au build par
        // l'editeur (ET_LICENSE_PUBKEY_FILE -> src/Generated/PublisherKey.g.cs,
        // ignore par git). VIDE dans le depot public : tant qu'elle est vide,
        // aucune licence n'est acceptee (message dedie) et l'essai de 14 jours
        // fonctionne normalement.
        public static readonly string PublicKeyXml = PublisherKey.LicensePublicKeyXml;

        public const string NoKeyMessage = "Clé de vérification non configurée dans cette version.";

        public const string Header = "ETABLI-LICENSE-1";

        // Renvoie le motif du dernier echec (pour l'ecran Licence).
        public static string LastError = "";

        public static LicenseInfo ParseAndVerify(string content)
        {
            LastError = "";
            if (string.IsNullOrEmpty(PublicKeyXml))
            {
                LastError = NoKeyMessage;
                return null;
            }
            return ParseAndVerify(content, PublicKeyXml);
        }

        public static LicenseInfo ParseAndVerify(string content, string publicKeyXml)
        {
            LastError = "";
            if (string.IsNullOrEmpty(content)) return null;
            if (string.IsNullOrEmpty(publicKeyXml))
            {
                LastError = NoKeyMessage;
                return null;
            }
            string[] lines = content.Trim().Replace("\r\n", "\n").Split('\n');
            if (lines.Length < 3) { LastError = "Fichier de licence incomplet."; return null; }
            if (lines[0].Trim() != Header) { LastError = "En-tête de licence inconnu."; return null; }
            byte[] payload;
            byte[] signature;
            try
            {
                payload = Convert.FromBase64String(lines[1].Trim());
                signature = Convert.FromBase64String(lines[2].Trim());
            }
            catch { LastError = "Contenu de licence illisible."; return null; }
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                try { rsa.FromXmlString(publicKeyXml); }
                catch { LastError = "Clé de vérification invalide."; return null; }
                if (!rsa.VerifyData(payload, new SHA256CryptoServiceProvider(), signature))
                {
                    LastError = "Signature de licence invalide ou falsifiée.";
                    return null;
                }
            }
            try
            {
                JavaScriptSerializer json = new JavaScriptSerializer();
                LicenseInfo info = json.Deserialize<LicenseInfo>(Encoding.UTF8.GetString(payload));
                if (info == null || string.IsNullOrEmpty(info.Expiry))
                {
                    LastError = "Licence incomplète (date d'expiration manquante).";
                    return null;
                }
                return info;
            }
            catch { LastError = "Contenu de licence illisible."; return null; }
        }
    }

    // Vérification de mise a jour facultative (manifeste JSON en HTTPS).
    public static class UpdateCheck
    {
        public class Manifest
        {
            public string latest = "";
            public string url = "";
            public string notes = "";
        }

        public static Manifest Fetch(string manifestUrl)
        {
            if (string.IsNullOrEmpty(manifestUrl)) return null;
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(manifestUrl);
                req.Method = "GET";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.UserAgent = "Etabli/" + AppVersion.Current;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string body = sr.ReadToEnd();
                    JavaScriptSerializer json = new JavaScriptSerializer();
                    return json.Deserialize<Manifest>(body);
                }
            }
            catch { return null; }
        }

        public static bool IsNewer(string remote, string local)
        {
            Version r, l;
            if (!Version.TryParse(remote, out r) || !Version.TryParse(local, out l)) return false;
            return r > l;
        }
    }

    public static class AppVersion
    {
        public const string Current = AppInfo.Version;
    }
}
