// Établi — AGPL-3.0
// Fiche travail : statuts, lignes, production, materiaux/lots, dossier
// MDR, fichiers, livraison, historique. Un travail facture ou archive
// est en lecture seule (sauf notes).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Etabli
{
    public class WorkForm : UserControl
    {
        private string _id;
        private Travail _t;
        private Label _head, _sub;
        private FlowLayoutPanel _actions;
        private UiTabControl _tabs;
        private DataGridView _lines, _tasks, _lots, _decls, _hist;
        private TextBox _notes, _instructions;
        private Label _livDetail;
        private List<LigneTravail> _lineList = new List<LigneTravail>();
        private List<Tache> _taskList = new List<Tache>();
        private List<Declaration> _declList = new List<Declaration>();
        private Declaration _prepared;
        private FlatButton _addLineBtn, _editLineBtn, _delLineBtn;

        public event Action<Travail> OpenWork;

        public WorkForm(string travailId)
        {
            _id = travailId;
            _t = Store.GetTravail(travailId);
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            Panel head = new Panel();
            head.BackColor = Theme.Panel;
            head.Padding = new Padding(16, 8, 16, 6);
            head.AutoSize = true;
            head.AutoSizeMode = AutoSizeMode.GrowAndShrink;

            _head = new Label();
            _head.Text = "";
            _head.AutoSize = false;
            _head.Height = 28;
            _head.Font = Theme.TitleFont;
            _head.ForeColor = Theme.Text;

            _sub = new Label();
            _sub.Text = "";
            _sub.AutoSize = false;
            _sub.Height = 22;
            _sub.Font = Theme.SmallFont;
            _sub.ForeColor = Theme.Muted;

            _actions = Ui.Toolbar();
            _actions.BackColor = Theme.Panel;
            _actions.Padding = new Padding(0, 4, 0, 2);

            Ui.Form(head, _head, _sub, _actions);

            _tabs = new UiTabControl();
            _tabs.Name = "workform.tabs";
            _tabs.Font = Theme.BodyFont;

            Ui.Stack(this, _tabs, new Control[] { head }, null);

            // --- onglet Lignes ---
            TabPage tabLines = new TabPage("Lignes");
            tabLines.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tabLines);
            _lines = new DataGridView();
            _lines.Name = "workform.lines";
            UiGrid.Setup(_lines);
            _lines.Columns.Add("d", "Désignation");
            _lines.Columns.Add("de", "Dents");
            _lines.Columns.Add("t", "Teinte");
            _lines.Columns.Add("m", "Matériau");
            _lines.Columns.Add("q", "Qté");
            _lines.Columns.Add("p", "Prix HT");
            _lines.CellDoubleClick += delegate { EditLine(); };

            FlowLayoutPanel lineBar = Ui.Toolbar();
            _addLineBtn = FlatButton.PrimaryBtn("Ajouter une ligne");
            _addLineBtn.Name = "workform.addLine";
            _addLineBtn.Click += delegate { AddLine(); };
            _editLineBtn = FlatButton.SecondaryBtn("Modifier (F2)");
            _editLineBtn.Click += delegate { EditLine(); };
            _delLineBtn = FlatButton.DangerBtn("Retirer");
            _delLineBtn.Name = "workform.delLine";
            _delLineBtn.Click += delegate { RemoveLine(); };
            lineBar.Controls.Add(_addLineBtn);
            lineBar.Controls.Add(_editLineBtn);
            lineBar.Controls.Add(_delLineBtn);

            Panel notesPanel = new Panel();
            notesPanel.Height = 200;
            notesPanel.BackColor = Theme.Panel;
            notesPanel.Padding = new Padding(12, 8, 12, 8);

            Label li = new Label();
            li.Text = "Instructions du praticien :";
            li.AutoSize = false;
            li.Height = 20;
            li.Font = Theme.SmallFont;
            li.ForeColor = Theme.Muted;

            _instructions = new TextBox();
            _instructions.Multiline = true;
            _instructions.Height = 42;
            _instructions.Font = Theme.BodyFont;
            _instructions.BackColor = Theme.Bg;
            _instructions.ForeColor = Theme.Text;
            _instructions.BorderStyle = BorderStyle.FixedSingle;

            Label ln = new Label();
            ln.Text = "Notes internes :";
            ln.AutoSize = false;
            ln.Height = 22;
            ln.Padding = new Padding(0, 4, 0, 0);
            ln.Font = Theme.SmallFont;
            ln.ForeColor = Theme.Muted;

            _notes = new TextBox();
            _notes.Multiline = true;
            _notes.Font = Theme.BodyFont;
            _notes.BackColor = Theme.Bg;
            _notes.ForeColor = Theme.Text;
            _notes.BorderStyle = BorderStyle.FixedSingle;

            FlowLayoutPanel saveRow = new FlowLayoutPanel();
            saveRow.Height = 42;
            saveRow.FlowDirection = FlowDirection.RightToLeft;
            saveRow.Padding = new Padding(0, 6, 0, 0);
            saveRow.BackColor = Theme.Panel;
            FlatButton saveNotes = FlatButton.SecondaryBtn("Enregistrer notes");
            saveNotes.Click += delegate { SaveNotes(); };
            saveRow.Controls.Add(saveNotes);

            Ui.Stack(notesPanel, _notes, new Control[] { li, _instructions, ln }, new Control[] { saveRow });
            Ui.Stack(tabLines, _lines, new Control[] { lineBar }, new Control[] { notesPanel });

            // --- onglet Production ---
            TabPage tabProd = new TabPage("Production");
            tabProd.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tabProd);
            _tasks = new DataGridView();
            UiGrid.Setup(_tasks);
            _tasks.Columns.Add("l", "Étape");
            _tasks.Columns.Add("p", "Poste");
            _tasks.Columns.Add("o", "Opérateur");
            _tasks.Columns.Add("s", "Statut");
            _tasks.Columns.Add("d", "Durée");
            _tasks.Columns.Add("st", "Sous-traitant");

            FlowLayoutPanel prodBar = Ui.Toolbar();
            FlatButton gen = FlatButton.PrimaryBtn("Générer les tâches");
            gen.Click += delegate { Generate(); };
            FlatButton start = FlatButton.SecondaryBtn("Démarrer");
            start.Click += delegate { TaskAction(delegate { Store.StartTask(SelectedTask()); }); };
            FlatButton finish = FlatButton.SecondaryBtn("Terminer");
            finish.Click += delegate { TaskAction(delegate { Store.FinishTask(SelectedTask()); }); };
            FlatButton assign = FlatButton.SecondaryBtn("Affecter…");
            assign.Click += delegate { Assign(); };
            FlatButton quality = FlatButton.SecondaryBtn("Contrôle qualité…");
            quality.Click += delegate { Quality(); };
            FlatButton subc = FlatButton.GhostBtn("Sous-traiter…");
            subc.Click += delegate { Subcontract(); };
            prodBar.Controls.Add(gen);
            prodBar.Controls.Add(start);
            prodBar.Controls.Add(finish);
            prodBar.Controls.Add(assign);
            prodBar.Controls.Add(quality);
            prodBar.Controls.Add(subc);
            Ui.Stack(tabProd, _tasks, new Control[] { prodBar }, null);

            // --- onglet Materiaux ---
            TabPage tabLots = new TabPage("Matériaux / lots");
            tabLots.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tabLots);
            _lots = new DataGridView();
            UiGrid.Setup(_lots);
            _lots.Columns.Add("m", "Matériau");
            _lots.Columns.Add("l", "Lot");
            _lots.Columns.Add("li", "Ligne");
            _lots.Columns.Add("q", "Quantité");
            _lots.Columns.Add("d", "Le");

            FlowLayoutPanel lotBar = Ui.Toolbar();
            FlatButton useLot = FlatButton.PrimaryBtn("Utiliser un lot (FEFO)…");
            useLot.Click += delegate { UseLotFefo(); };
            lotBar.Controls.Add(useLot);
            Ui.Stack(tabLots, _lots, new Control[] { lotBar }, null);

            // --- onglet Dossier MDR ---
            TabPage tabMdr = new TabPage("Dossier MDR");
            tabMdr.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tabMdr);
            _decls = new DataGridView();
            UiGrid.Setup(_decls);
            _decls.Columns.Add("n", "N° déclaration");
            _decls.Columns.Add("v", "Version");
            _decls.Columns.Add("s", "Signée par");
            _decls.Columns.Add("d", "Le");
            _decls.Columns.Add("m", "Motif");

            FlowLayoutPanel mdrBar = Ui.Toolbar();
            FlatButton genDecl = FlatButton.PrimaryBtn("Générer la déclaration");
            genDecl.Click += delegate { GenerateDeclaration(); };
            FlatButton signDecl = FlatButton.PrimaryBtn("Signer (ré-authentification)…");
            signDecl.Click += delegate { SignDeclaration(); };
            FlatButton declPdf = FlatButton.SecondaryBtn("PDF déclaration");
            declPdf.Click += delegate { SaveDeclPdf(); };
            FlatButton tracePdf = FlatButton.SecondaryBtn("Fiche de traçabilité");
            tracePdf.Click += delegate { SaveTracePdf(); };
            mdrBar.Controls.Add(genDecl);
            mdrBar.Controls.Add(signDecl);
            mdrBar.Controls.Add(declPdf);
            mdrBar.Controls.Add(tracePdf);
            Ui.Stack(tabMdr, _decls, new Control[] { mdrBar }, null);

            // --- onglet Fichiers ---
            TabPage tabFiles = new TabPage("Fichiers");
            tabFiles.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tabFiles);
            tabFiles.Controls.Add(new WorkFilesPanel(_id));

            // --- onglet Livraison ---
            TabPage tabLiv = new TabPage("Livraison");
            tabLiv.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tabLiv);
            FlowLayoutPanel livBar = Ui.Toolbar();
            FlatButton sendDecl = FlatButton.PrimaryBtn("Envoyer la déclaration au cabinet…");
            sendDecl.Click += delegate { SendConformity(); };
            FlatButton sendStatus = FlatButton.SecondaryBtn("Envoyer un statut…");
            sendStatus.Click += delegate { SendStatus(); };
            livBar.Controls.Add(sendDecl);
            livBar.Controls.Add(sendStatus);
            _livDetail = new Label();
            _livDetail.Text = "";
            _livDetail.AutoSize = false;
            _livDetail.Font = Theme.BodyFont;
            _livDetail.ForeColor = Theme.Muted;
            _livDetail.Padding = new Padding(16, 12, 16, 8);
            Ui.Stack(tabLiv, _livDetail, new Control[] { livBar }, null);

            // --- onglet Historique ---
            TabPage tabHist = new TabPage("Historique");
            tabHist.BackColor = Theme.Bg;
            _tabs.TabPages.Add(tabHist);
            _hist = new DataGridView();
            UiGrid.Setup(_hist);
            _hist.Dock = DockStyle.Fill;
            _hist.Columns.Add("d", "Date");
            _hist.Columns.Add("u", "Utilisateur");
            _hist.Columns.Add("a", "Action");
            _hist.Columns.Add("x", "Détail");
            tabHist.Controls.Add(_hist);

            RefreshAll();
        }

        private bool Locked
        {
            get { return _t != null && (_t.Statut == "facture" || _t.ArchiveAnnee != 0); }
        }

        private void UpdateHeader()
        {
            if (_t == null)
            {
                _head.Text = "Travail introuvable";
                return;
            }
            Patient p = Store.GetPatient(_t.PatientId);
            Client c = Store.GetClient(_t.ClientId);
            _head.Text = _t.Numero + " - " + (c != null ? c.Nom : "?") +
                " - " + (p != null ? (p.Nom.Length > 0 ? p.Nom : p.Code) : "?");
            string mdr = Store.MdrCompletion(_t);
            _sub.Text = "Statut : " + UiGrid.StatusLabel(_t.Statut) +
                (_t.EnEssayage ? " - en essayage" : "") +
                " - Réception : " + UiGrid.DateFr(_t.DateReception) +
                " - Livraison promise : " + UiGrid.DateFr(_t.DateLivraisonPromise) +
                (_t.DateLivraisonReelle.Length > 0 ? " - Livré le " + UiGrid.DateFr(_t.DateLivraisonReelle) : "") +
                (_t.ArchiveAnnee != 0 ? " - ARCHIVÉ " + _t.ArchiveAnnee + " (lecture seule)" : "") +
                (mdr != null ? " - MDR : " + mdr : "");
        }

        private void BuildActionButtons()
        {
            _actions.Controls.Clear();
            if (_t == null) return;
            string[] order = new string[] { "planifie", "en_cours", "controle", "pret", "livre", "facture" };
            string[] labels = new string[] { "Planifier", "Démarrer", "Contrôle", "Prêt", "Livrer", "Facturer" };
            for (int i = 0; i < order.Length; i++)
            {
                string to = order[i];
                if (!Store.WorkCanTransition(_t.Statut, to)) continue;
                FlatButton b = FlatButton.PrimaryBtn(labels[i]);
                b.Click += delegate { ChangeStatus(to); };
                if (!Store.Can("work.status")) b.Enabled = false;
                _actions.Controls.Add(b);
            }
            if (_t.Statut == "livre")
            {
                FlatButton refait = FlatButton.SecondaryBtn("Refait…");
                refait.Click += delegate { Refait(); };
                _actions.Controls.Add(refait);
            }
            if (_t.Statut != "livre" && _t.Statut != "facture" && _t.Statut != "annule" && _t.ArchiveAnnee == 0)
            {
                FlatButton essayage = FlatButton.SecondaryBtn(_t.EnEssayage ? "Retour d'essayage" : "Parti en essayage");
                essayage.Click += delegate { Essayage(); };
                _actions.Controls.Add(essayage);
                FlatButton annuler = FlatButton.DangerBtn("Annuler…");
                annuler.Click += delegate { Cancel(); };
                _actions.Controls.Add(annuler);
            }
            FlatButton printBon = FlatButton.GhostBtn("Imprimer le bon (PDF)");
            printBon.Click += delegate { PrintDoc("bon"); };
            FlatButton printLabel = FlatButton.GhostBtn("Étiquette (PDF)");
            printLabel.Click += delegate { PrintDoc("etiquette"); };
            FlatButton printSheet = FlatButton.GhostBtn("Fiche production (PDF)");
            printSheet.Click += delegate { PrintDoc("production"); };
            _actions.Controls.Add(printBon);
            _actions.Controls.Add(printLabel);
            _actions.Controls.Add(printSheet);
        }

        private void ChangeStatus(string to)
        {
            try
            {
                Store.SetWorkStatus(_id, to, "");
            }
            catch (Exception ex)
            {
                // dossier MDR incomplet : seul le gerant peut forcer, motif audite
                if (Store.CurrentUser != null && Store.CurrentUser.Role == "gerant" && Store.Can("work.status"))
                {
                    if (Ui.Confirm(this, "Forcer la transition ?",
                        ex.Message + "\r\n\r\nLe gérant peut forcer ce changement avec un motif (audité). La déclaration restera signalée comme incomplète.", true))
                    {
                        string motif = WorkForm.PromptText(this, "Motif du forçage", "Motif (obligatoire, audité) :");
                        if (motif == null || motif.Trim().Length < 3) { Ui.Error(this, "Forçage annulé : motif obligatoire."); return; }
                        try
                        {
                            Store.SetWorkStatus(_id, to, motif.Trim());
                        }
                        catch (Exception ex2)
                        {
                            Ui.Error(this, ex2.Message);
                            return;
                        }
                    }
                    else return;
                }
                else
                {
                    Ui.Error(this, ex.Message);
                    return;
                }
            }
            Ui.Notify("Statut : " + UiGrid.StatusLabel(to) + ".");
            RefreshAll();
        }

        private void Refait()
        {
            string cause = WorkForm.PromptText(this, "Créer un refait", "Cause du refait (obligatoire) :");
            if (cause == null || cause.Trim().Length < 3) return;
            try
            {
                Travail t2 = Store.CreateRefait(_id, cause.Trim());
                Ui.Notify("Refait " + t2.Numero + " créé.");
                if (OpenWork != null) OpenWork(t2);
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }

        private void Essayage()
        {
            try
            {
                if (_t.EnEssayage) Store.SetEssayage(_id, false, "");
                else
                {
                    string date = WorkForm.PromptText(this, "Essayage", "Date d'essayage prévue (vide = à définir) :");
                    Store.SetEssayage(_id, true, date == null ? "" : date.Trim());
                }
                Ui.Notify("Essayage mis à jour.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private void Cancel()
        {
            string motif = WorkForm.PromptText(this, "Annuler le travail", "Motif d'annulation (obligatoire) :");
            if (motif == null || motif.Trim().Length < 3) return;
            try
            {
                Store.CancelWork(_id, motif.Trim());
                Ui.Notify("Travail annulé.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        public static string PromptText(IWin32Window owner, string title, string label)
        {
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false; f.MaximizeBox = false;
            f.ClientSize = new Size(480, 176);
            f.Font = Theme.BodyFont;
            f.BackColor = Theme.Bg;
            f.KeyPreview = true;

            Panel body = new Panel();
            body.Padding = new Padding(Theme.S4, Theme.S3, Theme.S4, Theme.S2);
            body.BackColor = Theme.Bg;

            Label l = Ui.Muted(label);
            l.AutoSize = true;
            l.Padding = new Padding(0, 0, 0, Theme.S2);

            TextBox input = Ui.Input();
            UiFieldBox box = Ui.FieldBox(input, Theme.S2);

            FlowLayoutPanel row = Ui.ButtonsRow();
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider");
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(cancel);

            Action adjustLayout = delegate
            {
                int maxW = Math.Max(180, f.ClientSize.Width - body.Padding.Horizontal - 4);
                l.MaximumSize = new Size(maxW, 0);
                Size lSz = l.GetPreferredSize(new Size(maxW, 0));
                int needH = body.Padding.Vertical + lSz.Height + box.Height + box.Margin.Vertical + row.Height + Theme.S2;
                if (f.ClientSize.Height < needH)
                    f.ClientSize = new Size(f.ClientSize.Width, needH);
            };

            Ui.Form(body, l, box);
            Ui.Stack(f, body, null, new Control[] { row });
            adjustLayout();
            f.SizeChanged += delegate { adjustLayout(); };

            input.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; f.Close(); e.Handled = true; }
            };
            f.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; f.Close(); }
            };
            f.ActiveControl = input;
            if (f.ShowDialog(owner) == DialogResult.OK) return input.Text;
            return null;
        }

        // Impression par defaut pour Ctrl+P : le bon de travail.
        public void PrintDefault()
        {
            PrintDoc("bon");
        }

        private void PrintDoc(string kind)
        {
            if (_t == null) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.FileName = _t.Numero + (kind == "bon" ? "-bon.pdf" : (kind == "etiquette" ? "-etiquette.pdf" : "-production.pdf"));
                dlg.Filter = "PDF (*.pdf)|*.pdf";
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    PdfCanvas c;
                    if (kind == "etiquette") c = new PdfCanvas(100f, 50f, "Étiquette " + _t.Numero, Store.Data.Settings.RaisonSociale);
                    else c = new PdfCanvas(210f, 297f, _t.Numero, Store.Data.Settings.RaisonSociale);
                    if (kind == "bon") WorkDocs.WorkOrder(_t, c);
                    else if (kind == "etiquette") WorkDocs.Label(_t, c);
                    else WorkDocs.ProductionSheet(_t, c);
                    File.WriteAllBytes(dlg.FileName, c.ToBytes());
                    Ui.Notify("PDF généré.");
                    Shell.Open(dlg.FileName);
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }

        // ---------- lignes ----------

        private void AddLine()
        {
            if (Locked) { Ui.Error(this, "Travail facturé ou archivé : lignes non modifiables."); return; }
            LigneTravail l = LineEditorDialog.AddNew(this);
            if (l == null) return;
            try
            {
                Store.AddLine(_id, l);
                Ui.Notify("Ligne ajoutée.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        // F2 : modifier la ligne selectionnee (onglet Lignes).
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F2 && _tabs != null && _tabs.SelectedIndex == 0)
            {
                EditLine();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void EditLine()
        {
            if (_lines.CurrentRow == null) { Ui.Error(this, "Sélectionnez une ligne."); return; }
            LigneTravail l = _lineList[_lines.CurrentRow.Index];
            if (Locked) { Ui.Error(this, "Travail facturé ou archivé : lignes non modifiables."); return; }
            try
            {
                LineEditorDialog.Edit(this, l);
                Ui.Notify("Ligne modifiée.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private void RemoveLine()
        {
            if (_lines.CurrentRow == null) { Ui.Error(this, "Sélectionnez une ligne."); return; }
            LigneTravail l = _lineList[_lines.CurrentRow.Index];
            if (Locked) { Ui.Error(this, "Travail facturé ou archivé : lignes non modifiables."); return; }
            if (!Ui.Confirm(this, "Retirer la ligne ?", l.Designation + " sera retirée du travail.", true)) return;
            try
            {
                Store.RemoveLine(l);
                Ui.Notify("Ligne retirée.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private void SaveNotes()
        {
            try
            {
                Store.SaveWorkInstructions(_id, _instructions.Text);
                Store.SaveWorkNotes(_id, _notes.Text);
                Ui.Notify("Notes enregistrées.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }

        // ---------- production ----------

        private void Generate()
        {
            try
            {
                List<Tache> created = Store.GenerateTasks(_id);
                Ui.Notify(created.Count + " tâche(s) générée(s).");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private Tache SelectedTask()
        {
            if (_tasks.CurrentRow == null) throw new Exception("Sélectionnez une tâche.");
            return _taskList[_tasks.CurrentRow.Index];
        }

        private void TaskAction(Action act)
        {
            try
            {
                act();
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private void Assign()
        {
            try
            {
                Tache t = SelectedTask();
                List<User> techs = new List<User>();
                foreach (User u in Store.Data.Users)
                {
                    if (u.Actif && u.Role == "technicien") techs.Add(u);
                }
                if (techs.Count == 0) { Ui.Error(this, "Aucun technicien actif."); return; }
                Form f = new TvForm();
                f.Text = "Affecter la tâche";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ShowInTaskbar = false;
                f.MinimizeBox = false; f.MaximizeBox = false;
                f.ClientSize = new Size(420, 170);
                Panel body = new Panel();
                body.Padding = new Padding(16);
                ComboBox combo = Ui.Combo();
                foreach (User u in techs) combo.Items.Add(u.DisplayName);
                combo.SelectedIndex = 0;
                Ui.Form(body, Ui.Field("Opérateur :", combo));

                FlowLayoutPanel row = Ui.ButtonsRow();
                FlatButton ok = FlatButton.PrimaryBtn("Affecter");
                ok.Click += delegate
                {
                    try
                    {
                        Store.AssignTask(t, techs[combo.SelectedIndex].Id);
                        Ui.Notify("Tâche affectée.");
                        f.DialogResult = DialogResult.OK;
                        f.Close();
                    }
                    catch (Exception ex) { Ui.Error(f, ex.Message); }
                };
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
                row.Controls.Add(ok);
                row.Controls.Add(cancel);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                Ui.Stack(f, body, null, new Control[] { row });
                f.ShowDialog(this);
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private void Quality()
        {
            try
            {
                Tache t = SelectedTask();
                Form f = new TvForm();
                f.Text = "Contrôle qualité";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ShowInTaskbar = false;
                f.MinimizeBox = false; f.MaximizeBox = false;
                f.ClientSize = new Size(460, 400);
                f.BackColor = Theme.Bg;
                Panel body = new Panel();
                body.Padding = new Padding(16);
                body.AutoScroll = true;
                body.BackColor = Theme.Bg;
                ComboBox result = Ui.Combo();
                result.Items.Add("conforme");
                result.Items.Add("non conforme");
                result.Items.Add("retouche");
                result.SelectedIndex = 0;
                TextBox points = new TextBox();
                points.Multiline = true;
                points.Height = 120;
                points.Font = Theme.BodyFont;
                points.BackColor = Theme.Panel;
                points.ForeColor = Theme.Text;
                points.Text = ControlPointsText(t);
                CheckBox incident = new CheckBox();
                incident.AutoSize = true;
                incident.ForeColor = Theme.Text;
                incident.Text = "Enregistrer une non-conformité (incident)";
                Ui.Form(body,
                    Ui.Field("Résultat :", result),
                    Ui.Field("Points contrôlés (un par ligne) :", points),
                    incident);

                FlowLayoutPanel row = Ui.ButtonsRow();
                FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
                ok.Click += delegate
                {
                    try
                    {
                        string[] parts = points.Text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                        string pts = string.Join(";", parts);
                        Incident inc = Store.QualityCheck(t, result.Text, pts, incident.Checked);
                        Ui.Notify(inc != null ? "Non-conformité enregistrée : retour en cours de fabrication." : "Contrôle enregistré.");
                        f.DialogResult = DialogResult.OK;
                        f.Close();
                    }
                    catch (Exception ex) { Ui.Error(f, ex.Message); }
                };
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
                row.Controls.Add(ok);
                row.Controls.Add(cancel);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                Ui.Stack(f, body, null, new Control[] { row });
                f.ShowDialog(this);
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private string ControlPointsText(Tache t)
        {
            List<string> pts = new List<string>();
            foreach (LigneTravail l in Store.LinesFor(t.TravailId))
            {
                if (l.Id == t.LigneId)
                {
                    if (l.ProduitId.Length > 0)
                    {
                        Produit p = Store.GetProduit(l.ProduitId);
                        if (p != null) pts = new List<string>(p.PointsControle);
                    }
                    break;
                }
            }
            if (pts.Count == 0)
            {
                pts.Add("teinte validée");
                pts.Add("points de contact");
                pts.Add("occlusion");
                pts.Add("marge");
                pts.Add("aspect de surface");
                pts.Add("dimensions");
            }
            string s = "";
            foreach (string p in pts) s += p + "\r\n";
            return s;
        }

        private void Subcontract()
        {
            try
            {
                Tache t = SelectedTask();
                string nom = WorkForm.PromptText(this, "Sous-traiter", "Nom du sous-traitant :");
                if (nom == null || nom.Trim().Length == 0) return;
                string pays = WorkForm.PromptText(this, "Sous-traiter", "Pays du sous-traitant :");
                if (pays == null || pays.Trim().Length == 0) return;
                Store.SubcontractTask(t, nom.Trim(), pays.Trim());
                Ui.Notify("Tâche sous-traitée (alimente la déclaration MDR).");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        // ---------- materiaux ----------

        private void UseLotFefo()
        {
            if (_lines.CurrentRow == null) { Ui.Error(this, "Sélectionnez d'abord une ligne dans l'onglet Lignes."); return; }
            LigneTravail l = _lineList[_lines.CurrentRow.Index];
            Materiau m = l.Materiau.Length > 0 ? Store.ResolveMateriau(l.Materiau) : null;
            if (m == null) { Ui.Error(this, "Ligne sans matériau identifiable : renseignez le matériau de la ligne."); return; }
            Lot fefo = Store.FefoLot(m.Id, 1000);
            string lotNum = WorkForm.PromptText(this, "Utiliser un lot", "Numéro de lot (FEFO propose : " +
                (fefo != null ? fefo.Numero + ", péremption " + UiGrid.DateFr(fefo.PeremptionDate) : "aucun lot disponible") + ") :");
            if (lotNum == null || lotNum.Trim().Length == 0) return;
            string qtyText = WorkForm.PromptText(this, "Utiliser un lot", "Quantité en millièmes (1000 = 1 " + m.Unite + ") :");
            if (qtyText == null) return;
            long q;
            if (!long.TryParse(qtyText.Trim(), out q) || q <= 0) { Ui.Error(this, "Quantité invalide."); return; }
            Lot lot = null;
            foreach (Lot lo in Store.LotsFor(m.Id))
            {
                if (lo.Numero == lotNum.Trim()) { lot = lo; break; }
            }
            if (lot == null) { Ui.Error(this, "Lot inconnu pour ce matériau."); return; }
            string motif = "";
            if (fefo != null && lot.Id != fefo.Id)
            {
                motif = WorkForm.PromptText(this, "Utiliser un lot", "Ce n'est pas le lot FEGO proposé : motif du changement :");
                if (motif == null || motif.Trim().Length < 3) return;
            }
            try
            {
                Store.UseLot(_id, l.Id, lot.Id, q, motif.Trim());
                Ui.Notify("Lot utilisé (stock décrémenté, mouvement audité).");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        // ---------- MDR ----------

        private void GenerateDeclaration()
        {
            try
            {
                List<string> missing = Store.MdrMissingLots(_id);
                if (missing.Count > 0)
                {
                    string msg = "Matériaux tracables sans lot :\r\n";
                    foreach (string mm in missing) msg += " - " + mm + "\r\n";
                    Ui.Error(this, msg);
                }
                string exig = WorkForm.PromptText(this, "Générer la déclaration",
                    "Exigences non satisfaites en totalité + motifs (vide si aucune) :");
                _prepared = Store.GenerateDeclaration(_id, exig == null ? "" : exig.Trim());
                Ui.Notify("Déclaration générée : vérifiez puis signez (ré-authentification).");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshAll();
        }

        private void SignDeclaration()
        {
            if (_prepared == null)
            {
                try { _prepared = Store.GenerateDeclaration(_id, ""); }
                catch (Exception ex) { Ui.Error(this, ex.Message); return; }
            }
            Form f = new TvForm();
            f.Text = "Signature de la déclaration (ré-authentification)";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false; f.MaximizeBox = false;
            f.ClientSize = new Size(480, 340);
            f.Font = Theme.BodyFont;
            f.BackColor = Theme.Bg;
            Panel body = new Panel();
            body.Padding = new Padding(16);
            body.AutoScroll = true;
            body.BackColor = Theme.Bg;
            Label warn = Ui.Muted("Texte fourni à titre d'aide ; il appartient au fabricant de le valider (voir docs/mdr.md).");
            warn.AutoSize = true;
            TextBox login = Ui.Input();
            TextBox pass = Ui.Input();
            pass.UseSystemPasswordChar = true;
            TextBox motif = Ui.Input();
            Ui.Form(body,
                warn,
                Ui.Field("Identifiant du gérant ou du responsable MDR :", login),
                Ui.Field("Mot de passe :", pass),
                Ui.Field("Motif (obligatoire si nouvelle version d'une déclaration signée) :", motif));
            FlowLayoutPanel row = Ui.ButtonsRow();
            FlatButton ok = FlatButton.PrimaryBtn("Signer");
            ok.Click += delegate
            {
                try
                {
                    _prepared.Motif = motif.Text.Trim();
                    User signer = Store.CheckMdrSigner(login.Text.Trim(), pass.Text);
                    Declaration d = Store.SignDeclaration(_prepared, signer);
                    _prepared = null;
                    Ui.Notify("Déclaration " + d.Numero + " signée (PDF chiffré, SHA-256 enregistré).");
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                }
                catch (Exception ex)
                {
                    Ui.Error(f, ex.Message);
                }
            };
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(cancel);
            f.AcceptButton = ok;
            f.CancelButton = cancel;
            Ui.Stack(f, body, null, new Control[] { row });
            f.ShowDialog(this);
            RefreshAll();
        }

        private void SaveDeclPdf()
        {
            if (_decls.CurrentRow == null) { Ui.Error(this, "Sélectionnez une déclaration."); return; }
            Declaration d = _declList[_decls.CurrentRow.Index];
            if (d.SigneUtc.Length == 0) { Ui.Error(this, "Déclaration non signée."); return; }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.FileName = d.Numero + ".pdf";
                dlg.Filter = "PDF (*.pdf)|*.pdf";
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    File.WriteAllBytes(dlg.FileName, MdrDocs.DeclarationPdf(d, _t));
                    Shell.Open(dlg.FileName);
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }

        private void SaveTracePdf()
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.FileName = _t.Numero + "-tracabilite.pdf";
                dlg.Filter = "PDF (*.pdf)|*.pdf";
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    List<Travail> one = new List<Travail>();
                    one.Add(_t);
                    Declaration d = Store.LatestDeclaration(_id);
                    File.WriteAllBytes(dlg.FileName, MdrDocs.TraceabilityPdf(one, d));
                    Shell.Open(dlg.FileName);
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }

        // ---------- echange ----------

        private void SendConformity()
        {
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Envoyer la déclaration au cabinet (paquet signé)";
                dlg.Filter = "Paquet dentpack (*.dentpack)|*.dentpack";
                dlg.FileName = _t.Numero + "-conformite" + AppInfo.PackageExt;
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    Store.ExportConformityPackage(_t, dlg.FileName);
                    Ui.Notify("Paquet enregistré. Le logiciel n'envoie aucun e-mail : transmettez le fichier vous-même.");
                    Shell.Open(Path.GetDirectoryName(dlg.FileName));
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }

        private void SendStatus()
        {
            string message = WorkForm.PromptText(this, "Envoyer un statut", "Message pour le cabinet (500 caractères maximum) :");
            if (message == null) return;
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Envoyer un statut au cabinet";
                dlg.Filter = "Paquet dentpack (*.dentpack)|*.dentpack";
                dlg.FileName = _t.Numero + "-statut" + AppInfo.PackageExt;
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    Store.ExportStatusPackage(_t, _t.Statut, message.Trim(), dlg.FileName);
                    Ui.Notify("Paquet statut enregistré.");
                    Shell.Open(Path.GetDirectoryName(dlg.FileName));
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }

        // ---------- rafraichissement ----------

        public void RefreshAll()
        {
            _t = Store.GetTravail(_id);
            RefreshData();
            UpdateHeader();
            BuildActionButtons();
            bool canEditLines = _t != null && !Locked && _t.Statut != "livre" && Store.Can("work.edit");
            if (_addLineBtn != null) _addLineBtn.Enabled = canEditLines;
            if (_editLineBtn != null) _editLineBtn.Enabled = canEditLines;
            if (_delLineBtn != null) _delLineBtn.Enabled = canEditLines;
            if (_t != null)
            {
                _instructions.Text = _t.Instructions;
                _notes.Text = _t.Notes;
            }
        }

        public void RefreshData()
        {
            _lineList = Store.LinesFor(_id);
            _lines.Rows.Clear();
            foreach (LigneTravail l in _lineList)
            {
                _lines.Rows.Add(l.Designation, l.Dents, l.Teinte, l.Materiau, l.Quantite.ToString(), UiGrid.Eur(l.PrixHtCents));
            }

            _taskList = Store.TasksFor(_id);
            _tasks.Rows.Clear();
            foreach (Tache t in _taskList)
            {
                User u = null;
                foreach (User x in Store.Data.Users)
                {
                    if (x.Id == t.OperateurId) { u = x; break; }
                }
                _tasks.Rows.Add(t.Libelle, t.Poste, u != null ? u.DisplayName : "", UiGrid.StatusLabel(t.Statut),
                    t.DureeSec > 0 ? (t.DureeSec / 60) + " min" : "",
                    t.SousTraitant.Length > 0 ? t.SousTraitant + " (" + t.SousTraitantPays + ")" : "");
            }

            _lots.Rows.Clear();
            foreach (UtilisationLot u in Store.LotUsesFor(_id))
            {
                Lot lo = Store.GetLot(u.LotId);
                Materiau m = lo != null ? Store.GetMateriau(lo.MateriauId) : null;
                _lots.Rows.Add(m != null ? m.Libelle : "?", lo != null ? lo.Numero : "?",
                    u.LigneId.Length > 0 ? "ligne" : "", (u.QuantiteMilli / 1000.0).ToString("0.###"), UiGrid.DateFr(u.Utc));
            }

            _declList = new List<Declaration>();
            foreach (Declaration d in Store.Data.Declarations)
            {
                if (d.TravailId == _id) _declList.Add(d);
            }
            _declList.Reverse();
            _decls.Rows.Clear();
            foreach (Declaration d in _declList)
            {
                _decls.Rows.Add(d.Numero, "v" + d.Version, d.SignataireNom, UiGrid.DateFr(d.SigneUtc),
                    d.Motif + (d.SigneUtc.Length == 0 ? " (non signée)" : ""));
            }

            if (_livDetail != null)
            {
                string s = "";
                foreach (BonLivraison bl in Store.Data.Bons)
                {
                    foreach (BonLigne blg in bl.Lignes)
                    {
                        if (blg.TravailId == _id)
                        {
                            s += "BL " + bl.Numero + " du " + UiGrid.DateFr(bl.Date) +
                                " (" + bl.Mode + (bl.Livre ? ", livré" : ", non livré") + ")\r\n";
                        }
                    }
                }
                _livDetail.Text = s.Length > 0 ? s : "Aucun bon de livraison pour ce travail.";
            }

            _hist.Rows.Clear();
            if (_t != null)
            {
                foreach (AuditEntry a in Store.Data.Audit)
                {
                    if (a.EntityId == _id || (a.Cible == "travail" && a.Detail.Contains(_t.Numero)))
                    {
                        _hist.Rows.Add(UiGrid.DateFr(a.Utc), a.UserName, a.Action, a.Detail);
                    }
                }
            }
        }
    }
}
