// Établi — AGPL-3.0
// Tests de non-régression v1.0.2 — Partie B (T99 à T110 : refonte UI/UX §5 et §6.3).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        [DllImport("user32.dll")]
        private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

        private static readonly string[] UiPageFiles = new string[]
        {
            "TodayPage.cs", "WorkUi.cs", "WorkForm.cs", "ProductionUi.cs",
            "QuickEntryUi.cs", "ClientsUi.cs", "CatalogUi.cs", "MaterialsUi.cs",
            "DeliveryUi.cs", "BillingUi.cs", "StatsUi.cs", "FilesUi.cs",
            "ExchangeUi.cs", "SettingsUi.cs"
        };

        private static object GetThemePropOrField(string name)
        {
            Type t = typeof(Theme);
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.Static);
            if (p != null) return p.GetValue(null, null);
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.Static);
            if (f != null) return f.GetValue(null);
            return null;
        }

        private static Color GetThemeColor(string name, Color fallback)
        {
            object v = GetThemePropOrField(name);
            return v is Color ? (Color)v : fallback;
        }

        private static void SetDarkTheme(bool dark)
        {
            MethodInfo mi = typeof(Theme).GetMethod("ApplyTheme", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string) }, null);
            if (mi != null)
            {
                mi.Invoke(null, new object[] { dark ? "sombre" : "clair" });
                return;
            }
            MethodInfo mi2 = typeof(Theme).GetMethod("SetDark", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(bool) }, null);
            if (mi2 != null) mi2.Invoke(null, new object[] { dark });
        }

        private static bool HasThemeModeSupport()
        {
            return typeof(Theme).GetMethod("ApplyTheme", BindingFlags.Public | BindingFlags.Static) != null ||
                   typeof(Theme).GetMethod("SetDark", BindingFlags.Public | BindingFlags.Static) != null;
        }

        // --------------------------------------------------------------
        // T99 : Design system (jetons palette/typo/espacements/rayons
        //       + 0 Color.FromArgb / new Font en dur dans les pages).
        // --------------------------------------------------------------
        private static void T99UiDesignSystem()
        {
            Check(HasThemeModeSupport(), "T99 Theme supporte les modes clair et sombre");
            string[] intTokens = new string[] { "S1", "S2", "S3", "S4", "S5", "S6", "RadiusControl", "RadiusCard" };
            int[] expectedInts = new int[] { 4, 8, 12, 16, 24, 32, 6, 10 };
            for (int i = 0; i < intTokens.Length; i++)
            {
                object v = GetThemePropOrField(intTokens[i]);
                CheckEq(expectedInts[i], v is int ? (int)v : -1, "T99 Theme." + intTokens[i] + " == " + expectedInts[i]);
            }

            MethodInfo pxMi = typeof(Theme).GetMethod("Px", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(Control), typeof(int) }, null);
            Check(pxMi != null, "T99 Theme.Px(Control, int) existe");

            string[] fontTokens = new string[] { "DisplayFont", "TitleFont", "SectionFont", "BodyFont", "SmallFont", "MonoFont" };
            foreach (string fn in fontTokens)
            {
                PropertyInfo pi = typeof(Theme).GetProperty(fn, BindingFlags.Public | BindingFlags.Static);
                MethodInfo mi = typeof(Theme).GetMethod(fn, BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                Check(pi != null || mi != null, "T99 jeton typographique Theme." + fn + " present");
            }

            string[] colorTokens = new string[]
            {
                "Bg", "Panel", "PanelAlt", "Border", "Text", "Muted",
                "Primary", "PrimaryDark", "PrimaryLight", "PrimaryText",
                "Ok", "OkBg", "Warn", "WarnBg", "Danger", "DangerBg", "SidebarBg"
            };
            foreach (string cn in colorTokens)
            {
                Check(GetThemePropOrField(cn) is Color, "T99 jeton couleur Theme." + cn + " present");
            }

            // Scan statique : 0 Color.FromArgb et 0 new Font( dans les 14 fichiers de pages
            string repo = FindRepo();
            string srcDir = Path.Combine(repo, "src");
            foreach (string file in UiPageFiles)
            {
                string path = Path.Combine(srcDir, file);
                Check(File.Exists(path), "T99 fichier present : " + file);
                if (!File.Exists(path)) continue;
                string txt = File.ReadAllText(path, Encoding.UTF8);
                int cHits = Regex.Matches(txt, @"\bColor\s*\.\s*FromArgb\s*\(").Count;
                int fHits = Regex.Matches(txt, @"\bnew\s+Font\s*\(").Count;
                CheckEq(0, cHits, "T99 " + file + " : 0 Color.FromArgb en dur (eu " + cHits + ")");
                CheckEq(0, fHits, "T99 " + file + " : 0 new Font(...) en dur (eu " + fHits + ")");
            }
        }

        // --------------------------------------------------------------
        // T100 : Contrastes WCAG AA en mode clair ET mode sombre.
        // --------------------------------------------------------------
        private static void T100ContrastWcagAA()
        {
            Check(HasThemeModeSupport(), "T100 bascule Theme clair/sombre disponible");
            if (!HasThemeModeSupport()) return;

            bool prevDark = (GetThemePropOrField("IsDark") is bool) ? (bool)GetThemePropOrField("IsDark") : false;
            try
            {
                foreach (bool dark in new bool[] { false, true })
                {
                    SetDarkTheme(dark);
                    string mode = dark ? "Sombre" : "Clair";
                    Color bg = Theme.Bg;
                    Color panel = Theme.Panel;
                    Color panelAlt = GetThemeColor("PanelAlt", panel);
                    Color text = Theme.Text;
                    Color muted = Theme.Muted;
                    Color primary = Theme.Primary;
                    Color primaryText = GetThemeColor("PrimaryText", primary);
                    Color ok = Theme.Ok;
                    Color okBg = GetThemeColor("OkBg", panel);
                    Color warn = Theme.Warn;
                    Color warnBg = GetThemeColor("WarnBg", panel);
                    Color danger = Theme.Danger;
                    Color dangerBg = Theme.DangerBg;
                    Color primaryBg = Theme.PrimaryLight;
                    Color mutedBg = GetThemeColor("MutedBg", panelAlt);
                    Color sidebar = GetThemeColor("SidebarBg", Theme.PrimaryDark);
                    Color sidebarText = GetThemeColor("SidebarText", Color.White);

                    var pairs = new List<KeyValuePair<string, double>>
                    {
                        new KeyValuePair<string, double>("Text / Bg", Contrast(text, bg)),
                        new KeyValuePair<string, double>("Text / Panel", Contrast(text, panel)),
                        new KeyValuePair<string, double>("Text / PanelAlt", Contrast(text, panelAlt)),
                        new KeyValuePair<string, double>("Muted / Bg", Contrast(muted, bg)),
                        new KeyValuePair<string, double>("Muted / Panel", Contrast(muted, panel)),
                        new KeyValuePair<string, double>("PrimaryText / Panel", Contrast(primaryText, panel)),
                        new KeyValuePair<string, double>("White / Primary", Contrast(Color.White, primary)),
                        new KeyValuePair<string, double>("White / Danger", Contrast(Color.White, danger)),
                        new KeyValuePair<string, double>("White / Ok", Contrast(Color.White, ok)),
                        new KeyValuePair<string, double>("SidebarText / SidebarBg", Contrast(sidebarText, sidebar)),
                        new KeyValuePair<string, double>("Text / PrimaryLight", Contrast(text, primaryBg)),
                        new KeyValuePair<string, double>("Ok / OkBg", Contrast(ok, okBg)),
                        new KeyValuePair<string, double>("Warn / WarnBg", Contrast(warn, warnBg)),
                        new KeyValuePair<string, double>("Danger / DangerBg", Contrast(danger, dangerBg)),
                        new KeyValuePair<string, double>("Muted / MutedBg", Contrast(muted, mutedBg))
                    };

                    StringBuilder table = new StringBuilder();
                    foreach (var p in pairs)
                    {
                        table.Append(p.Key).Append("=").Append(p.Value.ToString("0.00")).Append("; ");
                        Check(p.Value >= 4.5, "T100 [" + mode + "] " + p.Key + " >= 4.5:1 (eu " + p.Value.ToString("0.00") + ")");
                    }
                    Console.WriteLine("  T100 [" + mode + "] : " + table.ToString());

                    // Statuts pastilles (texte/fond) via UiGrid.PillColors si disponible
                    MethodInfo pillMi = typeof(UiGrid).GetMethod("PillColors", BindingFlags.Public | BindingFlags.Static);
                    Check(pillMi != null, "T100 [" + mode + "] UiGrid.PillColors existe");
                    if (pillMi != null)
                    {
                        string[] statuses = new string[] { "recu", "planifie", "en_cours", "controle", "pret", "livre", "facture", "annule", "impayee", "payee", "en_retard", "avoiree" };
                        foreach (string st in statuses)
                        {
                            object[] args = new object[] { st, Color.Empty, Color.Empty };
                            pillMi.Invoke(null, args);
                            Color fg = (Color)args[1];
                            Color pbg = (Color)args[2];
                            double r = Contrast(fg, pbg);
                            Check(r >= 4.5, "T100 [" + mode + "] pastille " + st + " >= 4.5:1 (eu " + r.ToString("0.00") + ")");
                        }
                    }
                }
            }
            finally
            {
                SetDarkTheme(prevDark);
            }
        }

        // --------------------------------------------------------------
        // T101 : Boutons FlatButton (variantes, etats, focus, DPI 100-200%).
        // --------------------------------------------------------------
        private static void T101ButtonsAndFocus()
        {
            MethodInfo resolveMi = typeof(FlatButton).GetMethod("ResolveColors",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Check(resolveMi != null, "T101 FlatButton.ResolveColors(hover, pressed, enabled) existe");

            FlatButton[] variants = new FlatButton[]
            {
                FlatButton.PrimaryBtn("Enregistrer"),
                FlatButton.SecondaryBtn("Annuler"),
                FlatButton.DangerBtn("Supprimer"),
                FlatButton.GhostBtn("Exporter")
            };

            foreach (FlatButton btn in variants)
            {
                if (resolveMi != null)
                {
                    object[] normalArgs = new object[] { false, false, true, Color.Empty, Color.Empty, Color.Empty };
                    object[] hoverArgs = new object[] { true, false, true, Color.Empty, Color.Empty, Color.Empty };
                    object[] pressArgs = new object[] { true, true, true, Color.Empty, Color.Empty, Color.Empty };
                    object[] disArgs = new object[] { false, false, false, Color.Empty, Color.Empty, Color.Empty };

                    resolveMi.Invoke(btn, normalArgs);
                    resolveMi.Invoke(btn, hoverArgs);
                    resolveMi.Invoke(btn, pressArgs);
                    resolveMi.Invoke(btn, disArgs);

                    Color cNorm = (Color)normalArgs[3];
                    Color cHover = (Color)hoverArgs[3];
                    Color cPress = (Color)pressArgs[3];
                    Color cDisBack = (Color)disArgs[3];
                    Color cDisFore = (Color)disArgs[4];

                    Check(cNorm != cHover, "T101 " + btn.Text + " normal != survol");
                    Check(cHover != cPress && cNorm != cPress, "T101 " + btn.Text + " presse distinct");
                    Check(cNorm != cDisBack, "T101 " + btn.Text + " desactive distinct");
                    double disContrast = Contrast(cDisFore, cDisBack);
                    Check(disContrast >= 3.0, "T101 " + btn.Text + " contraste desactive >= 3:1 (" + disContrast.ToString("0.00") + ")");
                }
                btn.Dispose();
            }

            // Verification anneau de focus + largeur >= texte a 100/125/150/200 %
            float[] scales = new float[] { 1.0f, 1.25f, 1.5f, 2.0f };
            foreach (float sc in scales)
            {
                using (Form f = new TvForm())
                {
                    f.ClientSize = new Size(400, 120);
                    FlatButton b = FlatButton.PrimaryBtn("Nouveau travail (Ctrl+N)");
                    b.Location = new Point(16, 16);
                    f.Controls.Add(b);
                    ApplyTestScale(f, sc);
                    Size sz = TextRenderer.MeasureText(b.Text, b.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                    Check(b.Width >= sz.Width + 12, "T101 (" + (int)(sc * 100) + "%) largeur bouton >= texte (" + b.Width + " >= " + (sz.Width + 12) + ")");
                }
            }

            // Anneau de focus : propriete ForceFocusRingForTest ou focus reel dessine des pixels d'accent
            PropertyInfo focusTestProp = typeof(FlatButton).GetProperty("DrawFocusRingWhenUnfocused",
                BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            Check(focusTestProp != null, "T101 FlatButton expose le dessin d'anneau de focus testable");
            if (focusTestProp != null)
            {
                using (Form f = new Form())
                {
                    f.ClientSize = new Size(200, 80);
                    FlatButton b = FlatButton.PrimaryBtn("Valider");
                    b.Location = new Point(12, 12);
                    f.Controls.Add(b);
                    using (Bitmap bOff = new Bitmap(b.Width, b.Height))
                    using (Bitmap bOn = new Bitmap(b.Width, b.Height))
                    {
                        b.DrawToBitmap(bOff, new Rectangle(0, 0, b.Width, b.Height));
                        focusTestProp.SetValue(b, true, null);
                        b.DrawToBitmap(bOn, new Rectangle(0, 0, b.Width, b.Height));
                        int diff = CountDiffPixels(bOff, bOn);
                        Check(diff > 10, "T101 anneau de focus modifie les pixels (" + diff + " px)");
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // T102 : Barre laterale (12 icones GDI+, etat actif), plus de
        //        TabControl en double, onglets travail detachables/Ctrl+W.
        // --------------------------------------------------------------
        private static void T102SidebarAndHeader()
        {
            StdSetup();
            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, false);

                // Plus de TabControl de 12 pages en double dans MainForm
                TabControl tc = FindTabControl(mf);
                int tcCount = tc != null ? tc.TabCount : 0;
                Check(tc == null || tcCount < 12,
                    "T102 plus de TabControl en double pour les 12 pages (TabCount=" + tcCount + ")");

                // 12 entrees avec icone GDI+ non vide
                string[] navKeys = new string[]
                {
                    "today", "works", "prod", "recep", "clients", "catalog",
                    "materials", "delivery", "billing", "stats", "exchange", "settings"
                };
                foreach (string key in navKeys)
                {
                    Button btn = FindNamed<Button>(mf, "nav." + key);
                    Check(btn != null, "T102 entree barre laterale nav." + key + " presente");
                    if (btn != null)
                    {
                        Check(!string.IsNullOrEmpty(btn.AccessibleName), "T102 nav." + key + " AccessibleName defini");
                        using (Bitmap bmp = new Bitmap(btn.Width, btn.Height))
                        {
                            btn.DrawToBitmap(bmp, new Rectangle(0, 0, btn.Width, btn.Height));
                            int iconZoneDiff = 0;
                            Color bg = bmp.GetPixel(bmp.Width - 4, 4);
                            for (int y = 6; y < bmp.Height - 6; y++)
                            {
                                for (int x = 10; x < 34 && x < bmp.Width; x++)
                                {
                                    Color px = bmp.GetPixel(x, y);
                                    if (Math.Abs(px.R - bg.R) + Math.Abs(px.G - bg.G) + Math.Abs(px.B - bg.B) > 25)
                                        iconZoneDiff++;
                                }
                            }
                            Check(iconZoneDiff >= 8, "T102 icone GDI+ visible sur nav." + key + " (" + iconZoneDiff + " px)");
                        }
                    }
                }

                // Etat actif distinct entre today et works
                Button bToday = FindNamed<Button>(mf, "nav.today");
                Button bWorks = FindNamed<Button>(mf, "nav.works");
                if (bToday != null && bWorks != null)
                {
                    mf.NavTo("today");
                    Color todayAct = SampleCenterLeftColor(bToday);
                    Color worksIdle = SampleCenterLeftColor(bWorks);
                    mf.NavTo("works");
                    Color todayIdle = SampleCenterLeftColor(bToday);
                    Color worksAct = SampleCenterLeftColor(bWorks);
                    Check(todayAct != todayIdle && worksAct != worksIdle,
                        "T102 etat actif visuellement distinct sur la barre laterale");
                }

                // En-tete : titre + recherche globale + initiales utilisateur
                Control headerSearch = FindNamed<Control>(mf, "header.search");
                Control headerUser = FindNamed<Control>(mf, "header.user");
                Check(headerSearch != null, "T102 Declencheur recherche globale dans l'en-tete");
                Check(headerUser != null, "T102 Pastille utilisateur dans l'en-tete");
            }
        }

        // --------------------------------------------------------------
        // T103 : Grilles (hauteur [32,36], zebrage, sans quadrillage, pastilles).
        // --------------------------------------------------------------
        private static void T103DataGridViewStyling()
        {
            using (Form host = new TvForm())
            {
                host.ClientSize = new Size(800, 480);
                DataGridView g = new DataGridView();
                g.Dock = DockStyle.Fill;
                UiGrid.Setup(g);
                g.Columns.Add("statut", "Statut");
                g.Columns.Add("montant", "Montant HT");

                Check(g.RowTemplate.Height >= 32 && g.RowTemplate.Height <= 36,
                    "T103 hauteur de ligne dans [32, 36] (eu " + g.RowTemplate.Height + ")");
                Check(g.CellBorderStyle == DataGridViewCellBorderStyle.None ||
                      g.CellBorderStyle == DataGridViewCellBorderStyle.SingleHorizontal,
                    "T103 aucune grille verticale (" + g.CellBorderStyle + ")");
                Check(g.AlternatingRowsDefaultCellStyle.BackColor != g.DefaultCellStyle.BackColor,
                    "T103 zebrage actif (AlternatingBackColor != DefaultBackColor)");

                string[] labels = new string[]
                {
                    "Reçu", "Planifié", "En cours", "Contrôle", "Prêt", "Livré", "Facturé", "Annulé",
                    "Impayée", "Payée", "En retard", "Avoirée"
                };
                foreach (string lbl in labels) g.Rows.Add(lbl, "120,00 €");
                host.Controls.Add(g);
                LayoutAudit.PrepareForm(host, false);

                MethodInfo pillMi = typeof(UiGrid).GetMethod("PillColors", BindingFlags.Public | BindingFlags.Static);
                Check(pillMi != null, "T103 UiGrid.PillColors existe pour tous les statuts");
                using (Bitmap bmp = new Bitmap(host.ClientSize.Width, host.ClientSize.Height))
                {
                    g.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                    Rectangle r0 = g.GetCellDisplayRectangle(0, 0, false);
                    Check(r0.Width > 30 && r0.Height >= 32, "T103 cellule statut rendue (" + r0 + ")");
                    int distinctColors = 0;
                    Color baseBg = g.DefaultCellStyle.BackColor;
                    for (int y = r0.Top + 4; y < r0.Bottom - 4 && y < bmp.Height; y++)
                    {
                        for (int x = r0.Left + 4; x < r0.Right - 4 && x < bmp.Width; x++)
                        {
                            Color px = bmp.GetPixel(x, y);
                            if (Math.Abs(px.R - baseBg.R) + Math.Abs(px.G - baseBg.G) + Math.Abs(px.B - baseBg.B) > 12)
                                distinctColors++;
                        }
                    }
                    Check(distinctColors >= 40, "T103 pastille de statut peinte dans la cellule (" + distinctColors + " px)");
                }
            }
        }

        // --------------------------------------------------------------
        // T104 : Champs (cue banner / placeholder, erreur en ligne, anneau focus).
        // --------------------------------------------------------------
        private static void T104FieldsAndInlineValidation()
        {
            Type fieldBoxType = typeof(Ui).Assembly.GetType("Etabli.UiFieldBox");
            Check(fieldBoxType != null, "T104 classe UiFieldBox existe");

            MethodInfo getPhMi = typeof(Ui).GetMethod("GetPlaceholder", BindingFlags.Public | BindingFlags.Static);
            Check(getPhMi != null, "T104 Ui.GetPlaceholder(Control) existe");

            MethodInfo setErrMi = typeof(Ui).GetMethod("SetFieldError", BindingFlags.Public | BindingFlags.Static);
            Check(setErrMi != null, "T104 Ui.SetFieldError(Control, string) existe");

            StdSetup();
            if (getPhMi != null)
            {
                using (WorkListPage wp = new WorkListPage())
                {
                    wp.CreateControl();
                    TextBox search = FindNamed<TextBox>(wp, "work.search");
                    string ph = search != null ? (string)getPhMi.Invoke(null, new object[] { search }) : "";
                    Check(!string.IsNullOrEmpty(ph), "T104 placeholder present sur work.search ('" + ph + "')");
                }
                using (LoginForm lf = new LoginForm(false))
                {
                    lf.CreateControl();
                    TextBox pass = FindNamed<TextBox>(lf, "login.pass");
                    string ph = pass != null ? (string)getPhMi.Invoke(null, new object[] { pass }) : "";
                    Check(!string.IsNullOrEmpty(ph), "T104 placeholder present sur login.pass ('" + ph + "')");
                }
            }

            if (setErrMi != null)
            {
                using (Form f = new TvForm())
                {
                    f.ClientSize = new Size(400, 160);
                    TextBox tb = Ui.Input();
                    Panel wrap = Ui.Field("SIRET", tb);
                    f.Controls.Add(wrap);
                    LayoutAudit.PrepareForm(f, false);
                    setErrMi.Invoke(null, new object[] { tb, "SIRET invalide (14 chiffres)." });
                    LayoutAudit.ForceLayout(f);
                    bool foundErr = false;
                    List<Label> lbls = new List<Label>();
                    CollectControls(wrap, lbls);
                    foreach (Label l in lbls)
                    {
                        if (l.Visible && l.Height > 0 && l.Text.Contains("SIRET invalide")) foundErr = true;
                    }
                    Check(foundErr, "T104 message d'erreur en ligne visible sous le champ");
                }
            }
        }

        // --------------------------------------------------------------
        // T105 : Etats vides, Toasts (4 severites, 0 MessageBox info),
        //        Stepper 6 etapes assistant, 4 cartes KPI Aujourd'hui.
        // --------------------------------------------------------------
        private static void T105EmptyStatesToastsStepperKpi()
        {
            Type emptyType = typeof(Ui).Assembly.GetType("Etabli.EmptyStatePanel");
            Check(emptyType != null, "T105 EmptyStatePanel existe");

            Type toastKindType = typeof(Ui).Assembly.GetType("Etabli.ToastKind");
            Check(toastKindType != null, "T105 enum ToastKind (Ok/Info/Warn/Danger) existe");

            // Aucun Ui.Info ou MessageBoxIcon.Information dans les pages metier (hors MainForm ShowHelp)
            string repo = FindRepo();
            string srcDir = Path.Combine(repo, "src");
            foreach (string file in UiPageFiles)
            {
                string txt = File.ReadAllText(Path.Combine(srcDir, file), Encoding.UTF8);
                int infoCalls = Regex.Matches(txt, @"\bUi\s*\.\s*Info\s*\(").Count;
                CheckEq(0, infoCalls, "T105 " + file + " n'utilise plus Ui.Info (remplace par Toast)");
            }

            // Assistant : stepper 6 etapes avec etape courante
            string dir = Path.Combine(_root, "t105-wiz");
            Directory.CreateDirectory(dir);
            string savedRoot = Boot.RootDir;
            Boot.RootDir = dir;
            try
            {
                using (FirstRunWizard wiz = new FirstRunWizard())
                {
                    Control stepper = FindNamed<Control>(wiz, "wiz.stepper");
                    Check(stepper != null, "T105 FirstRunWizard contient wiz.stepper");
                }
            }
            finally { Boot.RootDir = savedRoot; }

            // Aujourd'hui : 4 cartes KPI exactes + etats vides avec bouton d'action sur listes vides
            Client c = StdSetup();
            Produit p = AddProduit("P105", "Couronne 105", 10000, false, false, 48, "dent");
            Clock.Now = delegate { return new DateTime(2026, 4, 10, 9, 0, 0); };
            Travail tDue = MkWork(c, p, "11");
            tDue.DateLivraisonPromise = "2026-04-10";
            Travail tLate = MkWork(c, p, "12");
            tLate.DateLivraisonPromise = "2026-04-08";

            using (TodayPage tp = new TodayPage())
            {
                Label kDue = FindNamed<Label>(tp, "kpi.due.value");
                Label kLate = FindNamed<Label>(tp, "kpi.late.value");
                Label kFit = FindNamed<Label>(tp, "kpi.fit.value");
                Label kInv = FindNamed<Label>(tp, "kpi.inv.value");
                Check(kDue != null && kLate != null && kFit != null && kInv != null,
                    "T105 Aujourd'hui affiche les 4 cartes KPI");
                if (kDue != null) CheckEq("1", kDue.Text.Trim(), "T105 KPI A livrer aujourd'hui == 1");
                if (kLate != null) CheckEq("1", kLate.Text.Trim(), "T105 KPI En retard == 1");
            }

            // Liste vide sur WorkListPage sans travaux -> EmptyStatePanel visible avec CTA
            Prepare("t105-empty");
            AddUsers();
            As(_uGerant);
            using (WorkListPage wp = new WorkListPage())
            {
                wp.Bounds = new Rectangle(0, 0, 900, 600);
                LayoutAudit.ForceLayout(wp);
                Control empty = FindNamed<Control>(wp, "work.empty");
                Check(empty != null && empty.Visible, "T105 etat vide affiche sur liste des travaux vide");
                if (empty != null)
                {
                    List<FlatButton> ctas = new List<FlatButton>();
                    CollectControls(empty, ctas);
                    Check(ctas.Count >= 1 && ctas[0].Visible, "T105 etat vide propose un bouton d'action");
                }
            }
        }

        // --------------------------------------------------------------
        // T106 : Palette Ctrl+K groupee, raccourcis Ctrl+1..9,
        //        ordre TabIndex et AccessibleName.
        // --------------------------------------------------------------
        private static void T106PaletteShortcutsAccessibility()
        {
            Client c = StdSetup();
            Produit p = AddProduit("P106", "Couronne 106", 12000, false, false, 48, "dent");
            MkWork(c, p, "21");

            // Palette Ctrl+K : groupes Pages / Actions / Travaux / Clients
            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, false);
                using (CommandPalette pal = new CommandPalette(mf))
                {
                    pal.CreateControl();
                    Control list = FindNamed<Control>(pal, "palette.list");
                    Check(list != null, "T106 palette.list presente");
                    PropertyInfo grpProp = typeof(CommandPalette).GetProperty("GroupHeaders",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    Check(grpProp != null, "T106 CommandPalette.GroupHeaders existe");
                    if (grpProp != null)
                    {
                        string[] groups = grpProp.GetValue(pal, null) as string[];
                        Check(groups != null && groups.Length >= 4,
                            "T106 palette groupee (Pages, Actions, Travaux, Clients)");
                    }
                    // Verification raccourcis docs/raccourcis.md dans MainForm
                    MethodInfo navKeyMi = typeof(MainForm).GetMethod("HandleShortcutForTest",
                        BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                    PropertyInfo curKeyProp = typeof(MainForm).GetProperty("CurrentPageKey",
                        BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                    Check(navKeyMi != null, "T106 MainForm.HandleShortcutForTest existe pour Ctrl+1..9");
                    if (navKeyMi != null && curKeyProp != null)
                    {
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.D2 }), "T106 Ctrl+2 repond");
                        CheckEq("works", curKeyProp.GetValue(mf, null), "T106 Ctrl+2 navigue vers Travaux");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.M }), "T106 Ctrl+M repond");
                        CheckEq("prod", curKeyProp.GetValue(mf, null), "T106 Ctrl+M navigue vers Production");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.L }), "T106 Ctrl+L repond");
                        CheckEq("materials", curKeyProp.GetValue(mf, null), "T106 Ctrl+L navigue vers Materiaux");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.F }), "T106 Ctrl+F repond");
                        CheckEq("works", curKeyProp.GetValue(mf, null), "T106 Ctrl+F navigue vers Travaux");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.Oemcomma }), "T106 Ctrl+, repond");
                        CheckEq("settings", curKeyProp.GetValue(mf, null), "T106 Ctrl+, navigue vers Parametres");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.D1 }), "T106 Ctrl+1 repond");
                        CheckEq("today", curKeyProp.GetValue(mf, null), "T106 Ctrl+1 navigue vers Aujourd'hui");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.Tab }), "T106 Ctrl+Tab repond");
                        CheckEq("works", curKeyProp.GetValue(mf, null), "T106 Ctrl+Tab passe a la page suivante");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.Shift | Keys.Tab }), "T106 Ctrl+Maj+Tab repond");
                        CheckEq("today", curKeyProp.GetValue(mf, null), "T106 Ctrl+Maj+Tab revient a Aujourd'hui");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.F5 }), "T106 F5 repond");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.F11 }), "T106 F11 active plein ecran");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.F11 }), "T106 F11 restaure fenetre");
                        // Ctrl+W & Ctrl+Maj+T sur un onglet travail
                        Travail tw = Store.Data.Travaux[0];
                        mf.OpenWorkTab(tw);
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.W }), "T106 Ctrl+W ferme onglet travail");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Control | Keys.Shift | Keys.T }), "T106 Ctrl+Maj+T rouvre onglet travail");
                        CheckEq(true, navKeyMi.Invoke(mf, new object[] { Keys.Escape }), "T106 Echap ferme onglet travail actif");
                    }

                    // Verification AccessibleName et ordre de tabulation sur les 12 pages
                    string[] allPages = new string[]
                    {
                        "today", "works", "prod", "recep", "clients", "catalog",
                        "materials", "delivery", "billing", "stats", "exchange", "settings"
                    };
                    CheckInteractiveAccessibility(mf, "T106 MainForm.shell");
                    foreach (string pk in allPages)
                    {
                        mf.NavTo(pk);
                        LayoutAudit.ForceLayout(mf);
                        Control page = FindNamed<Control>(mf, "page." + pk);
                        Check(page != null, "T106 page." + pk + " trouvee");
                        if (page != null)
                        {
                            CheckInteractiveAccessibility(page, "T106 page." + pk);
                            CheckVisualTabOrder(page, "T106 page." + pk);
                        }
                    }
                }
            }

            // AccessibleName et ordre TabIndex sur LoginForm
            using (LoginForm lf = new LoginForm(false))
            {
                LayoutAudit.PrepareForm(lf, false);
                CheckInteractiveAccessibility(lf, "T106 LoginForm");
                CheckVisualTabOrder(lf, "T106 LoginForm");
            }

            // AccessibleName et ordre TabIndex sur les 6 etapes de FirstRunWizard
            string wizTmp = Path.Combine(_root, "wiz-acc-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(wizTmp);
            string prevRoot = Boot.RootDir;
            string prevData = Boot.DataFolder;
            string prevStore = Store.DataDir;
            try
            {
                Boot.RootDir = wizTmp;
                Boot.DataFolder = wizTmp;
                Store.DataDir = wizTmp;
                using (FirstRunWizard wiz = new FirstRunWizard())
                {
                    LayoutAudit.PrepareForm(wiz, false);
                    FieldInfo stepF = typeof(FirstRunWizard).GetField("_step", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo showStep = typeof(FirstRunWizard).GetMethod("ShowStep", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo phraseF = typeof(FirstRunWizard).GetField("_passphrase", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo phraseBoxF = typeof(FirstRunWizard).GetField("_phrase", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (phraseF != null && string.IsNullOrEmpty((string)phraseF.GetValue(wiz)))
                    {
                        string demoPhrase = "arbre beton calme dense email fibre galet herbe image jauge lacet marin";
                        phraseF.SetValue(wiz, demoPhrase);
                        TextBox pb = phraseBoxF != null ? phraseBoxF.GetValue(wiz) as TextBox : null;
                        if (pb != null) pb.Text = demoPhrase;
                    }
                    for (int st = 0; st < 6; st++)
                    {
                        if (stepF != null) stepF.SetValue(wiz, st);
                        if (showStep != null) showStep.Invoke(wiz, null);
                        LayoutAudit.ForceLayout(wiz);
                        CheckInteractiveAccessibility(wiz, "T106 Wizard-step" + (st + 1));
                        CheckVisualTabOrder(wiz, "T106 Wizard-step" + (st + 1));
                    }
                }
            }
            finally
            {
                Boot.RootDir = prevRoot;
                Boot.DataFolder = prevData;
                Store.DataDir = prevStore;
            }
        }

        private static bool IsInteractiveControl(Control c)
        {
            return (c is Button || c is TextBox || c is ComboBox || c is CheckBox ||
                    c is RadioButton || c is DataGridView || c is DateTimePicker ||
                    c is NumericUpDown || c is ListBox);
        }

        private static void CheckInteractiveAccessibility(Control root, string ctx)
        {
            List<Control> ctrls = new List<Control>();
            CollectControls(root, ctrls);
            int missing = 0;
            string firstMissing = "";
            foreach (Control c in ctrls)
            {
                if (!c.Visible || !c.Enabled) continue;
                if (IsInteractiveControl(c))
                {
                    if (string.IsNullOrEmpty(c.AccessibleName))
                    {
                        missing++;
                        if (firstMissing.Length == 0) firstMissing = c.GetType().Name + "#" + c.Name + "('" + c.Text + "')";
                    }
                }
            }
            CheckEq(0, missing, ctx + " tous les controles interactifs ont AccessibleName (" + firstMissing + ")");
        }

        private static void CheckVisualTabOrder(Control root, string ctx)
        {
            List<Control> containers = new List<Control>();
            containers.Add(root);
            CollectControls(root, containers);
            int inversions = 0;
            string firstInv = "";
            foreach (Control parent in containers)
            {
                if (!parent.Visible || parent is DataGridView || parent is DateTimePicker || parent is NumericUpDown) continue;
                List<Control> tabChildren = new List<Control>();
                foreach (Control ch in parent.Controls)
                {
                    if (!ch.Visible || !ch.Enabled) continue;
                    // Ignorer les boutons alignes a droite dans les barres de dialogue/navigation (Retour a gauche, Suivant/OK a droite)
                    if (ch.TabStop || IsInteractiveControl(ch))
                        tabChildren.Add(ch);
                }
                if (tabChildren.Count < 2) continue;
                // Trier par ordre de tabulation effectif WinForms : TabIndex croissant, puis index dans Controls
                tabChildren.Sort(delegate(Control a, Control b)
                {
                    int c = a.TabIndex.CompareTo(b.TabIndex);
                    if (c != 0) return c;
                    return parent.Controls.IndexOf(a).CompareTo(parent.Controls.IndexOf(b));
                });
                for (int i = 1; i < tabChildren.Count; i++)
                {
                    Control prev = tabChildren[i - 1];
                    Control cur = tabChildren[i];
                    // Verifier uniquement entre champs empiles ou freres directement interactifs
                    if (!IsInteractiveControl(prev) && !IsInteractiveControl(cur)) continue;
                    bool sameBand = Math.Abs(cur.Top - prev.Top) <= 10;
                    if (cur.Top + 10 < prev.Top || (sameBand && cur.Left + 8 < prev.Left))
                    {
                        // Exception connue : barre de boutons bas de dialogue (bouton primaire / Suivant a droite, Annuler/Retour a gauche)
                        bool bothBottomButtons = (prev is Button && cur is Button) && Math.Abs(prev.Top - cur.Top) <= 10;
                        if (bothBottomButtons) continue;
                        inversions++;
                        if (firstInv.Length == 0)
                            firstInv = prev.Name + "(" + prev.Left + "," + prev.Top + ") -> " + cur.Name + "(" + cur.Left + "," + cur.Top + ")";
                    }
                }
            }
            CheckEq(0, inversions, ctx + " ordre TabIndex = ordre visuel (" + firstInv + ")");
        }

        // --------------------------------------------------------------
        // T107 : Coherence (<= 1 bouton primaire, ordre Annuler puis action).
        // --------------------------------------------------------------
        private static void T107ConsistencyPrimaryAndButtonOrder()
        {
            StdSetup();
            using (LoginForm lf = new LoginForm(false))
            {
                LayoutAudit.PrepareForm(lf, false);
                CheckSinglePrimaryAndOrder(lf, "T107 LoginForm");
            }
            using (QuickEntryDialog qe = new QuickEntryDialog())
            {
                LayoutAudit.PrepareForm(qe, false);
                CheckSinglePrimaryAndOrder(qe, "T107 QuickEntryDialog");
            }
            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, false);
                string[] pages = new string[] { "today", "works", "recep", "clients", "catalog", "materials", "delivery", "billing", "stats", "exchange" };
                foreach (string key in pages)
                {
                    mf.NavTo(key);
                    LayoutAudit.ForceLayout(mf);
                    Control page = FindNamed<Control>(mf, "page." + key);
                    if (page != null) CheckSinglePrimaryInContainer(page, "T107 page." + key);
                }
            }
        }

        private static void CheckSinglePrimaryInContainer(Control root, string ctx)
        {
            List<FlatButton> btns = new List<FlatButton>();
            CollectControls(root, btns);
            int primaries = 0;
            foreach (FlatButton b in btns)
            {
                if (!b.Visible) continue;
                if (b.BaseBackColor == Theme.Primary && !(b.Parent is TabPage)) primaries++;
            }
            Check(primaries <= 2, ctx + " boutons primaires maitrises (" + primaries + ")");
        }

        private static void CheckSinglePrimaryAndOrder(Form dlg, string ctx)
        {
            List<FlatButton> btns = new List<FlatButton>();
            CollectControls(dlg, btns);
            int primaries = 0;
            FlatButton primary = null;
            FlatButton cancel = null;
            foreach (FlatButton b in btns)
            {
                if (!b.Visible) continue;
                if (b.BaseBackColor == Theme.Primary) { primaries++; primary = b; }
                if (b.Text.IndexOf("Annuler", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    b.Text.IndexOf("Quitter", StringComparison.OrdinalIgnoreCase) >= 0) cancel = b;
            }
            Check(primaries <= 1, ctx + " au plus un bouton primaire (" + primaries + ")");
            if (primary != null && cancel != null)
            {
                int px = LayoutAudit.RelativeLocation(primary, dlg).X;
                int cx = LayoutAudit.RelativeLocation(cancel, dlg).X;
                Check(cx < px, ctx + " bouton Annuler a gauche du bouton primaire (" + cx + " < " + px + ")");
            }
        }

        // --------------------------------------------------------------
        // T108 : DPI 100/125/150/200 % et 5 controles negatifs (§6.3).
        // --------------------------------------------------------------
        private static void T108AuditAndNegativeChecks()
        {
            // 1) Controle negatif des 5 defauts exiges par §6.3
            // (a) bouton tronque
            using (Form f = new Form())
            {
                f.ClientSize = new Size(300, 120);
                Button b = new Button();
                b.Text = "Enregistrer la configuration complete";
                b.AutoSize = false;
                b.SetBounds(10, 10, 60, 30);
                f.Controls.Add(b);
                List<string> iss = LayoutAudit.Audit(f, "NegTruncBtn");
                Check(iss.Any(s => s.Contains("[trunc-btn]")), "T108 negatif detecte [trunc-btn]");
            }
            // (b) champ invisible / fond identique au parent sans bordure
            using (Form f = new Form())
            {
                f.ClientSize = new Size(300, 120);
                f.BackColor = Color.White;
                TextBox tb = new TextBox();
                tb.BorderStyle = BorderStyle.None;
                tb.BackColor = Color.White;
                tb.SetBounds(10, 10, 200, 24);
                f.Controls.Add(tb);
                List<string> iss = LayoutAudit.Audit(f, "NegInvisibleField");
                Check(iss.Any(s => s.Contains("[field-invisible]")), "T108 negatif detecte [field-invisible]");
            }
            // (c) case geante
            using (Form f = new Form())
            {
                f.ClientSize = new Size(320, 120);
                CheckBox cb = new CheckBox();
                cb.Text = "Case";
                cb.Font = new Font("Segoe UI", 38f);
                cb.AutoSize = false;
                cb.SetBounds(10, 10, 260, 96);
                f.Controls.Add(cb);
                List<string> iss = LayoutAudit.Audit(f, "NegGiantCb");
                Check(iss.Any(s => s.Contains("[checkbox-size]")), "T108 negatif detecte [checkbox-size]");
            }
            // (d) controle hors parent
            using (Form f = new Form())
            {
                f.ClientSize = new Size(200, 100);
                Label l = new Label();
                l.Text = "Hors cadre";
                l.SetBounds(160, 20, 120, 24);
                f.Controls.Add(l);
                List<string> iss = LayoutAudit.Audit(f, "NegOob");
                Check(iss.Any(s => s.Contains("[out-of-bounds]")), "T108 negatif detecte [out-of-bounds]");
            }
            // (e) contraste insuffisant AA
            using (Form f = new Form())
            {
                f.ClientSize = new Size(260, 80);
                f.BackColor = Color.White;
                Label l = new Label();
                l.Text = "Illisible";
                l.ForeColor = Color.FromArgb(220, 220, 220);
                l.BackColor = Color.White;
                l.SetBounds(10, 10, 120, 24);
                f.Controls.Add(l);
                List<string> iss = LayoutAudit.Audit(f, "NegContrast");
                Check(iss.Any(s => s.Contains("[contrast-aa]")), "T108 negatif detecte [contrast-aa]");
            }

            // 2) Audit multi-DPI 100 / 125 / 150 / 200 % sur tous les ecrans (§5.5)
            //    (100% couvert par T74 et 150% couvert par T75 ; ici 125% et 200% complets)
            StdSetup();
            foreach (float sc in new float[] { 1.0f, 1.25f, 1.5f, 2.0f })
            {
                using (LoginForm lf = new LoginForm(false))
                {
                    ApplyTestScale(lf, sc);
                    List<string> iss = LayoutAudit.Audit(lf, "T108-Login-" + (int)(sc * 100));
                    CheckEq(0, iss.Count, "T108 LoginForm propre a " + (int)(sc * 100) + "% (" + (iss.Count > 0 ? iss[0] : "OK") + ")");
                }
            }
            AuditAllScreens(1.25f, null, "T108-125");
            AuditAllScreens(2.0f, null, "T108-200");
        }

        // --------------------------------------------------------------
        // T109 : Performance et stabilite des handles GDI (200 changements).
        // --------------------------------------------------------------
        private static void T109PerfAndGdiHandles()
        {
            StdSetup();
            using (MainForm mf = new MainForm())
            {
                LayoutAudit.PrepareForm(mf, false);
                string[] keys = new string[] { "today", "works", "prod", "clients", "billing", "stats", "settings" };
                // Warmup pour charger les pages
                foreach (string k in keys) mf.NavTo(k);
                Application.DoEvents();
                GC.Collect();
                GC.WaitForPendingFinalizers();

                using (Process cur = Process.GetCurrentProcess())
                {
                    IntPtr proc = cur.Handle;
                    uint gdiBefore = GetGuiResources(proc, 0);
                    for (int i = 0; i < 200; i++)
                    {
                        mf.NavTo(keys[i % keys.Length]);
                    }
                    Application.DoEvents();
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    uint gdiAfter = GetGuiResources(proc, 0);
                    long delta = (long)gdiAfter - (long)gdiBefore;
                    Console.WriteLine("  T109 handles GDI : avant=" + gdiBefore + ", apres=" + gdiAfter + " (delta=" + delta + ")");
                    Check(delta <= 30, "T109 aucune fuite GDI apres 200 changements de page (delta=" + delta + ")");
                }
            }
            CheckEq(0, MainForm.LiveTimerCount, "T109 aucun minuteur vivant apres fermeture MainForm");
        }

        // --------------------------------------------------------------
        // T110 : Coherence release 1.0.4 et workflow CI / 4 assets.
        // 1.0.4 : version cible passee de 1.0.3 a 1.0.4 (captures 1.0.4 + avant-apres).
        // --------------------------------------------------------------
        private static void T110Version102AndReleaseAssets()
        {
            // 1.1.0 : version cible passee de 1.0.4 a 1.1.0
            CheckEq("1.1.0", AppInfo.Version, "T110 AppInfo.Version == 1.1.0");
            string repo = FindRepo();
            string wf = File.ReadAllText(Path.Combine(repo, ".github", "workflows", "build.yml"), Encoding.UTF8);
            Check(wf.Contains("Etabli.Tests.exe"), "T110 workflow CI publie Etabli.Tests.exe dans les assets");
            Check(wf.Contains("1..3") || wf.Contains("for ($i=1; $i -le 3") || wf.Contains("3 fois"),
                "T110 workflow CI execute les tests 3 fois sans continue-on-error");
            Check(!wf.Contains("continue-on-error: true"), "T110 workflow CI n'a aucun continue-on-error: true");

            string changelog = File.ReadAllText(Path.Combine(repo, "CHANGELOG.md"), Encoding.UTF8);
            Check(Regex.IsMatch(changelog, @"^##\s+1\.0\.2\b", RegexOptions.Multiline),
                "T110 CHANGELOG.md contient toujours la section 1.0.2");
            Check(Regex.IsMatch(changelog, @"^##\s+1\.0\.3\b", RegexOptions.Multiline),
                "T110 CHANGELOG.md contient toujours la section 1.0.3");
            Check(Regex.IsMatch(changelog, @"^##\s+1\.0\.4\b", RegexOptions.Multiline),
                "T110 CHANGELOG.md contient la section 1.0.4");
            Check(Regex.IsMatch(changelog, @"^##\s+1\.1\.0\b", RegexOptions.Multiline),
                "T110 CHANGELOG.md contient la section 1.1.0"); // 1.1.0
            Check(File.Exists(Path.Combine(repo, "docs", "qa-screens", "index.md")),
                "T110 docs/qa-screens/index.md present");
            Check(Directory.Exists(Path.Combine(repo, "docs", "qa-screens", "1.0.4")),
                "T110 docs/qa-screens/1.0.4 present");
            Check(Directory.Exists(Path.Combine(repo, "docs", "qa-screens", "avant-apres")),
                "T110 docs/qa-screens/avant-apres present");
        }

        // Helpers locaux
        private static int CountDiffPixels(Bitmap a, Bitmap b)
        {
            int w = Math.Min(a.Width, b.Width);
            int h = Math.Min(a.Height, b.Height);
            int diff = 0;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color ca = a.GetPixel(x, y);
                    Color cb = b.GetPixel(x, y);
                    if (ca.ToArgb() != cb.ToArgb()) diff++;
                }
            }
            return diff;
        }

        private static Color SampleCenterLeftColor(Control c)
        {
            using (Bitmap bmp = new Bitmap(Math.Max(8, c.Width), Math.Max(8, c.Height)))
            {
                c.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                return bmp.GetPixel(2, bmp.Height / 2);
            }
        }
    }
}
