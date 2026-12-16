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
            if (Store.Data == null || Store.Data.Settings == null) return;
            string s, l;
            LicenseState.SplitAnchorPayload(payload, out s, out l);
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
            if (changed && Vault.Unlocked && !Store.WritesBlocked && !Store.UnreadableContainer)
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

        // Mode : licensed | trial | grace | readonly
        public static string Mode = "trial";
        public static int DaysLeft = TrialDays;
        public static bool ReadOnly = false;
        public static bool ClockInconsistent = false;
        public static LicenseInfo Current = null;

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
            if (ClockInconsistent)
                return "Horloge système incohérente - mode lecture seule (données et export accessibles)";
            switch (Mode)
            {
                case "licensed": return "Licence valide (" + Current.Cabinet + ", plan " + Current.Plan + ", expire le " + Current.Expiry + ")";
                case "trial": return "Période d'essai - " + JoursRestants(DaysLeft);
                case "grace":
                    if (Current != null)
                        return "Licence expirée - délai de courtoisie " + JoursRestants(DaysLeft);
                    return "Essai terminé - délai de courtoisie " + JoursRestants(DaysLeft);
                default: return "Licence expirée - mode lecture seule (données et export accessibles)";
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
            startStr = "";
            lastSeenStr = "";
            if (string.IsNullOrEmpty(payload)) return;
            if (!payload.StartsWith("TRIAL|", StringComparison.Ordinal)) return;
            string[] parts = payload.Split('|');
            if (parts.Length >= 2) startStr = parts[1].Trim();
            if (parts.Length >= 3) lastSeenStr = parts[2].Trim();
        }

        private static void ReadAnchors(out DateTime? earliestStart, out DateTime? maxLastSeen)
        {
            earliestStart = null;
            maxLastSeen = null;
            if (Anchors == null) return;
            foreach (ILicenseAnchor anchor in Anchors)
            {
                if (anchor == null) continue;
                string raw = "";
                try { raw = anchor.Read(); } catch { raw = ""; }
                string startStr, lastStr;
                SplitAnchorPayload(raw, out startStr, out lastStr);
                DateTime ds;
                if (TryParseIsoDate(startStr, out ds))
                {
                    if (earliestStart == null || ds.Date < earliestStart.Value.Date)
                        earliestStart = ds.Date;
                }
                DateTime dl;
                if (TryParseIsoDate(lastStr, out dl))
                {
                    if (maxLastSeen == null || dl.Date > maxLastSeen.Value.Date)
                        maxLastSeen = dl.Date;
                }
            }
        }

        private static void WriteAnchors(DateTime? start, DateTime lastSeen)
        {
            if (Anchors == null) return;
            string s = start.HasValue ? start.Value.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
            string l = lastSeen.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string payload = "TRIAL|" + s + "|" + l;
            foreach (ILicenseAnchor anchor in Anchors)
            {
                if (anchor == null) continue;
                try { anchor.Write(payload); } catch { }
            }
        }

        // Met a jour LastSeen (appele par le minuteur 30s de MainForm, M5).
        public static void TouchLastSeen()
        {
            try
            {
                DateTime? start, lastSeen;
                ReadAnchors(out start, out lastSeen);
                DateTime clockToday = Clock.Now().Date;
                DateTime effective = (lastSeen.HasValue && lastSeen.Value.Date > clockToday) ? lastSeen.Value.Date : clockToday;
                if (!lastSeen.HasValue || effective > lastSeen.Value.Date)
                {
                    WriteAnchors(start, effective);
                }
            }
            catch { }
        }

        // A appeler après le chargement du coffre/des données.
        // publicKeyXml : uniquement pour les tests automatises (cle de test).
        public static void Evaluate(string publicKeyXml = null)
        {
            ReadOnly = false;
            ClockInconsistent = false;
            Current = null;

            DateTime? earliestStart, maxLastSeen;
            ReadAnchors(out earliestStart, out maxLastSeen);
            DateTime clockToday = Clock.Now().Date;

            // M5 : Aujourdhui = max(Clock.Now.Date, LastSeen.Date) => reculer l'horloge est sans effet
            DateTime today = (maxLastSeen.HasValue && maxLastSeen.Value.Date > clockToday) ? maxLastSeen.Value.Date : clockToday;

            // M5 : si un debut d'essai lu est dans le futur de plus d'un jour => lecture seule
            if (earliestStart.HasValue && earliestStart.Value.Date > today.AddDays(1))
            {
                Mode = "readonly";
                DaysLeft = 0;
                ReadOnly = true;
                ClockInconsistent = true;
                return;
            }

            string content = null;
            try { if (File.Exists(LicensePath)) content = File.ReadAllText(LicensePath, Encoding.UTF8); } catch { }
            if (content != null)
            {
                LicenseInfo info = LicenseCrypto.ParseAndVerify(content, publicKeyXml);
                if (info != null)
                {
                    DateTime expiry;
                    bool okDate = TryParseIsoDate(info.Expiry, out expiry);
                    if (okDate)
                    {
                        WriteAnchors(earliestStart, today);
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
                }
            }

            // pas de licence valide : essai 14j puis courtoisie 15j puis lecture seule (M4, M5)
            DateTime start = earliestStart.HasValue ? earliestStart.Value.Date : today;
            WriteAnchors(start, today);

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

    // Vérification RSA-SHA256 des licences. La cle publique est integree au
    // logiciel ; la cle privee de signature n'existe que chez l'editeur,
    // hors de l'application et hors de ce depot.
    public static class LicenseCrypto
    {
        // Cle publique de verification des licences. VIDE dans la version
        // livree : l'editeur la renseigne avant mise en vente. Tant qu'elle
        // est vide, aucune licence n'est acceptee et le message ci-dessous
        // s'affiche ; l'essai de 14 jours fonctionne normalement.
        public const string PublicKeyXml = "";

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
