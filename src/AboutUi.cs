// Établi — AGPL-3.0
// 1.1.0 : §3.5 — onglet « À propos » : version, éditeur, texte complet de la
// licence AGPL-3.0, lien vers les sources, mention « aucune donnée n'est
// envoyée sur Internet ». Coordonnées éditeur injectées au build
// (src/Generated/PublisherKey.g.cs) avec repli sur les valeurs de AppInfo.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Etabli
{
    // Coordonnées éditeur effective : valeur injectée au build si elle est
    // renseignée, sinon valeur par défaut de AppInfo. Jamais de lien inventé.
    public static class PublisherContact
    {
        public static string Name
        {
            get { return PublisherKey.PublisherName != null && PublisherKey.PublisherName.Length > 0 ? PublisherKey.PublisherName : AppInfo.PublisherName; }
        }

        public static string SupportEmail
        {
            get { return PublisherKey.SupportEmail != null && PublisherKey.SupportEmail.Length > 0 ? PublisherKey.SupportEmail : AppInfo.SupportEmail; }
        }

        public static string BuyUrl
        {
            get { return PublisherKey.BuyUrl != null && PublisherKey.BuyUrl.Length > 0 ? PublisherKey.BuyUrl : AppInfo.BuyUrl; }
        }
    }

    public static class AboutUi
    {
        // Dépôt public des sources (obligation AGPL-3.0 : le code doit rester
        // accessible). Vide => le lien « Consulter les sources » est masqué.
        public const string SourceUrl = "https://github.com/PierreLO812/ProTooth";

        // Construit l'onglet « À propos » (appelé par Paramètres).
        public static void BuildAboutTab(UiTabControl tabs)
        {
            TabPage tp = new TabPage("À propos");
            tp.BackColor = Theme.Bg;
            tabs.TabPages.Add(tp);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(24);
            body.AutoScroll = true;
            body.BackColor = Theme.Bg;
            tp.Controls.Add(body);

            Label name = Ui.Caption(AppInfo.ProductName + " " + AppInfo.Version, true, 15f);
            name.Name = "about.version";
            name.AutoSize = true;

            string editorLine = "Éditeur : " + PublisherContact.Name;
            if (PublisherContact.SupportEmail.Length > 0)
                editorLine += " — support : " + PublisherContact.SupportEmail;
            Label editor = Ui.Muted(editorLine);
            editor.Name = "about.publisher";
            editor.AutoSize = true;

            Label scope = Ui.Muted("Gestion de laboratoire de prothèse dentaire : travaux, production, matériaux et traçabilité, " +
                "aide à la conformité MDR (déclaration de conformité Annexe XIII), livraisons, facturation, échange signé avec les cabinets.\r\n" +
                "Ce logiciel ne traite aucune donnée de sécurité sociale et ne fournit aucune fonction d'analyse médicale. " +
                "Les mentions légales et la liste exacte de ce qu'il ne fait pas figurent dans la documentation (docs/).");
            scope.AutoSize = true;
            scope.ForeColor = Theme.Text;

            Label licenceLine = Ui.Muted("Licence du logiciel : GNU Affero General Public License, version 3 (AGPL-3.0).");
            licenceLine.Name = "about.licence";
            licenceLine.AutoSize = true;

            Label netLine = Ui.Muted("Aucune donnée n'est envoyée sur Internet : le logiciel fonctionne en local, hors ligne, sans télémétrie.");
            netLine.Name = "about.internet";
            netLine.AutoSize = true;

            // Texte complet de l'AGPL-3.0 : le fichier LICENSE est fourni avec
            // le logiciel (installeur et archive portable) ; il est chargé ici.
            Label agplHead = Ui.Muted("Texte complet de la licence AGPL-3.0 :");
            agplHead.AutoSize = true;
            agplHead.Padding = new Padding(0, 10, 0, 2);

            TextBox agplBox = new TextBox();
            agplBox.Name = "about.agpl";
            agplBox.Multiline = true;
            agplBox.ReadOnly = true;
            agplBox.Height = 240;
            agplBox.ScrollBars = ScrollBars.Vertical;
            agplBox.Font = Theme.MonoFont;
            agplBox.BackColor = Theme.Panel;
            agplBox.ForeColor = Theme.Text;
            agplBox.BorderStyle = BorderStyle.FixedSingle;
            agplBox.WordWrap = false;

            string agpl = TryLoadAgplText();
            if (agpl.Length > 0)
            {
                agplBox.Text = agpl;
            }
            else
            {
                agplBox.Visible = false;
                agplHead.Text = "Le texte complet de la licence AGPL-3.0 se trouve dans le fichier LICENSE fourni avec le logiciel.";
            }

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(0, 6, 0, 0);
            FlatButton sources = FlatButton.SecondaryBtn("Consulter les sources");
            sources.Name = "about.sources";
            sources.Visible = SourceUrl.Length > 0;
            sources.Click += delegate { Shell.Open(SourceUrl); };
            FlatButton logBtn = FlatButton.SecondaryBtn("Ouvrir le journal des plantages");
            logBtn.Name = "about.crashlog";
            logBtn.Click += delegate
            {
                try
                {
                    string latest = CrashLog.LatestLog();
                    if (latest == null) { Ui.Notify("Aucun plantage enregistré."); return; }
                    Shell.Open(latest);
                }
                catch (Exception ex) { Ui.Error(tp, ex.Message); }
            };
            bar.Controls.Add(sources);
            bar.Controls.Add(logBtn);

            Ui.Form(body, name, editor, scope, licenceLine, netLine, agplHead, agplBox, bar);
        }

        // Charge le texte complet de l'AGPL-3.0 : le fichier LICENSE accompagne
        // le logiciel (a côté de l'exe installé ou décompressé, ou à la racine
        // du dépôt). Retourne "" s'il est introuvable.
        internal static string TryLoadAgplText()
        {
            try
            {
                List<string> roots = new List<string>();
                string exeDir = "";
                try
                {
                    exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                }
                catch { }
                if (!string.IsNullOrEmpty(exeDir))
                {
                    roots.Add(exeDir);
                    DirectoryInfo di = new DirectoryInfo(exeDir);
                    for (int i = 0; i < 4 && di != null; i++)
                    {
                        if (di.Parent == null) break;
                        di = di.Parent;
                        roots.Add(di.FullName);
                    }
                }
                roots.Add(Environment.CurrentDirectory);
                foreach (string root in roots)
                {
                    if (string.IsNullOrEmpty(root)) continue;
                    string path = Path.Combine(root, "LICENSE");
                    if (File.Exists(path))
                    {
                        string text = File.ReadAllText(path, Encoding.UTF8);
                        if (text != null && text.Length > 0) return text;
                    }
                }
            }
            catch { }
            return "";
        }
    }
}
