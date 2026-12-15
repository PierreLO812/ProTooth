// Licence hors-ligne : fichier signe RSA (SHA-256), essai de 14 jours,
// delai de courtoisie de 15 jours après expiration, puis mode lecture
// seule -- jamais de verrouillage des données, l'export reste possible.
using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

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

    public static class LicenseState
    {
        public const int TrialDays = 14;
        public const int GraceDays = 15;

        // Mode : licensed | trial | grace | readonly
        public static string Mode = "trial";
        public static int DaysLeft = TrialDays;
        public static bool ReadOnly = false;
        public static LicenseInfo Current = null;

        public const string LicenseFileName = AppInfo.LicenseFile;

        public static string LicensePath { get { return Path.Combine(Store.DataDir, LicenseFileName); } }

        public static string StatusText()
        {
            switch (Mode)
            {
                case "licensed": return "Licence valide (" + Current.Cabinet + ", plan " + Current.Plan + ", expire le " + Current.Expiry + ")";
                case "trial": return "Période d'essai - " + DaysLeft + " jour(s) restant(s)";
                case "grace": return "Licence expiree - delai de courtoisie " + DaysLeft + " jour(s) restant(s)";
                default: return "Licence expiree - mode lecture seule (données et export accessibles)";
            }
        }

        // A appeler après le chargement du coffre/des données.
        // publicKeyXml : uniquement pour les tests automatises (cle de test).
        public static void Evaluate(string publicKeyXml = null)
        {
            ReadOnly = false;
            Current = null;
            string content = null;
            try { if (File.Exists(LicensePath)) content = File.ReadAllText(LicensePath, Encoding.UTF8); } catch { }
            if (content != null)
            {
                LicenseInfo info = LicenseCrypto.ParseAndVerify(content, publicKeyXml);
                if (info != null)
                {
                    DateTime expiry;
                    bool okDate = DateTime.TryParse(info.Expiry, out expiry);
                    if (okDate && expiry.Date >= DateTime.Now.Date)
                    {
                        Current = info;
                        Mode = "licensed";
                        DaysLeft = (int)(expiry.Date - DateTime.Now.Date).TotalDays;
                        return;
                    }
                    if (okDate)
                    {
                        int since = (int)(DateTime.Now.Date - expiry.Date).TotalDays;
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
            // pas de licence valide : essai
            DateTime? start = TrialStartDate();
            if (start == null)
            {
                // première utilisation : démarre l'essai et le grave
                // (conteneur chiffre + copie locale protégée DPAPI)
                DateTime s = DateTime.Now.Date;
                Store.Data.Settings.TrialStartedAt = s.ToString("yyyy-MM-dd");
                try { Store.Save(); } catch { }
                WriteTrialStamp(s);
                start = s;
            }
            int used = (int)(DateTime.Now.Date - start.Value.Date).TotalDays;
            if (used < TrialDays)
            {
                Mode = "trial";
                DaysLeft = TrialDays - used;
            }
            else
            {
                Mode = "readonly";
                DaysLeft = 0;
                ReadOnly = true;
            }
        }

        // Date de debut d'essai : la plus recente entre conteneur et copie
        // locale (anti-retour-arriere best-effort).
        private static DateTime? TrialStartDate()
        {
            DateTime? a = null, b = null;
            DateTime d;
            if (DateTime.TryParse(Store.Data.Settings.TrialStartedAt, out d)) a = d;
            string stamp = Path.Combine(Boot.RootDir, "trial.stamp");
            try
            {
                if (File.Exists(stamp))
                {
                    byte[] blob = File.ReadAllBytes(stamp);
                    byte[] plain = ProtectedData.Unprotect(blob, Encoding.UTF8.GetBytes("Etabli-Trial"), DataProtectionScope.CurrentUser);
                    string s = Encoding.UTF8.GetString(plain);
                    if (s.StartsWith("TRIAL|") && DateTime.TryParse(s.Substring(6), out d)) b = d;
                }
            }
            catch { }
            if (a == null) return b;
            if (b == null) return a;
            return a.Value > b.Value ? a : b;
        }

        private static void WriteTrialStamp(DateTime start)
        {
            try
            {
                byte[] plain = Encoding.UTF8.GetBytes("TRIAL|" + start.ToString("yyyy-MM-dd"));
                byte[] blob = ProtectedData.Protect(plain, Encoding.UTF8.GetBytes("Etabli-Trial"), DataProtectionScope.CurrentUser);
                File.WriteAllBytes(Path.Combine(Boot.RootDir, "trial.stamp"), blob);
            }
            catch { }
        }

        // Installe un fichier de licence (contenu colle ou fichier).
        public static string Install(string content)
        {
            LicenseInfo info = LicenseCrypto.ParseAndVerify(content);
            if (info == null)
                throw new Exception("Fichier de licence invalide ou falsifie. Verifiez que vous avez copie le fichier integralement.");
            DateTime expiry;
            if (!DateTime.TryParse(info.Expiry, out expiry))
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
