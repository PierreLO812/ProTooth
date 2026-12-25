// Établi — AGPL-3.0
// Tests de non-régression v1.0.2 — Partie A (T81 à T98 : correctifs N1..N10, U13, m10, T67).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWinProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private delegate bool EnumWinProc(IntPtr hWnd, IntPtr lParam);

        // --------------------------------------------------------------
        // T81 (N1) : Avance d'horloge sur poste A ne se propage pas au poste B.
        // --------------------------------------------------------------
        private static void T81N1Propagation()
        {
            string dir = Prepare("t81");
            // 1.0.4 : deux repertoires locaux distincts pour simuler deux postes (StationId differents),
            // car un poste unique qui se rouvre apres absence reelle ne declenche plus ClockAhead (§3.1).
            string rootA = Path.Combine(dir, "posteA");
            string rootB = Path.Combine(dir, "posteB");
            Directory.CreateDirectory(rootA);
            Directory.CreateDirectory(rootB);
            AddUsers();
            As(_uGerant);
            DateTime j0 = DateTime.UtcNow.Date;
            Clock.Now = delegate { return j0.AddHours(10); };
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            MemoryLicenseAnchor locA = new MemoryLicenseAnchor();
            MemoryLicenseAnchor locB = new MemoryLicenseAnchor();
            ContainerLicenseAnchor shared = new ContainerLicenseAnchor();

            // Poste B etablit la date de reference du cabinet a J0
            Boot.RootDir = rootB;
            Store.Save();
            LicenseState.Anchors = new List<ILicenseAnchor> { shared, locB };
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T81 poste B J0 => trial");

            // Poste A a J0
            Boot.RootDir = rootA;
            LicenseState.Anchors = new List<ILicenseAnchor> { shared, locA };
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T81 poste A J0 => trial");
            Check(!LicenseState.ReadOnly, "T81 poste A J0 => inscriptible");
            CheckEq(14, LicenseState.DaysLeft, "T81 poste A J0 => 14 jours");

            // Poste A saute a J+31 face au poste B reste a J0
            DateTime j31 = j0.AddDays(31);
            Clock.Now = delegate { return j31.AddHours(10); };
            LicenseState.Evaluate();
            Check(LicenseState.ReadOnly, "T81 poste A a J+31 => lecture seule temporaire");
            Check(Store.Data.Settings.TrialLastSeenUtc != j31.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "T81 ancre partagee non empoisonnee par J+31 (" + Store.Data.Settings.TrialLastSeenUtc + ")");

            // Poste B (horloge normale J+1, meme conteneur)
            Boot.RootDir = rootB;
            Clock.Now = delegate { return j0.AddDays(1).AddHours(10); };
            LicenseState.Anchors = new List<ILicenseAnchor> { shared, locB };
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T81 poste B J+1 => trial (pas lecture seule)");
            Check(!LicenseState.ReadOnly, "T81 poste B J+1 => inscriptible");
            CheckEq(13, LicenseState.DaysLeft, "T81 poste B J+1 => 13 jours restants");
        }

        // --------------------------------------------------------------
        // T82 (N1) : Recuperation automatique de A quand l'horloge revient.
        // --------------------------------------------------------------
        private static void T82N1AutoRecovery()
        {
            string dir = Prepare("t82");
            // 1.0.4 : un poste pair enregistre J+5 pour tester la detection ClockAhead
            // entre deux postes distincts puis l'auto-recuperation quand l'horloge revient (§3.1).
            string rootA = Path.Combine(dir, "posteA");
            string rootPeer = Path.Combine(dir, "postePair");
            Directory.CreateDirectory(rootA);
            Directory.CreateDirectory(rootPeer);
            Boot.RootDir = rootA;
            AddUsers();
            As(_uGerant);
            DateTime j0 = DateTime.UtcNow.Date;
            Clock.Now = delegate { return j0.AddHours(9); };
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Save();

            MemoryLicenseAnchor memA = new MemoryLicenseAnchor();
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                memA
            };
            LicenseState.Evaluate();
            CheckEq(14, LicenseState.DaysLeft, "T82 J0 => 14 jours");

            // Avance progressive a J+5 (via J+2, J+4, J+5)
            Clock.Now = delegate { return j0.AddDays(2).AddHours(9); }; LicenseState.Evaluate();
            Clock.Now = delegate { return j0.AddDays(4).AddHours(9); }; LicenseState.Evaluate();
            Clock.Now = delegate { return j0.AddDays(5).AddHours(9); };
            Store.Save();
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T82 J+5 => trial");
            CheckEq(9, LicenseState.DaysLeft, "T82 J+5 => 9 jours restants");

            // Poste pair enregistre egalement J+5 sur le dossier partage
            Boot.RootDir = rootPeer;
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };
            Store.Save();
            LicenseState.Evaluate();

            // Saut d'horloge a J+31 sur le poste A
            Boot.RootDir = rootA;
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                memA
            };
            DateTime j31 = j0.AddDays(31);
            Clock.Now = delegate { return j31.AddHours(9); };
            LicenseState.Evaluate();
            Check(LicenseState.ReadOnly, "T82 J+31 => lecture seule temporaire");
            // 1.1.0 : §3.1 — un poste avec historique local n'est plus bloqué pour un
            // saut de date sans écriture postérieure d'un autre poste : une date
            // passée ne prouve aucune avance. Le saut à J+31 consomme l'essai
            // (expiration normale en lecture seule) et l'ancre partagée n'est pas
            // avancée ; la récupération automatique au retour de l'horloge reste
            // le cœur du test (essai non prolongé, inscriptible).
            string st = LicenseState.StatusText();
            Check(st.IndexOf("horloge", StringComparison.OrdinalIgnoreCase) < 0,
                "T82 1.1.0 : absence traitée comme absence, pas comme avance (" + st + ")");
            Check(Store.Data.Settings.TrialLastSeenUtc != j31.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "T82 ancre partagée non empoisonnée par J+31 (" + Store.Data.Settings.TrialLastSeenUtc + ")");

            // Retour de l'horloge a J+5 => redevient inscriptible automatiquement, essai non prolonge
            Clock.Now = delegate { return j0.AddDays(5).AddHours(9); };
            LicenseState.Evaluate();
            Check(!LicenseState.ReadOnly, "T82 retour a J+5 => inscriptible automatiquement");
            CheckEq("trial", LicenseState.Mode, "T82 retour a J+5 => trial");
            CheckEq(9, LicenseState.DaysLeft, "T82 retour a J+5 => 9 jours (essai non prolonge)");
        }

        // --------------------------------------------------------------
        // T83 (N1) : Sortie de secours par phrase de recuperation (gerant).
        // --------------------------------------------------------------
        private static void T83N1EmergencyReset()
        {
            string dir = Prepare("t83");
            AddUsers();
            As(_uGerant);
            DateTime j0 = DateTime.UtcNow.Date;
            Clock.Now = delegate { return j0.AddHours(9); };
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Boot.RootDir = dir;
            Boot.DataFolder = dir;
            string phrase = Vault.CreateNew(dir);
            string lockReason;
            Check(NasLock.Acquire(out lockReason), "T83 verrou ecrivain acquis (" + lockReason + ")");
            Store.Save();

            // Simule une base 1.0.1 empoisonnee : toutes les ancres ont J+31
            string j0s = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string j31s = j0.AddDays(31).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Data.Settings.TrialStartedAt = j0s;
            Store.Data.Settings.TrialLastSeenUtc = j31s;
            using (Store.SystemWrite("test.poison")) Store.Save();

            StampFileLicenseAnchor stamp = new StampFileLicenseAnchor();
            stamp.Write("TRIAL|" + j0s + "|" + j31s);
            MemoryLicenseAnchor memReg = new MemoryLicenseAnchor();
            memReg.Write("TRIAL|" + j0s + "|" + j31s);
            LicenseState.Anchors = new List<ILicenseAnchor> { new ContainerLicenseAnchor(), stamp, memReg };

            LicenseState.Evaluate();
            MethodInfo resetMi = typeof(LicenseState).GetMethod("ResetTrialTracking",
                BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string) }, null);
            Check(resetMi != null, "T83 LicenseState.ResetTrialTracking(string) existe");
            if (resetMi == null) return;

            // 1) Non gerant refuse
            As(_uTech);
            CheckThrows(delegate
            {
                try { resetMi.Invoke(null, new object[] { phrase }); }
                catch (TargetInvocationException tie) { throw tie.InnerException; }
            }, "T83 non-gerant refuse ResetTrialTracking");

            // 2) Mauvaise phrase refusee
            As(_uGerant);
            CheckThrows(delegate
            {
                try { resetMi.Invoke(null, new object[] { "mot1 mot2 mot3 mot4 mot5 mot6 mot7 mot8 mot9 mot10 mot11 mot12" }); }
                catch (TargetInvocationException tie) { throw tie.InnerException; }
            }, "T83 mauvaise phrase refuse ResetTrialTracking");

            // 3) Bonne phrase par gerant avec horloge coherente => reinitialise
            int auditBefore = Store.Data.Audit.Count;
            resetMi.Invoke(null, new object[] { phrase.ToUpperInvariant() });
            Check(!LicenseState.ReadOnly, "T83 apres reset => inscriptible");
            CheckEq("trial", LicenseState.Mode, "T83 apres reset => trial");
            CheckEq(j0s, Store.Data.Settings.TrialStartedAt, "T83 debut d'essai conserve");
            CheckEq(j0s, Store.Data.Settings.TrialLastSeenUtc, "T83 LastSeen partage remis a J0");
            Check(Store.Data.Audit.Count > auditBefore &&
                Store.Data.Audit.Any(a => a.Action == "license.reset"),
                "T83 entree d'audit license.reset presente");
        }

        // --------------------------------------------------------------
        // T84 (N1) : Anti-recul M5 conserve + 15 jours de courtoisie.
        // --------------------------------------------------------------
        private static void T84N1AntiRollbackPreserved()
        {
            Prepare("t84");
            AddUsers();
            As(_uGerant);
            DateTime j0 = DateTime.UtcNow.Date;
            Clock.Now = delegate { return j0.AddHours(9); };
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Save();

            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };
            // Avance normale par pas de 2 jours jusqu'a J+10
            for (int d = 0; d <= 10; d += 2)
            {
                int day = d;
                Clock.Now = delegate { return j0.AddDays(day).AddHours(9); };
                LicenseState.Evaluate();
            }
            CheckEq("trial", LicenseState.Mode, "T84 J+10 => trial");
            CheckEq(4, LicenseState.DaysLeft, "T84 J+10 => 4 jours restants");

            // Recul d'horloge a J+2 => LastSeen (J+10) conserve
            Clock.Now = delegate { return j0.AddDays(2).AddHours(9); };
            LicenseState.Evaluate();
            CheckEq("trial", LicenseState.Mode, "T84 recul a J+2 => reste calcule depuis J+10");
            CheckEq(4, LicenseState.DaysLeft, "T84 recul a J+2 => toujours 4 jours restants");

            // Suppression de trial.stamp => ne relance pas l'essai
            string stamp = Path.Combine(Boot.RootDir, "trial.stamp");
            if (File.Exists(stamp)) File.Delete(stamp);
            LicenseState.Evaluate();
            CheckEq(4, LicenseState.DaysLeft, "T84 suppression trial.stamp => essai non relance");

            // Continuation jusqu'a la periode de courtoisie (J+14, J+16)
            for (int d = 12; d <= 16; d += 2)
            {
                int day = d;
                Clock.Now = delegate { return j0.AddDays(day).AddHours(9); };
                LicenseState.Evaluate();
            }
            CheckEq("grace", LicenseState.Mode, "T84 J+16 => periode de courtoisie");
            CheckEq(13, LicenseState.DaysLeft, "T84 J+16 => 13 jours de courtoisie restants");
        }

        // --------------------------------------------------------------
        // T85 (N2) : Arret propre (minuteurs, filtre, battement, Dispose).
        // --------------------------------------------------------------
        private static void T85N2CleanShutdown()
        {
            StdSetup();
            string reason;
            NasLock.Acquire(out reason);
            for (int i = 0; i < 3; i++)
            {
                MainForm mf = new MainForm();
                mf.ShowInTaskbar = false;
                mf.StartPosition = FormStartPosition.Manual;
                mf.Location = new Point(-32000, -32000);
                mf.Show();
                if (i == 0) mf.NavTo("recep");
                Application.DoEvents();
                Toast t = new Toast("Message test " + i, Theme.Primary);
                t.Show();
                Application.DoEvents();
                t.Close();
                t.Dispose();
                mf.Close();
                mf.Dispose();
                Application.DoEvents();
            }
            NasLock.Release();

            // Verifie compteur interne de minuteurs vivants / battement / retrait du filtre
            PropertyInfo liveTimerProp = typeof(MainForm).GetProperty("LiveTimerCount",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Check(liveTimerProp != null, "T85 MainForm.LiveTimerCount present");
            if (liveTimerProp != null)
            {
                int alive = (int)liveTimerProp.GetValue(null, null);
                CheckEq(0, alive, "T85 aucun minuteur WinForms encore actif apres fermeture (" + alive + ")");
            }
            FieldInfo hbField = typeof(NasLock).GetField("_heartbeat", BindingFlags.NonPublic | BindingFlags.Static);
            Check(hbField != null && hbField.GetValue(null) == null,
                "T85 NasLock._heartbeat nul apres Release()");

            // Reflexion : chaque classe tenant un System.Windows.Forms.Timer doit surcharger Dispose(bool)
            Type[] timerHolders = new Type[] { typeof(MainForm), typeof(ReceptionPage), typeof(Toast) };
            foreach (Type t in timerHolders)
            {
                bool hasTimerField = t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .Any(f => f.FieldType == typeof(System.Windows.Forms.Timer));
                MethodInfo disp = t.GetMethod("Dispose", BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new Type[] { typeof(bool) }, null);
                bool overridesDispose = disp != null && disp.DeclaringType == t;
                if (hasTimerField)
                    Check(overridesDispose, "T85 " + t.Name + " surcharge Dispose(bool) pour liberer ses minuteurs");
            }
        }

        // --------------------------------------------------------------
        // T86 (N2) : Processus Etabli.exe ferme 5 fois par WM_CLOSE => code 0.
        // --------------------------------------------------------------
        private static void T86N2ProcessCloseLoop()
        {
            string repo = FindRepo();
            string exe = Path.Combine(repo, "dist", "Etabli.exe");
            if (!File.Exists(exe))
            {
                Check(false, "T86 dist\\Etabli.exe introuvable : " + exe);
                return;
            }
            DateTime since = DateTime.Now.AddSeconds(-2);
            for (int i = 0; i < 5; i++)
            {
                string tmp = Path.Combine(_root, "t86-p" + i);
                Directory.CreateDirectory(tmp);
                ProcessStartInfo psi = new ProcessStartInfo(exe, "--root \"" + tmp + "\"");
                psi.UseShellExecute = false;
                psi.WorkingDirectory = Path.GetDirectoryName(exe);
                Process p = Process.Start(psi);
                Check(p != null, "T86 lancement " + i);
                if (p == null) continue;
                try
                {
                    IntPtr hWnd = IntPtr.Zero;
                    DateTime deadline = DateTime.UtcNow.AddSeconds(10);
                    while (DateTime.UtcNow < deadline && !p.HasExited)
                    {
                        uint targetPid = (uint)p.Id;
                        IntPtr found = IntPtr.Zero;
                        EnumWindows(delegate(IntPtr h, IntPtr lp)
                        {
                            uint pid;
                            GetWindowThreadProcessId(h, out pid);
                            if (pid == targetPid && IsWindowVisible(h))
                            {
                                found = h;
                                return false;
                            }
                            return true;
                        }, IntPtr.Zero);
                        if (found != IntPtr.Zero) { hWnd = found; break; }
                        System.Threading.Thread.Sleep(50);
                    }
                    Check(hWnd != IntPtr.Zero, "T86 fenetre visible trouve pour iteration " + i);
                    if (hWnd != IntPtr.Zero)
                    {
                        PostMessage(hWnd, 0x0010u, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE sans vol de focus
                    }
                    bool exited = p.WaitForExit(10000);
                    if (!exited) { try { p.Kill(); } catch { } }
                    Check(exited, "T86 processus ferme avant timeout (iter " + i + ")");
                    CheckEq(0, exited ? p.ExitCode : -1, "T86 code de sortie = 0 (iter " + i + ")");
                }
                finally
                {
                    p.Dispose();
                }
            }
            // Verification absence d'Application Error dans le journal d'evenements Windows
            try
            {
                EventLog log = new EventLog("Application");
                int crashCount = 0;
                for (int i = log.Entries.Count - 1; i >= 0; i--)
                {
                    EventLogEntry en = log.Entries[i];
                    if (en.TimeGenerated < since) break;
                    if (en.EntryType == EventLogEntryType.Error &&
                        (en.Source ?? "").IndexOf("Application Error", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        (en.Message ?? "").IndexOf("Etabli.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        crashCount++;
                    }
                }
                CheckEq(0, crashCount, "T86 aucun Application Error pour Etabli.exe pendant les 5 fermetures");
            }
            catch
            {
                // Permissions restreintes sur certains environnements CI : ignore silencieusement
            }
        }

        private static void ApplyTestScale(Control root, float factor)
        {
            if (Math.Abs(factor - 1.0f) < 0.01f) return;
            MethodInfo mi = typeof(LayoutAudit).GetMethod("ApplyScale",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null,
                new Type[] { typeof(Control), typeof(float) }, null);
            if (mi != null)
            {
                mi.Invoke(null, new object[] { root, factor });
            }
            else if (Math.Abs(factor - 1.5f) < 0.01f)
            {
                LayoutAudit.ApplyScale150(root);
            }
            else
            {
                ScaleFontsSimple(root, factor);
                root.Scale(new SizeF(factor, factor));
                LayoutAudit.ForceLayout(root);
            }
        }

        private static void ScaleFontsSimple(Control c, float factor)
        {
            if (c == null) return;
            if (c.Font != null)
            {
                try { c.Font = new Font(c.Font.FontFamily, c.Font.Size * factor, c.Font.Style, c.Font.Unit); }
                catch { }
            }
            foreach (Control ch in c.Controls) ScaleFontsSimple(ch, factor);
        }

        // --------------------------------------------------------------
        // T87 (N3) : Cases a cocher a 100/125/150/200 % jamais geantes ni tronquees.
        // --------------------------------------------------------------
        private static void T87N3CheckBoxesDpi()
        {
            StdSetup();
            float[] scales = new float[] { 1.0f, 1.25f, 1.5f, 2.0f };
            foreach (float sc in scales)
            {
                using (FirstRunWizard wiz = new FirstRunWizard())
                {
                    MethodInfo showStep = typeof(FirstRunWizard).GetMethod("ShowStep", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo stepFld = typeof(FirstRunWizard).GetField("_step", BindingFlags.Instance | BindingFlags.NonPublic);
                    foreach (int step in new int[] { 3, 5 })
                    {
                        stepFld.SetValue(wiz, step);
                        showStep.Invoke(wiz, null);
                        ApplyTestScale(wiz, sc);
                        List<CheckBox> cbs = new List<CheckBox>();
                        CollectControls(wiz, cbs);
                        foreach (CheckBox cb in cbs)
                        {
                            int lineH = TextRenderer.MeasureText("Mg", cb.Font).Height;
                            Size textSz = TextRenderer.MeasureText(cb.Text, cb.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                            int maxH = (int)Math.Ceiling(lineH * 2.0) + 12;
                            Check(cb.Height <= maxH,
                                "T87 (" + (int)(sc * 100) + "%) Wizard[" + step + "] " + cb.Name + " hauteur=" + cb.Height + " <= " + maxH);
                            Check(cb.Width >= textSz.Width + (int)(18 * sc),
                                "T87 (" + (int)(sc * 100) + "%) Wizard[" + step + "] " + cb.Name + " largeur=" + cb.Width + " >= " + (textSz.Width + (int)(18 * sc)));
                        }
                    }
                }
            }
            // Aussi Travaux ("En retard") et Parametres a 100 / 125 / 150 / 200 %
            foreach (float sc in new float[] { 1.0f, 1.25f, 1.5f, 2.0f })
            {
                using (WorkListPage wp = new WorkListPage())
                using (SettingsPage sp = new SettingsPage())
                {
                    ApplyTestScale(wp, sc);
                    ApplyTestScale(sp, sc);
                    List<CheckBox> all = new List<CheckBox>();
                    CollectControls(wp, all);
                    CollectControls(sp, all);
                    Check(all.Count > 0, "T87 CheckBox trouvees sur Travaux/Parametres @" + (int)(sc * 100));
                    foreach (CheckBox cb in all)
                    {
                        int lineH = TextRenderer.MeasureText("Mg", cb.Font).Height;
                        Size textSz = TextRenderer.MeasureText(cb.Text, cb.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                        int maxH = (int)Math.Ceiling(lineH * 2.0) + 12;
                        Check(cb.Height <= maxH,
                            "T87 (" + (int)(sc * 100) + "%) " + cb.Text + " hauteur=" + cb.Height + " <= " + maxH);
                        Check(cb.Width >= textSz.Width + (int)(18 * sc),
                            "T87 (" + (int)(sc * 100) + "%) " + cb.Text + " non tronquee (w=" + cb.Width + ", txt=" + textSz.Width + ")");
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // T88 (N3) : Captures reelles montrant les bordures des champs.
        // --------------------------------------------------------------
        private static void T88N3RealCaptureAndBorders()
        {
            MethodInfo capMi = typeof(LayoutAudit).GetMethod("CaptureRealBitmap",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Check(capMi != null, "T88 LayoutAudit.CaptureRealBitmap existe (capture reelle sans DrawToBitmap)");
            if (capMi == null) return;

            StdSetup();
            using (FirstRunWizard wiz = new FirstRunWizard())
            {
                FieldInfo stepFld = typeof(FirstRunWizard).GetField("_step", BindingFlags.Instance | BindingFlags.NonPublic);
                MethodInfo showStep = typeof(FirstRunWizard).GetMethod("ShowStep", BindingFlags.Instance | BindingFlags.NonPublic);
                stepFld.SetValue(wiz, 1); // Etape 2 : Votre laboratoire
                showStep.Invoke(wiz, null);
                Bitmap bmp = capMi.Invoke(null, new object[] { wiz }) as Bitmap;
                Check(bmp != null && bmp.Width > 200 && bmp.Height > 200, "T88 capture reelle assistant etape 2 produite");
                Check(LayoutAudit.LastCapturedDpi == 96 || LayoutAudit.IsStrict150Dpi(LayoutAudit.LastCapturedDpi),
                    "T88 GetDpiForWindow retourne un DPI valide pour la capture (" + LayoutAudit.LastCapturedDpi + ")");
                // 1.0.3 : T88 devient strict sur le DPI 150 % reel (144 +-1 en enfant PerMonitorV2, echec a 96)
                uint dpi150 = LayoutAudit.MeasureReal150DpiViaChild();
                Check(LayoutAudit.IsStrict150Dpi(dpi150),
                    "T88 controle 150 % reel exige 144 +-1 DPI (obtenu " + dpi150 + ")");
                if (bmp != null)
                {
                    using (bmp)
                    {
                        int surfaceRows = 0;
                        int themeBorderRows = 0;
                        for (int y = bmp.Height / 5; y < (bmp.Height * 4) / 5; y++)
                        {
                            int nonBgRun = 0;
                            int maxRun = 0;
                            int bdrRun = 0;
                            int maxBdrRun = 0;
                            for (int x = 30; x < bmp.Width - 30; x++)
                            {
                                Color px = bmp.GetPixel(x, y);
                                int dr = Math.Abs(px.R - Theme.Bg.R);
                                int dg = Math.Abs(px.G - Theme.Bg.G);
                                int db = Math.Abs(px.B - Theme.Bg.B);
                                if (dr + dg + db > 18) { nonBgRun++; if (nonBgRun > maxRun) maxRun = nonBgRun; }
                                else nonBgRun = 0;

                                int br = Math.Abs(px.R - Theme.Border.R);
                                int bg = Math.Abs(px.G - Theme.Border.G);
                                int bb = Math.Abs(px.B - Theme.Border.B);
                                int fr = Math.Abs(px.R - Theme.BorderFocus.R);
                                int fg = Math.Abs(px.G - Theme.BorderFocus.G);
                                int fb = Math.Abs(px.B - Theme.BorderFocus.B);
                                if ((br + bg + bb <= 28) || (fr + fg + fb <= 28))
                                {
                                    bdrRun++;
                                    if (bdrRun > maxBdrRun) maxBdrRun = bdrRun;
                                }
                                else bdrRun = 0;
                            }
                            if (maxRun >= 80) surfaceRows++;
                            if (maxBdrRun >= 60) themeBorderRows++;
                        }
                        Check(surfaceRows >= 8, "T88 surfaces de champs visibles dans capture etape 2 (" + surfaceRows + " lignes)");
                        Check(themeBorderRows >= 6, "T88 lignes horizontales couleur Theme.Border visibles dans capture etape 2 (" + themeBorderRows + " lignes)");
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // T89 (N3) : Test negatif de l'audit sur case volontairement geante/tronquee.
        // --------------------------------------------------------------
        private static void T89N3NegativeAuditCheckBox()
        {
            using (Form f = new Form())
            {
                f.ClientSize = new Size(320, 120);
                CheckBox giant = new CheckBox();
                giant.Text = "Case géante volontaire";
                giant.Font = new Font("Segoe UI", 40f);
                giant.AutoSize = false;
                giant.SetBounds(10, 10, 280, 100);
                f.Controls.Add(giant);
                List<string> iss = LayoutAudit.Audit(f, "TestNegGiantCheck");
                Check(iss.Any(s => s.IndexOf("case", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   s.IndexOf("CheckBox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   s.IndexOf("tronqu", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                   s.IndexOf("géant", StringComparison.OrdinalIgnoreCase) >= 0),
                    "T89 audit detecte une CheckBox geante/tronquee (eu " + iss.Count + " alertes)");
            }
        }

        // --------------------------------------------------------------
        // T90 (N4) : Adresse du laboratoire obligatoire avant signature MDR + PDF sans virgules orphelines.
        // --------------------------------------------------------------
        private static void T90N4MdrLabAddress()
        {
            Client c = StdSetup();
            Materiau m = AddMateriau("Zircone 90", "Z90", true);
            Lot lot = AddLot(m, "LOT-90", "2027-12-31", 5000);
            Produit p = AddProduit("P90", "Couronne 90", 15000, true, false, 48, "dent");
            Travail t = MkWork(c, p, "11");
            Store.UseLot(t.Id, Store.LinesFor(t.Id)[0].Id, lot.Id, 1000, "");
            Declaration prep = Store.GenerateDeclaration(t.Id, "");

            // 1) Adresse vide => SignDeclaration refuse avec message exact
            Store.Data.Settings.Adresse = "";
            Store.Data.Settings.CodePostal = "";
            Store.Data.Settings.Ville = "";
            CheckThrowsMsg(delegate { Store.SignDeclaration(prep, _uGerant); },
                "Adresse du laboratoire incomplète : renseignez-la dans Paramètres › Laboratoire",
                "T90 SignDeclaration refuse si adresse vide");

            // 2) Adresse complete => SignDeclaration OK et PDF sans virgules orphelines
            Store.Data.Settings.Adresse = "12 avenue Pasteur";
            Store.Data.Settings.CodePostal = "69007";
            Store.Data.Settings.Ville = "Lyon";
            Declaration prep2 = Store.GenerateDeclaration(t.Id, "");
            Declaration signed = Store.SignDeclaration(prep2, _uGerant);
            string txt = ExtractPdfText(MdrDocs.DeclarationPdf(signed, t));
            Check(!txt.Contains(", ,") && !txt.Contains(": ,"),
                "T90 PDF declaration sans virgules orphelines");
            Check(txt.Contains("12 avenue Pasteur"), "T90 PDF declaration contient adresse complete");
        }

        // --------------------------------------------------------------
        // T91 (N5) : Changement de mot de passe : 4 cas (actuel faux, confirm, faible, succes).
        // --------------------------------------------------------------
        private static void T91N5PasswordChange()
        {
            StdSetup();
            As(_uGerant);
            string origHash = _uGerant.PasswordHash;

            MethodInfo mi = typeof(Store).GetMethod("ChangeOwnPassword",
                BindingFlags.Public | BindingFlags.Static, null,
                new Type[] { typeof(string), typeof(string), typeof(string) }, null);
            Check(mi != null, "T91 Store.ChangeOwnPassword(cur, next, confirm) existe");
            if (mi == null) return;

            // 1) Actuel faux => refus, hash inchange
            CheckThrows(delegate
            {
                try { mi.Invoke(null, new object[] { "Mauvais-2026!", "NouveauFort-2026!", "NouveauFort-2026!" }); }
                catch (TargetInvocationException tie) { throw tie.InnerException; }
            }, "T91 mot de passe actuel faux refuse");
            CheckEq(origHash, _uGerant.PasswordHash, "T91 hash inchange apres actuel faux");

            // 2) Confirmation differente => refus, hash inchange
            CheckThrows(delegate
            {
                try { mi.Invoke(null, new object[] { Pw, "NouveauFort-2026!", "AutreFort-2026!" }); }
                catch (TargetInvocationException tie) { throw tie.InnerException; }
            }, "T91 confirmation differente refusee");
            CheckEq(origHash, _uGerant.PasswordHash, "T91 hash inchange apres confirmation differente");

            // 3) Nouveau faible => refus, hash inchange
            CheckThrows(delegate
            {
                try { mi.Invoke(null, new object[] { Pw, "faible", "faible" }); }
                catch (TargetInvocationException tie) { throw tie.InnerException; }
            }, "T91 nouveau mot de passe faible refuse");
            CheckEq(origHash, _uGerant.PasswordHash, "T91 hash inchange apres nouveau faible");

            // 4) Succes => hash modifie et connexion possible
            mi.Invoke(null, new object[] { Pw, "NouveauFort-2026!", "NouveauFort-2026!" });
            Check(_uGerant.PasswordHash != origHash, "T91 hash modifie en cas de succes");
            User logged = Store.Login(_uGerant.Login, "NouveauFort-2026!");
            Check(logged != null && logged.Id == _uGerant.Id, "T91 connexion reussie avec le nouveau mot de passe");
        }

        // --------------------------------------------------------------
        // T92 (N6) : --root partage : fichier station-<hashDossier>-<hashPoste>.dpapi + migration 1.0.1.
        // --------------------------------------------------------------
        private static void T92N6SharedRootStationDpapi()
        {
            string rootDir = Path.Combine(_root, "t92-shared-root-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir = Path.Combine(rootDir, "data");
            Directory.CreateDirectory(dataDir);
            ResetState(dataDir);
            Boot.RootDir = rootDir;
            Boot.DataFolder = dataDir;
            Vault.CreateNew(dataDir);

            MethodInfo pathForMi = typeof(Vault).GetMethod("StationDpapiPathFor",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null,
                new Type[] { typeof(string), typeof(string) }, null);
            Check(pathForMi != null, "T92 Vault.StationDpapiPathFor(dataDir, stationIdentity) existe");
            if (pathForMi == null) return;

            string p1 = (string)pathForMi.Invoke(null, new object[] { dataDir, "PC-LABO-1\\alice" });
            string p2 = (string)pathForMi.Invoke(null, new object[] { dataDir, "PC-LABO-2\\bob" });
            Check(p1 != p2, "T92 deux identites de poste produisent deux fichiers DPAPI distincts");
            Check(Regex.IsMatch(Path.GetFileName(p1), @"^station-[0-9a-f]{16}-[0-9a-f]{12}\.dpapi$"),
                "T92 format nom station-<hashDossier>-<hashPoste>.dpapi : " + Path.GetFileName(p1));

            // Migration d'un ancien fichier station-<hashDossier>.dpapi (1.0.1)
            string currentStation = (string)typeof(Vault).GetMethod("StationDpapiPath",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { dataDir });
            if (File.Exists(currentStation)) File.Delete(currentStation);

            MethodInfo legacyMi = typeof(Vault).GetMethod("LegacyStationDpapiPath",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            Check(legacyMi != null, "T92 Vault.LegacyStationDpapiPath existe");
            if (legacyMi != null)
            {
                string legacyPath = (string)legacyMi.Invoke(null, new object[] { dataDir });
                FieldInfo entFld = typeof(Vault).GetField("_entropy", BindingFlags.NonPublic | BindingFlags.Static);
                byte[] ent = (byte[])entFld.GetValue(null);
                byte[] dpapi = ProtectedData.Protect(Vault.MasterKey, ent, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(legacyPath, dpapi);
                Vault.MasterKey = null;
                Vault.Unlocked = false;
                bool ok = Vault.UnlockWithDpapi(dataDir);
                Check(ok, "T92 UnlockWithDpapi lit l'ancien fichier station-<hash>.dpapi 1.0.1");
                Check(File.Exists(currentStation), "T92 ancien fichier migre vers le nouveau nom par poste");
            }
        }

        // --------------------------------------------------------------
        // T93 (N7) : FEC chronologique le meme jour (FA avant AV).
        // --------------------------------------------------------------
        private static void T93N7FecChronologicalOrder()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-93", "Couronne 93", 10000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "11");
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            BonLivraison bl = Store.CreateBonLivraison(c.Id, new List<string> { t.Id });
            Store.DeliverBon(bl, "");

            Clock.Now = delegate { return new DateTime(2026, 3, 10, 9, 0, 0); };
            Facture fa = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            Clock.Now = delegate { return new DateTime(2026, 3, 10, 15, 30, 0); };
            Facture av = Store.CreateCreditNote(fa.Id, new List<FactureLigne>(fa.Lignes), "Avoir meme jour apres emission");

            CheckEq(fa.DateEmission, av.DateEmission, "T93 FA et AV ont la meme DateEmission");
            string fec = Store.ExportFec(new DateTime(2026, 3, 1), new DateTime(2026, 3, 31));
            string[] lines = fec.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            int faLine = -1, avLine = -1;
            long sumDebit = 0, sumCredit = 0;
            for (int i = 1; i < lines.Length; i++)
            {
                string[] cols = lines[i].Split('\t');
                if (cols.Length < 13) continue;
                if (cols[8] == fa.Numero && faLine < 0) faLine = i;
                if (cols[8] == av.Numero && avLine < 0) avLine = i;
                decimal d, cr;
                if (decimal.TryParse(cols[11].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    sumDebit += (long)Math.Round(d * 100m);
                if (decimal.TryParse(cols[12].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out cr))
                    sumCredit += (long)Math.Round(cr * 100m);
            }
            Check(faLine > 0 && avLine > 0 && faLine < avLine,
                "T93 FEC ecrit la facture (ligne " + faLine + ") avant son avoir (ligne " + avLine + ") le meme jour");
            CheckEq(sumDebit, sumCredit, "T93 FEC equilibre Debit == Credit");
        }

        // --------------------------------------------------------------
        // T94 (U13) : Avoir en negatif sur le PDF, facture positive.
        // --------------------------------------------------------------
        private static void T94U13CreditNoteNegativePdf()
        {
            Client c = StdSetup();
            Produit prod = AddProduit("ZIR-94", "Couronne 94", 12000, false, false, 48, "dent");
            Travail t = MkWork(c, prod, "36,37"); // 2 * 120 EUR = 240 EUR
            Store.SetWorkStatus(t.Id, "planifie", "");
            Store.SetWorkStatus(t.Id, "en_cours", "");
            Store.SetWorkStatus(t.Id, "controle", "");
            Store.SetWorkStatus(t.Id, "pret", "");
            BonLivraison bl = Store.CreateBonLivraison(c.Id, new List<string> { t.Id });
            Store.DeliverBon(bl, "");
            Facture inv = Store.IssueInvoice(Store.DraftMonthlyInvoice(c.Id, "2026-03"));
            Facture av = Store.CreateCreditNote(inv.Id, new List<FactureLigne>(inv.Lignes), "Annulation complete");

            string invTxt = DecodePdfOctalWinAnsi(BillingDocs.InvoicePdf(inv));
            string avTxt = DecodePdfOctalWinAnsi(BillingDocs.InvoicePdf(av));

            Check(!invTxt.Contains("-240"), "T94 facture sans signe moins sur 240");
            Check(avTxt.Contains("-240,00"), "T94 avoir contient -240,00 : " + avTxt);
            Check(avTxt.Contains("-120,00"), "T94 avoir contient PU negatif -120,00");
            Check(avTxt.Contains("Avoir de la facture n° " + inv.Numero), "T94 mention Avoir de la facture n°");
        }

        // --------------------------------------------------------------
        // T95 (m10) : Aucune variable inutilisee (user / _labSaved / _rivalPriv).
        // --------------------------------------------------------------
        private static void T95m10NoUnusedVariables()
        {
            string repo = FindRepo();
            string prog = File.ReadAllText(Path.Combine(repo, "src", "Program.cs"));
            string sett = File.ReadAllText(Path.Combine(repo, "src", "SettingsUi.cs"));
            string test = File.ReadAllText(Path.Combine(repo, "tests", "Tests.cs"));

            // Program.cs : plus de 'User user;' non lue
            Check(!Regex.IsMatch(prog, @"\bUser\s+user\s*;"),
                "T95 m10 Program.cs ne declare plus 'User user;' inutilisee");

            // SettingsUi.cs : _labSaved soit absente soit lue ailleurs qu'a sa declaration/affectation
            int labRefs = Regex.Matches(sett, @"\b_labSaved\b").Count;
            Check(labRefs == 0 || labRefs >= 3,
                "T95 m10 SettingsUi.cs _labSaved supprimee ou utilisee (" + labRefs + " occurrences)");

            // Tests.cs : _rivalPriv absente ou lue en dehors de sa declaration
            int rivRefs = Regex.Matches(test, @"\b_rivalPriv\b").Count;
            Check(rivRefs == 0 || rivRefs >= 2,
                "T95 m10 Tests.cs _rivalPriv supprimee ou utilisee (" + rivRefs + " occurrences)");
        }

        // --------------------------------------------------------------
        // T96 (N9) : Commentaire Licensing.cs reformule + T13 etendu sans erreur.
        // --------------------------------------------------------------
        private static void T96N9NoPrivateKeyMentionOrPersonalPath()
        {
            string repo = FindRepo();
            string lic = Store.Normalize(File.ReadAllText(Path.Combine(repo, "src", "Licensing.cs")));
            Check(!lic.Contains("clepriveedesignature"),
                "T96 Licensing.cs ne mentionne plus 'cle privee de signature'");
            Check(lic.Contains("laclepubliquedeverificationestintegreeaulogiciel"),
                "T96 Licensing.cs porte la nouvelle formulation sur la cle publique");
        }

        // --------------------------------------------------------------
        // T97 (N10) : Barre d'etat sur une ligne + aide Atelier non coupee.
        // --------------------------------------------------------------
        private static void T97N10StatusBarAndAtelierLayout()
        {
            StdSetup();
            LicenseState.Mode = "readonly";
            LicenseState.ReadOnly = true;
            string st = LicenseState.StatusText();
            Check(!st.Contains("\n") && !st.Contains("\r"), "T97 StatusText sur une seule ligne");
            Check(st.Length <= 48, "T97 libelle barre d'etat concis (<= 48 car) : '" + st + "'");

            using (MainForm mf = new MainForm())
            {
                mf.CreateControl();
                FieldInfo licFld = typeof(MainForm).GetField("_licLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo tipFld = typeof(MainForm).GetField("_licTip", BindingFlags.Instance | BindingFlags.NonPublic);
                Label lbl = licFld != null ? licFld.GetValue(mf) as Label : null;
                ToolTip tip = tipFld != null ? tipFld.GetValue(mf) as ToolTip : null;
                string tipTxt = (lbl != null && tip != null) ? tip.GetToolTip(lbl) : "";
                Check(lbl != null && !string.IsNullOrEmpty(tipTxt),
                    "T97 ToolTip complet present sur _licLabel (" + tipTxt + ")");
            }

            float[] scales = new float[] { 1.0f, 1.25f, 1.5f, 2.0f };
            foreach (float sc in scales)
            {
                using (SettingsPage sp = new SettingsPage())
                using (Panel host = new Panel())
                {
                    host.Bounds = new Rectangle(0, 0, 1280, 800);
                    sp.Dock = DockStyle.Fill;
                    host.Controls.Add(sp);
                    TabControl tc = null;
                    foreach (Control child in sp.Controls) { tc = child as TabControl; if (tc != null) break; }
                    if (tc != null && tc.TabPages.Count >= 2)
                    {
                        foreach (int idx in new int[] { tc.TabPages.Count - 2, tc.TabPages.Count - 1 })
                        {
                            tc.SelectedIndex = idx;
                            ApplyTestScale(host, sc);
                            host.Bounds = new Rectangle(0, 0, (int)(1280 * sc), (int)(800 * sc));
                            List<string> iss = LayoutAudit.Audit(host, "T97-Settings-" + idx + "-" + (int)(sc * 100));
                            CheckEq(0, iss.Count, "T97 Parametres/Atelier[" + idx + "] sans debordement a " + (int)(sc * 100) + "% : " +
                                (iss.Count > 0 ? iss[0] : "OK"));
                        }
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // T98 (T67) : Verrou PID + StartedUtc (PID reutilise, ancien format).
        // --------------------------------------------------------------
        private static void T98T67RobustProcessLock()
        {
            Prepare("t98");
            NasLock.Release();
            Process cur = Process.GetCurrentProcess();
            string curStart = cur.StartTime.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

            // 1) Verrou avec PID courant + meme StartedUtc => vivant => refuse
            File.WriteAllText(NasLock.LockPath,
                "{\"machine\":\"" + Environment.MachineName.Replace("\\", "\\\\") + "\",\"user\":\"alice\",\"pid\":" + cur.Id +
                ",\"token\":\"other-tok-1\",\"heartbeat\":\"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) +
                "\",\"startedUtc\":\"" + curStart + "\"}");
            string r1;
            bool got1 = NasLock.Acquire(out r1);
            Check(!got1, "T98 verrou PID courant + startedUtc correspondant => refuse");

            // 2) Verrou avec PID courant mais startedUtc different (-2h : PID reutilise) => reprise
            NasLock.Release();
            string otherStart = cur.StartTime.ToUniversalTime().AddHours(-2).ToString("o", CultureInfo.InvariantCulture);
            File.WriteAllText(NasLock.LockPath,
                "{\"machine\":\"" + Environment.MachineName.Replace("\\", "\\\\") + "\",\"user\":\"alice\",\"pid\":" + cur.Id +
                ",\"token\":\"other-tok-2\",\"heartbeat\":\"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) +
                "\",\"startedUtc\":\"" + otherStart + "\"}");
            string r2;
            bool got2 = NasLock.Acquire(out r2);
            Check(got2, "T98 verrou PID reutilise (startedUtc different) => reprise autorisee (" + r2 + ")");
            NasLock.Release();

            // 3) Verrou ancien format 1.0.1 (sans startedUtc) + PID mort => reprise
            File.WriteAllText(NasLock.LockPath,
                "{\"machine\":\"" + Environment.MachineName.Replace("\\", "\\\\") + "\",\"user\":\"old\",\"pid\":99999999,\"token\":\"old-tok\",\"heartbeat\":\"" +
                DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\"}");
            string r3;
            bool got3 = NasLock.Acquire(out r3);
            Check(got3, "T98 verrou ancien format PID mort => reprise autorisee (" + r3 + ")");
            NasLock.Release();
        }

        private static void CollectControls<T>(Control root, List<T> acc) where T : Control
        {
            foreach (Control child in root.Controls)
            {
                T item = child as T;
                if (item != null) acc.Add(item);
                CollectControls(child, acc);
            }
        }
    }
}
