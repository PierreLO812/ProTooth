// Établi — AGPL-3.0
// Echange signe avec les cabinets (M14) : format .dentpack (spec §5).
// Identite RSA-2048 par installation, paquets signes RSA PKCS#1 v1.5 /
// SHA-256, variante scellee (RSA-OAEP SHA-1, seul mode OAEP garanti par
// .NET Framework 4 ; AES-256-CBC + HMAC encrypt-then-MAC). Aucun compte,
// aucun serveur : e-mail, cle USB ou dossier partage.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Etabli
{
    public static partial class Store
    {
        // ---------------- identite d'echange ----------------

        public const string DentkeyFormat = "dentkey";
        public const string DentpackFormat = "dentpack";
        public const string DentpackSealedFormat = "dentpack-sealed";
        public const int DentpackVersion = 1;

        // Empreinte SHA-256 du couple (module || exposant) big-endian,
        // sans zeros de tete, hex minuscule (64 car.).
        public static string KeyFingerprint(string publicKeyXml)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(publicKeyXml);
                RSAParameters rp = rsa.ExportParameters(false);
                return Sha256Hex(TrimLeadingZeros(rp.Modulus).Concat(TrimLeadingZeros(rp.Exponent)).ToArray());
            }
        }

        private static byte[] TrimLeadingZeros(byte[] b)
        {
            int i = 0;
            while (i < b.Length && b[i] == 0) i++;
            byte[] r = new byte[b.Length - i];
            Buffer.BlockCopy(b, i, r, 0, r.Length);
            return r;
        }

        // Affichage par groupes de 4, comparable a voix haute au telephone.
        public static string FormatFingerprint(string fp)
        {
            if (fp == null) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < fp.Length; i++)
            {
                if (i > 0 && i % 4 == 0) sb.Append(' ');
                sb.Append(fp[i]);
            }
            return sb.ToString();
        }

        // Genere l'identite d'echange au premier lancement. La cle privee
        // est chiffree avec la cle maitresse dans le conteneur.
        public static ExchangeIdentity EnsureIdentity(string name, string siret)
        {
            if (Data.Identity != null && !string.IsNullOrEmpty(Data.Identity.PublicKeyXml)) return Data.Identity;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                ExchangeIdentity id = new ExchangeIdentity();
                id.Name = name;
                id.Role = "labo";
                id.Siret = siret ?? "";
                id.PublicKeyXml = rsa.ToXmlString(false);
                id.PrivateKeyCipher = Vault.EncryptString(rsa.ToXmlString(true));
                id.Fingerprint = KeyFingerprint(id.PublicKeyXml);
                id.CreatedAt = NowISO();
                Data.Identity = id;
                Audit("exchange.identity", "labo", "", "Identité d'échange générée (empreinte " +
                    FormatFingerprint(id.Fingerprint) + ").");
                Save();
                return id;
            }
        }

        public static string IdentityPrivateKey()
        {
            if (Data.Identity == null || string.IsNullOrEmpty(Data.Identity.PrivateKeyCipher)) return null;
            return Vault.DecryptString(Data.Identity.PrivateKeyCipher);
        }

        // Regeneration avec avertissement (gerant) : invalide la confiance.
        public static ExchangeIdentity RegenerateIdentity(string name, string siret)
        {
            EnsureCan("settings.write");
            ExchangeIdentity old = Data.Identity;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                ExchangeIdentity id = new ExchangeIdentity();
                id.Name = name;
                id.Role = "labo";
                id.Siret = siret ?? "";
                id.PublicKeyXml = rsa.ToXmlString(false);
                id.PrivateKeyCipher = Vault.EncryptString(rsa.ToXmlString(true));
                id.Fingerprint = KeyFingerprint(id.PublicKeyXml);
                id.CreatedAt = NowISO();
                Data.Identity = id;
                Audit("exchange.identity.regen", "labo", "",
                    "Identité d'échange RÉGÉNÉRÉE. Ancienne empreinte : " +
                    (old != null ? FormatFingerprint(old.Fingerprint) : "aucune") +
                    ". Les cabinets doivent vérifier la nouvelle empreinte.");
                Save();
                return id;
            }
        }

        // Export .dentkey (JSON, cle publique seule).
        public static string ExportDentkey()
        {
            ExchangeIdentity id = Data.Identity;
            if (id == null) throw new Exception("Identité d'échange non générée.");
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"format\":\"").Append(DentkeyFormat).Append("\",\"version\":1,");
            sb.Append("\"name\":").Append(JsonStr(id.Name));
            sb.Append(",\"role\":\"labo\"");
            sb.Append(",\"siret\":").Append(JsonStr(id.Siret));
            sb.Append(",\"publicKeyXml\":").Append(JsonStr(id.PublicKeyXml));
            sb.Append(",\"fingerprint\":").Append(JsonStr(id.Fingerprint));
            sb.Append("}");
            return sb.ToString();
        }

        // ---------------- manifeste et signature ----------------

        public class DentManifest
        {
            public string format = DentpackFormat;
            public int formatVersion = DentpackVersion;
            public string packageId = "";
            public string kind = "";
            public string createdUtc = "";
            public string expiresUtc = null;
            public DentParty sender = new DentParty();
            public DentParty recipient = new DentParty();
            public DentRef ref_ = new DentRef();
            public Dictionary<string, object> data = new Dictionary<string, object>();
            public List<DentFile> files = new List<DentFile>();
        }

        public class DentParty
        {
            public string name = "";
            public string role = "";
            public string siret = "";
            public string fingerprint = "";
        }

        public class DentRef
        {
            public string workNumber = "";
            public string externalRef = "";
        }

        public class DentFile
        {
            public string path = "";
            public string name = "";
            public string type = "";
            public long size = 0;
            public string sha256 = "";
        }

        private static string JsonStr(string s)
        {
            JavaScriptSerializer j = new JavaScriptSerializer();
            return j.Serialize(s ?? "");
        }

        // Signe les octets du manifeste (RSA PKCS#1 v1.5 / SHA-256).
        public static byte[] SignManifest(string manifestJson)
        {
            string priv = IdentityPrivateKey();
            if (priv == null) throw new Exception("Identité d'échange non générée.");
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(priv);
                return rsa.SignData(Encoding.UTF8.GetBytes(manifestJson), new SHA256CryptoServiceProvider());
            }
        }

        public static bool VerifyManifest(byte[] manifestBytes, byte[] signature, string publicKeyXml)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                try { rsa.FromXmlString(publicKeyXml); }
                catch { return false; }
                return rsa.VerifyData(manifestBytes, new SHA256CryptoServiceProvider(), signature);
            }
        }

        // Construit un paquet signe (ZIP stored) en memoire.
        public static byte[] BuildDentpack(DentManifest m, Dictionary<string, byte[]> payload)
        {
            if (Data.Identity == null) throw new Exception("Identité d'échange non générée.");
            m.format = DentpackFormat;
            m.formatVersion = DentpackVersion;
            if (string.IsNullOrEmpty(m.packageId)) m.packageId = Guid.NewGuid().ToString("D");
            m.createdUtc = NowISO();
            m.sender.name = Data.Identity.Name;
            m.sender.role = "labo";
            m.sender.siret = Data.Identity.Siret;
            m.sender.fingerprint = Data.Identity.Fingerprint;
            foreach (KeyValuePair<string, byte[]> kv in payload)
            {
                DentFile df = new DentFile();
                df.path = kv.Key;
                df.name = Path.GetFileName(kv.Key);
                df.type = GuessFileType(kv.Key);
                df.size = kv.Value.Length;
                df.sha256 = Sha256Hex(kv.Value);
                m.files.Add(df);
            }
            string manifestJson = SerializeManifest(m);
            byte[] manifestBytes = Encoding.UTF8.GetBytes(manifestJson);   // octets exacts signes
            byte[] sig = SignManifest(manifestJson);
            using (MemoryStream ms = new MemoryStream())
            {
                WriteZipTo(ms, manifestBytes, sig, Data.Identity.PublicKeyXml, payload);
                return ms.ToArray();
            }
        }

        private static void WriteZipTo(Stream s, byte[] manifest, byte[] signature,
            string senderKeyXml, Dictionary<string, byte[]> payload)
        {
            List<string> names = new List<string>();
            List<byte[]> blobs = new List<byte[]>();
            names.Add("manifest.json"); blobs.Add(manifest);
            names.Add("signature.sig"); blobs.Add(signature);
            names.Add("sender.dentkey"); blobs.Add(Encoding.UTF8.GetBytes(senderKeyXml));
            foreach (KeyValuePair<string, byte[]> kv in payload)
            {
                names.Add("payload/" + kv.Key);
                blobs.Add(kv.Value);
            }
            WriteZipEntries(s, names, blobs);
        }

        // Corps commun ZIP (stockage, pas de compression) : le paquet scelle
        // n'a pas la meme structure que le paquet signe, mais le meme conteneur.
        private static void WriteZipEntries(Stream s, List<string> names, List<byte[]> blobs)
        {
            BinaryWriter w = new BinaryWriter(s);
            long cdStart;
            List<object[]> entries = new List<object[]>();
            DateTime now = Clock.Now();
            ushort dosTime = (ushort)((now.Hour << 11) | (now.Minute << 5) | (now.Second / 2));
            ushort dosDate = (ushort)(((now.Year - 1980) << 9) | (now.Month << 5) | now.Day);
            for (int i = 0; i < names.Count; i++)
            {
                byte[] data = blobs[i];
                byte[] nameBytes = Encoding.UTF8.GetBytes(names[i].Replace('\\', '/'));
                long offset = s.Position;
                w.Write(0x04034b50u);
                w.Write((ushort)20); w.Write((ushort)0); w.Write((ushort)0);
                w.Write(dosTime); w.Write(dosDate);
                w.Write(ZipWriter.Crc32(data));
                w.Write((uint)data.Length);
                w.Write((uint)data.Length);
                w.Write((ushort)nameBytes.Length);
                w.Write((ushort)0);
                w.Write(nameBytes);
                if (data.Length > 0) w.Write(data);
                entries.Add(new object[] { names[i].Replace('\\', '/'), ZipWriter.Crc32(data), (long)data.Length, offset, dosTime, dosDate });
            }
            cdStart = s.Position;
            foreach (object[] e in entries)
            {
                byte[] nameBytes = Encoding.UTF8.GetBytes((string)e[0]);
                w.Write(0x02014b50u);
                w.Write((ushort)20); w.Write((ushort)20); w.Write((ushort)0); w.Write((ushort)0);
                w.Write((ushort)e[4]); w.Write((ushort)e[5]);
                w.Write((uint)e[1]); w.Write((uint)(long)e[2]); w.Write((uint)(long)e[2]);
                w.Write((ushort)nameBytes.Length);
                w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)0); w.Write((ushort)0);
                w.Write((uint)0); w.Write((uint)(long)e[3]);
                w.Write(nameBytes);
            }
            long cdSize = s.Position - cdStart;
            w.Write(0x06054b50u);
            w.Write((ushort)0); w.Write((ushort)0);
            w.Write((ushort)entries.Count); w.Write((ushort)entries.Count);
            w.Write((uint)cdSize); w.Write((uint)cdStart);
            w.Write((ushort)0);
            w.Flush();
        }

        internal static string GuessFileType(string name)
        {
            string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
            if (ext == ".stl" || ext == ".ply" || ext == ".obj") return "scan";
            if (ext == ".pdf") return "pdf";
            if (ext == ".jpg" || ext == ".jpeg" || ext == ".png") return "photo";
            return "autre";
        }

        // Serialisation stable du manifeste (champs tries, JSON strict).
        public static string SerializeManifest(DentManifest m)
        {
            JavaScriptSerializer j = new JavaScriptSerializer();
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"format\":").Append(JsonStr(m.format));
            sb.Append(",\"formatVersion\":").Append(m.formatVersion);
            sb.Append(",\"packageId\":").Append(JsonStr(m.packageId));
            sb.Append(",\"kind\":").Append(JsonStr(m.kind));
            sb.Append(",\"createdUtc\":").Append(JsonStr(m.createdUtc));
            sb.Append(",\"expiresUtc\":").Append(m.expiresUtc == null ? "null" : JsonStr(m.expiresUtc));
            sb.Append(",\"sender\":{\"name\":").Append(JsonStr(m.sender.name));
            sb.Append(",\"role\":").Append(JsonStr(m.sender.role));
            sb.Append(",\"siret\":").Append(JsonStr(m.sender.siret));
            sb.Append(",\"fingerprint\":").Append(JsonStr(m.sender.fingerprint)).Append("}");
            sb.Append(",\"recipient\":{\"name\":").Append(JsonStr(m.recipient.name));
            sb.Append(",\"role\":").Append(JsonStr(m.recipient.role));
            sb.Append(",\"siret\":").Append(JsonStr(m.recipient.siret));
            sb.Append(",\"fingerprint\":").Append(m.recipient.fingerprint == null ? "null" : JsonStr(m.recipient.fingerprint)).Append("}");
            sb.Append(",\"ref\":{\"workNumber\":").Append(JsonStr(m.ref_.workNumber));
            sb.Append(",\"externalRef\":").Append(JsonStr(m.ref_.externalRef)).Append("}");
            sb.Append(",\"data\":").Append(j.Serialize(m.data));
            sb.Append(",\"files\":[");
            for (int i = 0; i < m.files.Count; i++)
            {
                DentFile f = m.files[i];
                if (i > 0) sb.Append(',');
                sb.Append("{\"path\":").Append(JsonStr(f.path));
                sb.Append(",\"name\":").Append(JsonStr(f.name));
                sb.Append(",\"type\":").Append(JsonStr(f.type));
                sb.Append(",\"size\":").Append(f.size);
                sb.Append(",\"sha256\":").Append(JsonStr(f.sha256)).Append("}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        // ---------------- import (regles strictes §5.4) ----------------

        public class DentImportResult
        {
            public string Kind = "";
            public string PackageId = "";
            public string SenderFingerprint = "";
            public string SenderName = "";
            public string SenderSiret = "";
            public string Error = "";            // non vide = refuse
            public bool NeedTrust = false;         // TOFU : emetteur inconnu
            public bool KeyChanged = false;        // alerte rouge bloquante
            public string SuggestedClientId = "";  // rattachement propose
            public Travail CreatedWork = null;
            public Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
            public Dictionary<string, object> Data = new Dictionary<string, object>();
        }

        public const long MaxPackageBytes = 2L * 1024 * 1024 * 1024;   // 2 Go
        public const int MaxPackageEntries = 5000;        private static readonly string[] ReservedNames = new string[]
        {
            "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6",
            "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        // Valide un chemin d'entree (anti path traversal, noms reserves).
        public static bool SafeEntryName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (name.Contains("..")) return false;
            if (name.Contains("\\")) return false;
            if (Path.IsPathRooted(name)) return false;
            if (name.Length > 1 && name[1] == ':') return false;
            string[] parts = name.Split('/');
            foreach (string p in parts)
            {
                if (p.Length == 0) return false;
                string upper = p.ToUpperInvariant();
                if (upper.IndexOf('.') >= 0) upper = upper.Substring(0, upper.IndexOf('.'));
                foreach (string r in ReservedNames)
                    if (upper == r) return false;
            }
            return true;
        }

        // Lit un paquet (signe ou scelle) et applique TOUTES les
        // verifications. Aucune ecriture si une seule verification echoue.
        // trustDecision : "" (premiere passe), "trust" (TOFU accepte,
        // trustedClientId designe le client a rattacher), "refuse".
        public static DentImportResult ImportDentpack(string path, string trustDecision, string trustedClientId)
        {
            EnsureCan("exchange.import");
            DentImportResult res = new DentImportResult();
            try
            {
                // taille du fichier AVANT lecture : 2 Go maximum (spec 5.4.1)
                long size = 0;
                try { size = new FileInfo(path).Length; }
                catch { res.Error = "Fichier introuvable : " + path; return res; }
                if (size > MaxPackageBytes)
                {
                    res.Error = "Paquet trop volumineux (2 Go maximum).";
                    return res;
                }
                byte[] boxed = File.ReadAllBytes(path);
                Dictionary<string, byte[]> entries = ZipReader.ReadAll(boxed);
                if (entries.Count > MaxPackageEntries)
                {
                    res.Error = "Trop d'entrées dans le paquet (5000 maximum).";
                    return res;
                }
                if (entries.Count == 0) { res.Error = "Paquet vide ou illisible."; return res; }
                byte[] plain;
                if (entries.ContainsKey("sealed.json"))
                {
                    byte[] unsealed;
                    string err = Unseal(entries, out unsealed);
                    if (err != null) { res.Error = err; return res; }
                    Dictionary<string, byte[]> inner = ZipReader.ReadAll(unsealed);
                    if (!inner.ContainsKey("manifest.json") || !inner.ContainsKey("signature.sig") ||
                        !inner.ContainsKey("sender.dentkey"))
                    {
                        res.Error = "Paquet scellé incomplet.";
                        return res;
                    }
                    plain = VerifySigned(inner, res);
                }
                else
                {
                    if (!entries.ContainsKey("manifest.json") || !entries.ContainsKey("signature.sig") ||
                        !entries.ContainsKey("sender.dentkey"))
                    {
                        res.Error = "Paquet incomplet (manifeste, signature ou clé d'émetteur manquant).";
                        return res;
                    }
                    plain = VerifySigned(entries, res);
                }
                if (plain == null)
                {
                    // refuse : journal sans aucune ecriture de donnees
                    if (res.Error.Length > 0 && res.PackageId.Length > 0) LogExchange(res, "refuse");
                    return res;
                }
                // TOFU : decision explicite requise pour un emetteur inconnu
                if (res.NeedTrust)
                {
                    if (trustDecision == "trust")
                    {
                        if (string.IsNullOrEmpty(trustedClientId))
                        {
                            res.Error = "Rattachement à un cabinet requis pour faire confiance.";
                            return res;
                        }
                        TrustFingerprint(res.SenderFingerprint, trustedClientId);
                        res.SuggestedClientId = trustedClientId;
                        res.NeedTrust = false;
                    }
                    else
                    {
                        return res;      // l'UI demande : NeedTrust = true, Error vide
                    }
                }
                string err2 = ApplyWorkorder(res, plain);
                if (err2 != null)
                {
                    res.Error = err2;
                    LogExchange(res, "refuse");
                    return res;
                }
                LogExchange(res, "importe");
                return res;
            }
            catch (Exception ex)
            {
                res.Error = "Paquet illisible : " + ex.Message;
                return res;
            }
        }

        // Verifie le paquet signe : format, version, signature, empreinte,
        // sha256 et taille de chaque fichier, anti-rejeu, confiance.
        private static byte[] VerifySigned(Dictionary<string, byte[]> entries, DentImportResult res)
        {
            byte[] manifestBytes = entries["manifest.json"];
            byte[] signature = entries["signature.sig"];
            string senderKeyXml = Encoding.UTF8.GetString(entries["sender.dentkey"]);
            JavaScriptSerializer j = new JavaScriptSerializer();
            j.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> m;
            try { m = j.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(manifestBytes)); }
            catch { res.Error = "Manifeste illisible."; return null; }
            if (m == null) { res.Error = "Manifeste illisible."; return null; }
            string format = GetStr(m, "format");
            if (format != DentpackFormat) { res.Error = "Format inconnu : " + format + "."; return null; }
            double fv;
            if (!double.TryParse(Convert.ToString(m["formatVersion"]), out fv) || fv > DentpackVersion)
            {
                res.Error = "Version de format trop récente (" + Convert.ToString(m["formatVersion"]) +
                    ") : mettez Établi à jour.";
                return null;
            }
            // signature sur les octets bruts du manifeste
            string senderFpFromKey;
            try { senderFpFromKey = KeyFingerprint(senderKeyXml); }
            catch { res.Error = "Clé d'émetteur illisible."; return null; }
            if (!VerifyManifest(manifestBytes, signature, senderKeyXml))
            {
                res.Error = "Signature invalide : paquet falsifié ou altéré.";
                return null;
            }
            Dictionary<string, object> sender = m["sender"] as Dictionary<string, object>;
            if (sender == null) { res.Error = "Émetteur manquant."; return null; }
            res.SenderName = GetStr(sender, "name");
            res.SenderSiret = GetStr(sender, "siret");
            res.SenderFingerprint = GetStr(sender, "fingerprint");
            if (res.SenderFingerprint != senderFpFromKey)
            {
                res.Error = "Incohérence : l'empreinte de l'émetteur ne correspond pas à sa clé.";
                return null;
            }
            string packageId = GetStr(m, "packageId");
            res.PackageId = packageId;
            EchangePaquet prevImported = Data.Echanges.FirstOrDefault(e => e.PackageId == packageId && e.Resultat == "importe");
            if (prevImported != null)
            {
                res.Error = "Paquet déjà importé le " + prevImported.Utc + " (anti-rejeu).";
                return null;
            }
            // expiration
            object expiresObj;
            if (m.TryGetValue("expiresUtc", out expiresObj) && expiresObj != null)
            {
                string exp = Convert.ToString(expiresObj);
                DateTime d;
                if (DateTime.TryParse(exp, null, System.Globalization.DateTimeStyles.RoundtripKind, out d))
                {
                    if (d.ToUniversalTime() < Clock.Now().ToUniversalTime())
                    {
                        res.Error = "Paquet expiré le " + exp + ".";
                        return null;
                    }
                }
            }
            // fichiers : sha256 + taille de chaque entree, chemins surs
            Dictionary<string, byte[]> payload = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            System.Collections.ArrayList files = m["files"] as System.Collections.ArrayList;
            if (files != null)
            {
                foreach (object fo in files)
                {
                    Dictionary<string, object> f = fo as Dictionary<string, object>;
                    if (f == null) { res.Error = "Entrée de fichier illisible dans le manifeste."; return null; }
                    string p = GetStr(f, "path");
                    if (!SafeEntryName(p)) { res.Error = "Chemin interdit dans le paquet : " + p; return null; }
                    string key = "payload/" + p;
                    if (!entries.ContainsKey(key)) { res.Error = "Fichier annoncé absent du paquet : " + p; return null; }
                    byte[] data = entries[key];
                    long size = GetLong(f, "size");
                    if (size != data.Length) { res.Error = "Taille incorrecte pour " + p + "."; return null; }
                    string sha = GetStr(f, "sha256");
                    if (Sha256Hex(data) != sha) { res.Error = "Empreinte SHA-256 invalide pour " + p + "."; return null; }
                    if (payload.ContainsKey(p)) { res.Error = "Doublon dans le paquet : " + p; return null; }
                    payload[p] = data;
                }
            }
            res.Files = payload;
            res.Kind = GetStr(m, "kind");
            res.Data = m.ContainsKey("data") ? (m["data"] as Dictionary<string, object>) : new Dictionary<string, object>();
            // confiance : TOFU. Connu (empreinte sur un Client/Prescripteur)
            // => OK ; inconnu => decision utilisateur ; different =>
            // alerte rouge bloquante reservee au gerant.
            Client known = null;
            foreach (Client c in Data.Clients)
            {
                if (c.KeyFingerprint == res.SenderFingerprint) { known = c; break; }
            }
            if (known != null)
            {
                res.SuggestedClientId = known.Id;
            }
            else
            {
                // inconnu : TOUF ou alerte si un client porte ce nom ?
                Client byName = Data.Clients.FirstOrDefault(c =>
                    Normalize(c.Nom) == Normalize(res.SenderName));
                if (byName != null && !string.IsNullOrEmpty(byName.KeyFingerprint) &&
                    byName.KeyFingerprint != res.SenderFingerprint)
                {
                    res.KeyChanged = true;
                    res.Error = "CLÉ MODIFIÉE — risque d'usurpation : " + byName.Nom +
                        " a une empreinte enregistrée différente. Seul le gérant peut valider ce changement.";
                    return null;
                }
                res.NeedTrust = true;
                res.SuggestedClientId = byName != null ? byName.Id : "";
            }
            return manifestBytes;
        }

        // Descelement : MAC verifie AVANT tout dechiffrement (encrypt-then-MAC).
        private static string Unseal(Dictionary<string, byte[]> entries, out byte[] innerZip)
        {
            innerZip = null;
            string priv = IdentityPrivateKey();
            if (priv == null) return "Identité d'échange non générée : impossible d'ouvrir un paquet scellé.";
            if (Data.Identity == null) return "Identité d'échange absente.";
            JavaScriptSerializer j = new JavaScriptSerializer();
            Dictionary<string, object> sealed_;
            try { sealed_ = j.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(entries["sealed.json"])); }
            catch { return "Enveloppe de scellement illisible."; }
            if (sealed_ == null) return "Enveloppe de scellement illisible.";
            string format = GetStr(sealed_, "format");
            if (format != DentpackSealedFormat) return "Format de scellement inconnu : " + format + ".";
            double fv;
            if (!double.TryParse(Convert.ToString(sealed_["formatVersion"]), out fv) || fv > DentpackVersion)
                return "Version de scellement trop récente.";
            string wrappedKeyB64 = GetStr(sealed_, "wrappedKey");
            string ivB64 = GetStr(sealed_, "iv");
            string macB64 = GetStr(sealed_, "mac");
            string recipientFp = GetStr(sealed_, "recipientFingerprint");
            if (recipientFp != Data.Identity.Fingerprint)
                return "Ce paquet scellé n'est pas destiné à cette installation (empreinte du destinataire différente).";
            byte[] wrappedKey = Convert.FromBase64String(wrappedKeyB64);
            byte[] iv = Convert.FromBase64String(ivB64);
            byte[] mac = Convert.FromBase64String(macB64);
            byte[] payloadBin = entries.ContainsKey("payload.bin") ? entries["payload.bin"] : null;
            if (payloadBin == null) return "Paquet scellé incomplet (payload.bin manquant).";
            // MAC d'abord, jamais de dechiffrement avant verification
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(priv);
                byte[] keys;
                try
                {
                    // RSA-OAEP SHA-1 : seul mode OAEP garanti par .NET Framework 4
                    keys = rsa.Decrypt(wrappedKey, true);
                }
                catch { return "Ouverture de la clé scellée impossible (mauvaise clé)."; }
                if (keys.Length != 64) return "Clé scellée invalide.";
                byte[] aesKey = new byte[32];
                byte[] hmacKey = new byte[32];
                Buffer.BlockCopy(keys, 0, aesKey, 0, 32);
                Buffer.BlockCopy(keys, 32, hmacKey, 0, 32);
                byte[] macInput = new byte[iv.Length + payloadBin.Length];
                Buffer.BlockCopy(iv, 0, macInput, 0, iv.Length);
                Buffer.BlockCopy(payloadBin, 0, macInput, iv.Length, payloadBin.Length);
                using (HMACSHA256 h = new HMACSHA256(hmacKey))
                {
                    if (!Pbkdf2.FixedTimeEquals(h.ComputeHash(macInput), mac))
                        return "Scellement invalide (MAC incorrect) : paquet altéré.";
                }
                // MAC ok : dechiffrement AES-256-CBC
                using (AesCryptoServiceProvider aes = new AesCryptoServiceProvider())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = aesKey;
                    aes.IV = iv;
                    try
                    {
                        using (ICryptoTransform dec = aes.CreateDecryptor())
                            innerZip = dec.TransformFinalBlock(payloadBin, 0, payloadBin.Length);
                        return null;
                    }
                    catch { return "Déchiffrement du paquet impossible."; }
                }
            }
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null) return Convert.ToString(v);
            return "";
        }

        private static long GetLong(Dictionary<string, object> d, string key)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                long r;
                if (long.TryParse(Convert.ToString(v), out r)) return r;
                return (long)Convert.ToDouble(v);
            }
            return 0;
        }

        // Application d'un workorder : creation du travail (aucun prix repris).
        private static string ApplyWorkorder(DentImportResult res, byte[] manifestBytes)
        {
            if (res.Error.Length > 0) return res.Error;
            if (res.Kind != "workorder")
            {
                res.Error = "Établi ne importe que les bons de travail (kind=workorder) ; " +
                    "les déclarations et statuts sont produits par le laboratoire.";
                return res.Error;
            }
            Dictionary<string, object> data = res.Data;
            if (data == null || data.Count == 0) return "Paquet workorder sans données.";
            string clientName = "";
            Dictionary<string, object> practice = data["practice"] as Dictionary<string, object>;
            if (practice != null) clientName = GetStr(practice, "name");
            if (clientName.Length == 0) return "Cabinet émetteur non identifié.";
            // rattachement au client connu (empreinte) ou propose par nom
            Client c = string.IsNullOrEmpty(res.SuggestedClientId) ? null : GetClient(res.SuggestedClientId);
            if (c == null)
            {
                c = Data.Clients.FirstOrDefault(x => Normalize(x.Nom) == Normalize(clientName));
            }
            if (c == null) return "Cabinet inconnu dans Établi : rattachez-le d'abord (confiance TOFU).";
            Dictionary<string, object> refm = new Dictionary<string, object>();
            // reference externe
            JavaScriptSerializer j = new JavaScriptSerializer();
            j.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> m = j.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(manifestBytes));
            Dictionary<string, object> refObj = m != null && m.ContainsKey("ref") ?
                m["ref"] as Dictionary<string, object> : null;
            string externalRef = refObj != null ? GetStr(refObj, "externalRef") : "";
            Travail existing = GetTravailByExternalRef(c.Id, externalRef);
            Dictionary<string, object> patient = data["patient"] as Dictionary<string, object>;
            string patientCode = patient != null ? GetStr(patient, "code") : "";
            string patientName = patient != null ? GetStr(patient, "name") : "";
            string patientInitials = patient != null ? GetStr(patient, "initials") : "";
            Patient p = MatchPatient(c.Id, patientCode, patientName);
            if (p == null)
            {
                p = new Patient();
                p.ClientId = c.Id;
                p.Code = patientCode.Length > 0 ? patientCode : "";
                p.Nom = patientName;
                p.Initiales = patientInitials;
                SavePatient(p);
            }
            System.Collections.ArrayList lines = data["lines"] as System.Collections.ArrayList;
            if ((lines == null || lines.Count == 0) && existing == null)
                return "Aucune ligne dans le bon de travail.";
            List<LigneTravail> newLines = new List<LigneTravail>();
            if (lines != null)
            {
                foreach (object lo in lines)
                {
                    Dictionary<string, object> ld = lo as Dictionary<string, object>;
                    if (ld == null) continue;
                    LigneTravail l = new LigneTravail();
                    string desc = GetStr(ld, "description");
                    l.Designation = desc;
                    l.Dents = GetStr(ld, "teeth");
                    l.Teinte = GetStr(ld, "shade");
                    l.Materiau = GetStr(ld, "material");
                    l.Quantite = (int)Math.Max(1, GetLong(ld, "quantity"));
                    l.Notes = GetStr(ld, "notes");
                    // mapping catalogue par alias ; sinon ligne libre a qualifier
                    Produit prod = ResolveProduit(desc);
                    if (prod == null && l.Materiau.Length > 0) prod = ResolveProduit(l.Materiau);
                    if (prod != null) l.ProduitId = prod.Id;
                    newLines.Add(l);
                }
            }
            if (existing != null)
            {
                // proposition de mise a jour : nouveaux fichiers en versions
                foreach (KeyValuePair<string, byte[]> kv in res.Files)
                    ImportFileBytes(Path.GetFileName(kv.Key), kv.Value, existing.Id, GuessFileType(kv.Key));
                res.CreatedWork = existing;
                Audit("exchange.update", "travail", existing.Id,
                    "Mise à jour du travail " + existing.Numero + " par paquet " + res.PackageId + " (" +
                    res.Files.Count + " fichier(s)).");
                Save();
                return null;
            }
            string dueDate = GetStr(data, "dueDate");
            string fitDate = GetStr(data, "fittingDate");
            string instructions = GetStr(data, "instructions");
            Travail t = new Travail();
            // creation directe (le Store ne cree pas par CreateWork : origine dentpack)
            t.Id = NewId();
            t.Numero = NextNumber("TR");
            t.ClientId = c.Id;
            t.PatientId = p.Id;
            t.Statut = "recu";
            t.DateReception = Clock.Today();
            t.Origine = "dentpack";
            t.PackageId = res.PackageId;
            t.ExternalRef = externalRef;
            t.Instructions = instructions;
            t.CreatedBy = CurrentUser != null ? CurrentUser.Id : "";
            t.CreatedAt = NowISO();
            bool urgentObj;
            if (bool.TryParse(Convert.ToString(data.ContainsKey("urgent") ? data["urgent"] : "false"), out urgentObj))
                t.Urgent = urgentObj;
            foreach (LigneTravail l in newLines)
            {
                l.Id = NewId();
                l.TravailId = t.Id;
                if (!string.IsNullOrEmpty(l.ProduitId))
                {
                    Produit prod = GetProduit(l.ProduitId);
                    l.PrixHtCents = PriceFor(c.Id, l.ProduitId);   // prix LOCAL, jamais du paquet
                    l.TvaBp = prod.TvaBp;
                    l.RegimeTva = prod.RegimeTva;
                    l.MentionTva = prod.MentionTva;
                    if (string.IsNullOrEmpty(l.Designation)) l.Designation = prod.Libelle;
                }
                else
                {
                    l.PrixHtCents = 0;      // ligne libre "a qualifier"
                }
                Data.Lignes.Add(l);
            }
            if (dueDate.Length > 0) t.DateLivraisonPromise = dueDate;
            else t.DateLivraisonPromise = DefaultDueDate(
                newLines.Where(x => !string.IsNullOrEmpty(x.ProduitId)).Select(x => x.ProduitId).ToList(), Clock.Now());
            if (fitDate.Length > 0)
            {
                t.EnEssayage = true;
                t.DateEssayage = fitDate;
            }
            Data.Travaux.Add(t);
            foreach (KeyValuePair<string, byte[]> kv in res.Files)
                ImportFileBytes(Path.GetFileName(kv.Key), kv.Value, t.Id, GuessFileType(kv.Key));
            res.CreatedWork = t;
            Audit("work.create", "travail", t.Id, "Travail " + t.Numero + " créé depuis le paquet " +
                res.PackageId + " du cabinet " + c.Nom + " (origine dentpack, aucun prix repris du paquet).");
            Save();
            return null;
        }

        private static void LogExchange(DentImportResult res, string resultat)
        {
            EchangePaquet e = new EchangePaquet();
            e.Id = NewId();
            e.PackageId = res.PackageId;
            e.Sens = "in";
            e.Kind = res.Kind;
            e.FingerprintCle = res.SenderFingerprint;
            e.Resultat = resultat;
            e.Utc = NowISO();
            e.TravailId = res.CreatedWork != null ? res.CreatedWork.Id : "";
            Data.Echanges.Add(e);
            Audit("exchange.import", "paquet", e.PackageId, "Paquet " + res.Kind + " " + resultat +
                " (émetteur " + res.SenderName + ", empreinte " + FormatFingerprint(res.SenderFingerprint) + ").");
            Save();
        }

        // TOFU : rattacher l'empreinte a un client (ou en creer un).
        public static void TrustFingerprint(string fingerprint, string clientId)
        {
            EnsureCan("exchange.import");
            Client c = GetClient(clientId);
            if (c == null) throw new Exception("Client inconnu.");
            SaveClientKeyFingerprint(c, fingerprint);
        }

        // ---------------- export depuis Etabli ----------------

        // Envoie la declaration au cabinet : paquet conformity (PDF + fiche
        // de tracabilite), scelle si la cle du cabinet est connue.
        public static string ExportConformityPackage(Travail t, string targetPath)
        {
            EnsureCan("exchange.export");
            Declaration d = LatestDeclaration(t.Id);
            if (d == null) throw new Exception("Aucune déclaration signée pour ce travail.");
            DentManifest m = new DentManifest();
            m.kind = "conformity";
            m.ref_.workNumber = t.Numero;
            m.ref_.externalRef = t.ExternalRef;
            Client c = GetClient(t.ClientId);
            m.recipient.name = c != null ? c.Nom : "";
            m.recipient.role = "cabinet";
            m.recipient.fingerprint = c != null ? c.KeyFingerprint : null;
            Dictionary<string, object> data = new Dictionary<string, object>();
            data["workNumber"] = t.Numero;
            data["declarationNumber"] = d.Numero;
            data["version"] = d.Version;
            Dictionary<string, object> manuf = new Dictionary<string, object>();
            manuf["name"] = Data.Settings.RaisonSociale;
            manuf["address"] = Data.Settings.Adresse + " " + Data.Settings.CodePostal + " " + Data.Settings.Ville;
            data["manufacturer"] = manuf;
            List<object> sites = new List<object>();
            foreach (SiteFab s in Data.Settings.SitesFabrication)
            {
                Dictionary<string, object> so = new Dictionary<string, object>();
                so["name"] = s.Nom;
                so["address"] = s.Adresse;
                so["country"] = s.Pays;
                sites.Add(so);
            }
            data["sites"] = sites;
            Patient p = GetPatient(t.PatientId);
            data["patientCode"] = p != null ? p.Code : "";
            List<object> devices = new List<object>();
            Dictionary<string, object> dev = new Dictionary<string, object>();
            dev["designation"] = d.Instantane.Designation;
            dev["teeth"] = d.Instantane.Dents;
            List<object> mats = new List<object>();
            foreach (SnapMateriau sm in d.Instantane.Materiaux)
            {
                Dictionary<string, object> mo = new Dictionary<string, object>();
                mo["name"] = sm.Nom;
                mo["maker"] = sm.Fabricant;
                mo["ref"] = sm.Reference;
                mo["lot"] = sm.Lot;
                mo["ce"] = sm.MarquageCe;
                mats.Add(mo);
            }
            dev["materials"] = mats;
            devices.Add(dev);
            data["devices"] = devices;
            data["signedUtc"] = d.SigneUtc;
            DateTime retention = RetentionUntil(t);
            data["retentionUntil"] = retention.ToString("yyyy-MM-dd");
            m.data = data;
            Dictionary<string, byte[]> payload = new Dictionary<string, byte[]>();
            FichierRef pdf = Data.Fichiers.FirstOrDefault(f => f.Id == d.PdfFileId);
            if (pdf != null) payload["declaration-" + d.Numero + ".pdf"] = ReadFileBytes(pdf);
            payload["tracabilite-" + t.Numero + ".pdf"] = TraceabilitySheet(t.Id);
            byte[] zip = BuildDentpack(m, payload);
            if (c != null && !string.IsNullOrEmpty(c.KeyFingerprint))
            {
                // clee : cle publique du cabinet requise
                // (le cabinet exporte son .dentkey ; l'empreinte enregistree
                //  doit correspondre a une cle connue - stockee par client)
                string cabinetKey = ReadKnownClientKey(c);
                if (cabinetKey != null) zip = SealDentpack(zip, cabinetKey, c);
            }
            File.WriteAllBytes(targetPath, zip);
            EchangePaquet e = new EchangePaquet();
            e.Id = NewId();
            e.PackageId = m.packageId;
            e.Sens = "out";
            e.Kind = "conformity";
            e.FingerprintCle = c != null ? c.KeyFingerprint : "";
            e.Resultat = "exporte";
            e.Utc = NowISO();
            e.TravailId = t.Id;
            Data.Echanges.Add(e);
            Audit("exchange.export", "paquet", m.packageId, "Déclaration de conformité " + d.Numero +
                " exportée vers " + (c != null ? c.Nom : "?") + " (" + Path.GetFileName(targetPath) + ").");
            Save();
            return targetPath;
        }

        // Cle publique du cabinet : exportee en .dentkey et enregistree.
        public static void SaveKnownClientKey(Client c, string dentkeyJson)
        {
            EnsureCan("exchange.import");
            JavaScriptSerializer j = new JavaScriptSerializer();
            Dictionary<string, object> d = j.Deserialize<Dictionary<string, object>>(dentkeyJson);
            if (d == null || GetStr(d, "format") != DentkeyFormat)
                throw new Exception("Fichier .dentkey invalide.");
            string keyXml = GetStr(d, "publicKeyXml");
            string fp = GetStr(d, "fingerprint");
            string recomputed = KeyFingerprint(keyXml);
            if (fp.Length > 0 && fp != recomputed)
                throw new Exception("Empreinte incohérente dans le .dentkey (attendue " + fp +
                    ", recalculée " + recomputed + ").");
            SaveClientKeyFingerprint(c, recomputed);
            // stocke la cle publique dans Misc du client (chiffre pas requis :
            // c est une cle PUBLIQUE, sa confiance vient de l empreinte)
            c.Notes = (c.Notes ?? "") + "";
            Data.Settings.Misc["dentkey-" + c.Id] = keyXml;
            Save();
        }

        public static string ReadKnownClientKey(Client c)
        {
            string keyXml;
            if (Data.Settings.Misc.TryGetValue("dentkey-" + c.Id, out keyXml)) return keyXml;
            return null;
        }

        // Scellement : RSA-OAEP (SHA-1) de 64 octets (32 AES + 32 HMAC),
        // AES-256-CBC PKCS7, HMAC-SHA256 sur iv||chiffre, verifie avant
        // tout dechiffrement.
        public static byte[] SealDentpack(byte[] signedZip, string recipientPublicKeyXml, Client c)
        {
            byte[] aesKey = new byte[32];
            byte[] hmacKey = new byte[32];
            byte[] keys = new byte[64];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(keys);
            Buffer.BlockCopy(keys, 0, aesKey, 0, 32);
            Buffer.BlockCopy(keys, 32, hmacKey, 0, 32);
            byte[] iv = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(iv);
            byte[] cipher;
            using (AesCryptoServiceProvider aes = new AesCryptoServiceProvider())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = aesKey;
                aes.IV = iv;
                using (ICryptoTransform enc = aes.CreateEncryptor())
                    cipher = enc.TransformFinalBlock(signedZip, 0, signedZip.Length);
            }
            byte[] macInput = new byte[iv.Length + cipher.Length];
            Buffer.BlockCopy(iv, 0, macInput, 0, iv.Length);
            Buffer.BlockCopy(cipher, 0, macInput, iv.Length, cipher.Length);
            byte[] mac;
            using (HMACSHA256 h = new HMACSHA256(hmacKey)) mac = h.ComputeHash(macInput);
            byte[] wrapped;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
            {
                rsa.FromXmlString(recipientPublicKeyXml);
                wrapped = rsa.Encrypt(keys, true);   // OAEP SHA-1
            }
            StringBuilder sj = new StringBuilder();
            sj.Append("{\"format\":\"").Append(DentpackSealedFormat).Append("\",\"formatVersion\":1,");
            sj.Append("\"recipientFingerprint\":").Append(JsonStr(c.KeyFingerprint));
            sj.Append(",\"wrappedKey\":\"").Append(Convert.ToBase64String(wrapped)).Append("\"");
            sj.Append(",\"iv\":\"").Append(Convert.ToBase64String(iv)).Append("\"");
            sj.Append(",\"mac\":\"").Append(Convert.ToBase64String(mac)).Append("\"}");
            using (MemoryStream ms = new MemoryStream())
            {
                // enveloppe scellee : sealed.json + payload.bin a la racine
                // (spec §5.3), pas de signature ni de cle d'emetteur.
                List<string> names = new List<string>();
                List<byte[]> blobs = new List<byte[]>();
                names.Add("sealed.json");
                blobs.Add(Encoding.UTF8.GetBytes(sj.ToString()));
                names.Add("payload.bin");
                blobs.Add(cipher);
                WriteZipEntries(ms, names, blobs);
                return ms.ToArray();
            }
        }

        // Export d'un statut vers un cabinet.
        public static string ExportStatusPackage(Travail t, string statusText, string message, string targetPath)
        {
            EnsureCan("exchange.export");
            if (message != null && message.Length > 500)
                throw new Exception("Message trop long (500 caractères maximum).");
            DentManifest m = new DentManifest();
            m.kind = "status";
            m.ref_.workNumber = t.Numero;
            m.ref_.externalRef = t.ExternalRef;
            Client c = GetClient(t.ClientId);
            m.recipient.name = c != null ? c.Nom : "";
            m.recipient.role = "cabinet";
            Dictionary<string, object> data = new Dictionary<string, object>();
            data["workNumber"] = t.Numero;
            data["externalRef"] = t.ExternalRef;
            data["status"] = statusText;
            data["promisedDate"] = t.DateLivraisonPromise;
            data["message"] = message ?? "";
            m.data = data;
            byte[] zip = BuildDentpack(m, new Dictionary<string, byte[]>());
            File.WriteAllBytes(targetPath, zip);
            EchangePaquet e = new EchangePaquet();
            e.Id = NewId();
            e.PackageId = m.packageId;
            e.Sens = "out";
            e.Kind = "status";
            e.FingerprintCle = c != null ? c.KeyFingerprint : "";
            e.Resultat = "exporte";
            e.Utc = NowISO();
            e.TravailId = t.Id;
            Data.Echanges.Add(e);
            Audit("exchange.export", "paquet", m.packageId, "Statut \"" + statusText + "\" exporté pour " + t.Numero + ".");
            Save();
            return targetPath;
        }
    }
}
