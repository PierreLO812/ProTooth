// Établi — AGPL-3.0
// Tests de non-regression v1.0.1 — Domaine B (coffre, assistant, demarrage, crypto).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace Etabli.Tests
{
    public static partial class Tests
    {
        // --------------------------------------------------------------
        // T55 (B1) : PasswordIssue renvoie toujours une chaine non nulle
        // ("" quand valide), FirstRunWizard et Parametres ne levent pas
        // NullReferenceException sur un mot de passe fort.
        // --------------------------------------------------------------
        private static void T55PasswordIssueB1()
        {
            string dir = Prepare("t55");
            // (a) non nul pour toutes les entrees ; valide => ""
            string[] samples = new string[] { null, "", "abc", "abcdefgh", "Abcdefg1", "Fictif-Labo-2026!" };
            foreach (string s in samples)
            {
                string issue = Store.PasswordIssue(s);
                Check(issue != null, "T55 PasswordIssue(" + (s ?? "<null>") + ") non null");
            }
            CheckEq("", Store.PasswordIssue("Abcdefg1"), "T55 Abcdefg1 valide => chaine vide");
            CheckEq("", Store.PasswordIssue("Fictif-Labo-2026!"), "T55 Fictif-Labo-2026! valide => chaine vide");
            Check(Store.PasswordIssue("abc").Length > 0, "T55 abc refuse");
            Check(Store.PasswordIssue("abcdefgh").Length > 0, "T55 abcdefgh refuse");

            // (b) FirstRunWizard : saisie mot de passe fort a l'etape 3 (index 2)
            using (FirstRunWizard wiz = new FirstRunWizard())
            {
                BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                FieldInfo stepField = typeof(FirstRunWizard).GetField("_step", flags);
                MethodInfo showStep = typeof(FirstRunWizard).GetMethod("ShowStep", flags);
                stepField.SetValue(wiz, 2);
                showStep.Invoke(wiz, null);
                TextBox pass1 = (TextBox)typeof(FirstRunWizard).GetField("_pass1", flags).GetValue(wiz);
                Label strength = (Label)typeof(FirstRunWizard).GetField("_strength", flags).GetValue(wiz);
                CheckNoThrow(delegate { pass1.Text = "Fictif-Labo-2026!"; }, "T55 FirstRunWizard mot de passe fort sans exception");
                Check(strength.Text != null && strength.Text.IndexOf("suffisante", StringComparison.OrdinalIgnoreCase) >= 0,
                    "T55 FirstRunWizard etiquette 'suffisante' (" + strength.Text + ")");
                CheckNoThrow(delegate { pass1.Text = "abc"; }, "T55 FirstRunWizard mot de passe faible sans exception");
                Check(strength.ForeColor == Theme.Danger, "T55 FirstRunWizard faible en rouge");
                pass1.Text = "Fictif-Labo-2026!";
                Check(strength.ForeColor == Theme.Ok, "T55 FirstRunWizard fort en vert");
            }

            // (c) Parametres > mot de passe (dialogue d'ajout d'utilisateur)
            using (SettingsPage sp = new SettingsPage())
            using (Form dlg = sp.BuildAddUserDialog())
            {
                Control[] foundP1 = dlg.Controls.Find("settings.user.pass1", true);
                Control[] foundSt = dlg.Controls.Find("settings.user.strength", true);
                Check(foundP1.Length == 1 && foundSt.Length == 1, "T55 dialogue Parametres mot de passe trouve");
                TextBox p1 = (TextBox)foundP1[0];
                Label st = (Label)foundSt[0];
                CheckNoThrow(delegate { p1.Text = "Fictif-Labo-2026!"; }, "T55 Parametres mot de passe fort sans exception");
                Check(st.Text.IndexOf("suffisante", StringComparison.OrdinalIgnoreCase) >= 0 && st.ForeColor == Theme.Ok,
                    "T55 Parametres etiquette suffisante en vert (" + st.Text + ")");
                CheckNoThrow(delegate { p1.Text = "court"; }, "T55 Parametres mot de passe faible sans exception");
                Check(st.ForeColor == Theme.Danger, "T55 Parametres faible en rouge");
            }

            // (d) CreateInitialUser / SaveUserPassword / CreateUser
            User g = null;
            CheckNoThrow(delegate { g = Store.CreateInitialUser("gerant", "Gerant Test", "Fictif-Labo-2026!"); },
                "T55 CreateInitialUser accepte mot de passe fort");
            Check(g != null, "T55 gerant cree");
            Store.CurrentUser = g;
            CheckNoThrow(delegate { Store.SaveUserPassword(g, "Autre-Fort-2026!"); },
                "T55 SaveUserPassword accepte mot de passe fort");
            CheckNoThrow(delegate { Store.CreateUser("sec1", "Secretaire", "secretariat", "Secretaire-2026!", "SC"); },
                "T55 CreateUser accepte mot de passe fort");
            CheckThrows(delegate { Store.CreateUser("sec2", "Sec2", "secretariat", "faible", "S2"); },
                "T55 CreateUser refuse mot de passe faible");
        }
    }
}
