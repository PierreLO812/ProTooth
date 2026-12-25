// Établi — AGPL-3.0
// T135 (chantier installeur CI, 1.1.0) : installeur et version.
// ISCC (Inno Setup) n'est pas requis localement : ce test vérifie le
// SOURCE du script d'installation et la cohérence des versions ; la
// construction et l'exécution réelles de l'installeur sont vérifiées
// en CI (installation, mise à niveau et désinstallation silencieuses).
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        private static string T135ReadRepoFile(string dir, string file)
        {
            string path = Path.Combine(FindRepo(), dir, file);
            return File.ReadAllText(path, Encoding.UTF8);
        }

        // --------------------------------------------------------------
        // T135 : version à source unique (AppInfo.cs -> /DAppVersion en CI,
        // valeur par défaut identique), métadonnées d'installeur, AppId
        // inchangé, aucune donnée supprimée à la désinstallation,
        // AssemblyFileVersion alignée sur la version.
        // --------------------------------------------------------------
        private static void T135InstallerAndVersion()
        {
            // 1) Version à source unique : src/AppInfo.cs est la référence.
            string appInfo = T135ReadRepoFile("src", "AppInfo.cs");
            Match mv = Regex.Match(appInfo, @"string\s+Version\s*=\s*""([^""]*)""");
            Check(mv.Success, "T135 src/AppInfo.cs définit la version du produit");
            string ver = mv.Groups[1].Value;
            CheckEq(ver, AppInfo.Version, "T135 version lue dans AppInfo.cs == AppInfo.Version");
            CheckEq("1.1.0", AppInfo.Version, "T135 AppInfo.Version == 1.1.0");

            // 2) Valeur par défaut du #ifndef : identique à AppInfo.Version.
            // En CI, la version est passée par /DAppVersion (source unique).
            string iss = T135ReadRepoFile("installer", "Etabli.iss");
            Match def = Regex.Match(iss, @"#ifndef\s+AppVersion\s*\r?\n\s*#define\s+AppVersion\s+""([^""]*)""");
            Check(def.Success, "T135 Etabli.iss définit AppVersion derrière #ifndef (compilation CI avec /DAppVersion)");
            if (def.Success)
                CheckEq(ver, def.Groups[1].Value, "T135 valeur par défaut de AppVersion == AppInfo.Version");

            // 3) Le nom de l'installeur dérive de la version (source unique).
            Check(iss.IndexOf("OutputBaseFilename=Etabli-Setup-{#AppVersion}", StringComparison.Ordinal) >= 0,
                "T135 OutputBaseFilename dérive de {#AppVersion}");

            // 4) Métadonnées d'installeur présentes.
            Check(iss.IndexOf("SetupIconFile=", StringComparison.Ordinal) >= 0, "T135 SetupIconFile présent");
            Check(iss.IndexOf("UninstallDisplayIcon={app}", StringComparison.Ordinal) >= 0,
                "T135 UninstallDisplayIcon pointe vers {app}");
            Check(iss.IndexOf("VersionInfoVersion={#AppVersion}", StringComparison.Ordinal) >= 0,
                "T135 VersionInfoVersion dérive de {#AppVersion}");
            Check(iss.IndexOf("VersionInfoCompany=", StringComparison.Ordinal) >= 0, "T135 VersionInfoCompany présent");
            Check(iss.IndexOf("VersionInfoDescription=", StringComparison.Ordinal) >= 0, "T135 VersionInfoDescription présent");
            Check(iss.IndexOf("AppPublisher=", StringComparison.Ordinal) >= 0, "T135 AppPublisher présent");
            Check(iss.IndexOf("AppContact=", StringComparison.Ordinal) >= 0, "T135 AppContact présent");
            Check(iss.IndexOf("CloseApplications=yes", StringComparison.Ordinal) >= 0,
                "T135 CloseApplications=yes (fermeture propre de l'application ouverte)");
            Check(iss.IndexOf(AppInfo.PublisherName, StringComparison.Ordinal) >= 0,
                "T135 l'éditeur " + AppInfo.PublisherName + " est renseigné dans l'installeur");
            Check(iss.IndexOf(AppInfo.SupportEmail, StringComparison.Ordinal) >= 0,
                "T135 le contact support " + AppInfo.SupportEmail + " est renseigné dans l'installeur");

            // 5) AppId inchangé : une installation 1.0.4 existante est mise à
            // niveau sur place (mêmes dossier, raccourcis et associations).
            Check(iss.IndexOf("AppId={{7B4E2C91-6A3F-4E58-9C4B-1D0E5A6F2B77}", StringComparison.Ordinal) >= 0,
                "T135 AppId conservé à l'identique (mise à niveau sur place)");

            // 6) Aucune donnée supprimée à la désinstallation :
            // [UninstallDelete] vide ou absent, message final explicite.
            Match del = Regex.Match(iss, @"\[UninstallDelete\]([^\[]*)");
            if (del.Success)
            {
                string[] lines = del.Groups[1].Value.Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string rawLine in lines)
                {
                    string entry = rawLine.Trim(' ', '\t', '\r', ';');
                    // les lignes de commentaires (points-virgules) sont autorisees,
                    // aucune entree de suppression ne doit etre presente
                    if (rawLine.Trim(' ', '\t', '\r').Length > 0 && rawLine.Trim(' ', '\t', '\r')[0] == ';') continue;
                    Check(entry.Length == 0, "T135 [UninstallDelete] doit rester vide (" + entry + ")");
                }
                Console.WriteLine("  T135 : [UninstallDelete] présent et volontairement vide.");
            }
            else
            {
                Console.WriteLine("  T135 : [UninstallDelete] absent (aucune donnée supprimée).");
            }
            Check(iss.IndexOf("usPostUninstall", StringComparison.Ordinal) >= 0,
                "T135 message final de désinstallation via CurUninstallStepChanged usPostUninstall");
            Check(iss.IndexOf("sont conservées", StringComparison.Ordinal) >= 0,
                "T135 le message final de désinstallation annonce que les données sont conservées");

            // 7) AssemblyFileVersion == AppInfo.Version + ".0" (propriétés Windows).
            string asmInfo = T135ReadRepoFile("src", "AssemblyInfo.cs");
            Match fv = Regex.Match(asmInfo, @"AssemblyFileVersion\(""([^""]*)""\)");
            Check(fv.Success, "T135 src/AssemblyInfo.cs définit AssemblyFileVersion");
            if (fv.Success)
                CheckEq(ver + ".0", fv.Groups[1].Value, "T135 AssemblyFileVersion == AppInfo.Version + .0");
        }
    }
}
