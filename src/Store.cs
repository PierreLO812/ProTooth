// Établi — AGPL-3.0
// Persistance chiffree : conteneur AES-256-CBC + HMAC-SHA256 (data.etdb),
// coffre de cle, fichiers chiffres (files\), audit chaine par empreinte,
// RBAC au niveau des donnees, verrou mono-ecrivain (writer.lock) pour NAS.
// Adapté de ToothVibe 1.1.2 (AGPL-3.0) pour le domaine laboratoire.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace Etabli
{
    public class ReadOnlyException : Exception
    {
        public ReadOnlyException(string message) : base(message) { }
    }

    public class RecoveryCandidate
    {
        public string Path = "";
        public string Kind = "";
        public DateTime Date = DateTime.MinValue;
        public long Size = 0;
        public bool IsContainerFile = false;
    }

    // Racine des donnees persistees (serialisees en JSON puis chiffrees).
    public class AppData
    {
        public int Version = Store.ContainerVersion;
        public LabSettings Settings = new LabSettings();
        public List<User> Users = new List<User>();
        public List<Client> Clients = new List<Client>();
        public List<Prescripteur> Prescripteurs = new List<Prescripteur>();
        public List<Patient> Patients = new List<Patient>();
        public List<Produit> Produits = new List<Produit>();
        public List<TarifClient> TarifsClient = new List<TarifClient>();
        public List<PalierRemise> Paliers = new List<PalierRemise>();
        public List<Kit> Kits = new List<Kit>();
        public List<ModeleEtape> ModelesEtape = new List<ModeleEtape>();
        public List<Travail> Travaux = new List<Travail>();
        public List<LigneTravail> Lignes = new List<LigneTravail>();
        public List<Tache> Taches = new List<Tache>();
        public List<Materiau> Materiaux = new List<Materiau>();
        public List<Lot> Lots = new List<Lot>();
        public List<MouvementStock> Mouvements = new List<MouvementStock>();
        public List<UtilisationLot> Utilisations = new List<UtilisationLot>();
        public List<Declaration> Declarations = new List<Declaration>();
        public List<FichierRef> Fichiers = new List<FichierRef>();
        public List<BonLivraison> Bons = new List<BonLivraison>();
        public List<Tournee> Tournees = new List<Tournee>();
        public List<Facture> Factures = new List<Facture>();
        public List<Reglement> Reglements = new List<Reglement>();
        public List<Incident> Incidents = new List<Incident>();
        public List<AuditEntry> Audit = new List<AuditEntry>();
        public List<EchangePaquet> Echanges = new List<EchangePaquet>();
        public List<IndexTravail> IndexArchives = new List<IndexTravail>();
        public ExchangeIdentity Identity;             // null = pas encore generee
        public List<AtelierOperator> AtelierOperators = new List<AtelierOperator>();
        public List<WorkspaceState> Workspaces = new List<WorkspaceState>();
        public Dictionary<string, int> Seq = new Dictionary<string, int>();   // numerotation par prefixe+annee
        // 1.1.0 : toute cle racine inconnue d'une version anterieure est
        // conservee ici (valeur JSON brute) : une migration ne supprime rien.
        public Dictionary<string, string> UnknownKeys = new Dictionary<string, string>();
    }

    // Configuration de demarrage (non sensible, non chiffree) : emplacement
    // du dossier de donnees (local ou NAS \\NAS\Etabli).
    public static class Boot
    {
        public static string RootDir;       // %APPDATA%\Etabli
        public static string DataFolder;    // dossier reel des donnees chiffrees

        public static string CfgPath { get { return Path.Combine(RootDir, "boot.cfg"); } }

        public static void Load()
        {
            // RootDir peut deja etre fixe (chemin de donnees dedie) : il n'est
            // remplace par defaut qu'au demarrage ordinaire.
            if (string.IsNullOrEmpty(RootDir)) RootDir = AppInfo.DefaultRootDir();
            try { Directory.CreateDirectory(RootDir); } catch { }
            DataFolder = RootDir;
            if (!File.Exists(CfgPath)) { Save(); return; }
            try
            {
                foreach (string line in File.ReadAllLines(CfgPath))
                {
                    string l = line.Trim();
                    if (l.Length == 0 || l.StartsWith("#") || l.StartsWith("'")) continue;
                    int eq = l.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = l.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = l.Substring(eq + 1).Trim();
                    if (key == "datafolder") DataFolder = val;
                }
            }
            catch { }
        }

        public static void Save()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Etabli - configuration de demarrage (emplacement des donnees chiffrees).");
            sb.AppendLine("# Ce fichier ne contient aucune donnee patient.");
            sb.AppendLine("datafolder=" + DataFolder);
            string tmp = CfgPath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
            if (File.Exists(CfgPath))
            {
                try { File.Replace(tmp, CfgPath, null); }
                catch
                {
                    try { File.Copy(tmp, CfgPath, true); File.Delete(tmp); } catch { }
                }
            }
            else
            {
                try { File.Move(tmp, CfgPath); }
                catch { try { File.Copy(tmp, CfgPath, true); File.Delete(tmp); } catch { } }
            }
        }

        // Parse --root <dossier> ou --root=<dossier> depuis les arguments CLI (m7).
        public static string ParseRootArg(string[] args)
        {
            if (args == null) return "";
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.IsNullOrEmpty(a)) continue;
                if (string.Equals(a, "--root", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return CleanRootPath(args[i + 1]);
                }
                if (a.StartsWith("--root=", StringComparison.OrdinalIgnoreCase))
                {
                    return CleanRootPath(a.Substring(7));
                }
            }
            return "";
        }

        private static string CleanRootPath(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
                s = s.Substring(1, s.Length - 2).Trim();
            return s;
        }

        // Applique --root si present, cree le dossier s'il n'existe pas.
        public static bool ApplyRootArg(string[] args)
        {
            string r = ParseRootArg(args);
            if (r.Length == 0) return false;
            string full = Path.GetFullPath(r);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
            RootDir = full;
            return true;
        }

        // Diagnostic pur de l'etat de demarrage d'un dossier de donnees (B3).
        public static BootStartupState StartupState(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return BootStartupState.Wizard;
            string keyPath = Vault.KeyPathFor(dir);
            string dbPath = Path.Combine(dir, AppInfo.ContainerFile);
            bool hasKey = File.Exists(keyPath);
            bool hasDb = File.Exists(dbPath);
            if (!hasKey)
            {
                // Si un conteneur existe sans cle, ne jamais proposer l'assistant
                // (qui risquerait d'ecraser des donnees existantes).
                return hasDb ? BootStartupState.Unlock : BootStartupState.Wizard;
            }
            if (!hasDb)
            {
                // key.etk seul sans data.etdb : assistant interrompu avant Finish.
                return BootStartupState.IncompleteInstall;
            }
            // Les deux existent : on verifie si le conteneur est lisible et sans utilisateur.
            byte[] mk = Vault.TryPeekMasterKey(dir);
            if (mk == null) return BootStartupState.Unlock;
            try
            {
                int userCount;
                if (Store.TryPeekUserCount(mk, dbPath, out userCount) && userCount == 0)
                    return BootStartupState.IncompleteInstall;
                return BootStartupState.Unlock;
            }
            finally
            {
                Array.Clear(mk, 0, mk.Length);
            }
        }

        // Renomme key.etk (et un eventuel data.etdb vide) sans jamais supprimer (B3).
        public static string ArchiveIncompleteKey(string dir)
        {
            string stamp = Clock.Now().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string keyPath = Vault.KeyPathFor(dir);
            string archivedKey = "";
            if (File.Exists(keyPath))
            {
                archivedKey = UniqueArchivePath(keyPath, ".inachevee-" + stamp);
                File.Move(keyPath, archivedKey);
            }
            string dbPath = Path.Combine(dir, AppInfo.ContainerFile);
            if (File.Exists(dbPath))
            {
                string archivedDb = UniqueArchivePath(dbPath, ".inachevee-" + stamp);
                File.Move(dbPath, archivedDb);
            }
            return archivedKey;
        }

        private static string UniqueArchivePath(string path, string suffix)
        {
            string candidate = path + suffix;
            int n = 2;
            while (File.Exists(candidate))
            {
                candidate = path + suffix + "-" + n;
                n++;
            }
            return candidate;
        }
    }

    public enum BootStartupState
    {
        Wizard,
        Unlock,
        IncompleteInstall
    }

    // Le Store est 'partial' : chaque module ajoute ses methodes dans son
    // propre fichier (StoreClients, StoreWork, ...), en une seule classe
    // verifiee par les tests.
    public static partial class Store
    {
        // Versions du conteneur : 1 = 1.0.0 a 1.0.4, 2 = 1.1.0.
        public const int ContainerVersion = 2;

        public static AppData Data;
        public static User CurrentUser;
        public static string DataDir;

        public static int UpgradedFromOlder = 0;
        public static bool UnreadableContainer;
        public static bool WritesBlocked;
        public static string WritesBlockedReason = "";
        public static bool ReadOnlyMode { get { return WritesBlocked || LicenseState.ReadOnly; } }

        private static JavaScriptSerializer _json;
        private static List<string> _tempFiles = new List<string>();
        private static bool _warnedBlocked;

        static Store()
        {
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = int.MaxValue;
            Data = new AppData();
        }

        public static string ContainerPath { get { return Path.Combine(DataDir, AppInfo.ContainerFile); } }
        public static string FilesDir { get { return Path.Combine(DataDir, "files"); } }
        public static string BackupDir { get { return Path.Combine(DataDir, "backups"); } }
        public static string EventsDir { get { return Path.Combine(DataDir, "events"); } }
        public static string TempDir
        {
            get
            {
                string d = Path.Combine(DataDir, "tmp");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }

        public static string NewId() { return Guid.NewGuid().ToString("D"); }
        public static string NowISO() { return Clock.Iso(); }

        // ---------------- RBAC : enforcement au niveau donnees ----------------

        public static bool RoleCan(string role, string perm)
        {
            if (role == "gerant") return true;
            switch (perm)
            {
                case "clients.read":
                case "work.read":
                case "files.read":
                case "materials.read":
                case "mdr.read":
                case "stats.read":
                    return role == "secretariat" || role == "technicien" || role == "lecture";
                case "billing.read":
                    return role == "secretariat" || role == "lecture";
                case "clients.write":
                case "work.create":
                case "work.cancel":
                case "exchange.import":
                case "exchange.export":
                case "backup.run":
                    return role == "secretariat";
                // le technicien edite et fait avancer le travail jusqu'au
                // controle (SetWorkStatus borne ensuite) et prepare les BL
                case "work.edit":
                case "work.status":
                case "delivery.write":
                    return role == "secretariat" || role == "technicien";
                case "files.write":
                    return role == "secretariat" || role == "technicien";
                case "prod.plan":
                case "prod.run":
                case "lots.use":
                    return role == "technicien";
                case "mdr.generate":
                    return role == "technicien";
                case "billing.invoice":
                case "billing.pay":
                    return role == "secretariat";
                default:
                    return false;
            }
        }

        public static bool Can(string perm)
        {
            if (CurrentUser == null) return false;
            return RoleCan(CurrentUser.Role, perm);
        }

        public static void EnsureCan(string perm)
        {
            if (CurrentUser == null) throw new Exception("Aucune session ouverte.");
            if (!RoleCan(CurrentUser.Role, perm))
                throw new Exception("Votre rôle (" + RoleLabel(CurrentUser.Role) + ") ne permet pas cette action (" + perm + ").");
            EnsureWritable(perm);
        }

        public static string RoleLabel(string role)
        {
            if (role == "gerant") return "gérant";
            if (role == "secretariat") return "secrétariat";
            if (role == "technicien") return "technicien";
            if (role == "lecture") return "lecture seule";
            return role;
        }

        public static void EnsureWritable(string action)
        {
            if (UnreadableContainer)
                throw new InvalidOperationException("Conteneur illisible : écriture interdite pour protéger vos données existantes.");
            if (LicenseState.ClockAhead)
                throw new ReadOnlyException(!string.IsNullOrEmpty(LicenseState.ClockAheadMessage)
                    ? LicenseState.ClockAheadMessage
                    : "Horloge système en avance : écriture refusée.");
            if (LicenseState.ReadOnly)
                throw new ReadOnlyException("Licence expirée — vos données restent accessibles et exportables ; renouvelez votre licence pour écrire (Paramètres > Licence).");
            if (WritesBlocked)
                throw new Exception("Dossier de données verrouillé par un autre poste (" + WritesBlockedReason + "). " +
                    "Établi est en lecture seule sur ce poste. Reprenez la main quand l'autre poste ferme Établi.");
        }

        // ---------------- chargement / sauvegarde chiffres ----------------

        internal static bool TryPeekUserCount(byte[] masterKey, string dbPath, out int userCount)
        {
            userCount = -1;
            try
            {
                if (masterKey == null || masterKey.Length != 32 || !File.Exists(dbPath)) return false;
                byte[] boxed = File.ReadAllBytes(dbPath);
                byte[] plain;
                if (!AesBox.TryDecrypt(Vault.MasterKey != null ? masterKey : masterKey, boxed, out plain)) return false;
                string text = Encoding.UTF8.GetString(plain);
                AppData d = FastJsonReader.Deserialize<AppData>(text);
                if (d == null) return false;
                userCount = d.Users != null ? d.Users.Count : 0;
                return true;
            }
            catch { return false; }
        }

        public static List<RecoveryCandidate> ListRecoveryCandidates()
        {
            List<RecoveryCandidate> list = new List<RecoveryCandidate>();
            if (string.IsNullOrEmpty(DataDir) || !Directory.Exists(DataDir)) return list;
            string bak = ContainerPath + ".bak";
            if (File.Exists(bak))
            {
                FileInfo fi = new FileInfo(bak);
                list.Add(new RecoveryCandidate { Path = bak, Kind = "instantané (.bak)", Date = fi.LastWriteTime, Size = fi.Length, IsContainerFile = true });
            }
            try
            {
                foreach (string c in Directory.GetFiles(DataDir, AppInfo.ContainerFile + ".corrupt-*").OrderByDescending(x => x))
                {
                    FileInfo fi = new FileInfo(c);
                    list.Add(new RecoveryCandidate { Path = c, Kind = "copie endommagée", Date = fi.LastWriteTime, Size = fi.Length, IsContainerFile = true });
                }
            }
            catch { }
            // 1.1.0 : copies de securite creees avant une migration de version.
            try
            {
                foreach (string c in Directory.GetFiles(DataDir, AppInfo.ContainerFile + ".premigration-*").OrderByDescending(x => x))
                {
                    FileInfo fi = new FileInfo(c);
                    list.Add(new RecoveryCandidate { Path = c, Kind = "copie avant mise à niveau", Date = fi.LastWriteTime, Size = fi.Length, IsContainerFile = true });
                }
            }
            catch { }
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] dirs = new string[] { BackupDir, Data != null && Data.Settings != null ? Data.Settings.BackupFolder : "" };
            foreach (string bd in dirs)
            {
                if (string.IsNullOrEmpty(bd) || !Directory.Exists(bd)) continue;
                try
                {
                    foreach (BackupInfo b in BackupEngine.ListBackups(bd))
                    {
                        if (seen.Add(b.Path))
                        {
                            list.Add(new RecoveryCandidate
                            {
                                Path = b.Path,
                                Kind = "sauvegarde (" + b.Kind + ")",
                                Date = b.Date,
                                Size = b.Size,
                                IsContainerFile = false
                            });
                        }
                    }
                }
                catch { }
            }
            return list;
        }

        public static void Load()
        {
            if (!Vault.Unlocked) throw new InvalidOperationException("Le coffre de clé n'est pas ouvert.");
            UnreadableContainer = false;
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(FilesDir);

            if (File.Exists(ContainerPath))
            {
                if (LoadContainer(ContainerPath)) return;
                if (File.Exists(ContainerPath + ".bak"))
                {
                    if (LoadContainer(ContainerPath + ".bak"))
                    {
                        Audit("data.recovered", "labo", "", "Fichier de données endommagé : dernière sauvegarde saine restaurée automatiquement.");
                        using (SystemWrite("data.recovered")) Save();
                        return;
                    }
                }
                // M9 : conteneur illisible (avec ou sans sauvegarde) -> jamais d'ecrasement,
                // une seule copie .corrupt-<horodatage>
                UnreadableContainer = true;
                string broken = "";
                try
                {
                    string[] existing = Directory.GetFiles(DataDir, AppInfo.ContainerFile + ".corrupt-*");
                    if (existing.Length == 0)
                    {
                        broken = ContainerPath + ".corrupt-" + Clock.Now().ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
                        File.Copy(ContainerPath, broken, false);
                    }
                    else
                    {
                        broken = existing[0];
                    }
                }
                catch { }
                List<BackupInfo> archives = null;
                try { archives = BackupEngine.ListBackups(BackupDir); } catch { }
                if (archives != null && archives.Count > 0)
                {
                    Alert("Le fichier de données chiffré n'a pas pu être lu (fichier endommagé ou clé invalide).\n" +
                        "Une copie de secours a été conservée :\n" + broken +
                        "\n\nDes archives de sauvegarde chiffrées existent : Établi va vous proposer de restaurer une sauvegarde.\n" +
                        "Aucune donnée existante n'a été écrasée.");
                }
                else
                {
                    Alert("Le fichier de données chiffré n'a pas pu être lu (fichier endommagé ou clé invalide).\n" +
                        "Une copie de secours a été conservée :\n" + broken +
                        "\n\nAucune donnée existante n'a été écrasée. Restaurez une sauvegarde externe avant de reprendre.");
                }
                Data = new AppData();
                TouchData();
                return;
            }

            Data = new AppData();
            TouchData();
            Save();
        }

        private static bool LoadContainer(string path)
        {
            try
            {
                byte[] boxed = File.ReadAllBytes(path);
                byte[] plain;
                if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain)) return false;
                string json = Encoding.UTF8.GetString(plain);
                AppData loaded = FastJsonReader.Deserialize<AppData>(json);
                if (loaded == null) return false;
                Data = loaded;
                EnsureClientCodes();
                TouchData();
                _searchIndex = BuildSearchIndex();
                if (Data.Version > ContainerVersion)
                {
                    WritesBlocked = true;
                    WritesBlockedReason = "conteneur écrit par une version plus récente d'Établi";
                    Alert("Ces données ont été écrites par une version plus récente d'Établi.\n\n" +
                        "Ce poste passe en LECTURE SEULE : mettez à jour l'application sur ce poste\n" +
                        "avant toute modification, puis fermez et rouvrez Établi.");
                    return true;
                }
                if (Data.Version < ContainerVersion)
                {
                    // 1.1.0 : copie de securite AVANT toute migration. Si elle
                    // echoue, on ne migre pas et le poste passe en lecture seule :
                    // le fichier de donnees reste intact sur le disque.
                    if (!CreatePreMigrationBackup(path))
                    {
                        Alert("Avant la mise à niveau de vos données, Établi n'a pas pu créer la copie de sécurité prévue.\n" +
                              "Le fichier de données reste inchangé et ce poste passe en LECTURE SEULE.\n" +
                              "Vérifiez l'espace disponible et les droits d'écriture sur le dossier de données,\n" +
                              "puis fermez et rouvrez Établi.");
                        WritesBlocked = true;
                        WritesBlockedReason = "copie de sécurité avant mise à niveau impossible à créer";
                        return true;
                    }
                    // 1.1.0 : conserver toute cle racine inconnue de l'ancienne
                    // version, puis migrer ; une migration ne supprime jamais rien.
                    if (Data.UnknownKeys == null) Data.UnknownKeys = new Dictionary<string, string>();
                    CaptureUnknownKeys(json);
                    try
                    {
                        UpgradedFromOlder = Data.Version < 1 ? 1 : Data.Version;
                        Migrate(Data.Version);
                        Data.Version = ContainerVersion;
                    }
                    catch (Exception)
                    {
                        Alert("La mise à niveau de vos données a échoué (conteneur illisible ou endommagé).\n" +
                              "Aucune donnée n'a été écrasée : le fichier de données reste inchangé sur le disque,\n" +
                              "et la copie de sécurité créée avant la tentative est conservée.\n" +
                              "Fermez Établi, puis envoyez le journal au support pour être aidé.");
                        UnreadableContainer = true;
                        return false;
                    }
                }
                return true;
            }
            catch { return false; }
        }

        // 1.1.0 : copie horodatee du conteneur dans le meme dossier, nom ASCII,
        // AVANT toute migration. Une copie existante n'est jamais remplacee
        // (ouvertures repetees d'un conteneur pas encore re-enregistre) et le
        // conteneur de secours .bak n'est pas recopie.
        private static bool CreatePreMigrationBackup(string path)
        {
            try
            {
                if (!string.Equals(Path.GetFullPath(path), Path.GetFullPath(ContainerPath), StringComparison.OrdinalIgnoreCase))
                    return true;
                string dir = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
                if (Directory.GetFiles(dir, Path.GetFileName(path) + ".premigration-*").Length > 0)
                    return true;
                string stamp = Clock.Now().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
                string target = Path.Combine(dir, Path.GetFileName(path) + ".premigration-" + stamp);
                int n = 2;
                while (File.Exists(target))
                {
                    target = Path.Combine(dir, Path.GetFileName(path) + ".premigration-" + stamp + "-" + n);
                    n++;
                }
                File.Copy(path, target, false);
                return File.Exists(target);
            }
            catch { return false; }
        }

        // 1.1.0 : membres racine connus d'AppData, pour reconnaitre l'inconnu.
        private static HashSet<string> _appDataMembers;

        private static HashSet<string> AppDataMembers()
        {
            if (_appDataMembers != null) return _appDataMembers;
            HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
            foreach (System.Reflection.FieldInfo f in typeof(AppData).GetFields(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                set.Add(f.Name);
            foreach (System.Reflection.PropertyInfo p in typeof(AppData).GetProperties(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                set.Add(p.Name);
            _appDataMembers = set;
            return set;
        }

        // 1.1.0 : capture toute cle racine inconnue d'une version anterieure
        // (valeur JSON brute) afin qu'aucune donnee ne soit perdue a la
        // migration ; la valeur est re-emise telle quelle a chaque sauvegarde.
        internal static void CaptureUnknownKeys(string json)
        {
            if (string.IsNullOrEmpty(json) || Data == null) return;
            if (Data.UnknownKeys == null) Data.UnknownKeys = new Dictionary<string, string>();
            HashSet<string> known = AppDataMembers();
            int n = json.Length;
            int i = 0;
            while (i < n && json[i] != '{') i++;
            if (i >= n) return;
            i++;
            while (i < n)
            {
                while (i < n && (char.IsWhiteSpace(json[i]) || json[i] == ',')) i++;
                if (i >= n || json[i] == '}') break;
                if (json[i] != '"') break;          // format inattendu : on ne touche a rien
                int nameStart = i + 1;
                int nameEnd = ReadJsonString(json, nameStart);
                if (nameEnd < 0) return;
                string name = json.Substring(nameStart, nameEnd - nameStart);
                i = nameEnd + 1;
                while (i < n && char.IsWhiteSpace(json[i])) i++;
                if (i >= n || json[i] != ':') return;
                i++;
                while (i < n && char.IsWhiteSpace(json[i])) i++;
                if (i >= n) return;
                int valueStart = i;
                int valueEnd = ReadJsonValue(json, i);
                if (valueEnd < 0 || valueEnd <= valueStart) return;
                if (!known.Contains(name) && !Data.UnknownKeys.ContainsKey(name))
                    Data.UnknownKeys[name] = json.Substring(valueStart, valueEnd - valueStart);
                i = valueEnd;
            }
        }

        // Index du guillemet fermant d'une chaine JSON echappee, -1 si rompue.
        private static int ReadJsonString(string s, int start)
        {
            int i = start;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '\\') { i += 2; continue; }
                if (c == '"') return i;
                i++;
            }
            return -1;
        }

        // Fin d'une valeur JSON (chaine, nombre, mot-cle, objet, tableau).
        private static int ReadJsonValue(string s, int start)
        {
            if (start >= s.Length) return -1;
            if (s[start] == '"') return ReadJsonString(s, start + 1) + 1;
            int i = start;
            if (s[i] == '{' || s[i] == '[')
            {
                char open = s[i];
                char close = open == '{' ? '}' : ']';
                int depth = 0;
                while (i < s.Length)
                {
                    char c = s[i];
                    if (c == '"')
                    {
                        int e = ReadJsonString(s, i + 1);
                        if (e < 0) return -1;
                        i = e + 1;
                        continue;
                    }
                    if (c == open) depth++;
                    else if (c == close)
                    {
                        depth--;
                        if (depth == 0) return i + 1;
                    }
                    i++;
                }
                return -1;
            }
            while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']' && !char.IsWhiteSpace(s[i])) i++;
            return i;
        }

        // Migrations ascendantes : Migrate(from) fait passer un conteneur de
        // la version 'from' a la version courante. Chaque etape est
        // IDEMPOTENTE : la relancer ne change rien. v1 = 1.0.0 a 1.0.4,
        // v2 = 1.1.0 (conteneur 1.0.x : sauvegarde pre-migration + cles
        // inconnues conservees, aucun champ existant n'est retire ni ecrase).
        public static void Migrate(int from)
        {
            if (from < 2) MigrateV1ToV2();
        }

        // v1 -> v2 : les nouveaux membres recoivent leur valeur par defaut a
        // la deserialisation (tout nouveau champ reste facultatif a la
        // lecture) ; on garantit juste que les conteneurs obligatoires
        // existent, sans jamais ecraser une valeur deja presente.
        private static void MigrateV1ToV2()
        {
            if (Data == null) Data = new AppData();
            if (Data.UnknownKeys == null) Data.UnknownKeys = new Dictionary<string, string>();
            if (Data.Settings == null) Data.Settings = new LabSettings();
            if (Data.Seq == null) Data.Seq = new Dictionary<string, int>();
            if (Data.Settings.StationClocks == null)
                Data.Settings.StationClocks = new Dictionary<string, string>();
        }

        internal static bool LastSaveSucceeded;

        [ThreadStatic]
        private static int _systemWriteDepth;

        [ThreadStatic]
        private static int _readOnlyProbeDepth;

        internal static bool IsReadOnlyProbe
        {
            get { return _readOnlyProbeDepth > 0; }
        }

        private sealed class ReadOnlyProbeScope : IDisposable
        {
            private bool _disposed;
            public void Dispose()
            {
                if (!_disposed)
                {
                    _disposed = true;
                    if (_readOnlyProbeDepth > 0) _readOnlyProbeDepth--;
                }
            }
        }

        internal static IDisposable ReadOnlyProbe()
        {
            _readOnlyProbeDepth++;
            return new ReadOnlyProbeScope();
        }

        private sealed class SystemWriteScope : IDisposable
        {
            private bool _disposed;
            public void Dispose()
            {
                if (!_disposed)
                {
                    _disposed = true;
                    if (_systemWriteDepth > 0) _systemWriteDepth--;
                }
            }
        }

        // Autorise une ecriture systeme limitee en mode lecture seule de licence
        // (M6 : compteurs de connexion, espace de travail, mot de passe personnel,
        // import/ancres de licence, sauvegardes).
        public static IDisposable SystemWrite(string reason)
        {
            _systemWriteDepth++;
            return new SystemWriteScope();
        }

        public static void Save()
        {
            LastSaveSucceeded = false;
            if (IsReadOnlyProbe) return;
            if (UnreadableContainer)
                throw new InvalidOperationException("Conteneur illisible : écriture interdite pour protéger vos données existantes.");
            if (LicenseState.ClockAhead)
            {
                if (!_warnedBlocked)
                {
                    _warnedBlocked = true;
                    if (!string.IsNullOrEmpty(LicenseState.ClockAheadMessage))
                        Alert(LicenseState.ClockAheadMessage);
                }
                return;
            }
            TouchData();
            if (WritesBlocked)
            {
                if (!_warnedBlocked)
                {
                    _warnedBlocked = true;
                    Alert("Le dossier de données est verrouillé par un autre poste.\n" +
                        "Vos dernières modifications restent en mémoire mais ne seront pas enregistrées.\n" +
                        "Ce message ne s'affichera qu'une fois par session.");
                }
                return;
            }
            if (!NasLock.EnsureStillWriter())
            {
                if (!_warnedBlocked)
                {
                    _warnedBlocked = true;
                    Alert("Ce poste a perdu le verrou d'écriture (mise en veille pendant qu'un autre\n" +
                        "poste travaillait). Établi passe en LECTURE SEULE : vos dernières\n" +
                        "modifications restent en mémoire mais ne peuvent pas être enregistrées.\n" +
                        "Fermez puis rouvrez l'application pour reprendre la main.");
                }
                return;
            }
            if (LicenseState.ReadOnly && _systemWriteDepth <= 0)
                throw new ReadOnlyException("Licence expirée — vos données restent accessibles et exportables");
            if (!Vault.Unlocked) return;
            if (Data != null && Data.Version > ContainerVersion) return;
            if (Data != null && Data.Settings != null && !LicenseState.ClockAhead && !LicenseState.ClockInconsistent)
            {
                if (Data.Settings.StationClocks == null)
                    Data.Settings.StationClocks = new Dictionary<string, string>();
                string sid = LicenseState.CurrentStationId();
                string todayIso = Clock.Now().Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                string prev;
                if (!Data.Settings.StationClocks.TryGetValue(sid, out prev) || string.CompareOrdinal(prev ?? "", todayIso) < 0)
                    Data.Settings.StationClocks[sid] = todayIso;
            }
            string json = FastJsonWriter.Serialize(Data);
            byte[] boxed = AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(json));
            try
            {
                AtomicWrite(ContainerPath, boxed);
                LastSaveSucceeded = true;
            }
            catch (IOException) { OnWriteFailure(); }
            catch (UnauthorizedAccessException) { OnWriteFailure(); }
        }

        private static void OnWriteFailure()
        {
            if (!WritesBlocked)
            {
                WritesBlocked = true;
                WritesBlockedReason = "écriture impossible sur le dossier de données";
                Alert("Le dossier de données n'est plus accessible en écriture (disque ou NAS débranché ?).\n\n" +
                      "Établi passe en LECTURE SEULE pour le reste de la session : vos dernières\n" +
                      "modifications restent en mémoire mais ne peuvent pas être enregistrées.\n" +
                      "Rebranchez le support puis utilisez Paramètres > Données pour reprendre la main.");
            }
        }

        // Ecriture atomique : temporaire, vidage sur disque, remplacement en
        // conservant l'ancienne version comme dernier instantane sain.
        public static void AtomicWrite(string path, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.WriteThrough))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(path))
            {
                try
                {
                    string bak = path + ".bak";
                    if (File.Exists(bak)) File.Delete(bak);
                    File.Replace(tmp, path, bak);
                }
                catch (IOException)
                {
                    File.Copy(tmp, path, true);
                    try { File.Delete(tmp); } catch { }
                }
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public static void AtomicWriteText(string path, string text)
        {
            AtomicWrite(path, Encoding.UTF8.GetBytes(text));
        }

        // Deplacement du dossier de donnees (disque local ou NAS).
        // Copie le coffre, le conteneur, les fichiers chiffres, les archives
        // annuelles et la licence, puis reecrit boot.cfg.
        public static void MoveDataFolder(string newFolder)
        {
            EnsureCan("settings.write");
            if (string.IsNullOrEmpty(newFolder)) throw new Exception("Dossier cible invalide.");
            if (!newFolder.StartsWith("\\\\") && !Path.IsPathRooted(newFolder))
                throw new Exception("Indiquez un chemin complet (ex : C:\\Etabli ou \\\\NAS\\Etabli).");
            Directory.CreateDirectory(newFolder);
            string targetFiles = Path.Combine(newFolder, "files");
            Directory.CreateDirectory(targetFiles);

            List<string> names = new List<string>();
            names.Add(Vault.KeyFileName);
            names.Add(AppInfo.ContainerFile);
            names.Add(AppInfo.ContainerFile + ".bak");
            names.Add(LicenseState.LicenseFileName);
            foreach (string name in names)
            {
                string src = Path.Combine(DataDir, name);
                if (File.Exists(src)) File.Copy(src, Path.Combine(newFolder, name), true);
            }
            if (Directory.Exists(FilesDir))
            {
                foreach (string f in Directory.GetFiles(FilesDir))
                    File.Copy(f, Path.Combine(targetFiles, Path.GetFileName(f)), true);
            }
            // archives annuelles chiffrees
            foreach (string f in Directory.GetFiles(DataDir, "archive-*.etdb"))
                File.Copy(f, Path.Combine(newFolder, Path.GetFileName(f)), true);

            byte[] boxed = File.ReadAllBytes(Path.Combine(newFolder, AppInfo.ContainerFile));
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain))
                throw new Exception("La vérification de la copie a échoué : le dossier cible est-il fiable ?");
            Boot.DataFolder = newFolder;
            // la session courante continue dans le nouveau dossier : sans ce
            // rappel, l'ecriture suivante repartirait dans l'ancien dossier
            Store.DataDir = newFolder;
            Vault.KeyFilePath = Vault.KeyPathFor(newFolder);
            Boot.Save();
        }

        // Ecrase un fichier avec des zeros puis le supprime.
        public static void SecureDelete(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                long len = new FileInfo(path).Length;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    byte[] zeros = new byte[4096];
                    long written = 0;
                    while (written < len)
                    {
                        int n = (int)Math.Min(zeros.Length, len - written);
                        fs.Write(zeros, 0, n);
                        written += n;
                    }
                    fs.Flush(true);
                }
            }
            catch { }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }

        // ---------------- fichiers chiffres (files\) ----------------

        public static string FilePath(FichierRef f) { return Path.Combine(FilesDir, f.StorageKey); }

        // Importe un fichier : chiffre dans files\<guid>, versionne (meme nom
        // = nouvelle version, ancienne conservee), refuse > 500 Mo.
        public static FichierRef ImportFile(string sourcePath, string travailId, string type, string nom)
        {
            EnsureCan("files.write");
            if (!File.Exists(sourcePath)) throw new Exception("Fichier introuvable : " + sourcePath);
            long len = new FileInfo(sourcePath).Length;
            if (len > 500L * 1024 * 1024)
                throw new Exception("Fichier trop volumineux (500 Mo maximum par pièce) : " + sourcePath);
            byte[] plain = File.ReadAllBytes(sourcePath);
            return ImportFileBytes(nom != null && nom.Length > 0 ? nom : Path.GetFileName(sourcePath),
                plain, travailId, type);
        }

        public static FichierRef ImportFileBytes(string nom, byte[] plain, string travailId, string type)
        {
            EnsureCan("files.write");
            if (plain == null) plain = new byte[0];
            if (plain.Length > 500L * 1024 * 1024)
                throw new Exception("Fichier trop volumineux (500 Mo maximum par pièce).");
            string sha = Sha256Hex(plain);

            // versionnement : meme nom pour le meme travail => nouvelle version
            List<FichierRef> same = Data.Fichiers.Where(f => f.TravailId == (travailId ?? "") &&
                string.Equals(f.Nom, nom, StringComparison.OrdinalIgnoreCase)).ToList();
            int version = same.Count > 0 ? same.Max(f => f.Version) + 1 : 1;

            FichierRef rec = new FichierRef();
            rec.Id = NewId();
            rec.TravailId = travailId ?? "";
            rec.Nom = nom;
            rec.Type = type;
            rec.TailleOctets = plain.Length;
            rec.Sha256 = sha;
            rec.Version = version;
            rec.StorageKey = Guid.NewGuid().ToString("N");
            rec.Utc = NowISO();
            rec.ParUser = CurrentUser != null ? CurrentUser.Id : "";
            AtomicWrite(FilePath(rec), AesBox.Encrypt(Vault.MasterKey, plain));
            Data.Fichiers.Add(rec);
            Audit("file.import", "fichier", rec.Id, "Pièce \"" + nom + "\" (version " + version + ", " +
                rec.TailleOctets + " octets, SHA-256 " + sha.Substring(0, 12) + "…)");
            Save();
            return rec;
        }

        public static byte[] ReadFileBytes(FichierRef f)
        {
            EnsureCan("files.read");
            string path = FilePath(f);
            if (!File.Exists(path)) throw new Exception("Fichier chiffré introuvable sur le disque : " + f.Nom);
            byte[] boxed = File.ReadAllBytes(path);
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain))
                throw new Exception("Fichier chiffré illisible : " + f.Nom);
            return plain;
        }

        // Dechiffre vers un fichier temporaire PRIVE (jamais en clair
        // ailleurs) ; nettoye par SweepTempDir.
        public static string MaterializeFile(FichierRef f)
        {
            EnsureCan("files.read");
            byte[] plain = ReadFileBytes(f);
            string ext = Path.GetExtension(f.Nom);
            if (ext == null || ext.Length == 0) ext = ".bin";
            string path = Path.Combine(TempDir, "view-" + Guid.NewGuid().ToString("N") + ext);
            File.WriteAllBytes(path, plain);
            _tempFiles.Add(path);
            return path;
        }

        public static void CleanupTempFiles()
        {
            foreach (string p in _tempFiles)
            {
                try { SecureDelete(p); } catch { }
            }
            _tempFiles.Clear();
        }

        // Nettoie tout le dossier temporaire (plantage, fin de session).
        public static void SweepTempDir()
        {
            try
            {
                if (!Directory.Exists(TempDir)) return;
                foreach (string f in Directory.GetFiles(TempDir))
                {
                    try { SecureDelete(f); } catch { }
                }
            }
            catch { }
            _tempFiles.Clear();
        }

        // Collecte les cles de stockage de toutes les pieces referencees :
        // conteneur principal U toutes les archives annuelles archive-*.etdb (B5).
        internal static HashSet<string> AllReferencedFileKeys()
        {
            HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Data != null && Data.Fichiers != null)
            {
                foreach (FichierRef f in Data.Fichiers)
                    if (!string.IsNullOrEmpty(f.StorageKey)) used.Add(f.StorageKey);
            }
            if (!string.IsNullOrEmpty(DataDir) && Directory.Exists(DataDir) && Vault.Unlocked && Vault.MasterKey != null)
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                foreach (string archPath in Directory.GetFiles(DataDir, "archive-*.etdb"))
                {
                    try
                    {
                        byte[] boxed = File.ReadAllBytes(archPath);
                        byte[] plain;
                        if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain)) continue;
                        ArchiveData ad = js.Deserialize<ArchiveData>(Encoding.UTF8.GetString(plain));
                        if (ad != null && ad.Fichiers != null)
                        {
                            foreach (FichierRef f in ad.Fichiers)
                                if (!string.IsNullOrEmpty(f.StorageKey)) used.Add(f.StorageKey);
                        }
                    }
                    catch { }
                }
            }
            return used;
        }

        // Supprime les blobs de files\ plus references par aucun FichierRef
        // ni par aucune archive annuelle archive-*.etdb, uniquement s'ils
        // ont plus de 24 h (B5 : filet de securite).
        public static void SweepOrphanFiles()
        {
            try
            {
                if (UnreadableContainer || !Vault.Unlocked) return;
                if (!Directory.Exists(FilesDir)) return;
                HashSet<string> used = AllReferencedFileKeys();
                DateTime cutoffUtc = DateTime.UtcNow.AddHours(-24);
                foreach (string path in Directory.GetFiles(FilesDir))
                {
                    string name = Path.GetFileName(path);
                    if (used.Contains(name)) continue;
                    DateTime mtime = File.GetLastWriteTimeUtc(path);
                    if (mtime > cutoffUtc) continue;
                    SecureDelete(path);
                }
            }
            catch { }
        }

        // Suppression d'une piece : refusee tant que la conservation MDR du
        // dossier court (invariant 8).
        public static void DeleteFile(FichierRef f, string motif)
        {
            EnsureCan("files.write");
            if (f == null) throw new Exception("Aucune pièce désignée.");
            if (!FileRetentionExpired(f))
                throw new Exception("Suppression refusée : cette pièce fait partie du dossier MDR d'un travail livré, " +
                    "conservé pendant la durée légale (Paramètres > Dossier MDR).");
            string path = FilePath(f);
            SecureDelete(path);
            Data.Fichiers.Remove(f);
            Audit("file.delete", "fichier", f.Id, "Pièce \"" + f.Nom + "\" supprimée. Motif : " + motif);
            Save();
        }

        public static bool FileRetentionExpired(FichierRef f)
        {
            if (string.IsNullOrEmpty(f.TravailId)) return true;
            Travail t = GetTravail(f.TravailId);
            if (t == null) return true;
            return WorkRetentionExpired(t);
        }

        public static string Sha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return Pbkdf2.Hex(sha.ComputeHash(data));
            }
        }

        public static string Sha256Hex(string text)
        {
            return Sha256Hex(Encoding.UTF8.GetBytes(text ?? ""));
        }

        // ---------------- alertes UI (file de messages) ----------------

        private static readonly object _alertsLock = new object();

        public static List<string> UiAlerts = new List<string>();

        public static void Alert(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            lock (_alertsLock)
            {
                if (UiAlerts == null) UiAlerts = new List<string>();
                if (!UiAlerts.Contains(message))
                    UiAlerts.Add(message);
            }
        }

        internal static void ClearAlerts()
        {
            lock (_alertsLock)
            {
                if (UiAlerts == null) UiAlerts = new List<string>();
                else UiAlerts.Clear();
            }
        }

        internal static void RemoveAlertsContaining(string fragment)
        {
            if (string.IsNullOrEmpty(fragment)) return;
            lock (_alertsLock)
            {
                if (UiAlerts == null) return;
                for (int i = UiAlerts.Count - 1; i >= 0; i--)
                {
                    if (UiAlerts[i] != null && UiAlerts[i].IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                        UiAlerts.RemoveAt(i);
                }
            }
        }

        internal static List<string> GetAlertsSnapshot()
        {
            lock (_alertsLock)
            {
                return UiAlerts != null ? new List<string>(UiAlerts) : new List<string>();
            }
        }

        // ---------------- utilisateurs ----------------

        public static string HashPassword(string password)
        {
            return Pbkdf2.HashPassword(password);
        }

        public static bool CheckPassword(string password, string stored)
        {
            string upgraded;
            return Pbkdf2.CheckPassword(password, stored, out upgraded);
        }

        public static List<User> Users() { return Data.Users.Where(u => u.Actif).ToList(); }

        public static User FindUser(string login)
        {
            return Data.Users.FirstOrDefault(u => u.Actif &&
                string.Equals(u.Login, login, StringComparison.OrdinalIgnoreCase));
        }

        public static User CreateUser(string login, string displayName, string role, string password, string initials)
        {
            EnsureCan("users.admin");
            if (string.IsNullOrEmpty(login) || login.Trim().Length < 2)
                throw new Exception("Identifiant trop court (2 caractères minimum).");
            if (FindUser(login) != null) throw new Exception("Identifiant déjà utilisé : " + login);
            if (!IsValidRole(role)) throw new Exception("Rôle inconnu : " + role);
            string issue = PasswordIssue(password);
            if (issue.Length > 0) throw new Exception(issue);
            User u = new User();
            u.Id = NewId();
            u.Login = login.Trim();
            u.DisplayName = displayName != null && displayName.Length > 0 ? displayName : login.Trim();
            u.Role = role;
            u.PasswordHash = HashPassword(password);
            u.TechnicianInitials = initials ?? "";
            u.CreatedAt = NowISO();
            Data.Users.Add(u);
            Audit("user.create", "user", u.Id, "Utilisateur \"" + u.Login + "\" créé (rôle " + RoleLabel(role) + ").");
            Save();
            return u;
        }

        public static bool IsValidRole(string role)
        {
            return role == "gerant" || role == "secretariat" || role == "technicien" || role == "lecture";
        }

        public static void SaveUserPassword(User u, string password)
        {
            // changement de son propre mot de passe : toujours permis (meme en
            // lecture seule licence, autorise par la spec) ; changer le mot
            // de passe d'un autre utilisateur exige users.admin.
            bool own = (u != null && CurrentUser != null && u.Id == CurrentUser.Id);
            if (u == null) throw new Exception("Aucun utilisateur désigné.");
            if (LicenseState.ClockAhead)
                throw new ReadOnlyException(!string.IsNullOrEmpty(LicenseState.ClockAheadMessage)
                    ? LicenseState.ClockAheadMessage
                    : "Horloge système en avance : modification impossible sur ce poste.");
            if (!own) EnsureCan("users.admin");
            string issue = PasswordIssue(password);
            if (issue.Length > 0) throw new Exception(issue);
            u.PasswordHash = HashPassword(password);
            u.FailedCount = 0;
            Audit("user.password", "user", u.Id, "Mot de passe changé pour \"" + u.Login + "\".");
            if (own)
            {
                using (SystemWrite("user.own_password")) Save();
            }
            else
            {
                Save();
            }
        }

        public static void ChangeOwnPassword(string currentPassword, string newPassword, string confirmPassword)
        {
            if (CurrentUser == null) throw new Exception("Aucune session active.");
            if (string.IsNullOrEmpty(currentPassword) || !CheckPassword(currentPassword, CurrentUser.PasswordHash))
                throw new Exception("Mot de passe actuel incorrect.");
            if (newPassword != confirmPassword)
                throw new Exception("La confirmation ne correspond pas au nouveau mot de passe.");
            SaveUserPassword(CurrentUser, newPassword);
        }

        public static void DeactivateUser(User u)
        {
            EnsureCan("users.admin");
            if (u == null) throw new Exception("Aucun utilisateur désigné.");
            if (u.Id == CurrentUser.Id) throw new Exception("Vous ne pouvez pas désactiver votre propre compte.");
            u.Actif = false;
            Audit("user.deactivate", "user", u.Id, "Utilisateur \"" + u.Login + "\" désactivé (jamais supprimé).");
            Save();
        }

        public static string PasswordIssue(string pw)
        {
            if (pw == null || pw.Length < 8) return "Mot de passe trop court : 8 caractères minimum.";
            bool lower = false, upper = false, digit = false;
            foreach (char c in pw)
            {
                if (char.IsLower(c)) lower = true;
                else if (char.IsUpper(c)) upper = true;
                else if (char.IsDigit(c)) digit = true;
            }
            if (!lower || !upper || !digit)
                return "Mot de passe faible : mélangez minuscules, majuscules et chiffres.";
            return "";
        }

        // Premier utilisateur (assistant de premier lancement) : sans
        // EnsureCan car aucune session n existe encore.
        public static User CreateInitialUser(string login, string displayName, string password)
        {
            return CreateInitialUser(login, displayName, password, "", true);
        }

        public static User CreateInitialUser(string login, string displayName, string password, string initials, bool saveNow)
        {
            if (Data.Users.Count > 0) throw new Exception("Un utilisateur existe déjà.");
            if (string.IsNullOrEmpty(login) || login.Trim().Length < 2)
                throw new Exception("Identifiant trop court (2 caractères minimum).");
            string issue = PasswordIssue(password);
            if (issue.Length > 0) throw new Exception(issue);
            User u = new User();
            u.Id = NewId();
            u.Login = login.Trim();
            u.DisplayName = displayName != null && displayName.Length > 0 ? displayName : login.Trim();
            u.Role = "gerant";
            u.PasswordHash = HashPassword(password);
            u.TechnicianInitials = initials != null ? initials.Trim().ToUpperInvariant() : "";
            u.CreatedAt = NowISO();
            Data.Users.Add(u);
            Audit("user.create", "user", u.Id, "Premier utilisateur \"" + u.Login + "\" (gérant) créé par l'assistant.");
            if (saveNow) Save();
            return u;
        }

        // ---------------- audit (chaine d'empreintes) ----------------

        public static void Audit(string action, string entityType, string entityId, string summary)
        {
            TouchData();
            AuditEntry e = new AuditEntry();
            e.Id = NewId();
            e.Utc = NowISO();
            e.UserId = CurrentUser != null ? CurrentUser.Id : "";
            e.UserName = CurrentUser != null ? CurrentUser.DisplayName : "Système";
            e.Action = action;
            e.Cible = entityType;
            e.EntityId = entityId ?? "";
            e.Detail = summary ?? "";
            e.StationId = LicenseState.CurrentStationId();
            e.TrustedClock = !LicenseState.ClockAhead && !LicenseState.ClockInconsistent;
            AppendChained(e);
        }

        private static void AppendChained(AuditEntry e)
        {
            AuditEntry last = Data.Audit.Count > 0 ? Data.Audit[Data.Audit.Count - 1] : null;
            e.Seq = (last != null ? last.Seq : 0) + 1;
            e.HashPrecedent = last != null ? last.Hash : "";
            e.Hash = AuditHash(e);
            Data.Audit.Add(e);
        }

        public static string AuditHash(AuditEntry e)
        {
            string canonical = e.Seq + "|" + e.HashPrecedent + "|" + e.Id + "|" + e.UserId + "|" +
                e.Action + "|" + e.Cible + "|" + e.EntityId + "|" + e.Detail + "|" + e.Utc;
            return Sha256Hex(canonical);
        }

        private static readonly char[] AuditHexChars = "0123456789abcdef".ToCharArray();

        private static void ComputeAuditHashChars(AuditEntry e, SHA256 sha, StringBuilder sb,
            ref char[] charBuf, ref byte[] byteBuf, char[] hexOut)
        {
            sb.Length = 0;
            sb.Append(e.Seq).Append('|')
              .Append(e.HashPrecedent).Append('|')
              .Append(e.Id).Append('|')
              .Append(e.UserId).Append('|')
              .Append(e.Action).Append('|')
              .Append(e.Cible).Append('|')
              .Append(e.EntityId).Append('|')
              .Append(e.Detail).Append('|')
              .Append(e.Utc);
            int len = sb.Length;
            if (len > charBuf.Length)
            {
                charBuf = new char[Math.Max(len, charBuf.Length * 2)];
                byteBuf = new byte[Encoding.UTF8.GetMaxByteCount(charBuf.Length)];
            }
            sb.CopyTo(0, charBuf, 0, len);
            int byteCount = Encoding.UTF8.GetBytes(charBuf, 0, len, byteBuf, 0);
            byte[] h = sha.ComputeHash(byteBuf, 0, byteCount);
            for (int i = 0; i < 32; i++)
            {
                byte b = h[i];
                hexOut[i * 2] = AuditHexChars[b >> 4];
                hexOut[i * 2 + 1] = AuditHexChars[b & 0xF];
            }
        }

        // habilite la chaine sur un historique sans empreintes (import).
        public static void ChainAudit(List<AuditEntry> entries)
        {
            List<AuditEntry> list = entries != null ? entries : Data.Audit;
            string prev = "";
            int seq = 0;
            StringBuilder sb = new StringBuilder(256);
            char[] charBuf = new char[512];
            byte[] byteBuf = new byte[Encoding.UTF8.GetMaxByteCount(512)];
            char[] hexOut = new char[64];
            using (SHA256 sha = SHA256.Create())
            {
                foreach (AuditEntry e in list)
                {
                    seq++;
                    e.Seq = seq;
                    e.HashPrecedent = prev;
                    ComputeAuditHashChars(e, sha, sb, ref charBuf, ref byteBuf, hexOut);
                    e.Hash = new string(hexOut);
                    prev = e.Hash;
                }
            }
        }

        public static bool VerifyAuditChain(out int brokenAt)
        {
            brokenAt = -1;
            string prev = "";
            StringBuilder sb = new StringBuilder(256);
            char[] charBuf = new char[512];
            byte[] byteBuf = new byte[Encoding.UTF8.GetMaxByteCount(512)];
            char[] hexOut = new char[64];
            using (SHA256 sha = SHA256.Create())
            {
                foreach (AuditEntry e in Data.Audit)
                {
                    if (!string.IsNullOrEmpty(e.Hash))
                    {
                        if (e.HashPrecedent != prev) { brokenAt = e.Seq; return false; }
                        ComputeAuditHashChars(e, sha, sb, ref charBuf, ref byteBuf, hexOut);
                        string actual = e.Hash;
                        if (actual.Length != 64) { brokenAt = e.Seq; return false; }
                        for (int i = 0; i < 64; i++)
                        {
                            if (actual[i] != hexOut[i]) { brokenAt = e.Seq; return false; }
                        }
                        prev = actual;
                    }
                }
            }
            return true;
        }

        // ---------------- numerotation sans trou ----------------

        // Numero "PREF-AAAA-NNNNN" : sequence par prefixe ET par annee,
        // attribuee dans le Store, sans trou, remise a zero chaque annee.
        public static string NextNumber(string prefix)
        {
            int year = Clock.Now().Year;
            string key = prefix + "-" + year;
            int n;
            if (!Data.Seq.TryGetValue(key, out n)) n = 0;
            n++;
            Data.Seq[key] = n;
            return prefix + "-" + year + "-" + n.ToString("00000");
        }

        public static int PeekNumber(string prefix)
        {
            int year = Clock.Now().Year;
            string key = prefix + "-" + year;
            int n;
            if (!Data.Seq.TryGetValue(key, out n)) n = 0;
            return n + 1;
        }

        // ---------------- recherche indexee ----------------


        public static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            bool ascii = true;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] >= 128) { ascii = false; break; }
            }
            if (ascii)
            {
                StringBuilder fast = null;
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i];
                    if (c <= ' ')
                    {
                        if (fast == null) { fast = new StringBuilder(s.Length); fast.Append(s, 0, i); }
                    }
                    else if (c >= 'A' && c <= 'Z')
                    {
                        if (fast == null) { fast = new StringBuilder(s.Length); fast.Append(s, 0, i); }
                        fast.Append((char)(c + 32));
                    }
                    else if (fast != null)
                    {
                        fast.Append(c);
                    }
                }
                return fast != null ? fast.ToString() : s;
            }
            s = s.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (char.IsWhiteSpace(c)) continue;
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) ==
                    System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        private static void AppendNormalized(StringBuilder dst, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 128)
                {
                    dst.Append(Normalize(s));
                    return;
                }
            }
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c <= ' ') continue;
                dst.Append((c >= 'A' && c <= 'Z') ? (char)(c + 32) : c);
            }
        }

        // Recherche globale : numero, code patient, nom patient, client, lot,
        // produit, dent. Index memoire normalise (accents/casse ignores),
        // construit une fois puis reutilise : l'index est invalide des que
        // le conteneur change (version interne) ou qu'un effectif bouge
        // (ajout direct dans les listes, sans passer par le Store).
        private sealed class SearchIndex
        {
            public int Version;
            public string Shape;
            public string[] WorkKeys;
            public string[] ArchiveKeys;
        }

        private static SearchIndex _searchIndex;
        private static int _dataVersion;

        private static string DataShape()
        {
            return Data.Travaux.Count + "|" + Data.Lignes.Count + "|" + Data.Clients.Count +
                "|" + Data.Patients.Count + "|" + Data.Produits.Count + "|" + Data.IndexArchives.Count;
        }

        // Incremente a chaque ecriture auditee/sauvegardee : invalide l'index.
        private static void TouchData()
        {
            _dataVersion++;
            if (Data != null && Data.Settings != null && Data.Settings.StationClocks == null)
                Data.Settings.StationClocks = new Dictionary<string, string>();
        }

        private static SearchIndex BuildSearchIndex()
        {
            SearchIndex idx = new SearchIndex();
            idx.Version = _dataVersion;
            idx.Shape = DataShape();
            const char Sep = '\u0001';

            Dictionary<string, string> clientNames = new Dictionary<string, string>();
            foreach (Client cl in Data.Clients) clientNames[cl.Id] = Normalize(cl.Nom);
            Dictionary<string, string> productNames = new Dictionary<string, string>();
            foreach (Produit pr in Data.Produits) productNames[pr.Id] = Normalize(pr.Libelle);
            Dictionary<string, Patient> patientsById = new Dictionary<string, Patient>();
            foreach (Patient pa in Data.Patients) patientsById[pa.Id] = pa;
            Dictionary<string, List<LigneTravail>> linesByWork = new Dictionary<string, List<LigneTravail>>();
            foreach (LigneTravail l in Data.Lignes)
            {
                List<LigneTravail> bucket;
                if (!linesByWork.TryGetValue(l.TravailId, out bucket))
                {
                    bucket = new List<LigneTravail>();
                    linesByWork[l.TravailId] = bucket;
                }
                bucket.Add(l);
            }

            // une cle normalisee par travail : tous les champs recherchables
            // concatenes (le separateur ne peut pas apparaitre dans une requete)
            idx.WorkKeys = new string[Data.Travaux.Count];
            StringBuilder key = new StringBuilder(256);
            for (int i = 0; i < Data.Travaux.Count; i++)
            {
                Travail t = Data.Travaux[i];
                key.Length = 0;
                AppendNormalized(key, t.Numero); key.Append(Sep);
                AppendNormalized(key, t.ExternalRef); key.Append(Sep);
                Patient p;
                if (patientsById.TryGetValue(t.PatientId, out p))
                {
                    AppendNormalized(key, p.Nom); key.Append(Sep);
                    AppendNormalized(key, p.Code); key.Append(Sep);
                }
                else key.Append(Sep).Append(Sep);
                string cn;
                if (clientNames.TryGetValue(t.ClientId, out cn)) key.Append(cn);
                key.Append(Sep);
                List<LigneTravail> lines;
                if (linesByWork.TryGetValue(t.Id, out lines))
                {
                    for (int j = 0; j < lines.Count; j++)
                    {
                        LigneTravail l = lines[j];
                        AppendNormalized(key, l.Dents); key.Append(Sep);
                        AppendNormalized(key, l.Designation); key.Append(Sep);
                        string pn;
                        if (productNames.TryGetValue(l.ProduitId, out pn)) key.Append(pn);
                        key.Append(Sep);
                        AppendNormalized(key, l.Materiau); key.Append(Sep);
                    }
                }
                idx.WorkKeys[i] = key.ToString();
            }

            idx.ArchiveKeys = new string[Data.IndexArchives.Count];
            for (int i = 0; i < Data.IndexArchives.Count; i++)
            {
                IndexTravail ix = Data.IndexArchives[i];
                key.Length = 0;
                AppendNormalized(key, ix.Numero); key.Append(Sep);
                AppendNormalized(key, ix.PatientCode); key.Append(Sep);
                AppendNormalized(key, ClientName(ix.ClientId));
                idx.ArchiveKeys[i] = key.ToString();
            }
            return idx;
        }

        public static List<Travail> SearchWorks(string term, int limit)
        {
            string q = Normalize(term);
            List<Travail> res = new List<Travail>();
            if (q.Length == 0) return res;
            SearchIndex idx = _searchIndex;
            if (idx == null || idx.Version != _dataVersion || idx.Shape != DataShape())
            {
                idx = BuildSearchIndex();
                _searchIndex = idx;
            }
            for (int i = 0; i < Data.Travaux.Count && res.Count < limit; i++)
            {
                if (idx.WorkKeys[i].IndexOf(q, StringComparison.Ordinal) >= 0) res.Add(Data.Travaux[i]);
            }
            for (int i = 0; i < Data.IndexArchives.Count && res.Count < limit; i++)
            {
                if (idx.ArchiveKeys[i].IndexOf(q, StringComparison.Ordinal) >= 0)
                {
                    IndexTravail ix = Data.IndexArchives[i];
                    Travail stub = new Travail();
                    stub.Id = ix.TravailId;
                    stub.Numero = ix.Numero;
                    stub.ClientId = ix.ClientId;
                    stub.Statut = "archive";
                    stub.ArchiveAnnee = ix.ArchiveAnnee;
                    res.Add(stub);
                }
            }
            return res;
        }

        public static string ClientName(string clientId)
        {
            Client c = Data.Clients.FirstOrDefault(x => x.Id == clientId);
            return c != null ? c.Nom : "";
        }

        public static string ClientCode(string clientId)
        {
            Client c = Data.Clients.FirstOrDefault(x => x.Id == clientId);
            return c != null ? (c.Code ?? "") : "";
        }

        public static string ProductName(string produitId)
        {
            Produit p = Data.Produits.FirstOrDefault(x => x.Id == produitId);
            return p != null ? p.Libelle : "";
        }

        public static Travail GetTravail(string id)
        {
            return Data.Travaux.FirstOrDefault(t => t.Id == id);
        }

        public static Travail GetTravailByNumero(string numero)
        {
            return Data.Travaux.FirstOrDefault(t => t.Numero == numero);
        }

        public static Patient GetPatient(string id)
        {
            return Data.Patients.FirstOrDefault(p => p.Id == id);
        }

        public static Client GetClient(string id)
        {
            return Data.Clients.FirstOrDefault(c => c.Id == id);
        }

        public static Produit GetProduit(string id)
        {
            return Data.Produits.FirstOrDefault(p => p.Id == id);
        }

        public static Lot GetLot(string id)
        {
            return Data.Lots.FirstOrDefault(l => l.Id == id);
        }

        public static List<LigneTravail> LinesFor(string travailId)
        {
            return Data.Lignes.Where(l => l.TravailId == travailId).ToList();
        }

        public static List<Tache> TasksFor(string travailId)
        {
            return Data.Taches.Where(x => x.TravailId == travailId).OrderBy(x => x.Ordre).ToList();
        }

        public static List<UtilisationLot> LotUsesFor(string travailId)
        {
            return Data.Utilisations.Where(u => u.TravailId == travailId).ToList();
        }

        public static List<FichierRef> FilesFor(string travailId)
        {
            return Data.Fichiers.Where(f => f.TravailId == travailId)
                .OrderBy(f => f.Nom).ThenBy(f => f.Version).ToList();
        }

        // Travail par reference externe (dentpack) pour un client donne.
        public static Travail GetTravailByExternalRef(string clientId, string externalRef)
        {
            if (string.IsNullOrEmpty(externalRef)) return null;
            return Data.Travaux.FirstOrDefault(t => t.ClientId == clientId && t.ExternalRef == externalRef);
        }
    }
}
