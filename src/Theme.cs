// Établi — AGPL-3.0
// Design system centralisé : palettes clair/sombre WCAG AA, typographie,
// échelle d'espacements 4px, rayons, ombres, DPI et préférence locale poste.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Etabli
{
    public static class Theme
    {
        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        // Jetons d'espacement (multiples de 4 px à 96 dpi)
        public const int S1 = 4;
        public const int S2 = 8;
        public const int S3 = 12;
        public const int S4 = 16;
        public const int S5 = 24;
        public const int S6 = 32;

        // Rayons d'angles arrondis
        public const int RadiusControl = 6;
        public const int RadiusCard = 10;

        public static string Mode { get; private set; }
        public static bool IsDark { get; private set; }
        public static bool SidebarCollapsed { get; set; }
        internal static string PrefPathOverride { get; set; }

        public static event Action ThemeChanged;

        // Palette dynamique (initialisée en mode clair)
        public static Color Primary;
        public static Color PrimaryDark;
        public static Color PrimaryHover;
        public static Color PrimaryPressed;
        public static Color PrimaryLight;
        public static Color PrimaryText;
        public static Color Accent;

        public static Color Bg;
        public static Color Panel;
        public static Color PanelAlt;
        public static Color Text;
        public static Color Muted;
        public static Color MutedBg;
        public static Color Border;
        public static Color BorderFocus;

        public static Color Danger;
        public static Color DangerHover;
        public static Color DangerPressed;
        public static Color DangerBg;
        public static Color Ok;
        public static Color OkBg;
        public static Color Warn;
        public static Color WarnBg;
        public static Color Amber;

        public static Color SecondaryHover;
        public static Color SecondaryPressed;
        public static Color GhostHover;
        public static Color GhostPressed;
        public static Color DisabledBack;
        public static Color DisabledFore;

        public static Color SidebarBg;
        public static Color SidebarHover;
        public static Color SidebarActive;
        public static Color SidebarText;
        public static Color SidebarMuted;

        // Statuts dents (schéma dentaire — conservés sobres)
        public static Color ToothSain = Color.White;
        public static Color ToothCarie = Color.FromArgb(239, 68, 68);
        public static Color ToothResto = Color.FromArgb(59, 130, 246);
        public static Color ToothAbsent = Color.FromArgb(203, 213, 225);
        public static Color ToothCouronne = Color.FromArgb(245, 158, 11);
        public static Color ToothImplant = Color.FromArgb(139, 92, 246);
        public static Color ToothProthese = Color.FromArgb(20, 184, 166);
        public static Color ToothIncluse = Color.FromArgb(226, 232, 240);

        // Polices mises en cache (aucun leak GDI)
        private static readonly Font _displayFont = new Font("Segoe UI", 20f, FontStyle.Bold);
        private static readonly Font _titleFont = new Font("Segoe UI", 14f, FontStyle.Bold);
        private static readonly Font _sectionFont = new Font("Segoe UI", 11f, FontStyle.Bold);
        private static readonly Font _bodyFont = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        private static readonly Font _bodyBoldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private static readonly Font _smallFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        private static readonly Font _smallBoldFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        private static readonly Font _monoFont = new Font("Consolas", 9.5f, FontStyle.Regular);
        private static readonly Font _monoLargeFont = new Font("Consolas", 13.5f, FontStyle.Regular);
        private static readonly Dictionary<string, Font> _fontCache = new Dictionary<string, Font>();

        public static Font DisplayFont { get { return _displayFont; } }
        public static Font TitleFont { get { return _titleFont; } }
        public static Font SectionFont { get { return _sectionFont; } }
        public static Font BodyFont { get { return _bodyFont; } }
        public static Font BodyBoldFont { get { return _bodyBoldFont; } }
        public static Font SmallFont { get { return _smallFont; } }
        public static Font SmallBoldFont { get { return _smallBoldFont; } }
        public static Font MonoFont { get { return _monoFont; } }
        public static Font MonoLargeFont { get { return _monoLargeFont; } }

        public static Font FontOf(float sizePt, FontStyle style)
        {
            string key = sizePt.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + (int)style;
            Font f;
            if (!_fontCache.TryGetValue(key, out f))
            {
                f = new Font("Segoe UI", sizePt, style);
                _fontCache[key] = f;
            }
            return f;
        }

        static Theme()
        {
            ApplyTheme("clair");
        }

        public static int Px(Control c, int basePx)
        {
            float scale = 1.0f;
            if (c != null)
            {
                try
                {
                    if (c.IsHandleCreated)
                    {
                        uint dpi = GetDpiForWindow(c.Handle);
                        if (dpi > 0) scale = dpi / 96.0f;
                    }
                }
                catch { }
                try
                {
                    Form top = c.FindForm();
                    if (top != null && top.Font != null)
                    {
                        float fScale = top.Font.Size / 9.5f;
                        if (fScale > scale) scale = fScale;
                    }
                }
                catch { }
            }
            return (int)Math.Round(basePx * scale);
        }

        public static void SetDark(bool dark)
        {
            ApplyTheme(dark ? "sombre" : "clair");
        }

        public static void ApplyTheme(string mode)
        {
            string norm = string.IsNullOrEmpty(mode) ? "clair" : mode.Trim().ToLowerInvariant();
            if (norm != "clair" && norm != "sombre" && norm != "systeme" && norm != "système")
                norm = "clair";
            if (norm == "système") norm = "systeme";

            Mode = norm;
            bool dark = (norm == "sombre") || (norm == "systeme" && IsWindowsDarkMode());
            IsDark = dark;

            if (!dark)
            {
                Primary = Color.FromArgb(14, 116, 144);        // #0E7490
                PrimaryDark = Color.FromArgb(11, 94, 117);     // #0B5E75
                PrimaryHover = Color.FromArgb(11, 94, 117);
                PrimaryPressed = Color.FromArgb(8, 76, 97);    // #084C61
                PrimaryLight = Color.FromArgb(224, 242, 254);  // #E0F2FE
                PrimaryText = Color.FromArgb(14, 116, 144);    // 5.38:1 sur blanc
                Accent = Color.FromArgb(13, 148, 136);         // #0D9488

                Bg = Color.FromArgb(246, 248, 250);            // #F6F8FA
                Panel = Color.FromArgb(255, 255, 255);         // #FFFFFF
                PanelAlt = Color.FromArgb(241, 245, 249);      // #F1F5F9
                Text = Color.FromArgb(15, 23, 42);             // #0F172A
                Muted = Color.FromArgb(71, 85, 105);           // #475569 (>= 6.1:1)
                MutedBg = Color.FromArgb(226, 232, 240);       // #E2E8F0
                Border = Color.FromArgb(208, 215, 222);        // #D0D7DE
                BorderFocus = Color.FromArgb(14, 116, 144);

                Danger = Color.FromArgb(185, 28, 28);          // #B91C1C
                DangerHover = Color.FromArgb(153, 27, 27);
                DangerPressed = Color.FromArgb(127, 29, 29);
                DangerBg = Color.FromArgb(254, 226, 226);      // #FEE2E2

                Ok = Color.FromArgb(21, 128, 61);              // #15803D
                OkBg = Color.FromArgb(220, 252, 231);          // #DCFCE7
                Warn = Color.FromArgb(146, 64, 14);            // #92400E
                WarnBg = Color.FromArgb(254, 243, 199);        // #FEF3C7
                Amber = Color.FromArgb(217, 119, 6);

                SecondaryHover = Color.FromArgb(241, 245, 249);
                SecondaryPressed = Color.FromArgb(226, 232, 240);
                GhostHover = Color.FromArgb(226, 232, 240);
                GhostPressed = Color.FromArgb(203, 213, 225);
                DisabledBack = Color.FromArgb(226, 232, 240);
                DisabledFore = Color.FromArgb(71, 85, 105);    // 6.19:1
            }
            else
            {
                Primary = Color.FromArgb(14, 116, 144);        // #0E7490 (blanc 5.38:1)
                PrimaryDark = Color.FromArgb(8, 76, 97);       // #084C61
                PrimaryHover = Color.FromArgb(11, 94, 117);
                PrimaryPressed = Color.FromArgb(8, 76, 97);
                PrimaryLight = Color.FromArgb(22, 78, 99);     // #164E63
                PrimaryText = Color.FromArgb(56, 189, 248);    // #38BDF8 (6.99:1 sur #1E293B)
                Accent = Color.FromArgb(20, 184, 166);

                Bg = Color.FromArgb(15, 23, 42);               // #0F172A
                Panel = Color.FromArgb(30, 41, 59);            // #1E293B
                PanelAlt = Color.FromArgb(51, 65, 85);         // #334155
                Text = Color.FromArgb(241, 245, 249);          // #F1F5F9
                Muted = Color.FromArgb(148, 163, 184);         // #94A3B8 (5.66:1 sur #1E293B)
                MutedBg = Color.FromArgb(30, 41, 59);          // #1E293B
                Border = Color.FromArgb(71, 85, 105);          // #475569
                BorderFocus = Color.FromArgb(56, 189, 248);

                Danger = Color.FromArgb(185, 28, 28);
                DangerHover = Color.FromArgb(153, 27, 27);
                DangerPressed = Color.FromArgb(127, 29, 29);
                DangerBg = Color.FromArgb(254, 226, 226);

                Ok = Color.FromArgb(21, 128, 61);
                OkBg = Color.FromArgb(220, 252, 231);
                Warn = Color.FromArgb(146, 64, 14);
                WarnBg = Color.FromArgb(254, 243, 199);
                Amber = Color.FromArgb(245, 158, 11);

                SecondaryHover = Color.FromArgb(51, 65, 85);
                SecondaryPressed = Color.FromArgb(71, 85, 105);
                GhostHover = Color.FromArgb(30, 41, 59);
                GhostPressed = Color.FromArgb(51, 65, 85);
                DisabledBack = Color.FromArgb(51, 65, 85);
                DisabledFore = Color.FromArgb(148, 163, 184);  // 3.88:1 >= 3.0
            }

            // Barre latérale sombre dans les deux modes
            SidebarBg = Color.FromArgb(15, 23, 42);            // #0F172A
            SidebarHover = Color.FromArgb(30, 41, 59);         // #1E293B
            SidebarActive = Color.FromArgb(22, 78, 99);        // #164E63
            SidebarText = Color.FromArgb(248, 250, 252);       // #F8FAFC
            SidebarMuted = Color.FromArgb(148, 163, 184);      // #94A3B8

            Action ev = ThemeChanged;
            if (ev != null)
            {
                try { ev(); } catch { }
            }
        }

        private static bool IsWindowsDarkMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("AppsUseLightTheme");
                        if (v is int && (int)v == 0) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static string GetPrefPath()
        {
            if (!string.IsNullOrEmpty(PrefPathOverride)) return PrefPathOverride;
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(appData)) appData = Path.GetTempPath();
            return Path.Combine(Path.Combine(appData, "Etabli"), "ui-prefs.json");
        }

        public static void LoadUserPref()
        {
            string mode = "clair";
            bool collapsed = false;
            try
            {
                string path = GetPrefPath();
                if (File.Exists(path))
                {
                    string txt = File.ReadAllText(path, Encoding.UTF8);
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    Dictionary<string, object> dict = js.DeserializeObject(txt) as Dictionary<string, object>;
                    if (dict != null)
                    {
                        object m;
                        if (dict.TryGetValue("theme", out m) && m != null) mode = m.ToString();
                        object col;
                        if (dict.TryGetValue("sidebarCollapsed", out col) && col is bool) collapsed = (bool)col;
                    }
                }
            }
            catch { }
            SidebarCollapsed = collapsed;
            ApplyTheme(mode);
        }

        public static void SaveUserPref(string mode, bool sidebarCollapsed)
        {
            SidebarCollapsed = sidebarCollapsed;
            ApplyTheme(mode);
            try
            {
                string path = GetPrefPath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                Dictionary<string, object> dict = new Dictionary<string, object>();
                dict["theme"] = Mode;
                dict["sidebarCollapsed"] = sidebarCollapsed;
                File.WriteAllText(path, new JavaScriptSerializer().Serialize(dict), Encoding.UTF8);
            }
            catch { }
        }

        public static void DrawShadow(Graphics g, Rectangle bounds, int radius)
        {
            if (g == null || bounds.Width <= 4 || bounds.Height <= 4) return;
            int passes = IsDark ? 2 : 3;
            int maxAlpha = IsDark ? 36 : 18;
            for (int i = passes; i >= 1; i--)
            {
                Rectangle r = new Rectangle(bounds.X, bounds.Y + i, bounds.Width, bounds.Height);
                int alpha = Math.Max(4, maxAlpha / (i + 1));
                using (GraphicsPath p = Ui.RoundPath(r, radius + i - 1))
                using (SolidBrush br = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0)))
                {
                    g.FillPath(br, p);
                }
            }
        }
    }
}
