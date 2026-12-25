// Établi — AGPL-3.0
// Identite du produit : TOUT le texte affiche et tous les noms de fichiers
// derivent de ces constantes. Le renommage du produit se fait ici (plus
// l'icone et le manifeste), rien ailleurs.
using System;

namespace Etabli
{
    public static class AppInfo
    {
        public const string ProductName = "Établi";          // affichage
        public const string ExeName = "Etabli";              // fichiers exe
        public const string DataFolderName = "Etabli";       // %APPDATA%\Etabli
        public const string Version = "1.1.0";
        public const string ReleaseDate = "2026-12-25";  // plancher de publication pour détection horloge en retard // 1.1.0

        public const string ContainerFile = "data.etdb";
        public const string KeyFile = "key.etk";
        public const string LicenseFile = "license.etlic";
        public const string LicenseHeader = "ETABLI-LICENSE-1";
        public const string PackageExt = ".dentpack";
        public const string KeyExt = ".dentkey";
        public const string Mutex = "Etabli.SingleInstance";
        public const string BackupExt = ".etbak";

        // Tarif affiche dans l'ecran Licence (lien d'achat parametrable,
        // vide => bouton masque, jamais de lien invente).
        public const string PriceText = "29,90 € HT par mois et par site, essai de 14 jours sans carte bancaire";
        public const string BuyUrl = "";                      // renseigne par l'editeur au build (ET_BUY_URL)
        public const string UpdateManifestUrl = "";          // mise a jour facultative, desactivee
        public const string PublisherName = "AMELO 1927";
        public const string SupportEmail = "contact@amelo1927.com";

        // Dossier de donnees (local ou reseau) : %APPDATA%\Etabli par defaut.
        public static string DefaultRootDir()
        {
            return System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                DataFolderName);
        }
    }
}
