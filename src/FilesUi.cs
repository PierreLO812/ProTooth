// Établi — AGPL-3.0
// Fichiers : boite de reception des scans (dossier surveille) et panneau
// des pieces jointes d'un travail (imports chiffres, versionnes, exports
// CAO en clair avertis, visionneuse 3D).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Etabli
{
    // ------------------------------------------------------------------
    // Page Reception : fichiers deposés par le scanner / mail / cle USB
    // dans le dossier surveille. Import chiffre puis deplacement vers
    // _importes (ou suppression) selon le reglage ; jamais de suppression
    // avant un import verifie.
    // ------------------------------------------------------------------
    public class ReceptionPage : UserControl
    {
        private DataGridView _grid;
        private EmptyStatePanel _empty;
        private FlatButton _createBtn;
        private FlatButton _attachBtn;
        private Label _hint;
        private List<string> _paths = new List<string>();
        private Timer _timer;

        public event Action<Travail> OpenWork;
        public Action<string> RequestQuickEntry;   // pre-remplit la saisie rapide

        public ReceptionPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            Panel top = new Panel();
            top.BackColor = Theme.Panel;
            top.Padding = new Padding(16, 10, 16, 10);
            top.AutoSize = true;
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Label title = Ui.Caption("Réception des scans", true, 14f);
            _hint = Ui.Muted("");
            Ui.Form(top, title, _hint);

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(8, 6, 8, 6);
            _createBtn = FlatButton.PrimaryBtn("Créer un travail depuis ce fichier");
            _createBtn.Click += delegate { CreateFromSelected(); };
            _attachBtn = FlatButton.SecondaryBtn("Associer à un travail…");
            _attachBtn.Click += delegate { AttachSelected(); };
            FlatButton refresh = FlatButton.GhostBtn("Actualiser (F5)");
            refresh.Click += delegate { RefreshData(); };
            bar.Controls.Add(_createBtn);
            bar.Controls.Add(_attachBtn);
            bar.Controls.Add(refresh);

            _grid = new DataGridView();
            UiGrid.Setup(_grid);
            _grid.Columns.Add("f", "Fichier");
            _grid.Columns.Add("t", "Taille");
            _grid.Columns.Add("d", "Déposé le");
            _grid.Columns.Add("s", "État");
            _grid.CellDoubleClick += delegate { CreateFromSelected(); };
            _grid.SelectionChanged += delegate { UpdateButtons(); };

            _empty = new EmptyStatePanel(
                "Aucun scan en attente",
                "Déposez un fichier STL, PLY, OBJ ou PDF dans le dossier surveillé puis actualisez.",
                "Actualiser (F5)",
                delegate { RefreshData(); });

            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Theme.Bg;
            _grid.Dock = DockStyle.Fill;
            host.Controls.Add(_grid);
            host.Controls.Add(_empty);

            Ui.Stack(this, host, new Control[] { top }, new Control[] { bar });

            _timer = new Timer();
            _timer.Interval = 15000;
            _timer.Tick += delegate { if (!_disposed && !IsDisposed && !Disposing && Visible) RefreshData(); };
            MainForm.RegisterTimer(_timer);
            _timer.Start();

            RefreshData();
        }

        private bool _disposed;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                MainForm.DisposeTimer(ref _timer);
            }
            base.Dispose(disposing);
        }

        private void UpdateButtons()
        {
            bool hasSel = _paths.Count > 0 && _grid.CurrentRow != null;
            if (_createBtn != null) _createBtn.Enabled = hasSel;
            if (_attachBtn != null) _attachBtn.Enabled = hasSel;
        }

        public void RefreshData()
        {
            _paths.Clear();
            _grid.Rows.Clear();
            string inbox = Store.Data != null && Store.Data.Settings != null ? Store.Data.Settings.DossierInbox : "";
            if (inbox.Length == 0 || !Directory.Exists(inbox))
            {
                _hint.Text = "Dossier surveillé : non configuré (Paramètres › Laboratoire › Dossier inbox).";
                _empty.Visible = true;
                _grid.Visible = false;
                _empty.BringToFront();
                UpdateButtons();
                return;
            }
            _hint.Text = "Dossier surveillé : " + inbox;
            string[] files;
            try { files = Directory.GetFiles(inbox); }
            catch
            {
                _empty.Visible = true;
                _grid.Visible = false;
                _empty.BringToFront();
                UpdateButtons();
                return;
            }
            foreach (string p in files)
            {
                // fichier encore en cours d'ecriture par le scanner : on
                // reessaiera au prochain passage, jamais d'import partiel.
                try
                {
                    using (FileStream fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Write))
                    {
                        if (fs.Length == 0) continue;
                    }
                }
                catch { continue; }
                _paths.Add(p);
                FileInfo fi = new FileInfo(p);
                _grid.Rows.Add(Path.GetFileName(p), HumanSize(fi.Length), fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm"), "");
            }
            bool isEmpty = _paths.Count == 0;
            _empty.Visible = isEmpty;
            _grid.Visible = !isEmpty;
            if (isEmpty) _empty.BringToFront();
            UpdateButtons();
        }

        private string SelectedPath()
        {
            if (_grid.CurrentRow == null) { Ui.Error(this, "Sélectionnez un fichier."); return null; }
            return _paths[_grid.CurrentRow.Index];
        }

        private void CreateFromSelected()
        {
            string p = SelectedPath();
            if (p == null) return;
            if (RequestQuickEntry != null)
                RequestQuickEntry(Path.GetFileNameWithoutExtension(p));
        }

        private void AttachSelected()
        {
            string p = SelectedPath();
            if (p == null) return;
            Travail t = WorkPickerDialog.Pick(this);
            if (t == null) return;
            try
            {
                FichierRef f = Store.ImportFile(p, t.Id, FileTypeOf(p), Path.GetFileName(p));
                if (f == null) throw new Exception("Import refusé.");
                MoveAfterImport(p);
                Ui.Notify("Fichier importé et chiffré sur le travail " + t.Numero + ".");
                if (OpenWork != null) OpenWork(t);
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshData();
        }

        // L'import etant verifie (SHA-256 calcule a l'import), le fichier
        // source peut etre deplace ou supprime selon le reglage.
        private void MoveAfterImport(string path)
        {
            string mode = Store.Data.Settings.InboxMoveMode;
            try
            {
                if (mode == "supprimer")
                {
                    File.Delete(path);
                    return;
                }
            }
            catch
            {
                // suppression impossible : on garde le fichier, aucun risque
            }
            try
            {
                string inbox = Store.Data.Settings.DossierInbox;
                string dir = Path.Combine(inbox, "_importes");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string target = Path.Combine(dir, Path.GetFileName(path));
                if (File.Exists(target)) File.Delete(target);
                File.Move(path, target);
            }
            catch (Exception ex)
            {
                Ui.Error(this, "Fichier importé, mais le déplacement vers _importes a échoué : " + ex.Message);
            }
        }

        public static string FileTypeOf(string path)
        {
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            if (ext == ".stl" || ext == ".ply" || ext == ".obj") return "scan";
            if (ext == ".pdf") return "pdf";
            if (ext == ".jpg" || ext == ".jpeg" || ext == ".png") return "photo";
            return "autre";
        }

        public static string HumanSize(long bytes)
        {
            if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " Mo";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " Ko";
            return bytes + " o";
        }
    }

    // ------------------------------------------------------------------
    // Petit dialogue de choix d'un travail (recherche par numero, client,
    // patient). Reutilise par la reception et les imports CAO.
    // ------------------------------------------------------------------
    public class WorkPickerDialog : TvForm
    {
        private TextBox _search;
        private DataGridView _grid;
        private List<Travail> _results = new List<Travail>();
        private Travail _picked;

        public static Travail Pick(IWin32Window owner)
        {
            using (WorkPickerDialog dlg = new WorkPickerDialog())
            {
                if (dlg.ShowDialog(owner) == DialogResult.OK) return dlg._picked;
                return null;
            }
        }

        public WorkPickerDialog()
        {
            Text = "Choisir un travail";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            ClientSize = new Size(760, 480);
            BackColor = Theme.Bg;
            KeyPreview = true;

            Panel top = new Panel();
            top.AutoSize = true;
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            top.Padding = new Padding(10, 10, 10, 6);
            _search = Ui.Input();
            _search.TextChanged += delegate { RunSearch(); };
            Ui.Form(top, Ui.Field("Rechercher (numéro, cabinet, patient) :", _search));

            _grid = new DataGridView();
            UiGrid.Setup(_grid);
            _grid.Columns.Add("n", "N°");
            _grid.Columns.Add("c", "Cabinet");
            _grid.Columns.Add("p", "Patient");
            _grid.Columns.Add("s", "Statut");
            _grid.Columns.Add("d", "Livraison promise");
            _grid.CellDoubleClick += delegate { Ok(); };

            FlowLayoutPanel bottom = new FlowLayoutPanel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 50;
            bottom.FlowDirection = FlowDirection.RightToLeft;
            bottom.Padding = new Padding(10, 8, 10, 8);
            bottom.BackColor = Theme.Bg;
            FlatButton ok = FlatButton.PrimaryBtn("Ouvrir");
            ok.Click += delegate { Ok(); };
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            bottom.Controls.Add(ok);
            bottom.Controls.Add(cancel);
            Ui.Stack(this, _grid, new Control[] { top }, new Control[] { bottom });
            AcceptButton = ok;
            CancelButton = cancel;

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            };
            RunSearch();
        }

        private void RunSearch()
        {
            _results = Store.SearchWorks(_search.Text, 200);
            _grid.Rows.Clear();
            foreach (Travail t in _results)
            {
                Patient p = Store.GetPatient(t.PatientId);
                _grid.Rows.Add(t.Numero, Store.ClientName(t.ClientId),
                    p != null ? (p.Nom.Length > 0 ? p.Nom : p.Code) : "",
                    UiGrid.StatusLabel(t.Statut), UiGrid.DateFr(t.DateLivraisonPromise));
            }
            if (_results.Count > 0 && _grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[0];
        }

        private void Ok()
        {
            if (_grid.CurrentRow == null) return;
            _picked = _results[_grid.CurrentRow.Index];
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // ------------------------------------------------------------------
    // Panneau des pieces jointes d'un travail.
    // ------------------------------------------------------------------
    public class WorkFilesPanel : UserControl
    {
        private string _travailId;
        private bool _locked;
        private DataGridView _grid;
        private FlatButton _view3dBtn;
        private FlatButton _openBtn;
        private FlatButton _cadBtn;
        private FlatButton _delBtn;
        private List<FichierRef> _files = new List<FichierRef>();

        public WorkFilesPanel(string travailId)
        {
            _travailId = travailId;
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            FlowLayoutPanel bar = Ui.Toolbar();
            bar.Padding = new Padding(8, 6, 8, 6);

            Travail t = Store.GetTravail(travailId);
            _locked = t != null && (t.Statut == "livre" || t.Statut == "facture" || t.ArchiveAnnee != 0);

            FlatButton add = FlatButton.PrimaryBtn("Ajouter un fichier…");
            add.Enabled = !_locked && Store.Can("files.write");
            add.Click += delegate { AddFiles(); };
            _view3dBtn = FlatButton.SecondaryBtn("Visionneuse 3D");
            _view3dBtn.Click += delegate { View3D(); };
            _openBtn = FlatButton.SecondaryBtn("Ouvrir (temporaire)");
            _openBtn.Click += delegate { OpenSelected(); };
            _cadBtn = FlatButton.GhostBtn("Exporter pour la CAO…");
            _cadBtn.Click += delegate { ExportCad(); };
            _delBtn = FlatButton.DangerBtn("Supprimer…");
            _delBtn.Click += delegate { DeleteSelected(); };
            bar.Controls.Add(add);
            bar.Controls.Add(_view3dBtn);
            bar.Controls.Add(_openBtn);
            bar.Controls.Add(_cadBtn);
            bar.Controls.Add(_delBtn);

            _grid = new DataGridView();
            UiGrid.Setup(_grid);
            _grid.Columns.Add("n", "Nom");
            _grid.Columns.Add("t", "Type");
            _grid.Columns.Add("v", "Version");
            _grid.Columns.Add("s", "Taille");
            _grid.Columns.Add("d", "Ajouté le");
            _grid.Columns.Add("u", "Par");
            _grid.SelectionChanged += delegate { UpdateButtons(); };
            Ui.Stack(this, _grid, new Control[] { bar }, null);

            RefreshData();
        }

        private void UpdateButtons()
        {
            bool hasSel = _files.Count > 0 && _grid.CurrentRow != null;
            if (_view3dBtn != null) _view3dBtn.Enabled = hasSel;
            if (_openBtn != null) _openBtn.Enabled = hasSel;
            if (_cadBtn != null) _cadBtn.Enabled = hasSel;
            if (_delBtn != null) _delBtn.Enabled = hasSel && !_locked && Store.Can("files.write");
        }

        private static string UserDisplayName(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return "—";
            if (Store.Data != null && Store.Data.Users != null)
            {
                foreach (User u in Store.Data.Users)
                {
                    if (u != null && u.Id == userId)
                    {
                        if (!string.IsNullOrEmpty(u.DisplayName)) return u.DisplayName;
                        if (!string.IsNullOrEmpty(u.TechnicianInitials)) return u.TechnicianInitials;
                        if (!string.IsNullOrEmpty(u.Login)) return u.Login;
                    }
                }
            }
            return "—";
        }

        public void RefreshData()
        {
            _files = Store.FilesFor(_travailId);
            _grid.Rows.Clear();
            foreach (FichierRef f in _files)
            {
                _grid.Rows.Add(f.Nom, f.Type, f.Version.ToString(), ReceptionPage.HumanSize(f.TailleOctets),
                    UiGrid.DateFr(f.Utc), UserDisplayName(f.ParUser));
                _grid.Rows[_grid.Rows.Count - 1].Tag = f;
            }
            UpdateButtons();
        }

        private FichierRef Selected()
        {
            if (_grid.CurrentRow == null) { Ui.Error(this, "Sélectionnez un fichier."); return null; }
            return (FichierRef)_grid.CurrentRow.Tag;
        }

        private void AddFiles()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Ajouter des fichiers au travail";
                dlg.Multiselect = true;
                dlg.Filter = "Tous les fichiers (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                foreach (string p in dlg.FileNames)
                {
                    try
                    {
                        Store.ImportFile(p, _travailId, ReceptionPage.FileTypeOf(p), Path.GetFileName(p));
                    }
                    catch (Exception ex)
                    {
                        Ui.Error(this, Path.GetFileName(p) + " : " + ex.Message);
                    }
                }
                Ui.Notify("Import chiffré terminé.");
            }
            RefreshData();
        }

        private void View3D()
        {
            FichierRef f = Selected();
            if (f == null) return;
            string ext = (Path.GetExtension(f.Nom) ?? "").ToLowerInvariant();
            if (ext != ".stl" && ext != ".ply" && ext != ".obj")
            {
                Ui.Notify("La visionneuse 3D n'ouvre que les fichiers STL, PLY et OBJ.");
                return;
            }
            FichierRef prev = null;
            foreach (FichierRef other in _files)
            {
                if (other.Id != f.Id && other.Nom == f.Nom && other.Version == f.Version - 1) prev = other;
            }
            ScanViewerForm v = new ScanViewerForm(f, prev);
            v.Show(this);
        }

        private void OpenSelected()
        {
            FichierRef f = Selected();
            if (f == null) return;
            try
            {
                Shell.Open(Store.MaterializeFile(f));
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }

        // Export CAO : copie en clair des fichiers choisis vers un dossier
        // designe par l'utilisateur, avec avertissement.
        private void ExportCad()
        {
            FichierRef f = Selected();
            if (f == null) return;
            if (!Ui.Confirm(this, "Exporter en clair ?", "Les fichiers seront copiés NON CHIFFRÉS dans le dossier choisi.\n" +
                "Pensez à les supprimer après usage.", true)) return;
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Dossier d'export CAO (contenu non chiffré)";
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    string tmp = Store.MaterializeFile(f);
                    string target = Path.Combine(dlg.SelectedPath, f.Nom);
                    if (File.Exists(target)) File.Delete(target);
                    File.Copy(tmp, target);
                    Ui.Notify("Fichier exporté (non chiffré) : " + target);
                    Shell.Open(dlg.SelectedPath);
                }
                catch (Exception ex)
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }

        private void DeleteSelected()
        {
            FichierRef f = Selected();
            if (f == null) return;
            if (!Ui.Confirm(this, "Supprimer la pièce ?", "Le fichier sera définitivement supprimé du dossier MDR si la durée de conservation est écoulée ; sinon la suppression est refusée.", true)) return;
            try
            {
                Store.DeleteFile(f, "suppression demandée depuis la fiche travail");
                Ui.Notify("Pièce supprimée.");
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshData();
        }
    }
}
