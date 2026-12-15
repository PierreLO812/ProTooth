// Établi — AGPL-3.0
// Pointage atelier (M13) : fichier de jumelage atelier.etpair protege par
// phrase (PBKDF2), cles d'atelier 32 octets AES + 32 octets HMAC dans le
// conteneur, evenements chiffres (AES-256-CBC + HMAC-SHA256) dans
// events\<POSTE>\, ingestion par le poste ecrivain avec validation
// MAC / operateur / travail / transition / anti-rejeu. Le poste atelier
// n'ecrit jamais dans data.etdb.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Etabli
{
    public class AtelierPairing
    {
        public string KeyBase64 = "";
        public string DataFolder = "";
        public List<AtelierOperator> Operators = new List<AtelierOperator>();
    }

    public static class Atelier
    {
        public const string PairExt = ".etpair";
        private static readonly byte[] PairMagic = new byte[] { (byte)'E', (byte)'T', (byte)'P', (byte)'A', (byte)'I', (byte)'R' };

        public static string LocalPairPath()
        {
            return Path.Combine(Boot.RootDir, "atelier.pair");
        }

        // ---- cote poste principal : export du jumelage ----

        public static string BuildPairingFile(string passphrase, string targetPath)
        {
            if (passphrase == null || passphrase.Trim().Length < 8)
                throw new Exception("Choisissez une phrase d'au moins 8 caractères pour protéger le fichier de jumelage.");
            byte[] key = PairKeyBytes();
            AtelierPairing p = new AtelierPairing();
            p.KeyBase64 = Convert.ToBase64String(key);
            p.DataFolder = Store.DataDir;
            foreach (AtelierOperator op in Store.Data.AtelierOperators)
            {
                if (op.Actif && op.PinHash.Length > 0) p.Operators.Add(op);
            }
            if (p.Operators.Count == 0)
                throw new Exception("Aucun opérateur d'atelier n'a de PIN : définissez les PIN dans Paramètres › Atelier.");

            string json = new JavaScriptSerializer().Serialize(p);
            byte[] salt = new byte[16];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
            byte[] passKey = Pbkdf2.Derive(passphrase, salt, Pbkdf2.Iterations, 32);
            byte[] blob = AesBox.Encrypt(passKey, Encoding.UTF8.GetBytes(json));

            using (FileStream fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write(PairMagic);
                w.Write((byte)1);
                w.Write(salt);
                w.Write(Pbkdf2.Iterations);
                w.Write(blob.Length);
                w.Write(blob);
            }
            Array.Clear(passKey, 0, passKey.Length);
            return targetPath;
        }

        // La cle d'atelier (32 AES + 32 HMAC) est generee une fois et
        // conservee chiffree dans le conteneur (Settings.AtelierKey base64).
        public static byte[] PairKeyBytes()
        {
            string stored = Store.Data.Settings.AtelierKey;
            if (stored.Length > 0)
            {
                byte[] k = Convert.FromBase64String(stored);
                if (k.Length == 64) return k;
            }
            byte[] fresh = new byte[64];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(fresh);
            Store.Data.Settings.AtelierKey = Convert.ToBase64String(fresh);
            Store.Save();
            return fresh;
        }

        public static void RevokeAtelierKey()
        {
            Store.Data.Settings.AtelierKey = "";
            Store.Save();
        }

        // ---- cote poste atelier : import du jumelage (stocke en DPAPI) ----

        public static void ImportPairing(string path, string passphrase)
        {
            byte[] all = File.ReadAllBytes(path);
            if (all.Length < 6 + 1 + 16 + 4 + 4) throw new Exception("Fichier de jumelage invalide.");
            for (int i = 0; i < 6; i++)
            {
                if (all[i] != PairMagic[i]) throw new Exception("Fichier de jumelage invalide.");
            }
            byte ver = all[6];
            if (ver != 1) throw new Exception("Version de jumelage non prise en charge.");
            byte[] salt = new byte[16];
            Buffer.BlockCopy(all, 7, salt, 0, 16);
            int iter = BitConverter.ToInt32(all, 23);
            int blobLen = BitConverter.ToInt32(all, 27);
            if (blobLen <= 0 || 31 + blobLen > all.Length) throw new Exception("Fichier de jumelage tronqué.");
            byte[] blob = new byte[blobLen];
            Buffer.BlockCopy(all, 31, blob, 0, blobLen);
            byte[] passKey = Pbkdf2.Derive(passphrase, salt, iter, 32);
            byte[] json;
            if (!AesBox.TryDecrypt(passKey, blob, out json))
                throw new Exception("Phrase de jumelage incorrecte.");
            AtelierPairing p = new JavaScriptSerializer().Deserialize<AtelierPairing>(Encoding.UTF8.GetString(json));
            if (p == null || p.KeyBase64.Length == 0) throw new Exception("Jumelage illisible.");
            Array.Clear(passKey, 0, passKey.Length);

            // stockage local protege par DPAPI (aucun mot de passe maitre)
            byte[] protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(json)), null, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(LocalPairPath(), protectedBytes);
        }

        public static AtelierPairing LoadLocalPairing()
        {
            string p = LocalPairPath();
            if (!File.Exists(p)) return null;
            try
            {
                byte[] protectedBytes = File.ReadAllBytes(p);
                byte[] json = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                return new JavaScriptSerializer().Deserialize<AtelierPairing>(Encoding.UTF8.GetString(json));
            }
            catch
            {
                return null;
            }
        }

        public static bool CheckPin(AtelierPairing pair, string operatorId, string pin)
        {
            foreach (AtelierOperator op in pair.Operators)
            {
                if (op.UserId == operatorId)
                {
                    string upgraded;
                    return Pbkdf2.CheckPassword(pin, op.PinHash, out upgraded);
                }
            }
            return false;
        }

        // ---- ecriture d'un evenement par le poste atelier ----

        public static string PostName()
        {
            string n = Environment.MachineName;
            foreach (char c in Path.GetInvalidFileNameChars()) n = n.Replace(c, '-');
            return n.Length == 0 ? "poste" : n;
        }

        public static string WriteEvent(AtelierPairing pair, string operatorId, string workNumber, string action)
        {
            if (pair == null) throw new Exception("Poste non jumelé.");
            if (action != "demarrer" && action != "pause" && action != "terminer" && action != "probleme")
                throw new Exception("Action inconnue : " + action);
            byte[] key = new byte[32];
            byte[] all = Convert.FromBase64String(pair.KeyBase64);
            if (all.Length < 32) throw new Exception("Clé d'atelier invalide.");
            Buffer.BlockCopy(all, 0, key, 0, 32);

            Dictionary<string, object> evt = new Dictionary<string, object>();
            evt["format"] = "etevt";
            evt["version"] = 1;
            evt["guid"] = Guid.NewGuid().ToString("D");
            evt["utc"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            evt["operatorId"] = operatorId;
            evt["workNumber"] = workNumber;
            evt["action"] = action;
            byte[] plain = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(evt));
            byte[] boxed = AesBox.Encrypt(key, plain);

            string dir = Path.Combine(pair.DataFolder, "events", PostName());
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + evt["guid"] + ".evt");
            File.WriteAllBytes(file, boxed);
            return file;
        }
    }

    public static partial class Store
    {
        // PIN d'operateur atelier (gerant).
        public static void SetAtelierPin(string userId, string pin)
        {
            EnsureCan("users.admin");
            if (pin == null || pin.Length != 4) throw new Exception("Le PIN doit comporter 4 chiffres.");
            foreach (char c in pin)
            {
                if (c < '0' || c > '9') throw new Exception("Le PIN doit comporter 4 chiffres.");
            }
            AtelierOperator op = null;
            foreach (AtelierOperator o in Data.AtelierOperators)
            {
                if (o.UserId == userId) { op = o; break; }
            }
            if (op == null)
            {
                op = new AtelierOperator();
                op.UserId = userId;
                foreach (User u in Data.Users)
                {
                    if (u.Id == userId) op.Initials = u.TechnicianInitials;
                }
                Data.AtelierOperators.Add(op);
            }
            op.PinHash = Pbkdf2.HashPassword(pin);
            op.Actif = true;
            Audit("atelier.pin", "atelier", userId, "PIN d'atelier défini pour l'opérateur " + op.Initials + ".");
            Save();
        }

        public static void DeactivateAtelierOperator(string userId)
        {
            EnsureCan("users.admin");
            foreach (AtelierOperator o in Data.AtelierOperators)
            {
                if (o.UserId == userId) o.Actif = false;
            }
            Audit("atelier.revoke", "atelier", userId, "Opérateur d'atelier révoqué (les jumelages doivent être refaits).");
            Save();
        }

        // Ingestion des evenements atelier (poste ecrivain uniquement).
        // Validation complete AVANT application : un evenement invalide est
        // deplace en _rejetes sans rien appliquer.
        public static void IngestPending()
        {
            if (!NasLock.IsWriter) return;
            EnsureWritable("ingestion du pointage atelier");
            string events = EventsDir;
            if (!Directory.Exists(events)) return;

            byte[] keyBytes;
            try { keyBytes = Convert.FromBase64String(Data.Settings.AtelierKey); }
            catch { return; }
            if (keyBytes.Length < 32) return;
            byte[] key = new byte[32];
            Buffer.BlockCopy(keyBytes, 0, key, 0, 32);

            HashSet<string> seen = LoadSeenGuids();
            bool seenChanged = false;
            JavaScriptSerializer json = new JavaScriptSerializer();
            int applied = 0;

            string[] dirs = Directory.GetDirectories(events);
            foreach (string dir in dirs)
            {
                string dirName = Path.GetFileName(dir);
                if (dirName == "_traites" || dirName == "_rejetes") continue;
                string[] files = Directory.GetFiles(dir, "*.evt");
                Array.Sort(files);
                foreach (string file in files)
                {
                    string reject = null;
                    Dictionary<string, object> evt = null;
                    try
                    {
                        byte[] boxed = File.ReadAllBytes(file);
                        byte[] plain;
                        if (!AesBox.TryDecrypt(key, boxed, out plain))
                        {
                            reject = "MAC invalide ou clé d'atelier régénérée";
                        }
                        else
                        {
                            evt = json.DeserializeObject(Encoding.UTF8.GetString(plain)) as Dictionary<string, object>;
                            if (evt == null) reject = "Événement illisible";
                        }
                    }
                    catch (Exception ex)
                    {
                        reject = "Lecture impossible : " + ex.Message;
                    }

                    if (reject == null && evt != null)
                    {
                        string guid = evt.ContainsKey("guid") ? Convert.ToString(evt["guid"]) : "";
                        string opId = evt.ContainsKey("operatorId") ? Convert.ToString(evt["operatorId"]) : "";
                        string num = evt.ContainsKey("workNumber") ? Convert.ToString(evt["workNumber"]) : "";
                        string action = evt.ContainsKey("action") ? Convert.ToString(evt["action"]) : "";

                        if (guid.Length == 0) reject = "GUID absent";
                        else if (seen.Contains(guid)) reject = "Rejeu : événement déjà appliqué";
                        else
                        {
                            AtelierOperator op = null;
                            foreach (AtelierOperator o in Data.AtelierOperators)
                            {
                                if (o.UserId == opId) { op = o; break; }
                            }
                            if (op == null || !op.Actif) reject = "Opérateur inconnu ou révoqué";
                            else
                            {
                                Travail t = GetTravailByNumero(num);
                                if (t == null) reject = "Travail inconnu : " + num;
                                else
                                {
                                    try
                                    {
                                        if (action == "demarrer")
                                        {
                                            SetWorkStatus(t.Id, "en_cours", "");
                                            Audit("atelier.ingest", "travail", t.Id, "Pointage atelier : " + op.Initials + " démarre " + t.Numero + ".");
                                        }
                                        else if (action == "terminer")
                                        {
                                            SetWorkStatus(t.Id, "controle", "");
                                            Audit("atelier.ingest", "travail", t.Id, "Pointage atelier : " + op.Initials + " termine " + t.Numero + ".");
                                        }
                                        else if (action == "probleme")
                                        {
                                            Incident i = new Incident();
                                            i.Type = "incident";
                                            i.TravailId = t.Id;
                                            i.Description = "Problème signalé au poste d'atelier par " + op.Initials + " sur " + t.Numero + ".";
                                            i.DateOuverture = Clock.Today();
                                            SaveIncident(i);
                                        }
                                        else if (action == "pause")
                                        {
                                            Audit("atelier.ingest", "travail", t.Id, "Pointage atelier : " + op.Initials + " met " + t.Numero + " en pause.");
                                        }
                                        else reject = "Action inconnue : " + action;
                                        if (reject == null)
                                        {
                                            seen.Add(guid);
                                            seenChanged = true;
                                            applied++;
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        reject = ex.Message;
                                    }
                                }
                            }
                        }
                    }

                    string subdir = reject == null ? "_traites" : "_rejetes";
                    try
                    {
                        string target = Path.Combine(events, subdir);
                        if (!Directory.Exists(target)) Directory.CreateDirectory(target);
                        string dest = Path.Combine(target, Path.GetFileName(file));
                        if (File.Exists(dest)) File.Delete(dest);
                        File.Move(file, dest);
                        if (reject != null)
                        {
                            try { File.WriteAllText(dest + ".txt", reject); } catch { }
                            Alert("Pointage atelier rejeté (" + Path.GetFileName(file) + ") : " + reject);
                        }
                    }
                    catch
                    {
                        // fichier verrouille : ce sera reessaie au prochain passage
                    }
                }
            }
            if (seenChanged) SaveSeenGuids(seen);
            if (applied > 0) Save();
        }

        private static HashSet<string> LoadSeenGuids()
        {
            HashSet<string> seen = new HashSet<string>();
            string v;
            if (Data.Settings.Misc.TryGetValue("AtelierSeen", out v) && v.Length > 0)
            {
                foreach (string s in v.Split(',')) seen.Add(s);
            }
            return seen;
        }

        private static void SaveSeenGuids(HashSet<string> seen)
        {
            List<string> list = new List<string>(seen);
            if (list.Count > 5000) list = list.GetRange(list.Count - 5000, 5000);
            Data.Settings.Misc["AtelierSeen"] = string.Join(",", list.ToArray());
        }
    }
}
