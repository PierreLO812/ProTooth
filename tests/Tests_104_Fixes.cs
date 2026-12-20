// Établi — AGPL-3.0
// Tests de non-régression v1.0.4 (T125 à T130) :
// T125 absence réelle (+3, +10, +30 j) essai & licence + ancres |SUSPECT,
// T126 sortie de secours depuis ClockAhead dans la même session,
// T127 alertes réelles (horloge en retard, date incohérente, verrou) dans MainForm sans init harnais,
// T128 login avec verrou détenu par un autre poste n'écrit rien dans data.etdb,
// T129 sélecteur Mois MM/yyyy et titre/mise en page Phrase de récupération 100%/150%,
// T130 non-régression N1 (2 postes J+30 x4) et M5 (J-30 sans rallonge + alerte affichée).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        private static string SignLicenseForTest(string privXml, LicenseInfo info)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            string payloadJson = js.Serialize(info);
            byte[] payload = Encoding.UTF8.GetBytes(payloadJson);
            return LicenseCrypto.Header + "\n" +
                Convert.ToBase64String(payload) + "\n" +
                SignB64(privXml, payload);
        }

        // --------------------------------------------------------------
        // T125 (§3.1) : Absence réelle +3, +10, +30 jours avec horloge
        // cohérente, en essai ET sous licence valide + ancres |SUSPECT 1.0.3.
        // --------------------------------------------------------------
        private static void T125RealAbsenceNotClockAhead()
        {
            // 1) En essai : fermeture à J0, réouverture à J+3, J+10, J+20, J+30
            string dir = Prepare("t125-trial");
            Vault.CreateNew(dir);
            AddUsers();
            As(_uGerant);
            DateTime j0 = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
            Clock.Now = delegate { return j0; };
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Save();

            MemoryLicenseAnchor mem = new MemoryLicenseAnchor();
            StampFileLicenseAnchor stamp = new StampFileLicenseAnchor();
            LicenseState.Anchors = new List<ILicenseAnchor> { new ContainerLicenseAnchor(), stamp, mem };
            LicenseState.Evaluate();
            string lr;
            Check(NasLock.Acquire(out lr), "T125 J0 verrou acquis (" + lr + ")");
            Store.Save();
            NasLock.Release();

            // Absence de 3 jours (vendredi -> lundi)
            Clock.Now = delegate { return j0.AddDays(3); };
            LicenseState.Evaluate();
            Check(!LicenseState.ClockAhead, "T125 J+3 essai : ClockAhead doit être faux");
            Check(!LicenseState.ClockInconsistent, "T125 J+3 essai : ClockInconsistent doit être faux");
            CheckEq("trial", LicenseState.Mode, "T125 J+3 essai : mode trial");
            Check(!LicenseState.ReadOnly, "T125 J+3 essai : poste inscriptible");
            Check(NasLock.Acquire(out lr), "T125 J+3 essai : verrou écrivain acquis (" + lr + ")");
            Client c3 = Store.SaveClient(new Client { Nom = "Cabinet J3" });
            Check(c3 != null && Store.LastSaveSucceeded, "T125 J+3 essai : écriture client réussie");
            NasLock.Release();

            // Absence supplémentaire -> J+10
            Clock.Now = delegate { return j0.AddDays(10); };
            LicenseState.Evaluate();
            Check(!LicenseState.ClockAhead, "T125 J+10 essai : ClockAhead doit être faux");
            CheckEq("trial", LicenseState.Mode, "T125 J+10 essai : mode trial");
            Check(!LicenseState.ReadOnly, "T125 J+10 essai : poste inscriptible");
            Check(NasLock.Acquire(out lr), "T125 J+10 essai : verrou écrivain acquis (" + lr + ")");
            NasLock.Release();

            // Absence -> J+30 (essai 14j + courtoisie 15j = 29j expirés : lecture seule licence, PAS ClockAhead)
            Clock.Now = delegate { return j0.AddDays(30); };
            LicenseState.Evaluate();
            Check(!LicenseState.ClockAhead, "T125 J+30 essai : ClockAhead doit être faux");
            Check(!LicenseState.ClockInconsistent, "T125 J+30 essai : ClockInconsistent doit être faux");
            CheckEq("readonly", LicenseState.Mode, "T125 J+30 essai : expiration normale (readonly)");
            Check(!LicenseState.StatusText().Contains("Horloge en avance"),
                "T125 J+30 essai : statut n'affiche pas Horloge en avance (" + LicenseState.StatusText() + ")");
            Check(NasLock.Acquire(out lr), "T125 J+30 essai : verrou acquis sans faux ClockAhead (" + lr + ")");
            NasLock.Release();

            // 2) Ancre locale marquée |SUSPECT héritée de v1.0.3 ne bloque pas un poste sain
            string dirSusp = Prepare("t125-suspect");
            Vault.CreateNew(dirSusp);
            AddUsers();
            As(_uGerant);
            Clock.Now = delegate { return j0; };
            Store.Data.Settings.TrialStartedAt = "2026-12-17";
            Store.Data.Settings.TrialLastSeenUtc = "2026-12-17";
            Store.Save();
            StampFileLicenseAnchor stampSusp = new StampFileLicenseAnchor();
            MemoryLicenseAnchor memSusp = new MemoryLicenseAnchor();
            stampSusp.Write("TRIAL|2026-12-17|2026-12-20|SUSPECT");
            memSusp.Write("TRIAL|2026-12-17|2026-12-20|SUSPECT");
            LicenseState.Anchors = new List<ILicenseAnchor> { new ContainerLicenseAnchor(), stampSusp, memSusp };
            Clock.Now = delegate { return j0.AddDays(3); };
            LicenseState.Evaluate();
            Check(!LicenseState.ClockAhead, "T125 ancre |SUSPECT héritée de 1.0.3 ne déclenche pas ClockAhead");
            Check(!LicenseState.ReadOnly, "T125 poste sain reste inscriptible malgré ancre |SUSPECT");
            Check(NasLock.Acquire(out lr), "T125 verrou acquis malgré ancre |SUSPECT");
            NasLock.Release();

            // 3) Sous licence payante valide : +3, +10, +30 jours jamais bloqués
            string dirLic = Prepare("t125-licensed");
            Vault.CreateNew(dirLic);
            AddUsers();
            As(_uGerant);
            string testPub, testPriv;
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                testPub = rsa.ToXmlString(false);
                testPriv = rsa.ToXmlString(true);
            }
            LicenseInfo licInfo = new LicenseInfo
            {
                LicenseId = "LIC-125",
                Cabinet = "Labo Licence T125",
                Plan = "standard",
                IssuedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Expiry = j0.AddDays(180).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            };
            File.WriteAllText(LicenseState.LicensePath, SignLicenseForTest(testPriv, licInfo), Encoding.UTF8);

            Clock.Now = delegate { return j0; };
            Store.Data.Settings.TrialStartedAt = "2026-12-17";
            Store.Save();
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };
            LicenseState.Evaluate(testPub);
            CheckEq("licensed", LicenseState.Mode, "T125 J0 sous licence => licensed");

            foreach (int jump in new int[] { 3, 10, 30 })
            {
                int days = jump;
                Clock.Now = delegate { return j0.AddDays(days); };
                LicenseState.Evaluate(testPub);
                Check(!LicenseState.ClockAhead, "T125 J+" + days + " sous licence : pas de ClockAhead");
                Check(!LicenseState.ReadOnly, "T125 J+" + days + " sous licence : poste inscriptible");
                CheckEq("licensed", LicenseState.Mode, "T125 J+" + days + " sous licence : mode licensed");
                Check(NasLock.Acquire(out lr), "T125 J+" + days + " sous licence : verrou acquis (" + lr + ")");
                Client cl = Store.SaveClient(new Client { Nom = "Cabinet Lic J" + days });
                Check(cl != null && Store.LastSaveSucceeded, "T125 J+" + days + " sous licence : écriture réussie");
                NasLock.Release();
            }
        }

        // --------------------------------------------------------------
        // T126 (§3.2) : Sortie de secours depuis ClockAhead.
        // Phrase valide -> poste inscriptible dans la même session sans relance.
        // Phrase invalide -> refus.
        // --------------------------------------------------------------
        private static void T126EmergencyResetFromClockAhead()
        {
            string baseDir = Path.Combine(_root, "t126-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir = Path.Combine(baseDir, "data");
            string rootA = Path.Combine(baseDir, "posteA");
            string rootB = Path.Combine(baseDir, "posteB");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(rootA);
            Directory.CreateDirectory(rootB);

            DateTime j0 = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
            DateTime j10 = j0.AddDays(10); // > MaxForwardJumpDays (2) et encore dans les 14 j d'essai

            ResetState(dataDir);
            Boot.RootDir = rootB;
            Boot.DataFolder = dataDir;
            Store.DataDir = dataDir;
            string phrase = Vault.CreateNew(dataDir);
            Clock.Now = delegate { return j0; };
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.RaisonSociale = "Labo T126";
            Store.Data.Settings.TrialStartedAt = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Store.Data.Settings.TrialLastSeenUtc = j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string lr;
            Check(NasLock.Acquire(out lr), "T126 poste B J0 verrou acquis");
            Store.Save();
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };
            LicenseState.Evaluate();
            NasLock.Release();
            Store.Logout();

            try
            {
                // Poste A s'ouvre à J+10 face au poste B à J0 -> entre en ClockAhead (lecture seule)
                Clock.Now = delegate { return j10; };
                Boot.RootDir = rootA;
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
                    new MemoryLicenseAnchor()
                };
                LicenseState.Evaluate();
                Check(LicenseState.ClockAhead, "T126 poste A J+10 est en ClockAhead");
                Check(LicenseState.ReadOnly, "T126 poste A J+10 est en ReadOnly");

                Store.Login(_uGerant.Login, Pw);

                // Phrase invalide -> refus et état ClockAhead conservé
                CheckThrows(delegate { LicenseState.ResetTrialTracking("mot faux un deux trois quatre cinq six sept huit neuf dix"); },
                    "T126 phrase invalide refusée");
                Check(LicenseState.ClockAhead, "T126 après phrase invalide : toujours ClockAhead");

                // Phrase valide -> réinitialisation réussie depuis ClockAhead, poste inscriptible dans la même session
                CheckNoThrow(delegate { LicenseState.ResetTrialTracking(phrase); },
                    "T126 ResetTrialTracking autorisé depuis ClockAhead avec phrase valide");
                Check(!LicenseState.ClockAhead, "T126 même session : ClockAhead effacé");
                Check(!LicenseState.ClockInconsistent, "T126 même session : ClockInconsistent effacé");
                Check(!LicenseState.ReadOnly, "T126 même session : ReadOnly effacé");
                CheckEq("trial", LicenseState.Mode, "T126 même session : mode trial conservé (4 jours restants)");
                CheckEq(4, LicenseState.DaysLeft, "T126 même session : 4 jours restants sans rallonge");
                Check(NasLock.IsWriter, "T126 même session : verrou écrivain acquis");
                Check(!Store.WritesBlocked, "T126 même session : écritures débloquées");
                CheckEq(j0.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Store.Data.Settings.TrialStartedAt,
                    "T126 date de début la plus ancienne conservée");
                Check(Store.Data.Audit.Any(a => a.Action == "license.reset"),
                    "T126 réinitialisation auditée");

                Client saved = Store.SaveClient(new Client { Nom = "Cabinet Débloqué T126" });
                Check(saved != null && Store.LastSaveSucceeded,
                    "T126 même session : écriture métier possible sans relance");
            }
            finally
            {
                Clock.Reset();
                LicenseState.ResetAnchors();
                NasLock.Release();
            }
        }

        // --------------------------------------------------------------
        // T127 (§3.3) : Alertes visibles dans MainForm réellement construite,
        // SANS que le harnais initialise Store.UiAlerts : horloge en retard,
        // date incohérente, verrou.
        // --------------------------------------------------------------
        private static void T127RealAlertsDisplayedInMainForm()
        {
            // Vérifie dès après ResetState (Prepare) que Store initialise UiAlerts lui-même
            string dir = Prepare("t127-behind");
            Check(Store.UiAlerts != null, "T127 Store.UiAlerts initialisé par Store sans intervention du harnais");
            Vault.CreateNew(dir);
            AddUsers();
            As(_uGerant);
            DateTime j0 = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
            Clock.Now = delegate { return j0; };
            Store.Data.Settings.TrialStartedAt = "2026-12-01";
            Store.Save();
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };
            for (int d = 0; d <= 10; d += 2)
            {
                int step = d;
                Clock.Now = delegate { return j0.AddDays(step); };
                LicenseState.Evaluate();
                Store.Save();
            }

            // 1) Alerte horloge en retard (M5)
            Clock.Now = delegate { return j0; };
            LicenseState.Evaluate();
            Check(LicenseState.ClockBehind, "T127 ClockBehind déclenché");

            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, false);
                mf.NavTo("today");
                LayoutAudit.ForceLayout(mf);
                AssertAlertVisibleInMainForm(mf, "en retard", "T127 M5");
            }

            // 2) Alerte date incohérente dans les données partagées
            string dirIncoh = Prepare("t127-incoh");
            Check(Store.UiAlerts != null, "T127 Store.UiAlerts non null après ResetState (date incohérente)");
            Vault.CreateNew(dirIncoh);
            AddUsers();
            As(_uGerant);
            Clock.Now = delegate { return j0; };
            Store.Data.Settings.TrialStartedAt = "2026-12-01";
            Store.Data.Settings.TrialLastSeenUtc = "2027-01-15"; // futur hors tolérance
            LicenseState.Anchors = new List<ILicenseAnchor>
            {
                new ContainerLicenseAnchor(),
                new StampFileLicenseAnchor(),
                new MemoryLicenseAnchor()
            };
            LicenseState.Evaluate();
            Check(!string.IsNullOrEmpty(LicenseState.SharedClockWarning), "T127 SharedClockWarning généré");

            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, false);
                mf.NavTo("today");
                LayoutAudit.ForceLayout(mf);
                AssertAlertVisibleInMainForm(mf, "incohérente", "T127 date incohérente");
            }

            // 3) Alerte de verrou perdu (reprise par un autre poste -> Lost() appelle Store.Alert)
            string dirLock = Prepare("t127-lock");
            Check(Store.UiAlerts != null, "T127 Store.UiAlerts non null après ResetState (verrou)");
            Vault.CreateNew(dirLock);
            AddUsers();
            As(_uGerant);
            Clock.Now = delegate { return j0; };
            Store.Save();
            string lockReason;
            bool gotInitialLock = NasLock.Acquire(out lockReason);
            Check(gotInitialLock, "T127 verrou initial acquis (" + lockReason + ")");
            File.WriteAllText(NasLock.LockPath,
                "{\"machine\":\"POSTE-RIVAL\",\"user\":\"paul\",\"pid\":4242,\"token\":\"tok-rival\"," +
                "\"heartbeat\":\"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\"}",
                Encoding.UTF8);
            bool stillWriter = NasLock.EnsureStillWriter();
            Check(!stillWriter, "T127 verrou perdu détecté par EnsureStillWriter");

            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, false);
                mf.NavTo("today");
                LayoutAudit.ForceLayout(mf);
                AssertAlertVisibleInMainForm(mf, "POSTE-RIVAL", "T127 verrou autre poste");
            }
        }

        private static void AssertAlertVisibleInMainForm(MainForm mf, string expectedFragment, string ctx)
        {
            FieldInfo alertFld = typeof(MainForm).GetField("_alertLabel", BindingFlags.Instance | BindingFlags.NonPublic);
            Label alertLbl = alertFld != null ? alertFld.GetValue(mf) as Label : null;
            Check(alertLbl != null && alertLbl.Visible && alertLbl.Text.IndexOf("alerte", StringComparison.OrdinalIgnoreCase) >= 0,
                ctx + " barre d'état affiche compteur alerte ('" + (alertLbl != null ? alertLbl.Text : "null") + "')");

            TableLayoutPanel grid = FindNamed<TableLayoutPanel>(mf, "today.grid");
            Check(grid != null && grid.Controls.Count > 0, ctx + " today.grid présent");
            if (grid == null || grid.Controls.Count == 0) return;

            Control statusCard = grid.Controls[grid.Controls.Count - 1];
            List<Label> labels = new List<Label>();
            CollectControls(statusCard, labels);
            Label matched = labels.FirstOrDefault(l => l.Visible &&
                l.Text.IndexOf(expectedFragment, StringComparison.OrdinalIgnoreCase) >= 0);
            Check(matched != null, ctx + " carte État du poste affiche '" + expectedFragment + "'");
            if (matched != null && matched.Parent != null)
            {
                Size pref = TextRenderer.MeasureText(matched.Text, matched.Font,
                    new Size(Math.Max(60, matched.Parent.ClientSize.Width - matched.Margin.Horizontal), int.MaxValue),
                    TextFormatFlags.WordBreak);
                Check(matched.Height >= pref.Height - 2,
                    ctx + " texte d'alerte non coupé verticalement (h=" + matched.Height + ", requis=" + pref.Height + ")");
                Check(matched.Right <= matched.Parent.ClientSize.Width + 2,
                    ctx + " texte d'alerte ne déborde pas horizontalement (" + matched.Right + " <= " + matched.Parent.ClientSize.Width + ")");
                Check(matched.Bottom <= matched.Parent.ClientSize.Height + 2,
                    ctx + " texte d'alerte tient dans son conteneur (" + matched.Bottom + " <= " + matched.Parent.ClientSize.Height + ")");
            }
        }

        // --------------------------------------------------------------
        // T128 (§3.4.1) : Login avec un autre poste détenant un verrou frais.
        // data.etdb reste strictement inchangé (hash et nb d'entrées d'audit).
        // --------------------------------------------------------------
        private static void T128LoginDoesNotWriteWithoutLock()
        {
            string dir = Prepare("t128");
            Vault.CreateNew(dir);
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.RaisonSociale = "Labo T128";
            Store.Save();
            NasLock.Release();
            Store.Logout();

            byte[] beforeBytes = File.ReadAllBytes(Store.ContainerPath);
            string hashBefore = Store.Sha256Hex(beforeBytes);
            int auditCountBefore = Store.Data.Audit.Count;
            AppData decBefore = DecryptContainerFromDisk(dir);
            int diskAuditBefore = decBefore != null ? decBefore.Audit.Count : -1;

            // Un autre poste détient un verrou frais
            File.WriteAllText(NasLock.LockPath,
                "{\"machine\":\"AUTRE-POSTE-T128\",\"user\":\"confrere\",\"pid\":7777,\"token\":\"rival-t128\"," +
                "\"heartbeat\":\"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\"}",
                Encoding.UTF8);

            // 1) Échec de mot de passe : ne doit rien écrire sur le conteneur partagé
            CheckThrowsMsg(delegate { Store.Login(_uGerant.Login, "MauvaisMotDePasse"); }, "incorrect",
                "T128 mauvais mot de passe refusé");
            byte[] afterFailBytes = File.ReadAllBytes(Store.ContainerPath);
            CheckEq(hashBefore, Store.Sha256Hex(afterFailBytes),
                "T128 data.etdb inchangé après échec login sans verrou");
            CheckEq(auditCountBefore, Store.Data.Audit.Count,
                "T128 aucune entrée d'audit auth.fail écrite sans verrou");

            // 2) Connexion valide : réussit en lecture mais n'écrit rien dans data.etdb
            User logged = Store.Login(_uGerant.Login, Pw);
            Check(logged != null && logged.Id == _uGerant.Id, "T128 connexion valide autorisée en lecteur");

            byte[] afterOkBytes = File.ReadAllBytes(Store.ContainerPath);
            CheckEq(hashBefore, Store.Sha256Hex(afterOkBytes),
                "T128 data.etdb inchangé (hash SHA-256 identique) après login sans verrou");
            CheckEq(auditCountBefore, Store.Data.Audit.Count,
                "T128 nombre d'entrées d'audit en mémoire inchangé");
            AppData decAfter = DecryptContainerFromDisk(dir);
            CheckEq(diskAuditBefore, decAfter != null ? decAfter.Audit.Count : -1,
                "T128 nombre d'entrées d'audit déchiffrées sur disque inchangé");
        }

        // --------------------------------------------------------------
        // T129 (§3.4.2 et §3.2 UI) : Format sélecteur Mois (MM/yyyy),
        // titre fenêtre Phrase de récupération, zéro chevauchement 100 % et 150 %.
        // --------------------------------------------------------------
        private static void T129BillingMonthFormatAndPassphraseDialog()
        {
            StdSetup();
            As(_uGerant);
            DateTime sampleDate = new DateTime(2026, 12, 17, 10, 0, 0);
            Clock.Now = delegate { return sampleDate; };

            // 1) Sélecteur Mois dans Facturation
            using (BillingPage bp = new BillingPage())
            using (Control host = LayoutAudit.HostControl(bp, 1.0f, false))
            {
                DateTimePicker dtp = FindControlOfType<DateTimePicker>(bp);
                Check(dtp != null, "T129 sélecteur DateTimePicker présent dans Facturation");
                if (dtp != null)
                {
                    Check(dtp.Format == DateTimePickerFormat.Custom &&
                          (dtp.CustomFormat == "MM/yyyy" || dtp.CustomFormat == "MMMM yyyy"),
                        "T129 sélecteur Mois au format MM/yyyy ou MMMM yyyy (eu " + dtp.Format + " / '" + dtp.CustomFormat + "')");
                    Check(!Regex.IsMatch(dtp.Text ?? "", @"^\d{2}/\d{2}/\d{4}$"),
                        "T129 texte du sélecteur Mois sans jour du mois ('" + dtp.Text + "')");
                    CheckEq("12/2026", dtp.Text, "T129 sélecteur Mois affiche 12/2026");
                }
            }

            // 2) Fenêtre Phrase de récupération (SettingsUi -> WorkForm.PromptText) :
            //    titre exact + aucun chevauchement libellé/champ à 100 % et 150 %
            using (SettingsPage sp = new SettingsPage())
            using (Form ownerHost = new TvForm())
            {
                ownerHost.StartPosition = FormStartPosition.Manual;
                ownerHost.Location = new Point(-32000, -32000);
                ownerHost.ShowInTaskbar = false;
                ownerHost.ClientSize = new Size(1280, 800);
                sp.Dock = DockStyle.Fill;
                ownerHost.Controls.Add(sp);
                LayoutAudit.PrepareForm(ownerHost, false);

                TabControl tc = FindControlOfType<TabControl>(sp);
                if (tc != null)
                {
                    for (int i = 0; i < tc.TabPages.Count; i++)
                    {
                        if (tc.TabPages[i].Text.IndexOf("Licence", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            tc.SelectedIndex = i;
                            break;
                        }
                    }
                }
                LayoutAudit.ForceLayout(ownerHost);

                FlatButton resetBtn = FindNamed<FlatButton>(sp, "settings.license.resetDates");
                Check(resetBtn != null, "T129 bouton settings.license.resetDates présent");
                if (resetBtn != null)
                {
                    string capturedTitle = "";
                    bool checked100 = false;
                    bool checked150 = false;
                    Rectangle lbl100 = Rectangle.Empty, inp100 = Rectangle.Empty;
                    Rectangle lbl150 = Rectangle.Empty, inp150 = Rectangle.Empty;
                    bool overlap100 = true, overlap150 = true;
                    List<string> audit150 = new List<string>();
                    int ticks = 0;

                    Timer closeTimer = new Timer();
                    closeTimer.Interval = 50;
                    closeTimer.Tick += delegate
                    {
                        ticks++;
                        Form dlg = null;
                        foreach (Form of in Application.OpenForms)
                        {
                            if (!object.ReferenceEquals(of, ownerHost) && !of.IsDisposed)
                            {
                                dlg = of;
                            }
                        }
                        if (dlg != null)
                        {
                            closeTimer.Stop();
                            try
                            {
                                LayoutAudit.ForceLayout(dlg);
                                capturedTitle = dlg.Text ?? "";
                                CheckPromptDialogLayout(dlg, 1.0f, out checked100, out lbl100, out inp100, out overlap100, null);
                                ApplyTestScale(dlg, 1.5f);
                                LayoutAudit.ForceLayout(dlg);
                                CheckPromptDialogLayout(dlg, 1.5f, out checked150, out lbl150, out inp150, out overlap150, audit150);
                            }
                            finally
                            {
                                dlg.DialogResult = DialogResult.Cancel;
                                dlg.Close();
                            }
                        }
                        else if (ticks >= 40)
                        {
                            closeTimer.Stop();
                        }
                    };
                    closeTimer.Start();
                    try
                    {
                        resetBtn.PerformClick();
                    }
                    finally
                    {
                        closeTimer.Stop();
                        closeTimer.Dispose();
                    }

                    CheckEq("Phrase de récupération", capturedTitle,
                        "T129 titre explicite du dialogue ('" + capturedTitle + "')");
                    Check(checked100 && !overlap100,
                        "T129 @100% aucun chevauchement libellé/champ (lbl=" + lbl100 + ", inp=" + inp100 + ")");
                    Check(checked150 && !overlap150,
                        "T129 @150% aucun chevauchement libellé/champ (lbl=" + lbl150 + ", inp=" + inp150 + ")");
                    CheckEq(0, audit150.Count,
                        "T129 @150% audit mise en page dialogue sans erreur (" + (audit150.Count > 0 ? audit150[0] : "OK") + ")");
                }
            }
        }

        private static void CheckPromptDialogLayout(Form dlg, float scale, out bool foundBoth,
            out Rectangle lblRect, out Rectangle inpRect, out bool overlaps, List<string> auditOut)
        {
            List<Label> labels = new List<Label>();
            CollectControls(dlg, labels);
            List<TextBox> inputs = new List<TextBox>();
            CollectControls(dlg, inputs);

            Label promptLbl = labels.FirstOrDefault(l => l.Visible &&
                l.Text.IndexOf("phrase", StringComparison.OrdinalIgnoreCase) >= 0);
            TextBox promptInp = inputs.FirstOrDefault(t => t.Visible);

            foundBoth = promptLbl != null && promptInp != null;
            lblRect = Rectangle.Empty;
            inpRect = Rectangle.Empty;
            overlaps = true;
            if (foundBoth)
            {
                Point lp = LayoutAudit.RelativeLocation(promptLbl, dlg);
                Point ip = LayoutAudit.RelativeLocation(promptInp, dlg);
                lblRect = new Rectangle(lp, promptLbl.Size);
                inpRect = new Rectangle(ip, promptInp.Size);
                // En incluant l'éventuel UiFieldBox parent du TextBox
                Rectangle effectiveInp = inpRect;
                if (promptInp.Parent is UiFieldBox)
                {
                    Point bp = LayoutAudit.RelativeLocation(promptInp.Parent, dlg);
                    effectiveInp = new Rectangle(bp, promptInp.Parent.Size);
                }
                overlaps = lblRect.IntersectsWith(effectiveInp) || lblRect.Bottom > effectiveInp.Top;
            }
            if (auditOut != null)
            {
                auditOut.AddRange(LayoutAudit.Audit(dlg, "T129-Prompt-" + (int)(scale * 100)));
            }
        }

        // --------------------------------------------------------------
        // T130 (§4) : Non-régression N1 (2 postes, J+30, 4 lancements)
        // et M5 (J-30 : essai non rallongé ET alerte affichée dans MainForm).
        // --------------------------------------------------------------
        private static void T130RegressionN1AndM5WithRealAlert()
        {
            // 1) N1 : 2 postes, poste 2 à J0, poste 1 à J+30 sur 4 lancements
            string baseDir = Path.Combine(_root, "t130-n1-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            string dataDir = Path.Combine(baseDir, "shared");
            string rootA = Path.Combine(baseDir, "poste1");
            string rootB = Path.Combine(baseDir, "poste2");
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(rootA);
            Directory.CreateDirectory(rootB);

            DateTime j0 = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
            DateTime j30 = j0.AddDays(30);
            InitSharedBaseForN1(dataDir, rootB, j0);

            MemoryLicenseAnchor memA = new MemoryLicenseAnchor();
            MemoryLicenseAnchor memB = new MemoryLicenseAnchor();
            try
            {
                for (int launch = 1; launch <= 4; launch++)
                {
                    Clock.Now = delegate { return j30.AddHours(launch); };
                    Boot.RootDir = rootA;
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
                        memA
                    };
                    LicenseState.Evaluate();
                    Check(LicenseState.ClockAhead, "T130 N1 lancement " + launch + " : poste1 en avance => ClockAhead");
                    Check(LicenseState.ReadOnly, "T130 N1 lancement " + launch + " : poste1 en lecture seule");
                    string lr;
                    bool gotLock = NasLock.Acquire(out lr);
                    Check(!gotLock, "T130 N1 lancement " + launch + " : poste1 ne prend jamais writer.lock");
                    Check(!File.Exists(NasLock.LockPath), "T130 N1 lancement " + launch + " : aucun fichier writer.lock");
                    Store.Logout();
                }

                AppData dec = DecryptContainerFromDisk(dataDir);
                Check(dec != null, "T130 N1 conteneur déchiffrable");
                if (dec != null)
                {
                    DateTime tls;
                    Check(!LicenseState.TryParseIsoDate(dec.Settings.TrialLastSeenUtc, out tls) ||
                          tls.Date <= j0.AddDays(LicenseState.MaxForwardJumpDays).Date,
                        "T130 N1 TrialLastSeenUtc non pollué (" + dec.Settings.TrialLastSeenUtc + ")");
                }

                Clock.Now = delegate { return j0.AddHours(14); };
                Boot.RootDir = rootB;
                Boot.DataFolder = dataDir;
                Store.DataDir = dataDir;
                Vault.UnlockWithDpapi(dataDir);
                Store.Load();
                LicenseState.Anchors = new List<ILicenseAnchor>
                {
                    new ContainerLicenseAnchor(),
                    new StampFileLicenseAnchor(),
                    memB
                };
                LicenseState.Evaluate();
                CheckEq("trial", LicenseState.Mode, "T130 N1 poste2 à J0 reste en trial");
                Check(!LicenseState.ReadOnly, "T130 N1 poste2 reste inscriptible");
                string lrB;
                Check(NasLock.Acquire(out lrB), "T130 N1 poste2 acquiert le verrou");
                NasLock.Release();
                Store.Logout();

                // 2) M5 : progression à J+16 (courtoisie 13j restants), puis recul J-30 => essai NON rallongé ET alerte visible
                string dirM5 = Prepare("t130-m5");
                Check(Store.UiAlerts != null, "T130 M5 Store.UiAlerts non null sans init du harnais");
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
                CheckEq("grace", LicenseState.Mode, "T130 M5 J+16 => courtoisie");
                int daysAt16 = LicenseState.DaysLeft;

                Clock.Now = delegate { return start.AddDays(-30); };
                LicenseState.Evaluate();
                CheckEq("grace", LicenseState.Mode, "T130 M5 J-30 => courtoisie maintenue (essai non rallongé)");
                CheckEq(daysAt16, LicenseState.DaysLeft, "T130 M5 J-30 => jours restants inchangés (" + daysAt16 + ")");
                Check(LicenseState.ClockBehind, "T130 M5 J-30 => ClockBehind activé");

                using (MainForm mf = new MainForm())
                {
                    LayoutAudit.PrepareForm(mf, false);
                    mf.NavTo("today");
                    LayoutAudit.ForceLayout(mf);
                    AssertAlertVisibleInMainForm(mf, "en retard", "T130 M5");
                }
            }
            finally
            {
                Clock.Reset();
                LicenseState.ResetAnchors();
                NasLock.Release();
            }
        }
    }
}
