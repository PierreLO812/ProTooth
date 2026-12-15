// Établi — AGPL-3.0
// Saisie rapide (Ctrl+N) : analyse en direct de la ligne de commande
// metier, apercu avant validation, Entree valide, Tab ouvre le formulaire
// detaille, Echap annule. Palette de commandes (Ctrl+K).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Etabli
{
    public class QuickEntryDialog : TvForm
    {
        private TextBox _input;
        private Label _client, _patient, _dates;
        private ListBox _lines, _issues;
        private ComboBox _clientCombo;
        private QuickResult _result;
        private Action<Travail> _onCreated;
        private Client _picked;

        public static void Run(IWin32Window owner, string prefill, Action<Travail> onCreated)
        {
            using (QuickEntryDialog dlg = new QuickEntryDialog())
            {
                dlg._onCreated = onCreated;
                dlg._input.Text = prefill == null ? "" : prefill;
                dlg.ShowDialog(owner);
            }
        }

        public QuickEntryDialog()
        {
            Text = "Saisie rapide - nouveau travail";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            ClientSize = new Size(760, 620);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);
            KeyPreview = true;

            Label help = Ui.Muted("Exemple : dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j #notes\r\n" +
                "Cabinet : @texte ou cab=texte - produit : code/alias - dents FDI - teinte - liv=+7j/+7jo/2412/lun - ! urgent - # notes");
            help.Dock = DockStyle.Top;
            help.Height = 40;
            Controls.Add(help);

            _input = new TextBox();
            _input.Dock = DockStyle.Top;
            _input.Font = new Font("Consolas", 14f);
            _input.Height = 40;
            _input.TextChanged += delegate { Reparse(); };
            _input.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { Create(false); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Tab) { Create(true); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            };
            Controls.Add(_input);

            Panel preview = new Panel();
            preview.Dock = DockStyle.Fill;
            preview.BackColor = Theme.Bg;
            preview.Padding = new Padding(12);
            Controls.Add(preview);

            _issues = new ListBox();
            _issues.Dock = DockStyle.Bottom;
            _issues.Height = 64;
            _issues.BorderStyle = BorderStyle.None;
            _issues.BackColor = Theme.DangerBg;
            _issues.ForeColor = Theme.Danger;
            _issues.Font = new Font("Segoe UI", 9f);
            preview.Controls.Add(_issues);

            _lines = new ListBox();
            _lines.Dock = DockStyle.Fill;
            _lines.BorderStyle = BorderStyle.None;
            _lines.BackColor = Theme.Panel;
            _lines.Font = new Font("Segoe UI", 10f);
            preview.Controls.Add(_lines);
            Label linesL = Ui.Muted("Lignes :");
            linesL.Dock = DockStyle.Top;
            preview.Controls.Add(linesL);

            _clientCombo = Ui.Combo();
            _clientCombo.Dock = DockStyle.Top;
            _clientCombo.SelectedIndexChanged += delegate
            {
                if (_result != null && _clientCombo.SelectedIndex >= 0 && _clientCombo.SelectedIndex < _result.ClientCandidates.Count)
                {
                    _picked = _result.ClientCandidates[_clientCombo.SelectedIndex];
                }
                Reparse();
            };
            preview.Controls.Add(_clientCombo);
            _client = Ui.Muted("");
            _client.Dock = DockStyle.Top;
            preview.Controls.Add(_client);

            _patient = Ui.Muted("");
            _patient.Dock = DockStyle.Top;
            preview.Controls.Add(_patient);
            _dates = Ui.Muted("");
            _dates.Dock = DockStyle.Top;
            preview.Controls.Add(_dates);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 48;
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(8);
            bar.BackColor = Theme.Bg;
            Controls.Add(bar);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler (Échap)");
            cancel.Click += delegate { Close(); };
            FlatButton create = FlatButton.PrimaryBtn("Créer (Entrée)");
            create.Click += delegate { Create(false); };
            FlatButton createOpen = FlatButton.SecondaryBtn("Créer et ouvrir (Tab)");
            createOpen.Click += delegate { Create(true); };
            bar.Controls.Add(createOpen);
            bar.Controls.Add(create);
            bar.Controls.Add(cancel);

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };

            ActiveControl = _input;
        }

        private void Reparse()
        {
            _result = QuickEntry.Parse(_input.Text);
            QuickResult r = _result;

            if (r.ClientCandidates.Count == 1) _picked = r.ClientCandidates[0];
            else if (r.ClientCandidates.Count == 0) _picked = null;
            if (_picked != null && r.ClientCandidates.IndexOf(_picked) < 0) _picked = null;

            string clientTxt;
            if (r.ClientTerm.Length == 0) clientTxt = "Cabinet : à préciser (@nom ou cab=nom)";
            else if (r.ClientCandidates.Count == 0) clientTxt = "Cabinet : aucun ne correspond à \"" + r.ClientTerm + "\"";
            else clientTxt = "Cabinet : " + _picked.Nom + (_picked != null ? " (" + _picked.Ville + ")" : "");
            _client.Text = clientTxt;

            _clientCombo.Visible = r.ClientCandidates.Count > 1;
            if (r.ClientCandidates.Count > 1)
            {
                _clientCombo.Items.Clear();
                foreach (Client c in r.ClientCandidates) _clientCombo.Items.Add(c.Nom + " - " + c.Ville);
            }

            string pat;
            if (r.PatientTerm.Length == 0) pat = "Patient : à préciser (nom ou code P-...) avant la première dent";
            else if (r.NewPatient) pat = "Patient : \"" + r.PatientTerm + "\" (sera créé)";
            else pat = "Patient : " + (r.PatientTerm.StartsWith("P-", StringComparison.OrdinalIgnoreCase) ? r.PatientTerm : r.PatientTerm + " (rapproché)");
            _patient.Text = pat;

            _dates.Text = (r.DueDate.Length > 0 ? "Livraison : " + UiGrid.DateFr(r.DueDate) : "Livraison : défaut (délai catalogue, jours ouvrés)") +
                (r.FitDate.Length > 0 ? " - Essayage : " + UiGrid.DateFr(r.FitDate) : "") +
                (r.Urgent ? " - URGENT" : "") +
                (r.Notes.Length > 0 ? " - Notes : " + r.Notes : "");

            _lines.Items.Clear();
            foreach (QuickLine l in r.Lines)
            {
                _lines.Items.Add((l.Designation.Length > 0 ? l.Designation : l.ProduitId) +
                    (l.Dents.Length > 0 ? " - " + l.Dents : "") +
                    (l.Teinte.Length > 0 ? " - " + l.Teinte : "") +
                    (l.Materiau.Length > 0 ? " - " + l.Materiau : "") +
                    " x" + l.Quantite);
            }

            _issues.Items.Clear();
            foreach (string w in r.Warnings) _issues.Items.Add("Erreur : " + w);
            if (r.ClientCandidates.Count > 1 && _picked == null)
                _issues.Items.Add("Plusieurs cabinets correspondent : choisissez dans la liste.");
            if (r.ClientTerm.Length == 0) _issues.Items.Add("Cabinet requis : ajoutez @nom ou cab=nom.");
            if (r.PatientTerm.Length == 0 && r.Lines.Count > 0)
                _issues.Items.Add("Patient requis : indiquez le nom ou le code avant les dents.");
        }

        private void Create(bool openDetail)
        {
            Reparse();
            QuickResult r = _result;
            if (_issues.Items.Count > 0)
            {
                Ui.NotifyError("Corrigez les points signalés avant de valider.");
                return;
            }
            Client client = _picked;
            if (client == null) { Ui.NotifyError("Cabinet requis."); return; }

            try
            {
                // patient : rapprochement par code ou nom, sinon creation
                Patient pat;
                if (r.PatientTerm.StartsWith("P-", StringComparison.OrdinalIgnoreCase))
                {
                    pat = Store.MatchPatient(client.Id, r.PatientTerm, "");
                }
                else
                {
                    pat = Store.MatchPatient(client.Id, "", r.PatientTerm);
                }
                if (pat == null)
                {
                    Patient np = new Patient();
                    np.ClientId = client.Id;
                    np.Code = Store.NextPatientCode();
                    np.Nom = r.PatientTerm;
                    pat = Store.SavePatient(np);
                }

                List<LigneTravail> lignes = new List<LigneTravail>();
                foreach (QuickLine l in r.Lines)
                {
                    LigneTravail lt = new LigneTravail();
                    lt.ProduitId = l.ProduitId;
                    lt.Designation = l.Designation;
                    lt.Dents = l.Dents;
                    lt.Teinte = l.Teinte;
                    lt.Materiau = l.Materiau;
                    lt.Quantite = l.Quantite;
                    lignes.Add(lt);
                }
                Travail t = Store.CreateWork(client.Id, pat.Id, "", lignes, Clock.Now().Date, r.Notes, "manuel");
                if (r.DueDate.Length > 0) Store.SetDueDate(t.Id, r.DueDate);
                if (r.FitDate.Length > 0) Store.SetEssayage(t.Id, true, r.FitDate);
                if (r.Urgent) Store.SetWorkUrgent(t.Id, true);
                Ui.Notify("Travail " + t.Numero + " créé (" + lignes.Count + " ligne(s)).");
                if (openDetail && _onCreated != null) _onCreated(Store.GetTravail(t.Id));
                Close();
            }
            catch (Exception ex)
            {
                Ui.NotifyError(ex.Message);
            }
        }
    }

    // ------------------------------------------------------------------
    // Palette de commandes (Ctrl+K) : actions + recherche d'objets.
    // ------------------------------------------------------------------
    public class CommandPalette : TvForm
    {
        private class Cmd
        {
            public string Title;
            public Action Run;
        }

        private TextBox _input;
        private ListBox _list;
        private List<Cmd> _all = new List<Cmd>();
        private List<Cmd> _shown = new List<Cmd>();

        public static void Run(IWin32Window owner, MainForm shell)
        {
            using (CommandPalette dlg = new CommandPalette(shell))
            {
                dlg.ShowDialog(owner);
            }
        }

        public CommandPalette(MainForm shell)
        {
            shellRef = shell;
            Text = "Palette de commandes";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            ClientSize = new Size(600, 420);
            BackColor = Theme.Bg;
            Font = new Font("Segoe UI", 9.5f);
            KeyPreview = true;

            _input = Ui.Input();
            _input.Font = new Font("Segoe UI", 13f);
            _input.Dock = DockStyle.Top;
            _input.TextChanged += delegate { Filter(); };
            Controls.Add(_input);

            _list = new ListBox();
            _list.Dock = DockStyle.Fill;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Theme.Panel;
            _list.Font = new Font("Segoe UI", 10f);
            _list.DoubleClick += delegate { Execute(); };
            Controls.Add(_list);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 44;
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(8);
            bar.BackColor = Theme.Bg;
            Controls.Add(bar);
            FlatButton go = FlatButton.PrimaryBtn("Ouvrir (Entrée)");
            go.Click += delegate { Execute(); };
            FlatButton cancel = FlatButton.SecondaryBtn("Fermer (Échap)");
            cancel.Click += delegate { Close(); };
            bar.Controls.Add(go);
            bar.Controls.Add(cancel);

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                if (e.KeyCode == Keys.Enter) { Execute(); e.Handled = true; }
                if (e.KeyCode == Keys.Down && _list.Items.Count > 0)
                {
                    _list.SelectedIndex = Math.Min(_list.Items.Count - 1, _list.SelectedIndex + 1);
                    e.Handled = true;
                }
                if (e.KeyCode == Keys.Up && _list.Items.Count > 0)
                {
                    _list.SelectedIndex = Math.Max(0, _list.SelectedIndex - 1);
                    e.Handled = true;
                }
            };

            // commandes
            AddCmd("Aujourd'hui", delegate { shell.NavTo("today"); });
            AddCmd("Travaux", delegate { shell.NavTo("works"); });
            AddCmd("Production - ma file (Ctrl+M)", delegate { shell.NavTo("prod"); });
            AddCmd("Réception des scans", delegate { shell.NavTo("recep"); });
            AddCmd("Clients et praticiens", delegate { shell.NavTo("clients"); });
            AddCmd("Catalogue", delegate { shell.NavTo("catalog"); });
            AddCmd("Matériaux et lots (Ctrl+L)", delegate { shell.NavTo("materials"); });
            AddCmd("Livraisons et tournées", delegate { shell.NavTo("delivery"); });
            AddCmd("Facturation", delegate { shell.NavTo("billing"); });
            AddCmd("Statistiques", delegate { shell.NavTo("stats"); });
            AddCmd("Échange avec les cabinets (dentpack)", delegate { shell.NavTo("exchange"); });
            AddCmd("Paramètres (Ctrl+,)", delegate { shell.NavTo("settings"); });
            AddCmd("Nouveau travail (saisie rapide, Ctrl+N)", delegate { shell.ShowQuickEntry(""); });
            AddCmd("Sauvegarde immédiate", delegate
            {
                try
                {
                    string p = BackupEngine.CreateBackup(Store.BackupDir, "manuel");
                    Ui.Notify("Sauvegarde créée : " + PathSafeName(p));
                }
                catch (Exception ex) { Ui.NotifyError(ex.Message); }
            });
            AddCmd("Vérifier la chaîne d'audit", delegate
            {
                int brokenAt;
                if (Store.VerifyAuditChain(out brokenAt)) Ui.Notify("Chaîne d'audit vérifiée : intacte (" + Store.Data.Audit.Count + " entrées).");
                else Ui.NotifyError("Chaîne d'audit rompue à l'entrée " + brokenAt + ".");
            });
            AddCmd("Verrouiller la session maintenant", delegate { shell.LockNow(); });
            AddCmd("Aide et raccourcis (F1)", delegate { shell.ShowHelp(); });

            Filter();
            ActiveControl = _input;
        }

        private string PathSafeName(string p)
        {
            try { return System.IO.Path.GetFileName(p); }
            catch { return p; }
        }

        private void AddCmd(string title, Action run)
        {
            Cmd c = new Cmd();
            c.Title = title;
            c.Run = run;
            _all.Add(c);
        }

        private void Filter()
        {
            string term = Store.Normalize(_input.Text.Trim());
            _shown = new List<Cmd>();
            _list.Items.Clear();

            foreach (Cmd c in _all)
            {
                if (term.Length == 0 || Store.Normalize(c.Title).Contains(term))
                {
                    _shown.Add(c);
                    _list.Items.Add(c.Title);
                }
            }
            // recherche d'objets : travaux par numero / client / patient
            if (term.Length > 0)
            {
                List<Travail> works = Store.SearchWorks(_input.Text.Trim(), 20);
                foreach (Travail t in works)
                {
                    Patient p = Store.GetPatient(t.PatientId);
                    Cmd c = new Cmd();
                    c.Title = "Travail " + t.Numero + " - " + Store.ClientName(t.ClientId) +
                        " - " + (p != null ? (p.Nom.Length > 0 ? p.Nom : p.Code) : "?") +
                        " (" + UiGrid.StatusLabel(t.Statut) + ")";
                    string id = t.Id;
                    c.Run = delegate { shellRef.OpenWorkByNumero(t.Numero); };
                    _shown.Add(c);
                    _list.Items.Add(c.Title);
                }
            }
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
        }

        private MainForm shellRef;

        private void Execute()
        {
            int idx = _list.SelectedIndex;
            if (idx < 0 || idx >= _shown.Count) return;
            Cmd c = _shown[idx];
            Close();
            try { c.Run(); }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }
    }
}
