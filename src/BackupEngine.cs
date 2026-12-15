// Sauvegardes chiffrées : quotidienne + a la fermeture, rotation 7 jours /
// 4 semaines / 12 mois, restauration vérifiée en un clic. Les archives sont
// chiffrées avec la cle maitresse du coffre.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Etabli
{
    public class BackupInfo
    {
        public string Path = "";
        public string Kind = "";
        public DateTime Date = DateTime.MinValue;
        public long Size = 0;
    }

    public static class BackupEngine
    {
        public const string Ext = AppInfo.BackupExt;

        public static string TargetFolder()
        {
            string f = Store.Data.Settings.BackupFolder;
            if (string.IsNullOrEmpty(f)) f = Store.BackupDir;
            return f;
        }

        // Créé une sauvegarde chiffrée et retourne son chemin. Autorisée en
        // mode lecture seule (spec §9 : l'export et la sauvegarde restent
        // toujours possibles, jamais de données verrouillées).
        public static string CreateBackup(string folder, string kind)
        {
            Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string name = kind + "-" + stamp + Ext;
            string path = Path.Combine(folder, name);
            int dup = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(folder, kind + "-" + stamp + "-" + dup + Ext);
                dup++;
            }

            // Premiere passe : collecter uniquement les entrees disponibles
            // sur disque (un fichier absent ne doit jamais fausser le compteur
            // d'entetes, sinon l'archive serait illisible a la restauration).
            List<string> names = new List<string>();
            List<byte[]> blobs = new List<byte[]>();
            names.Add("data");
            blobs.Add(File.ReadAllBytes(Store.ContainerPath));
            foreach (FichierRef f in (Store.Data.Fichiers ?? new List<FichierRef>()))
            {
                string fp = Store.FilePath(f);
                if (File.Exists(fp))
                {
                    names.Add("files/" + f.StorageKey);
                    blobs.Add(File.ReadAllBytes(fp));
                }
            }
            // archives annuelles chiffrees (archive-AAAA.etdb), lecture seule
            foreach (string arch in Directory.GetFiles(Store.DataDir, "archive-*.etdb"))
            {
                names.Add("archives/" + Path.GetFileName(arch));
                blobs.Add(File.ReadAllBytes(arch));
            }

            MemoryStream plain = new MemoryStream();
            using (BinaryWriter w = new BinaryWriter(plain))
            {
                w.Write(new byte[] { (byte)'E', (byte)'T', (byte)'A', (byte)'R', (byte)'C', (byte)'H', (byte)'1' });
                w.Write(names.Count);
                for (int i = 0; i < names.Count; i++) WriteEntry(w, names[i], blobs[i]);
            }
            byte[] boxed = AesBox.Encrypt(Vault.MasterKey, plain.ToArray());
            Store.AtomicWrite(path, boxed);
            return path;
        }

        private static void WriteEntry(BinaryWriter w, string name, byte[] data)
        {
            byte[] nameBytes = Encoding.UTF8.GetBytes(name);
            w.Write((ushort)nameBytes.Length);
            w.Write(nameBytes);
            w.Write(data.Length);
            w.Write(data);
        }

        public static void Rotate(string folder)
        {
            if (!Directory.Exists(folder)) return;
            RotateKind(folder, "daily", 7);
            RotateKind(folder, "weekly", 4);
            RotateKind(folder, "monthly", 12);
        }

        private static void RotateKind(string folder, string kind, int keep)
        {
            List<string> files = Directory.GetFiles(folder, kind + "-*" + Ext).OrderByDescending(f => f).ToList();
            for (int i = keep; i < files.Count; i++)
            {
                try { File.Delete(files[i]); } catch { }
            }
        }

        public static List<BackupInfo> ListBackups(string folder)
        {
            List<BackupInfo> list = new List<BackupInfo>();
            if (!Directory.Exists(folder)) return list;
            foreach (string path in Directory.GetFiles(folder, "*" + Ext).OrderByDescending(f => f))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                BackupInfo b = new BackupInfo();
                b.Path = path;
                b.Kind = name.Contains("-") ? name.Substring(0, name.IndexOf('-')) : "manuel";
                b.Size = new FileInfo(path).Length;
                try { b.Date = DateTime.ParseExact(name.Substring(name.LastIndexOf('-') + 1), "yyyyMMdd-HHmmss", null); }
                catch { b.Date = File.GetLastWriteTime(path); }
                list.Add(b);
            }
            return list;
        }

        // Sauvegarde de sécurité pre-restauration, puis restauration vérifiée.
        public static void Restore(string backupPath)
        {
            byte[] boxed = File.ReadAllBytes(backupPath);
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain))
                throw new Exception("Cette sauvegarde ne peut pas etre ouverte (cle inconnue ou archive alteree).");
            Dictionary<string, byte[]> entries = ReadArchive(plain);

            // vérification d'integrite avant tout remplacement
            if (!entries.ContainsKey("data")) throw new Exception("Archive de sauvegarde incomplete.");
            byte[] containerBytes = entries["data"];
            byte[] check;
            if (!AesBox.TryDecrypt(Vault.MasterKey, containerBytes, out check))
                throw new Exception("La vérification d'integrite de la sauvegarde a échoué.");

            // sécurité : snapshot de l'etat actuel
            try { CreateBackup(TargetFolder(), "manual"); } catch { }

            // remplacement atomique du conteneur
            Store.AtomicWrite(Store.ContainerPath, containerBytes);
            Directory.CreateDirectory(Store.FilesDir);
            foreach (KeyValuePair<string, byte[]> kv in entries)
            {
                if (kv.Key.StartsWith("files/"))
                    Store.AtomicWrite(Path.Combine(Store.FilesDir, kv.Key.Substring(6)), kv.Value);
                else if (kv.Key.StartsWith("archives/"))
                    Store.AtomicWrite(Path.Combine(Store.DataDir, kv.Key.Substring(9)), kv.Value);
            }
            Store.SweepOrphanFiles();
        }

        public static Dictionary<string, byte[]> ReadArchive(byte[] plain)
        {
            Dictionary<string, byte[]> entries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (BinaryReader r = new BinaryReader(new MemoryStream(plain)))
            {
                byte[] magic = r.ReadBytes(7);
                if (magic.Length != 7 || magic[0] != 'E' || magic[1] != 'T' || magic[2] != 'A' || magic[3] != 'R' || magic[4] != 'C' || magic[5] != 'H' || magic[6] != '1')
                    throw new Exception("Format d'archive inconnu.");
                int count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    ushort nameLen = r.ReadUInt16();
                    string name = Encoding.UTF8.GetString(r.ReadBytes(nameLen));
                    int len = r.ReadInt32();
                    entries[name] = r.ReadBytes(len);
                }
            }
            return entries;
        }

        // Une sauvegarde hebdomadaire doit-elle etre créée le jour donne ?
        // (lundi) ; mensuelle : le 1er du mois ; quotidienne : chaque jour.
        public static bool ShouldRun(string kind, DateTime now, string last)
        {
            string today = now.ToString("yyyy-MM-dd");
            if (last == today) return false;
            if (kind == "weekly") return now.DayOfWeek == DayOfWeek.Monday;
            if (kind == "monthly") return now.Day == 1;
            return true;   // daily
        }

        // Sauvegardes planifiees, appelees au démarrage : quotidienne,
        // hebdomadaire le lundi, mensuelle le 1er du mois.
        public static void MaybeScheduled(DateTime now)
        {
            try
            {
                if (Store.ReadOnlyMode || !Vault.Unlocked) return;
                string today = now.ToString("yyyy-MM-dd");
                string folder = TargetFolder();
                bool changed = false;
                if (Store.Data.Settings.LastDailyBackup != today)
                {
                    CreateBackup(folder, "daily");
                    Store.Data.Settings.LastDailyBackup = today;
                    changed = true;
                }
                if (ShouldRun("weekly", now, Store.Data.Settings.LastWeeklyBackup))
                {
                    CreateBackup(folder, "weekly");
                    Store.Data.Settings.LastWeeklyBackup = today;
                    changed = true;
                }
                if (ShouldRun("monthly", now, Store.Data.Settings.LastMonthlyBackup))
                {
                    CreateBackup(folder, "monthly");
                    Store.Data.Settings.LastMonthlyBackup = today;
                    changed = true;
                }
                Rotate(folder);
                if (changed) Store.Save();
            }
            catch { }
        }

        // Archives chiffrées creees AVANT un effacement RGPD : elles
        // contiennent encore le dossier efface. L'oubli n'est total qu'une
        // fois ces archives supprimees (ou remplacees par une sauvegarde
        // post-effacement, les anciennes restant a supprimer).
        public static List<BackupInfo> BackupsBefore(string folder, DateTime eraseUtc)
        {
            List<BackupInfo> res = new List<BackupInfo>();
            foreach (BackupInfo b in ListBackups(folder))
            {
                if (b.Date.ToUniversalTime() < eraseUtc) res.Add(b);
            }
            return res;
        }

        // Suppression sécurisée d'une archive (ecrasement + suppression).
        public static void SecureDeleteBackup(string path)
        {
            Store.SecureDelete(path);
        }

        // Sauvegarde créée après un effacement RGPD : archive propre,
        // hors rotation automatique (elle ne doit pas disparaitre).
        public static string CreatePostEraseBackup(string folder)
        {
            return CreateBackup(folder, "postgdpr");
        }

        // Sauvegarde quotidienne (une seule par jour, appelee au démarrage).
        public static void MaybeDaily()
        {
            MaybeScheduled(DateTime.Now);
        }

        public static void OnExit()
        {
            try
            {
                if (!Store.Data.Settings.BackupOnExit) return;
                if (Store.ReadOnlyMode || !Vault.Unlocked) return;
                MaybeDaily();
            }
            catch { }
        }
    }
}
