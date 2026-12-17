// Établi — AGPL-3.0
// Saisie rapide (Ctrl+N) : analyse en direct de la ligne de commande
// métier, aperçu avant validation, Entrée valide, Tab ouvre le formulaire
// détaillé, Échap annule. Palette de commandes groupée (Ctrl+K).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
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
            Font = Theme.BodyFont;
            KeyPreview = true;

            Label help = new Label();
            help.Text = "Exemple : dupont @martin 36 zir A2 +37 +38 pont zir B1 liv=+7j #notes\r\n" +
                "Cabinet : @texte ou cab=texte - produit : code/alias - dents FDI - teinte - liv=+7j/+7jo/2412/lun - ! urgent - # notes";
            help.AutoSize = false;
            help.Height = 46;
            help.Padding = new Padding(Theme.S3, Theme.S2, Theme.S3, 2);
            help.Font = Theme.SmallFont;
            help.ForeColor = Theme.Muted;

            Panel inputWrap = new Panel();
            inputWrap.Height = 52;
            inputWrap.Padding = new Padding(Theme.S3, Theme.S1, Theme.S3, Theme.S1);
            inputWrap.BackColor = Theme.Bg;
            _input = Ui.Input();
            _input.Name = "qe.input";
            _input.AccessibleName = "Ligne de saisie rapide";
            _input.Font = Theme.MonoLargeFont;
            Ui.SetPlaceholder(_input, "dupont @martin 36 zir A2 liv=+7j");
            _input.TextChanged += delegate { Reparse(); };
            _input.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { Create(false); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Tab) { Create(true); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape) { Close(); e.Handled = true; }
            };
            UiFieldBox inputBox = new UiFieldBox(_input);
            inputBox.Dock = DockStyle.Fill;
            inputWrap.Controls.Add(inputBox);

            Panel preview = new Panel();
            preview.BackColor = Theme.Bg;
            preview.Padding = new Padding(Theme.S3, Theme.S2, Theme.S3, Theme.S2);

            _client = new Label();
            _client.Text = "";
            _client.AutoSize = false;
            _client.Height = 22;
            _client.Font = Theme.SmallFont;
            _client.ForeColor = Theme.Text;

            _clientCombo = Ui.Combo();
            _clientCombo.Name = "qe.client";
            _clientCombo.AccessibleName = "Choix du cabinet";
            _clientCombo.Visible = false;
            _clientCombo.SelectedIndexChanged += delegate
            {
                if (_result != null && _clientCombo.SelectedIndex >= 0 && _clientCombo.SelectedIndex < _result.ClientCandidates.Count)
                {
                    _picked = _result.ClientCandidates[_clientCombo.SelectedIndex];
                }
                Reparse();
            };

            _patient = new Label();
            _patient.Text = "";
            _patient.AutoSize = false;
            _patient.Height = 22;
            _patient.Font = Theme.SmallFont;
            _patient.ForeColor = Theme.Text;

            _dates = new Label();
            _dates.Text = "";
            _dates.AutoSize = false;
            _dates.Height = 22;
            _dates.Font = Theme.SmallFont;
            _dates.ForeColor = Theme.Muted;

            Label linesL = new Label();
            linesL.Text = "Lignes :";
            linesL.AutoSize = false;
            linesL.Height = 24;
            linesL.Padding = new Padding(0, 4, 0, 0);
            linesL.Font = Theme.SmallBoldFont;
            linesL.ForeColor = Theme.Muted;

            _lines = new ListBox();
            _lines.Name = "qe.lines";
            _lines.AccessibleName = "Aperçu des lignes détectées";
            _lines.BorderStyle = BorderStyle.None;
            _lines.BackColor = Theme.Panel;
            _lines.ForeColor = Theme.Text;
            _lines.Font = Theme.BodyFont;
            _lines.IntegralHeight = false;

            _issues = new ListBox();
            _issues.Name = "qe.issues";
            _issues.AccessibleName = "Erreurs de saisie rapide";
            _issues.Height = 68;
            _issues.BorderStyle = BorderStyle.None;
            _issues.BackColor = Theme.DangerBg;
            _issues.ForeColor = Theme.Danger;
            _issues.Font = Theme.SmallFont;
            _issues.IntegralHeight = false;

            Ui.Stack(preview, _lines,
                new Control[] { _client, _clientCombo, _patient, _dates, linesL },
                new Control[] { _issues });

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Height = 52;
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(Theme.S3, Theme.S2, Theme.S3, Theme.S2);
            bar.BackColor = Theme.Bg;
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler (Échap)");
            cancel.Name = "qe.cancel";
            cancel.AccessibleName = "Annuler";
            cancel.Click += delegate { Close(); };
            FlatButton create = FlatButton.PrimaryBtn("Créer (Entrée)");
            create.Name = "qe.ok";
            create.AccessibleName = "Créer le travail";
            create.Click += delegate { Create(false); };
            FlatButton createOpen = FlatButton.SecondaryBtn("Créer et ouvrir (Tab)");
            createOpen.Name = "qe.createOpen";
            createOpen.AccessibleName = "Créer et ouvrir le travail";
            createOpen.Click += delegate { Create(true); };
            bar.Controls.Add(create);
            bar.Controls.Add(createOpen);
            bar.Controls.Add(cancel);

            Ui.Stack(this, preview, new Control[] { help, inputWrap }, new Control[] { bar });

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };

            Reparse();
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
            else if (_picked != null) clientTxt = "Cabinet : " + _picked.Nom + " (" + _picked.Ville + ")";
            else clientTxt = "Cabinet : " + r.ClientCandidates.Count + " cabinets correspondent (choisissez ci-dessous)";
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
                Ui.Error(this, "Corrigez les points signalés avant de valider.");
                return;
            }
            Client client = _picked;
            if (client == null) { Ui.Error(this, "Cabinet requis."); return; }

            try
            {
                Patient pat;
                if (r.PatientTerm.StartsWith("P-", StringComparison.OrdinalIgnoreCase))
                    pat = Store.MatchPatient(client.Id, r.PatientTerm, "");
                else
                    pat = Store.MatchPatient(client.Id, "", r.PatientTerm);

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
                Ui.Error(this, ex.Message);
            }
        }
    }

    // ------------------------------------------------------------------
    // Palette de commandes (Ctrl+K) : groupes Pages / Actions / Travaux / Clients.
    // ------------------------------------------------------------------
    public class CommandPalette : TvForm
    {
        private class Cmd
        {
            public string Group;
            public string Title;
            public string Shortcut;
            public bool IsHeader;
            public Action Run;
        }

        private TextBox _input;
        private ListBox _list;
        private List<Cmd> _all = new List<Cmd>();
        private List<Cmd> _shown = new List<Cmd>();
        private List<string> _groupHeaders = new List<string>();
        private MainForm shellRef;

        public string[] GroupHeaders { get { return _groupHeaders.ToArray(); } }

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
            ClientSize = new Size(640, 460);
            BackColor = Theme.Bg;
            Font = Theme.BodyFont;
            KeyPreview = true;

            Panel inputWrap = new Panel();
            inputWrap.Height = 52;
            inputWrap.Padding = new Padding(Theme.S3, Theme.S2, Theme.S3, Theme.S1);
            inputWrap.BackColor = Theme.Bg;
            _input = Ui.Input();
            _input.Name = "palette.input";
            _input.AccessibleName = "Rechercher une page, une action, un travail ou un client";
            _input.Font = Theme.SectionFont;
            Ui.SetPlaceholder(_input, "Taper une page, un numéro de travail, un cabinet ou une action…");
            _input.TextChanged += delegate { Filter(); };
            UiFieldBox inputBox = new UiFieldBox(_input);
            inputBox.Dock = DockStyle.Fill;
            inputWrap.Controls.Add(inputBox);

            _list = new ListBox();
            _list.Name = "palette.list";
            _list.AccessibleName = "Résultats de la palette";
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Theme.Panel;
            _list.ForeColor = Theme.Text;
            _list.Font = Theme.BodyFont;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 30;
            _list.IntegralHeight = false;
            _list.DrawItem += DrawPaletteItem;
            _list.DoubleClick += delegate { Execute(); };

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Height = 52;
            bar.FlowDirection = FlowDirection.RightToLeft;
            bar.Padding = new Padding(Theme.S3, Theme.S2, Theme.S3, Theme.S2);
            bar.BackColor = Theme.Bg;
            FlatButton go = FlatButton.PrimaryBtn("Ouvrir (Entrée)");
            go.Name = "palette.ok";
            go.AccessibleName = "Ouvrir l'élément sélectionné";
            go.Click += delegate { Execute(); };
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler (Échap)");
            cancel.Name = "palette.cancel";
            cancel.AccessibleName = "Fermer la palette";
            cancel.Click += delegate { Close(); };
            bar.Controls.Add(go);
            bar.Controls.Add(cancel);

            Ui.Stack(this, _list, new Control[] { inputWrap }, new Control[] { bar });

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.KeyCode == Keys.Enter) { Execute(); e.Handled = true; }
                else if (e.KeyCode == Keys.Down && _list.Items.Count > 0)
                {
                    MoveSelection(1);
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Up && _list.Items.Count > 0)
                {
                    MoveSelection(-1);
                    e.Handled = true;
                }
            };

            // Groupe Pages
            AddCmd("Pages", "Aujourd'hui", "Ctrl+1", delegate { shell.NavTo("today"); });
            AddCmd("Pages", "Travaux", "Ctrl+2", delegate { shell.NavTo("works"); });
            AddCmd("Pages", "Production — ma file", "Ctrl+M", delegate { shell.NavTo("prod"); });
            AddCmd("Pages", "Réception des scans", "Ctrl+4", delegate { shell.NavTo("recep"); });
            AddCmd("Pages", "Clients et praticiens", "Ctrl+5", delegate { shell.NavTo("clients"); });
            AddCmd("Pages", "Catalogue", "Ctrl+6", delegate { shell.NavTo("catalog"); });
            AddCmd("Pages", "Matériaux et lots", "Ctrl+L", delegate { shell.NavTo("materials"); });
            AddCmd("Pages", "Livraisons et tournées", "Ctrl+8", delegate { shell.NavTo("delivery"); });
            AddCmd("Pages", "Facturation", "Ctrl+9", delegate { shell.NavTo("billing"); });
            AddCmd("Pages", "Statistiques", "", delegate { shell.NavTo("stats"); });
            AddCmd("Pages", "Échange avec les cabinets (dentpack)", "", delegate { shell.NavTo("exchange"); });
            AddCmd("Pages", "Paramètres", "Ctrl+,", delegate { shell.NavTo("settings"); });

            // Groupe Actions
            AddCmd("Actions", "Nouveau travail (saisie rapide)", "Ctrl+N", delegate { shell.ShowQuickEntry(""); });
            AddCmd("Actions", "Sauvegarde immédiate", "", delegate
            {
                try
                {
                    string p = BackupEngine.CreateBackup(Store.BackupDir, "manuel");
                    Ui.Notify("Sauvegarde créée : " + PathSafeName(p));
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            });
            AddCmd("Actions", "Vérifier la chaîne d'audit", "", delegate
            {
                int brokenAt;
                if (Store.VerifyAuditChain(out brokenAt)) Ui.Notify("Chaîne d'audit vérifiée : intacte (" + Store.Data.Audit.Count + " entrées).");
                else Ui.Error(this, "Chaîne d'audit rompue à l'entrée " + brokenAt + ".");
            });
            AddCmd("Actions", "Basculer thème clair / sombre", "", delegate
            {
                Theme.SaveUserPref(Theme.IsDark ? "clair" : "sombre", Theme.SidebarCollapsed);
                Ui.ToastInfo("Thème appliqué : " + (Theme.IsDark ? "Sombre" : "Clair"));
            });
            AddCmd("Actions", "Verrouiller la session maintenant", "", delegate { shell.LockNow(); });
            AddCmd("Actions", "Aide et raccourcis", "F1", delegate { shell.ShowHelp(); });

            Filter();
            ActiveControl = _input;
        }

        private string PathSafeName(string p)
        {
            try { return System.IO.Path.GetFileName(p); }
            catch { return p; }
        }

        private void AddCmd(string group, string title, string shortcut, Action run)
        {
            Cmd c = new Cmd();
            c.Group = group;
            c.Title = title;
            c.Shortcut = shortcut ?? "";
            c.Run = run;
            _all.Add(c);
        }

        private void AddSection(string header, List<Cmd> items)
        {
            if (items.Count == 0) return;
            _groupHeaders.Add(header);
            Cmd hdr = new Cmd();
            hdr.IsHeader = true;
            hdr.Group = header;
            hdr.Title = header;
            hdr.Shortcut = "";
            _shown.Add(hdr);
            _list.Items.Add(header);

            foreach (Cmd c in items)
            {
                _shown.Add(c);
                _list.Items.Add(c.Title);
            }
        }

        private void Filter()
        {
            string raw = _input.Text.Trim();
            string term = Store.Normalize(raw);
            _shown = new List<Cmd>();
            _groupHeaders = new List<string>();
            _list.Items.Clear();

            List<Cmd> pages = new List<Cmd>();
            List<Cmd> actions = new List<Cmd>();
            foreach (Cmd c in _all)
            {
                if (term.Length == 0 || Store.Normalize(c.Title).Contains(term))
                {
                    if (c.Group == "Pages") pages.Add(c);
                    else actions.Add(c);
                }
            }

            List<Cmd> worksList = new List<Cmd>();
            List<Travail> works;
            if (term.Length == 0)
            {
                works = new List<Travail>();
                for (int i = Store.Data.Travaux.Count - 1; i >= 0 && works.Count < 5; i--)
                    works.Add(Store.Data.Travaux[i]);
            }
            else
            {
                works = Store.SearchWorks(raw, 15);
            }
            foreach (Travail t in works)
            {
                Patient p = Store.GetPatient(t.PatientId);
                Cmd c = new Cmd();
                c.Group = "Travaux";
                c.Title = "Travail " + t.Numero + " — " + Store.ClientName(t.ClientId) +
                    " — " + (p != null ? (p.Nom.Length > 0 ? p.Nom : p.Code) : "?") +
                    " (" + UiGrid.StatusLabel(t.Statut) + ")";
                c.Shortcut = UiGrid.DateFr(t.DateLivraisonPromise);
                string numero = t.Numero;
                c.Run = delegate { shellRef.OpenWorkByNumero(numero); };
                worksList.Add(c);
            }

            List<Cmd> clientsList = new List<Cmd>();
            foreach (Client cl in Store.Data.Clients)
            {
                if (!cl.Actif) continue;
                string lbl = cl.Nom + (cl.Ville.Length > 0 ? " (" + cl.Ville + ")" : "");
                if (term.Length == 0 || Store.Normalize(lbl).Contains(term))
                {
                    Cmd c = new Cmd();
                    c.Group = "Clients";
                    c.Title = lbl;
                    c.Shortcut = "Client";
                    c.Run = delegate { shellRef.NavTo("clients"); };
                    clientsList.Add(c);
                    if (term.Length == 0 && clientsList.Count >= 5) break;
                }
            }

            AddSection("Pages", pages);
            AddSection("Actions", actions);
            AddSection("Travaux", worksList);
            AddSection("Clients", clientsList);

            for (int i = 0; i < _shown.Count; i++)
            {
                if (!_shown[i].IsHeader) { _list.SelectedIndex = i; break; }
            }
        }

        private void MoveSelection(int delta)
        {
            int idx = _list.SelectedIndex;
            int n = _shown.Count;
            if (n == 0) return;
            for (int step = 0; step < n; step++)
            {
                idx += delta;
                if (idx < 0) idx = n - 1;
                if (idx >= n) idx = 0;
                if (!_shown[idx].IsHeader)
                {
                    _list.SelectedIndex = idx;
                    return;
                }
            }
        }

        private void DrawPaletteItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _shown.Count) return;
            Cmd c = _shown[e.Index];
            Graphics g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (c.IsHeader)
            {
                using (SolidBrush br = new SolidBrush(Theme.PanelAlt)) g.FillRectangle(br, e.Bounds);
                Rectangle hr = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 24, e.Bounds.Height);
                TextRenderer.DrawText(g, c.Title.ToUpperInvariant(), Theme.SmallBoldFont, hr, Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                return;
            }

            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = sel ? Theme.PrimaryLight : Theme.Panel;
            using (SolidBrush br = new SolidBrush(bg)) g.FillRectangle(br, e.Bounds);

            int badgeW = string.IsNullOrEmpty(c.Shortcut) ? 0 : 96;
            Rectangle tr = new Rectangle(e.Bounds.X + 16, e.Bounds.Y, Math.Max(20, e.Bounds.Width - 28 - badgeW), e.Bounds.Height);
            TextRenderer.DrawText(g, c.Title, sel ? Theme.BodyBoldFont : Theme.BodyFont, tr, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            if (!string.IsNullOrEmpty(c.Shortcut))
            {
                Rectangle sr = new Rectangle(e.Bounds.Right - badgeW - 8, e.Bounds.Y + 4, badgeW, e.Bounds.Height - 8);
                TextRenderer.DrawText(g, c.Shortcut, Theme.SmallFont, sr, Theme.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis);
            }
        }

        private void Execute()
        {
            int idx = _list.SelectedIndex;
            if (idx < 0 || idx >= _shown.Count) return;
            Cmd c = _shown[idx];
            if (c.IsHeader || c.Run == null) return;
            IWin32Window owner = Owner;
            Close();
            try { c.Run(); }
            catch (Exception ex) { Ui.Error(owner, ex.Message); }
        }
    }
}
