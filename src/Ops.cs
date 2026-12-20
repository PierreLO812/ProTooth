// Exploitation : verrou mono-ecrivain pour dossier réseau (NAS),
// journal de plantage sans données patient, envoi au support.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Etabli
{
    // Verrou mono-ecrivain : un seul poste ecrit dans le dossier de données
    // (local ou NAS). Les autres postes ouvrent en lecture seule, jamais de
    // perte de données. Un verrou de plus de 2 minutes sans battement de
    // coeur est considere comme orphelin (poste plante) et repris.
    // Chaque instance signe son verrou d'un jeton : un poste qui sort de
    // veille APRES que son verrou stale a ete repris ne peut plus ecraser
    // le travail du poste qui ecrit desormais — il repasse en lecture seule.
    public static class NasLock
    {
        private const string LockName = "writer.lock";
        public static bool IsWriter;
        private static System.Threading.Timer _heartbeat;
        private static readonly object _hbLock = new object();
        private static readonly string Token = Guid.NewGuid().ToString("N");

        public static string LockPath { get { return Path.Combine(Store.DataDir, LockName); } }

        public static bool Acquire(out string reason)
        {
            bool ok = AcquireForToken(Token, out reason);
            if (ok)
            {
                IsWriter = true;
                System.Threading.Timer old;
                lock (_hbLock)
                {
                    old = _heartbeat;
                    _heartbeat = new System.Threading.Timer(delegate { try { Beat(); } catch { } },
                        null, 30000, 30000);
                }
                if (old != null)
                {
                    try
                    {
                        using (System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false))
                        {
                            if (old.Dispose(done)) done.WaitOne(500);
                        }
                    }
                    catch { }
                }
            }
            return ok;
        }

        internal static bool HasActiveOtherWriter()
        {
            try
            {
                if (!File.Exists(LockPath)) return false;
                LockInfo info = Read();
                if (info == null) return false;
                if (info.Token == Token) return false;
                bool sameMachine = string.Equals(info.Machine, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
                bool fresh = (DateTime.UtcNow - info.HeartbeatUtc).TotalMinutes < 2;
                if (!sameMachine) return fresh;
                return fresh && IsLiveEtabliProcess(info.Pid, info.StartedUtc);
            }
            catch { return false; }
        }

        private static bool IsLiveEtabliProcess(int pid, DateTime startedUtc)
        {
            if (pid <= 0) return false;
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    if (p.HasExited) return false;
                    if (startedUtc != default(DateTime))
                    {
                        try
                        {
                            DateTime pStart = p.StartTime.ToUniversalTime();
                            if (Math.Abs((pStart - startedUtc.ToUniversalTime()).TotalSeconds) > 5.0)
                                return false;
                        }
                        catch { }
                    }
                    try
                    {
                        string fn = p.MainModule != null ? p.MainModule.FileName : "";
                        if (!string.IsNullOrEmpty(fn))
                        {
                            string baseName = Path.GetFileNameWithoutExtension(fn);
                            if (baseName.IndexOf("etabli", StringComparison.OrdinalIgnoreCase) >= 0)
                                return true;
                            try
                            {
                                using (Process cur = Process.GetCurrentProcess())
                                {
                                    string curFn = cur.MainModule != null ? Path.GetFileNameWithoutExtension(cur.MainModule.FileName) : "";
                                    if (!string.IsNullOrEmpty(curFn) && string.Equals(baseName, curFn, StringComparison.OrdinalIgnoreCase))
                                        return true;
                                }
                            }
                            catch { }
                            return false;
                        }
                    }
                    catch
                    {
                        // Acces refuse (autre session Windows avec privileges differents) : considerer vivant par prudence
                        return true;
                    }
                    return true;
                }
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch { return false; }
        }

        private static string BuildLockJson(string token)
        {
            LockInfo info = new LockInfo();
            info.Machine = Environment.MachineName;
            info.User = Store.CurrentUser != null ? Store.CurrentUser.DisplayName : Environment.UserName;
            using (Process cur = Process.GetCurrentProcess())
            {
                info.Pid = cur.Id;
                try { info.StartedUtc = cur.StartTime.ToUniversalTime(); } catch { }
            }
            info.Token = token;
            info.HeartbeatUtc = DateTime.UtcNow;
            return info.ToJson();
        }

        private static bool TryCreateExclusive(string token)
        {
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(BuildLockJson(token));
                using (FileStream fs = new FileStream(LockPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        internal static bool AcquireForToken(string token, out string reason)
        {
            reason = "";
            if (LicenseState.ClockAhead)
            {
                reason = !string.IsNullOrEmpty(LicenseState.ClockAheadMessage)
                    ? LicenseState.ClockAheadMessage
                    : "horloge du poste en avance — verrou d'écriture refusé";
                return false;
            }
            try
            {
                Directory.CreateDirectory(Store.DataDir);
                // 1) Tentative atomique CreateNew
                if (TryCreateExclusive(token))
                    return true;

                // 2) Fichier deja present : inspecter le proprietaire (petite attente si ecriture en cours)
                LockInfo info = null;
                for (int tries = 0; tries < 5 && info == null; tries++)
                {
                    info = Read();
                    if (info == null) System.Threading.Thread.Sleep(25);
                }
                if (info != null)
                {
                    if (info.Token == token) return true;
                    bool sameMachine = string.Equals(info.Machine, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
                    bool fresh = (DateTime.UtcNow - info.HeartbeatUtc).TotalMinutes < 2;
                    if (!sameMachine && fresh)
                    {
                        reason = "poste " + info.Machine + " (utilisateur " + info.User + ") depuis " +
                                 info.HeartbeatUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
                        return false;
                    }
                    if (sameMachine && IsLiveEtabliProcess(info.Pid, info.StartedUtc))
                    {
                        reason = "Établi est déjà ouvert dans une autre session de cette machine (utilisateur " + info.User + ")";
                        return false;
                    }
                }

                // 3) Verrou perime (> 2 min) ou PID mort : reprise + relecture apres 300 ms
                try
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(BuildLockJson(token));
                    using (FileStream fs = new FileStream(LockPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(true);
                    }
                }
                catch (IOException)
                {
                    reason = "un autre poste vient de prendre le verrou d'écriture";
                    return false;
                }
                System.Threading.Thread.Sleep(300);
                LockInfo check = Read();
                if (check == null || check.Token != token)
                {
                    reason = check != null
                        ? "verrou repris simultanément par " + check.Machine + " (utilisateur " + check.User + ")"
                        : "verrou repris simultanément par un autre poste";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                reason = "dossier de données inaccessible (" + ex.Message + ")";
                return false;
            }
        }

        // Battement de coeur : verifier AVANT d'ecrire. Si le verrou a ete
        // repris (mise en veille > 2 min pendant qu'un autre poste ecrivait),
        // le poste qui se reveille devient lecteur, jamais ecrivain fantome.
        private static void Beat()
        {
            lock (_hbLock)
            {
                if (!IsWriter || LicenseState.ClockAhead) return;
                if (!EnsureStillWriter()) return;
                try { Write(); } catch { }
            }
        }

        // Appelé avant chaque écriture du conteneur : true = nous sommes
        // toujours l'écrivain légitime. Si le verrou a changé de main,
        // bascule en lecture seule avec message — aucune écrasement possible.
        public static bool EnsureStillWriter()
        {
            if (!IsWriter)
            {
                if (HasActiveOtherWriter())
                {
                    Store.WritesBlocked = true;
                    Store.WritesBlockedReason = "verrou d'écriture détenu par un autre poste";
                    return false;
                }
                return true;   // session autonome sans verrou concurrent
            }
            if (LicenseState.ClockAhead)
            {
                Lost("horloge système en avance");
                return false;
            }
            try
            {
                if (!File.Exists(LockPath)) { Lost("le verrou d'écriture a disparu"); return false; }
                LockInfo info = Read();
                if (info == null || info.Token != Token)
                {
                    Lost(info != null && info.Token.Length > 0
                        ? "le verrou d'écriture a été repris par " + info.Machine + " (mise en veille ?)"
                        : "le verrou d'écriture n'est plus celui de cette session");
                    return false;
                }
                return true;
            }
            catch { return true; }   // dossier momentanément injoignable : l'écriture échouera proprement
        }

        private static void Lost(string why)
        {
            IsWriter = false;
            System.Threading.Timer hb;
            lock (_hbLock)
            {
                hb = _heartbeat;
                _heartbeat = null;
            }
            if (hb != null) { try { hb.Dispose(); } catch { } }
            Store.WritesBlocked = true;
            Store.WritesBlockedReason = "verrou d'écriture perdu (" + why + ")";
            Store.Alert("Ce poste a perdu le verrou d'écriture pendant la mise en veille : " + why + ".\n\n" +
                        "Établi passe en LECTURE SEULE pour ne pas écraser le travail de l'autre poste.\n" +
                        "Fermez l'application puis rouvrez-la pour reprendre la main quand le dossier est libre.");
        }

        public static void Release()
        {
            bool wasWriter = IsWriter;
            IsWriter = false;
            System.Threading.Timer hb;
            lock (_hbLock)
            {
                hb = _heartbeat;
                _heartbeat = null;
            }
            if (hb != null)
            {
                try
                {
                    using (System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false))
                    {
                        if (hb.Dispose(done)) done.WaitOne(1000);
                    }
                }
                catch { try { hb.Dispose(); } catch { } }
            }
            try
            {
                if (wasWriter && !string.IsNullOrEmpty(Store.DataDir) && File.Exists(LockPath))
                    File.Delete(LockPath);
            }
            catch { }
        }

        internal static void RefreshOwner()
        {
            if (!IsWriter || LicenseState.ClockAhead) return;
            try { Write(); } catch { }
        }

        private static void Write()
        {
            File.WriteAllText(LockPath, BuildLockJson(Token), Encoding.UTF8);
        }

        private static LockInfo Read()
        {
            try
            {
                using (FileStream fs = new FileStream(LockPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                {
                    return LockInfo.FromJson(sr.ReadToEnd());
                }
            }
            catch { return null; }
        }
    }

    public class LockInfo
    {
        public string Machine = "";
        public string User = "";
        public int Pid;
        public string Token = "";        // identifiant de session d'écriture
        public DateTime HeartbeatUtc;
        public DateTime StartedUtc;

        public string ToJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"machine\":\"").Append(Escape(Machine)).Append("\",\"user\":\"").Append(Escape(User))
              .Append("\",\"pid\":").Append(Pid)
              .Append(",\"token\":\"").Append(Escape(Token)).Append("\"")
              .Append(",\"heartbeat\":\"").Append(HeartbeatUtc.ToString("o", System.Globalization.CultureInfo.InvariantCulture)).Append("\"");
            if (StartedUtc != default(DateTime))
                sb.Append(",\"startedUtc\":\"").Append(StartedUtc.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture)).Append("\"");
            sb.Append("}");
            return sb.ToString();
        }

        public static LockInfo FromJson(string json)
        {
            LockInfo info = new LockInfo();
            info.Machine = Grab(json, "machine");
            info.User = Grab(json, "user");
            string pid = Grab(json, "pid");
            int p;
            int.TryParse(pid, out p);
            info.Pid = p;
            info.Token = Grab(json, "token");
            DateTime h;
            DateTime.TryParse(Grab(json, "heartbeat"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out h);
            if (h.Kind == DateTimeKind.Local) h = h.ToUniversalTime();
            info.HeartbeatUtc = h;
            string sRaw = Grab(json, "startedUtc");
            if (!string.IsNullOrEmpty(sRaw))
            {
                DateTime st;
                if (DateTime.TryParse(sRaw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out st))
                {
                    if (st.Kind == DateTimeKind.Local) st = st.ToUniversalTime();
                    info.StartedUtc = st;
                }
            }
            return info;
        }

        private static string Grab(string json, string key)
        {
            string needle = "\"" + key + "\":";
            int i = json.IndexOf(needle, StringComparison.Ordinal);
            if (i < 0) return "";
            int start = i + needle.Length;
            if (start < json.Length && json[start] == '"')
            {
                int end = json.IndexOf('"', start + 1);
                if (end < 0) return "";
                return json.Substring(start + 1, end - start - 1);
            }
            int stop = json.IndexOf(',', start);
            if (stop < 0) stop = json.IndexOf('}', start);
            if (stop < 0) stop = json.Length;
            return json.Substring(start, stop - start).Trim();
        }

        private static string Escape(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""); }
    }

    // Politique anti-force-brute partagee (connexion et déverrouillage) :
    // delai exponentiel a partir du 5e échec, plafonne a 5 minutes.
    public static class Auth
    {
        public static int ThrottleSeconds(int fails)
        {
            if (fails < 5) return 0;
            return (int)Math.Min(Math.Pow(2, fails - 4), 300);
        }
    }

    // Ouverture externe durcie : seuls les liens http(s), le lien mailto du
    // support (destinataire choisi par l'administrateur) et les fichiers dont
    // l'extension est dans la liste blanche peuvent etre lances. Aucun
    // executable, script ou raccourci n'est jamais ouvert via le shell.
    public static class Shell
    {
        private static readonly string[] AllowedExtensions = new string[]
        {
            ".pdf", ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff",
            ".txt", ".csv", ".json", ".htm", ".html",
            ".dcm", ".stl", ".obj", ".ply"
        };

        public static bool IsAllowed(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            string t = target.Trim();
            if (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return true;
            if (t.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) return true;
            // tout autre schema (file://, ftp://, smb://...) est refuse :
            // après les trois autorises, un separateur de scheme est interdit
            if (t.IndexOf("://", StringComparison.Ordinal) >= 0) return false;
            if (t.IndexOf(':', t.IndexOf(':') + 1) >= 0) return false;   // double deux-points (hors lecteur C:)
            string ext = Path.GetExtension(t);
            if (ext == null || ext.Length == 0) return false;
            foreach (string a in AllowedExtensions)
                if (string.Equals(a, ext, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static void Open(string target)
        {
            if (!IsAllowed(target))
                throw new Exception("Ouverture externe refusee : seuls les liens http(s) et certains types de fichiers sont autorises (" + target + ").");
            Process.Start(target);
        }
    }

    // Journal de plantage (m6) : ne contient pas volontairement de donnees
    // patient ; relisez-le avant envoi.
    public static class CrashLog
    {
        public static void Install()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                Write(e.Exception);
                ShowCrashDialog();
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                Write(ex != null ? ex : new Exception("Exception non identifiee"));
            };
        }

        public static string LogDir
        {
            get
            {
                string root = string.IsNullOrEmpty(Boot.RootDir) ? Path.GetTempPath() : Boot.RootDir;
                return Path.Combine(root, "logs");
            }
        }

        private static string SanitizeMessage(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < msg.Length && sb.Length < 300; i++)
            {
                char ch = msg[i];
                if (ch == '\r' || ch == '\n' || ch == '\t') sb.Append(' ');
                else if (!char.IsControl(ch)) sb.Append(ch);
            }
            if (msg.Length > 300) sb.Append("…");
            return sb.ToString();
        }

        public static string Write(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(LogDir);
                string path = Path.Combine(LogDir, "crash-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) + ".txt");
                string pseudoMachine = "poste-" + Store.Sha256Hex(Environment.MachineName ?? "").Substring(0, 12);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Établi journal technique — le journal ne contient pas volontairement de données patient ; relisez-le avant envoi.");
                sb.AppendLine("Date        : " + DateTime.Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("Version     : " + AppVersion.Current);
                sb.AppendLine("OS          : " + Environment.OSVersion.VersionString);
                sb.AppendLine("64 bits     : " + Environment.Is64BitProcess);
                sb.AppendLine("Machine     : " + pseudoMachine);
                sb.AppendLine();
                Exception cur = ex;
                int depth = 0;
                while (cur != null && depth < 8)
                {
                    sb.AppendLine("[" + depth + "] " + cur.GetType().Name + " : " + SanitizeMessage(cur.Message));
                    if (cur.StackTrace != null) sb.AppendLine(cur.StackTrace);
                    sb.AppendLine();
                    cur = cur.InnerException;
                    depth++;
                }
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
                // Nettoyage best-effort des fichiers temporaires dechiffres
                // (repertoire prive) : rien ne doit survivre a un plantage.
                try { Store.SweepTempDir(); } catch { }
                return path;
            }
            catch { return null; }
        }

        private static void ShowCrashDialog()
        {
            try
            {
                DialogResult r = MessageBox.Show(
                    "Une erreur inattendue est survenue.\n" +
                    "Un journal technique a été enregistré (le journal ne contient pas volontairement de données patient ; relisez-le avant envoi).\n\n" +
                    "Souhaitez-vous l'envoyer au support ?",
                    "Établi", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r == DialogResult.Yes) SendToSupport(null);
            }
            catch { }
        }

        // Envoie un e-mail pre-rempli a l'adresse support de l'editeur (si
        // configuree) et copie le chemin du journal dans le presse-papiers.
        public static void SendToSupport(IWin32Window owner)
        {
            string log = LatestLog();
            string mail = AppInfo.SupportEmail;
            if (log == null)
            {
                MessageBox.Show(owner, "Aucun journal de plantage n'est présent.",
                    "Établi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try { Clipboard.SetText(log); } catch { }
            if (string.IsNullOrEmpty(mail))
            {
                MessageBox.Show(owner,
                    "Le chemin du journal technique a été copié (relisez-le avant envoi) :\n" + log,
                    "Établi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string body = Uri.EscapeDataString(
                "Bonjour,\n\nÉtabli a rencontré un problème.\n" +
                "Le journal technique (qui ne contient pas volontairement de données patient — relisez-le avant envoi) se trouve ici :\n" + log +
                "\n\nDécrivez ce que vous faisiez :\n");
            string subject = Uri.EscapeDataString("Établi " + AppVersion.Current + " - rapport de plantage");
            string mailto = "mailto:" + mail + "?subject=" + subject + "&body=" + body;
            try
            {
                Shell.Open(mailto);
            }
            catch
            {
                MessageBox.Show(owner,
                    "Impossible d'ouvrir votre messagerie automatiquement.\n" +
                    "Le chemin du journal a été copié :\n" + log,
                    "Établi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public static string LatestLog()
        {
            try
            {
                if (!Directory.Exists(LogDir)) return null;
                string[] files = Directory.GetFiles(LogDir, "crash-*.txt");
                if (files.Length == 0) return null;
                Array.Sort(files);
                return files[files.Length - 1];
            }
            catch { return null; }
        }
    }
}
