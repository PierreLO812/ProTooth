// Établi — AGPL-3.0
// 1.0.4 : test T80 adapte pour verifier la coherence version 1.0.4 et les captures 1.0.4.
// 1.1.0 : coherence version portee a 1.1.0 (AppInfo, AssemblyInfo, installeur a source unique).
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        private static void T80ReleaseChecks()
        {
            string repo = FindRepo();
            Check(!string.IsNullOrEmpty(repo), "T80 depot trouve");
            // 1.0.4 : version cible passee de 1.0.3 a 1.0.4
            // 1.1.0 : version cible passee de 1.0.4 a 1.1.0
            CheckEq("1.1.0", AppInfo.Version, "T80 AppInfo.Version == 1.1.0");
            CheckEq("", LicenseCrypto.PublicKeyXml, "T80 LicenseCrypto.PublicKeyXml toujours vide");

            // 1. Coherence version 1.1.0 sur les fichiers requis
            string appInfo = File.ReadAllText(Path.Combine(repo, "src", "AppInfo.cs"), Encoding.UTF8);
            // 1.1.0 : Version = 1.1.0
            Check(Regex.IsMatch(appInfo, "public\\s+const\\s+string\\s+Version\\s*=\\s*\"1\\.1\\.0\""),
                "T80 src/AppInfo.cs contient Version = 1.1.0");

            string asmInfo = File.ReadAllText(Path.Combine(repo, "src", "AssemblyInfo.cs"), Encoding.UTF8);
            // 1.1.0 : versions d'assembly 1.1.0.0
            Check(Regex.IsMatch(asmInfo, "AssemblyVersion\\(\"1\\.1\\.0\\.0\"\\)"),
                "T80 src/AssemblyInfo.cs AssemblyVersion 1.1.0.0");
            Check(Regex.IsMatch(asmInfo, "AssemblyFileVersion\\(\"1\\.1\\.0\\.0\"\\)"),
                "T80 src/AssemblyInfo.cs AssemblyFileVersion 1.1.0.0");

            string iss = File.ReadAllText(Path.Combine(repo, "installer", "Etabli.iss"), Encoding.UTF8);
            // 1.1.0 : la version vient d'une source unique (AppInfo.cs, /DAppVersion en CI) ;
            // la valeur par defaut du #ifndef doit rester egale a la version.
            Check(Regex.IsMatch(iss, "#define\\s+AppVersion\\s+\"1\\.1\\.0\""),
                "T80 installer/Etabli.iss AppVersion 1.1.0");
            Check(Regex.IsMatch(iss, "OutputBaseFilename=Etabli-Setup-\\{#AppVersion\\}"),
                "T80 installer/Etabli.iss OutputBaseFilename derive de {#AppVersion}");

            string readme = File.ReadAllText(Path.Combine(repo, "README.md"), Encoding.UTF8);
            // 1.1.0 : version cible passee de 1.0.4 a 1.1.0
            Check(Regex.IsMatch(readme, "Version\\s*:\\s*\\*\\*1\\.1\\.0\\*\\*"),
                "T80 README.md affiche Version : **1.1.0**");
            Check(Regex.IsMatch(readme, "releases/tag/v1\\.1\\.0"),
                "T80 README.md pointe vers v1.1.0");

            string changelog = File.ReadAllText(Path.Combine(repo, "CHANGELOG.md"), Encoding.UTF8);
            Check(Regex.IsMatch(changelog, "^##\\s+1\\.1\\.0\\s+", RegexOptions.Multiline),
                "T80 CHANGELOG.md contient la section ## 1.1.0"); // 1.1.0

            // 2. Scripts tools\*.ps1 : smoke-ui.ps1 present, anciens supprimes, 0 API interdite
            string toolsDir = Path.Combine(repo, "tools");
            Check(File.Exists(Path.Combine(toolsDir, "smoke-ui.ps1")),
                "T80 tools/smoke-ui.ps1 present");
            Check(!File.Exists(Path.Combine(toolsDir, "smoke-wizard.ps1")),
                "T80 tools/smoke-wizard.ps1 supprime");
            Check(!File.Exists(Path.Combine(toolsDir, "smoke-workflow.ps1")),
                "T80 tools/smoke-workflow.ps1 supprime");

            string[] forbidden = new string[]
            {
                "Send" + "Keys",
                "App" + "Activate",
                "SetForeground" + "Window",
                "SwitchToThis" + "Window",
                "keybd_" + "event",
                "mouse_" + "event",
                "Send" + "Input",
                "SetCursor" + "Pos",
                "Clip" + "board"
            };
            string[] psFiles = Directory.GetFiles(toolsDir, "*.ps1", SearchOption.AllDirectories);
            Check(psFiles.Length >= 1, "T80 au moins un script ps1 dans tools");
            foreach (string f in psFiles)
            {
                string content = File.ReadAllText(f, Encoding.UTF8);
                foreach (string tok in forbidden)
                {
                    bool found = content.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0;
                    Check(!found, "T80 aucun token interdit '" + tok + "' dans " + Path.GetFileName(f));
                }
            }

            // 3. Captures QA archivees dans docs/qa-screens/1.0.4 (100 % et 150 % + sombre + avant/apres)
            // 1.0.4 : repertoire dedie docs/qa-screens/1.0.4/ avec planches avant-apres et dark/
            string shotsDir = Path.Combine(repo, "docs", "qa-screens", "1.0.4");
            Check(Directory.Exists(shotsDir), "T80 docs/qa-screens/1.0.4 existe");
            if (Directory.Exists(shotsDir))
            {
                string[] pngs = Directory.GetFiles(shotsDir, "*.png");
                Check(pngs.Length >= 40, "T80 docs/qa-screens/1.0.4 contient >= 40 captures PNG (" + pngs.Length + ")");
                string[] required = new string[]
                {
                    "wizard-step-1-100.png", "wizard-step-1-150.png",
                    "wizard-step-6-100.png", "wizard-step-6-150.png",
                    "login-100.png", "login-150.png",
                    "page-today-100.png", "page-today-150.png",
                    "page-billing-100.png", "page-billing-150.png",
                    "viewer-3d-single-100.png", "viewer-3d-single-150.png",
                    "atelier-pairing-100.png", "atelier-pairing-150.png",
                    "palette-100.png", "palette-150.png",
                    "empty-state-100.png", "toast-100.png"
                };
                foreach (string req in required)
                {
                    string fp = Path.Combine(shotsDir, req);
                    Check(File.Exists(fp) && new FileInfo(fp).Length > 1000,
                        "T80 capture presente et non vide : " + req);
                }
                string darkDir = Path.Combine(shotsDir, "dark");
                Check(Directory.Exists(darkDir) && Directory.GetFiles(darkDir, "*.png").Length >= 12,
                    "T80 captures mode sombre presentes dans docs/qa-screens/1.0.4/dark");
            }
        }
    }
}
