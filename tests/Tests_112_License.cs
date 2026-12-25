// tests/Tests_112_License.cs — 1.1.0 : §3.3 (écran Licence), §3.3 (injection
// de licence avec clé de test générée dans le test) et §3.4 (sauvegardes :
// sauvegarde manuelle horodatée, restauration avec confirmation tapée et
// instantané de sécurité, export horodaté). Aucune clé privée dans le code
// de l'application : la paire RSA de test est jetable et reste ici.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        // --------------------------------------------------------------
        // T136 : écran Licence — 4 états exacts, tarif affiché, boutons
        // Acheter/Support masqués quand l'URL ou l'adresse est vide,
        // deux voies d'activation (coller / importer un fichier .etlic).
        // --------------------------------------------------------------
        private static void T136LicenseScreenStates()
        {
            Prepare("t136");
            AddUsers();
            As(_uGerant);
            bool prevSuppress = Ui.SuppressDialogs;
            Ui.SuppressDialogs = true;
            try
            {
                using (SettingsPage sp = new SettingsPage())
                {
                    sp.Bounds = new Rectangle(0, 0, 1200, 800);
                    LayoutAudit.ForceLayout(sp);
                    TabControl tc = FindControlOfType<TabControl>(sp);
                    if (tc != null)
                    {
                        for (int i = 0; i < tc.TabPages.Count; i++)
                        {
                            if (tc.TabPages[i].Text != null &&
                                tc.TabPages[i].Text.IndexOf("Licence", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                tc.SelectedIndex = i;
                                break;
                            }
                        }
                    }
                    Label licStatus = FindNamed<Label>(sp, "licStatus");
                    Check(licStatus != null, "T136 libellé d'état de licence présent");
                    if (licStatus == null) return;

                    // Etat 1 : essai actif
                    LicenseState.Mode = "trial";
                    LicenseState.DaysLeft = 14;
                    LicenseState.Current = null;
                    LicenseState.ReadOnly = false;
                    LicenseState.ClockAhead = false;
                    LicenseState.ClockInconsistent = false;
                    sp.RefreshData();
                    CheckEq("Essai : 14 jours restants", licStatus.Text, "T136 état essai exact");

                    // Etat 2 : période de courtoisie
                    LicenseState.Mode = "grace";
                    LicenseState.DaysLeft = 15;
                    sp.RefreshData();
                    CheckEq("Période de courtoisie : 15 jours", licStatus.Text, "T136 état courtoisie exact");

                    // Etat 3 : lecture seule (licence ou essai épuisé)
                    LicenseState.Mode = "readonly";
                    LicenseState.DaysLeft = 0;
                    LicenseState.ReadOnly = true;
                    sp.RefreshData();
                    CheckEq("Lecture seule - vos données restent consultables et exportables", licStatus.Text,
                        "T136 état lecture seule exact");
                    Check(licStatus.ForeColor == Theme.DangerText, "T136 état lecture seule en couleur d'alerte");

                    // Etat 4 : licence active (date de fin + cabinet de la licence validée)
                    LicenseInfo info = new LicenseInfo();
                    info.LicenseId = "L-T136";
                    info.Cabinet = "Labo Test SARL";
                    info.Plan = "standard";
                    info.Expiry = "2026-07-31";
                    info.IssuedAt = "2026-03-10";
                    LicenseState.Mode = "licensed";
                    LicenseState.Current = info;
                    LicenseState.ReadOnly = false;
                    LicenseState.DaysLeft = 143;
                    sp.RefreshData();
                    CheckEq("Licence active jusqu'au 31/07/2026 - Labo Test SARL", licStatus.Text,
                        "T136 état licence active exact (date + cabinet)");

                    // Tarif affiché
                    Label licPrice = FindNamed<Label>(sp, "licPrice");
                    Check(licPrice != null, "T136 tarif affiché dans l'onglet");
                    if (licPrice != null)
                        Check(licPrice.Text.Contains(AppInfo.PriceText), "T136 texte du tarif exact : " + AppInfo.PriceText);

                    // Boutons Acheter / Support : masqués si vides, jamais de lien inventé
                    FlatButton buy = FindNamed<FlatButton>(sp, "settings.license.buy");
                    FlatButton support = FindNamed<FlatButton>(sp, "settings.license.support");
                    Check(buy != null, "T136 bouton Acheter présent dans l'onglet");
                    Check(support != null, "T136 bouton Support présent dans l'onglet");
                    Check(PublisherContact.BuyUrl.Length == 0, "T136 URL d'achat vide dans cette version");
                    Check(buy == null || !buy.Visible, "T136 bouton Acheter masqué quand l'URL d'achat est vide");
                    Check(support != null && support.Visible == (PublisherContact.SupportEmail.Length > 0),
                        "T136 bouton Support visible seulement si l'adresse de support est renseignée");

                    // Deux voies d'activation côte à côte, même validation
                    TextBox box = FindNamed<TextBox>(sp, "settings.license.input");
                    Check(box != null && box.Multiline, "T136 voie coller : zone de texte multi-lignes");
                    FlatButton activate = FindNamed<FlatButton>(sp, "settings.license.activate");
                    FlatButton importFile = FindNamed<FlatButton>(sp, "settings.license.importfile");
                    Check(activate != null, "T136 voie coller : bouton Activer présent");
                    Check(importFile != null, "T136 voie importer : bouton présent");
                    if (activate != null)
                        Check(activate.Text.Trim() == "Activer", "T136 libellé exact du bouton d'activation");
                    if (importFile != null)
                        Check(importFile.Text.Contains(".etlic"), "T136 libellé du bouton d'import mentionne .etlic");
                }
            }
            finally
            {
                Ui.SuppressDialogs = prevSuppress;
            }
        }

        // --------------------------------------------------------------
        // T137 : injection de licence — paire RSA générée DANS le test,
        // licence valide acceptée, autres refus précis (autre cabinet,
        // expirée, signature invalide, fichier illisible), et les deux
        // voies d'activation passent par la même validation.
        // --------------------------------------------------------------
        private static void T137LicenseInjection()
        {
            Prepare("t137");
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.RaisonSociale = "Labo Test SARL";
            Store.Save();
            bool prevSuppress = Ui.SuppressDialogs;
            Ui.SuppressDialogs = true;
            try
            {
                // Paire RSA-2048 jetable en mémoire : aucune clé privée dans le
                // code de l'application, aucune clé écrite dans le dépôt.
                string testPub;
                string testPriv;
                using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
                {
                    testPub = rsa.ToXmlString(false);
                    testPriv = rsa.ToXmlString(true);
                }
                DateTime now = Clock.Now();
                JavaScriptSerializer js = new JavaScriptSerializer();

                // 1) licence valide pour ce laboratoire => application activée
                string valid = MakeT137License(js, testPriv, "Labo Test SARL",
                    now.AddDays(120).ToString("yyyy-MM-dd"), now.ToString("yyyy-MM-dd"));
                string cabinet = SettingsPage.ActivateLicenseContent(valid, testPub);
                CheckEq("Labo Test SARL", cabinet, "T137 cabinet activé");
                Check(LicenseState.Mode == "licensed", "T137 licence valide : application activée");
                Check(!LicenseState.ReadOnly, "T137 licence valide : écritures permises");
                Check(LicenseState.Current != null && LicenseState.Current.Cabinet == "Labo Test SARL",
                    "T137 état licence active avec le cabinet de la licence validée");
                Check(File.Exists(LicenseState.LicensePath), "T137 fichier de licence installé sur le poste");

                // 2) licence pour un autre cabinet => refus précis
                string other = MakeT137License(js, testPriv, "Cabinet Autre Ville",
                    now.AddDays(120).ToString("yyyy-MM-dd"), now.ToString("yyyy-MM-dd"));
                CheckThrowsMsg(delegate { SettingsPage.ActivateLicenseContent(other, testPub); },
                    "autre cabinet", "T137 licence d'un autre cabinet refusée");
                Check(LicenseState.Mode == "licensed", "T137 la licence valide reste active après un refus");

                // 3) même cabinet, casse différente => accepté (liaison insensible à la casse)
                string same = MakeT137License(js, testPriv, "labo test sarl",
                    now.AddDays(120).ToString("yyyy-MM-dd"), now.ToString("yyyy-MM-dd"));
                CheckNoThrow(delegate { SettingsPage.ActivateLicenseContent(same, testPub); },
                    "T137 cabinet identique (casse différente) accepté");

                // 4) licence expirée => refus précis
                string expired = MakeT137License(js, testPriv, "Labo Test SARL",
                    now.AddDays(-30).ToString("yyyy-MM-dd"), now.ToString("yyyy-MM-dd"));
                CheckThrowsMsg(delegate { SettingsPage.ActivateLicenseContent(expired, testPub); },
                    "expiré", "T137 licence expirée refusée avec message précis");

                // 5) signature invalide => message précis, sans jargon
                string tampered = TamperT137Signature(valid);
                CheckThrowsMsg(delegate { SettingsPage.ActivateLicenseContent(tampered, testPub); },
                    "n'a pas été émise pour ce logiciel", "T137 signature invalide : message précis");

                // 6) fichier corrompu / illisible => message précis
                CheckThrowsMsg(delegate { SettingsPage.ActivateLicenseContent("ceci n'est pas un fichier de licence", testPub); },
                    "illisible", "T137 fichier corrompu refusé avec message précis");
                string garbage = "ETABLI-LICENSE-1\n###\n###";
                CheckThrowsMsg(delegate { SettingsPage.ActivateLicenseContent(garbage, testPub); },
                    "illisible", "T137 contenu illisible refusé avec message précis");

                // 7) les deux voies (coller puis Activer) passent par la même validation
                using (SettingsPage sp = new SettingsPage())
                {
                    sp.Bounds = new Rectangle(0, 0, 1200, 800);
                    LayoutAudit.ForceLayout(sp);
                    TextBox box = FindNamed<TextBox>(sp, "settings.license.input");
                    Check(box != null && box.Multiline, "T137 voie coller : zone multi-lignes présente");
                    if (box != null)
                    {
                        box.Text = garbage;
                        Ui.LastErrorMessage = "";
                        sp.PerformActivate(testPub);
                        Check(Ui.LastErrorMessage.Contains("illisible"),
                            "T137 voie coller : même message précis que la validation unique");
                        box.Text = valid;
                        Ui.LastErrorMessage = "";
                        sp.PerformActivate(testPub);
                        Check(Ui.LastErrorMessage.Length == 0,
                            "T137 voie coller : activation réussie sans erreur (" + Ui.LastErrorMessage + ")");
                        Check(LicenseState.Mode == "licensed", "T137 voie coller : application activée");
                        Check(box.Text.Length == 0, "T137 zone vidée après activation réussie");
                    }
                }
            }
            finally
            {
                Ui.SuppressDialogs = prevSuppress;
            }
        }

        private static string MakeT137License(JavaScriptSerializer js, string privXml, string cabinet,
            string expiry, string issuedAt)
        {
            LicenseInfo info = new LicenseInfo();
            info.LicenseId = "L-T137";
            info.Cabinet = cabinet;
            info.Plan = "standard";
            info.Expiry = expiry;
            info.IssuedAt = issuedAt;
            string json = js.Serialize(info);
            return LicenseCrypto.Header + "\n" +
                Convert.ToBase64String(Encoding.UTF8.GetBytes(json)) + "\n" +
                SignB64(privXml, Encoding.UTF8.GetBytes(json));
        }

        private static string TamperT137Signature(string content)
        {
            string[] lines = content.Trim().Replace("\r\n", "\n").Split('\n');
            byte[] sig = Convert.FromBase64String(lines[2].Trim());
            sig[sig.Length / 2] ^= 0xFF;
            return lines[0] + "\n" + lines[1] + "\n" + Convert.ToBase64String(sig);
        }

        // --------------------------------------------------------------
        // T140 : sauvegardes — « Sauvegarder maintenant » crée un fichier
        // horodaté, « Restaurer… » exige la confirmation tapée CONFIRMER
        // (refus si le texte est inexact) et crée un instantané de sécurité
        // avant de restaurer les données à l'identique, « Exporter… »
        // produit une copie horodatée.
        // --------------------------------------------------------------
        private static void T140BackupsUi()
        {
            string dir = Prepare("t140");
            AddUsers();
            As(_uGerant);
            Store.Data.Settings.RaisonSociale = "Labo Test SARL";
            Store.Save();
            bool prevSuppress = Ui.SuppressDialogs;
            Ui.SuppressDialogs = true;
            try
            {
                Check(File.Exists(Store.ContainerPath), "T140 conteneur écrit avant sauvegarde");
                Regex nameRe = new Regex("^manuel-\\d{8}-\\d{6}\\.etbak$");

                using (SettingsPage sp = new SettingsPage())
                {
                    sp.Bounds = new Rectangle(0, 0, 1200, 800);
                    LayoutAudit.ForceLayout(sp);
                    // sélectionner l'onglet Sauvegardes (PerformClick exige un contrôle visible)
                    TabControl tc = FindControlOfType<TabControl>(sp);
                    if (tc != null)
                    {
                        for (int i = 0; i < tc.TabPages.Count; i++)
                        {
                            if (tc.TabPages[i].Text != null &&
                                tc.TabPages[i].Text.IndexOf("Sauvegardes", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                tc.SelectedIndex = i;
                                break;
                            }
                        }
                    }

                    // 1) « Sauvegarder maintenant » => fichier horodaté
                    FlatButton nowBtn = FindNamed<FlatButton>(sp, "settings.backup.now");
                    Check(nowBtn != null, "T140 bouton « Sauvegarder maintenant » présent");
                    List<BackupInfo> backups = new List<BackupInfo>();
                    if (nowBtn != null)
                    {
                        Ui.LastErrorMessage = "";
                        nowBtn.PerformClick();
                        backups = BackupEngine.ListBackups(BackupEngine.TargetFolder());
                        Check(backups.Count == 1, "T140 sauvegarde manuelle créée (" + backups.Count +
                            " fichier(s), erreur : " + Ui.LastErrorMessage + ")");
                        if (backups.Count == 1)
                            Check(nameRe.IsMatch(Path.GetFileName(backups[0].Path)),
                                "T140 nom de sauvegarde horodaté (" + Path.GetFileName(backups[0].Path) + ")");
                    }
                    if (backups.Count != 1) return;
                    string b1 = backups[0].Path;

                    // 2) données modifiées après la sauvegarde
                    Client c = new Client();
                    c.Nom = "Cabinet Ajoute Apres";
                    Store.Data.Clients.Add(c);
                    Store.Save();
                    Check(Store.Data.Clients.Count == 1, "T140 client ajouté après la sauvegarde");

                    // 3) « Restaurer… » : confirmation tapée CONFIRMER (refus si inexact)
                    sp.RefreshData();
                    DataGridView grid = FindNamed<DataGridView>(sp, "settings.backups.grid");
                    Check(grid != null && grid.Rows.Count >= 1, "T140 grille des sauvegardes remplie");
                    if (grid != null && grid.Rows.Count >= 1)
                        grid.CurrentCell = grid.Rows[0].Cells[0];
                    FlatButton restoreBtn = FindNamed<FlatButton>(sp, "settings.backup.restore");
                    Check(restoreBtn != null, "T140 bouton « Restaurer… » présent");

                    bool wrongRefused = false;
                    bool confirmEnabled = false;
                    bool dialogSeen = false;
                    Timer t = new Timer();
                    t.Interval = 50;
                    int ticks = 0;
                    t.Tick += delegate
                    {
                        ticks++;
                        Form dlg = null;
                        foreach (Form of in Application.OpenForms)
                        {
                            if (!of.IsDisposed && of.Text == "Restaurer la sauvegarde ?") dlg = of;
                        }
                        if (dlg == null)
                        {
                            if (ticks >= 60) t.Stop();
                            return;
                        }
                        t.Stop();
                        try
                        {
                            dialogSeen = true;
                            List<TextBox> boxes = new List<TextBox>();
                            CollectControls(dlg, boxes);
                            TextBox input = null;
                            foreach (TextBox b in boxes) if (b.Visible) { input = b; break; }
                            List<Button> btns = new List<Button>();
                            CollectControls(dlg, btns);
                            Button ok = null;
                            foreach (Button b in btns)
                            {
                                if (b.Text != null && b.Text.IndexOf("Confirmer", StringComparison.Ordinal) >= 0) { ok = b; break; }
                            }
                            if (input == null || ok == null)
                            {
                                Check(false, "T140 dialogue de confirmation sans champ ou sans bouton");
                                dlg.DialogResult = DialogResult.Cancel;
                                dlg.Close();
                                return;
                            }
                            // texte inexact => refus (le bouton de confirmation reste inactif)
                            input.Text = "CONFIRM";
                            Application.DoEvents();
                            wrongRefused = !ok.Enabled;
                            // texte exact => confirmation possible
                            input.Text = "CONFIRMER";
                            Application.DoEvents();
                            confirmEnabled = ok.Enabled;
                            ok.PerformClick();
                        }
                        finally
                        {
                            t.Stop();
                        }
                    };
                    t.Start();
                    try
                    {
                        if (restoreBtn != null) restoreBtn.PerformClick();
                    }
                    finally
                    {
                        t.Stop();
                        t.Dispose();
                    }
                    Check(dialogSeen, "T140 dialogue de confirmation affiché avant restauration");
                    Check(wrongRefused, "T140 refus quand le texte tapé est inexact (CONFIRM)");
                    Check(confirmEnabled, "T140 confirmation possible quand le texte tapé est exact (CONFIRMER)");

                    // 4) données restaurées à l'identique
                    Check(Store.Data.Clients.Count == 0, "T140 données restaurées : le client ajouté après la sauvegarde a disparu");
                    Check(Store.Data.Settings.RaisonSociale == "Labo Test SARL", "T140 raison sociale relue à l'identique");
                    Check(Store.Data.Users.Count == 4, "T140 utilisateurs relus à l'identique après restauration");

                    // 5) instantané de sécurité créé automatiquement avant la restauration
                    List<BackupInfo> afterRestore = BackupEngine.ListBackups(BackupEngine.TargetFolder());
                    bool hasSecurity = false;
                    foreach (BackupInfo b in afterRestore)
                    {
                        if (Path.GetFileName(b.Path).StartsWith("manual-", StringComparison.Ordinal)) hasSecurity = true;
                    }
                    Check(hasSecurity, "T140 sauvegarde de sécurité créée automatiquement avant la restauration");

                    // 6) « Exporter une sauvegarde vers… » => copie horodatée identique
                    FlatButton exportBtn = FindNamed<FlatButton>(sp, "settings.backup.export");
                    Check(exportBtn != null, "T140 bouton « Exporter une sauvegarde vers… » présent");
                    string exportDir = Path.Combine(dir, "export-cle-usb");
                    string dest = SettingsPage.ExportBackupCopy(b1, exportDir);
                    Check(File.Exists(dest), "T140 copie exportée vers le dossier choisi");
                    Check(Regex.IsMatch(Path.GetFileName(dest), "^etabli-sauvegarde-\\d{8}-\\d{6}\\.etbak$"),
                        "T140 copie horodatée (" + Path.GetFileName(dest) + ")");
                    byte[] src = File.ReadAllBytes(b1);
                    byte[] copy = File.ReadAllBytes(dest);
                    Check(src.Length == copy.Length, "T140 copie de même taille que l'original");
                    bool same = src.Length == copy.Length;
                    for (int i = 0; i < src.Length && same; i++)
                    {
                        if (src[i] != copy[i]) same = false;
                    }
                    Check(same, "T140 copie identique octet par octet à la sauvegarde d'origine");
                }
            }
            finally
            {
                Ui.SuppressDialogs = prevSuppress;
            }
        }
    }
}
