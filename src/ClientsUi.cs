// Établi — AGPL-3.0
// Page Clients (M2 / M4) : cabinets dentaires, praticiens prescripteurs,
// patients (identifiés par un code unique, jamais de données de sécurité
// sociale) et historique des travaux. Toute écriture passe par le Store
// (RBAC + audit) ; la page ne fait que présenter, valider et confirmer.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Etabli
{
    public class ClientsPage : UserControl
    {
        public event Action<Travail> OpenWork;

        private bool _canWrite;
        private bool _loading;
        private string _selectedId = "";

        private TextBox _search;
        private DataGridView _grid;
        private FlatButton _btnNew;
        private FlatButton _btnEdit;
        private FlatButton _btnDup;
        private FlatButton _btnOff;

        private Label _fTitle;
        private Label _fSolde;
        private Label _vContact;
        private Label _vTel;
        private Label _vEmail;
        private Label _vAdrFac;
        private Label _vAdrLiv;
        private Label _vCpVille;
        private Label _vSiret;
        private Label _vRemise;
        private Label _vJours;
        private Label _vKey;
        private Label _vNotes;

        private DataGridView _workGrid;
        private FlatButton _btnOpenWork;
        private DataGridView _prescGrid;
        private FlatButton _btnAddPresc;
        private FlatButton _btnEditPresc;
        private DataGridView _patGrid;
        private TextBox _patSearch;
        private FlatButton _btnAddPat;
        private FlatButton _btnEditPat;

        public ClientsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            BuildDetail();
            BuildMaster();
            BuildToolbar();
            RefreshData();
        }

        // Recharge tout depuis le Store (appelé par la coque et après
        // chaque mutation réussie).
        public void RefreshData()
        {
            _canWrite = Store.Can("clients.write");
            LoadClients();
        }

        // =================================================================
        // Construction de la mise en page
        // =================================================================

        private void BuildToolbar()
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 56;
            bar.BackColor = Theme.Bg;

            Label l = Ui.Muted("Rechercher un cabinet :");
            l.Location = new Point(16, 20);
            bar.Controls.Add(l);

            _search = Ui.Input();
            _search.Location = new Point(160, 14);
            _search.Width = 210;
            _search.TextChanged += delegate { LoadClients(); };
            bar.Controls.Add(_search);

            _btnNew = FlatButton.PrimaryBtn("Nouveau cabinet");
            _btnNew.Location = new Point(390, 12);
            _btnNew.Width = 135;
            _btnNew.Click += delegate { NewClient(); };
            bar.Controls.Add(_btnNew);

            _btnEdit = FlatButton.SecondaryBtn("Modifier");
            _btnEdit.Location = new Point(535, 12);
            _btnEdit.Width = 95;
            _btnEdit.Click += delegate { EditSelectedClient(); };
            bar.Controls.Add(_btnEdit);

            _btnDup = FlatButton.SecondaryBtn("Dupliquer");
            _btnDup.Location = new Point(640, 12);
            _btnDup.Width = 105;
            _btnDup.Click += delegate { DuplicateSelectedClient(); };
            bar.Controls.Add(_btnDup);

            _btnOff = FlatButton.DangerBtn("Désactiver");
            _btnOff.Location = new Point(755, 12);
            _btnOff.Width = 105;
            _btnOff.Click += delegate { DeactivateSelectedClient(); };
            bar.Controls.Add(_btnOff);

            Controls.Add(bar);
        }

        private void BuildMaster()
        {
            Panel master = new Panel();
            master.Dock = DockStyle.Left;
            master.Width = 420;
            master.BackColor = Theme.Panel;
            master.Padding = new Padding(0, 16, 0, 16);

            _grid = NewGrid();
            AddCol(_grid, "nom", "Cabinet", 46);
            AddCol(_grid, "ville", "Ville", 28);
            AddCol(_grid, "tel", "Téléphone", 26);
            _grid.SelectionChanged += delegate
            {
                if (_loading) return;
                if (_grid.SelectedRows.Count == 0) return;
                Client c = _grid.SelectedRows[0].Tag as Client;
                if (c == null) return;
                _selectedId = c.Id;
                RefreshDetail();
            };
            master.Controls.Add(_grid);

            Controls.Add(master);
        }

        private void BuildDetail()
        {
            Panel detail = new Panel();
            detail.Dock = DockStyle.Fill;
            detail.BackColor = Theme.Bg;
            detail.Padding = new Padding(16, 16, 16, 16);

            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Font = new Font("Segoe UI", 9.5f);
            tabs.TabPages.Add(BuildFicheTab());
            tabs.TabPages.Add(BuildWorksTab());
            tabs.TabPages.Add(BuildPrescTab());
            tabs.TabPages.Add(BuildPatientsTab());
            detail.Controls.Add(tabs);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 72;
            head.BackColor = Theme.Panel;
            _fTitle = Ui.Caption("", true, 13f);
            _fTitle.Location = new Point(4, 10);
            _fTitle.AutoEllipsis = true;
            _fTitle.AutoSize = false;
            _fTitle.Size = new Size(640, 26);
            head.Controls.Add(_fTitle);
            _fSolde = Ui.Caption("", true, 9.5f);
            _fSolde.Location = new Point(4, 40);
            head.Controls.Add(_fSolde);
            detail.Controls.Add(head);

            Controls.Add(detail);
        }

        private TabPage BuildFicheTab()
        {
            TabPage page = new TabPage("Fiche");
            page.BackColor = Theme.Panel;
            Panel wrap = new Panel();
            wrap.Dock = DockStyle.Fill;
            wrap.AutoScroll = true;
            page.Controls.Add(wrap);

            TableLayoutPanel g = new TableLayoutPanel();
            g.Dock = DockStyle.Top;
            g.AutoSize = true;
            g.Padding = new Padding(12, 8, 12, 12);
            g.ColumnCount = 2;
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _vContact = ValueLabel();
            _vTel = ValueLabel();
            _vEmail = ValueLabel();
            _vAdrFac = ValueLabel();
            _vAdrLiv = ValueLabel();
            _vCpVille = ValueLabel();
            _vSiret = ValueLabel();
            _vRemise = ValueLabel();
            _vJours = ValueLabel();
            _vKey = ValueLabel();
            _vNotes = ValueLabel();
            _vNotes.AutoSize = false;
            _vNotes.Height = 64;
            _vNotes.Dock = DockStyle.Fill;

            AddRow(g, "Contact", _vContact);
            AddRow(g, "Téléphone", _vTel);
            AddRow(g, "Email", _vEmail);
            AddRow(g, "Adresse de facturation", _vAdrFac);
            AddRow(g, "Adresse de livraison", _vAdrLiv);
            AddRow(g, "Code postal / ville", _vCpVille);
            AddRow(g, "SIRET", _vSiret);
            AddRow(g, "Remise de facturation", _vRemise);
            AddRow(g, "Délai de paiement", _vJours);
            AddRow(g, "Clé de confiance (échange)", _vKey);
            AddRow(g, "Notes", _vNotes);
            wrap.Controls.Add(g);
            return page;
        }

        private TabPage BuildWorksTab()
        {
            TabPage page = new TabPage("Travaux");
            page.BackColor = Theme.Panel;
            _workGrid = NewGrid();
            AddCol(_workGrid, "num", "Numéro", 18);
            AddCol(_workGrid, "pat", "Patient", 14);
            AddCol(_workGrid, "statut", "Statut", 14);
            AddCol(_workGrid, "recu", "Reçu le", 16);
            AddCol(_workGrid, "promis", "Livraison promise", 19);
            AddCol(_workGrid, "livre", "Livré le", 19);
            _workGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                Travail t = _workGrid.Rows[e.RowIndex].Tag as Travail;
                if (t != null && OpenWork != null) OpenWork(t);
            };
            page.Controls.Add(_workGrid);

            Panel strip = Strip();
            _btnOpenWork = FlatButton.SecondaryBtn("Ouvrir le travail");
            _btnOpenWork.Location = new Point(12, 8);
            _btnOpenWork.Width = 160;
            _btnOpenWork.Click += delegate
            {
                if (_workGrid.SelectedRows.Count == 0) { Ui.NotifyError("Sélectionnez un travail."); return; }
                Travail t = _workGrid.SelectedRows[0].Tag as Travail;
                if (t != null && OpenWork != null) OpenWork(t);
            };
            strip.Controls.Add(_btnOpenWork);
            page.Controls.Add(strip);
            return page;
        }

        private TabPage BuildPrescTab()
        {
            TabPage page = new TabPage("Praticiens");
            page.BackColor = Theme.Panel;
            _prescGrid = NewGrid();
            AddCol(_prescGrid, "nom", "Praticien", 62);
            AddCol(_prescGrid, "rpps", "RPPS", 38);
            page.Controls.Add(_prescGrid);

            Panel strip = Strip();
            _btnAddPresc = FlatButton.PrimaryBtn("Ajouter un praticien");
            _btnAddPresc.Location = new Point(12, 8);
            _btnAddPresc.Width = 175;
            _btnAddPresc.Click += delegate { AddPrescripteur(); };
            strip.Controls.Add(_btnAddPresc);

            _btnEditPresc = FlatButton.SecondaryBtn("Modifier");
            _btnEditPresc.Location = new Point(200, 8);
            _btnEditPresc.Width = 100;
            _btnEditPresc.Click += delegate { EditSelectedPrescripteur(); };
            strip.Controls.Add(_btnEditPresc);
            page.Controls.Add(strip);
            return page;
        }

        private TabPage BuildPatientsTab()
        {
            TabPage page = new TabPage("Patients");
            page.BackColor = Theme.Panel;
            _patGrid = NewGrid();
            AddCol(_patGrid, "code", "Code", 15);
            AddCol(_patGrid, "ini", "Initiales", 13);
            AddCol(_patGrid, "nom", "Nom", 26);
            AddCol(_patGrid, "prenom", "Prénom", 26);
            AddCol(_patGrid, "an", "Né(e) en", 20);
            page.Controls.Add(_patGrid);

            Panel strip = Strip();
            Label l = Ui.Muted("Rechercher :");
            l.Location = new Point(12, 14);
            strip.Controls.Add(l);

            _patSearch = Ui.Input();
            _patSearch.Location = new Point(100, 8);
            _patSearch.Width = 170;
            _patSearch.TextChanged += delegate { Client c = Store.GetClient(_selectedId); if (c != null) LoadPatients(c); };
            strip.Controls.Add(_patSearch);

            _btnAddPat = FlatButton.PrimaryBtn("Nouveau patient");
            _btnAddPat.Location = new Point(290, 8);
            _btnAddPat.Width = 145;
            _btnAddPat.Click += delegate { AddPatient(); };
            strip.Controls.Add(_btnAddPat);

            _btnEditPat = FlatButton.SecondaryBtn("Modifier");
            _btnEditPat.Location = new Point(448, 8);
            _btnEditPat.Width = 100;
            _btnEditPat.Click += delegate { EditSelectedPatient(); };
            strip.Controls.Add(_btnEditPat);
            page.Controls.Add(strip);
            return page;
        }

        // =================================================================
        // Chargement des données
        // =================================================================

        private void LoadClients()
        {
            List<Client> list = Store.SearchClients(_search.Text.Trim());
            _loading = true;
            _grid.Rows.Clear();
            foreach (Client c in list)
            {
                int i = _grid.Rows.Add(c.Nom, c.Ville, c.Telephone);
                _grid.Rows[i].Tag = c;
            }
            int idx = -1;
            for (int i = 0; i < _grid.Rows.Count; i++)
            {
                Client r = _grid.Rows[i].Tag as Client;
                if (r != null && r.Id == _selectedId) { idx = i; break; }
            }
            if (idx < 0 && _grid.Rows.Count > 0)
            {
                idx = 0;
                Client first = _grid.Rows[0].Tag as Client;
                if (first != null) _selectedId = first.Id;
            }
            if (_grid.Rows.Count == 0) _selectedId = "";
            if (idx >= 0) _grid.CurrentCell = _grid.Rows[idx].Cells[0];
            _loading = false;
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            Client c = Store.GetClient(_selectedId);
            bool has = c != null;
            _btnNew.Enabled = _canWrite;
            _btnEdit.Enabled = has && _canWrite;
            _btnDup.Enabled = has && _canWrite;
            _btnOff.Enabled = has && _canWrite;
            _btnAddPresc.Enabled = has && _canWrite;
            _btnEditPresc.Enabled = has && _canWrite;
            _btnAddPat.Enabled = has && _canWrite;
            _btnEditPat.Enabled = has && _canWrite;
            _btnOpenWork.Enabled = has;
            if (!has)
            {
                _fTitle.Text = "Aucun cabinet sélectionné";
                _fSolde.Text = "";
                _vContact.Text = "";
                _vTel.Text = "";
                _vEmail.Text = "";
                _vAdrFac.Text = "";
                _vAdrLiv.Text = "";
                _vCpVille.Text = "";
                _vSiret.Text = "";
                _vRemise.Text = "";
                _vJours.Text = "";
                _vKey.Text = "";
                _vNotes.Text = "";
                _workGrid.Rows.Clear();
                _prescGrid.Rows.Clear();
                _patGrid.Rows.Clear();
                return;
            }
            _fTitle.Text = c.Nom;
            string cpv = (c.CodePostal + " " + c.Ville).Trim();
            _vContact.Text = Nz(c.Contact);
            _vTel.Text = Nz(c.Telephone);
            _vEmail.Text = Nz(c.Email);
            _vAdrFac.Text = Nz(c.AdresseFacturation);
            _vAdrLiv.Text = Nz(c.AdresseLivraison);
            _vCpVille.Text = cpv.Length == 0 ? "—" : cpv;
            _vSiret.Text = Nz(c.Siret);
            _vRemise.Text = c.RemiseBp > 0 ? PctText(c.RemiseBp) + " %" : "Aucune";
            _vJours.Text = c.JoursPaiement + " jours";
            _vKey.Text = c.KeyFingerprint.Length == 0 ? "Aucune clé enregistrée" : Store.FormatFingerprint(c.KeyFingerprint);
            _vNotes.Text = c.Notes;
            long bal = Store.ClientBalance(c.Id);
            _fSolde.Text = "Solde dû : " + Eur(bal);
            _fSolde.ForeColor = bal > 0 ? Theme.Warn : Theme.Ok;
            LoadWorks(c);
            LoadPrescripteurs(c);
            LoadPatients(c);
        }

        private void LoadWorks(Client c)
        {
            _workGrid.Rows.Clear();
            List<Travail> works = Store.WorksFor(c.Id);
            foreach (Travail t in works)
            {
                Patient p = Store.GetPatient(t.PatientId);
                int i = _workGrid.Rows.Add(t.Numero, p != null ? p.Code : "", StatutLabel(t.Statut),
                    D(t.DateReception), D(t.DateLivraisonPromise), D(t.DateLivraisonReelle));
                _workGrid.Rows[i].Tag = t;
            }
        }

        private void LoadPrescripteurs(Client c)
        {
            _prescGrid.Rows.Clear();
            List<Prescripteur> list = Store.PrescripteursFor(c.Id);
            foreach (Prescripteur p in list)
            {
                int i = _prescGrid.Rows.Add(p.Nom, p.Rpps);
                _prescGrid.Rows[i].Tag = p;
            }
        }

        private void LoadPatients(Client c)
        {
            _patGrid.Rows.Clear();
            List<Patient> list;
            string term = _patSearch.Text.Trim();
            if (term.Length == 0)
            {
                list = new List<Patient>();
                foreach (Patient p in Store.Data.Patients)
                {
                    if (p.ClientId == c.Id) list.Add(p);
                }
                list.Sort(delegate(Patient a, Patient b) { return string.CompareOrdinal(a.Code, b.Code); });
            }
            else
            {
                list = new List<Patient>();
                foreach (Patient p in Store.SearchPatients(term))
                {
                    if (p.ClientId == c.Id) list.Add(p);
                }
            }
            foreach (Patient p in list)
            {
                _patGrid.Rows.Add(p.Code, p.Initiales, p.Nom, p.Prenom,
                    p.AnneeNaissance > 0 ? p.AnneeNaissance.ToString() : "");
            }
        }

        // =================================================================
        // Actions clients
        // =================================================================

        private void NewClient()
        {
            Client c = new Client();
            ClientEditForm f = new ClientEditForm(c, "Nouveau cabinet");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveClient(c);
                Ui.Notify("Cabinet enregistré.");
                _selectedId = c.Id;
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void EditSelectedClient()
        {
            Client c = Store.GetClient(_selectedId);
            if (c == null) return;
            ClientEditForm f = new ClientEditForm(c, "Modifier le cabinet");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveClient(c);
                Ui.Notify("Cabinet enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void DuplicateSelectedClient()
        {
            Client src = Store.GetClient(_selectedId);
            if (src == null) return;
            Client c = new Client();
            c.Nom = src.Nom + " (copie)";
            c.AdresseFacturation = src.AdresseFacturation;
            c.AdresseLivraison = src.AdresseLivraison;
            c.CodePostal = src.CodePostal;
            c.Ville = src.Ville;
            c.Contact = src.Contact;
            c.Email = src.Email;
            c.Telephone = src.Telephone;
            c.Siret = src.Siret;
            c.TourId = src.TourId;
            c.JoursLivraison = src.JoursLivraison;
            c.RemiseBp = src.RemiseBp;
            c.JoursPaiement = src.JoursPaiement;
            c.RegimeTva = src.RegimeTva;
            c.Notes = src.Notes;
            // la clé de confiance n'est jamais copiée : le nouveau cabinet
            // doit être rattaché à sa propre clé d'échange.
            ClientEditForm f = new ClientEditForm(c, "Dupliquer le cabinet");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveClient(c);
                Ui.Notify("Cabinet dupliqué.");
                _selectedId = c.Id;
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void DeactivateSelectedClient()
        {
            Client c = Store.GetClient(_selectedId);
            if (c == null) return;
            string msg = "Le cabinet \"" + c.Nom + "\" sera désactivé (ou supprimé s'il n'a aucun " +
                "historique). Les données existantes sont conservées et restent consultables.";
            if (!Ui.ConfirmTyped(this, "Désactiver le cabinet", msg, c.Nom)) return;
            string motif = AskText(this, "Motif de désactivation", "Motif (consigné dans le journal d'audit) :");
            if (motif == null) return;
            try
            {
                Store.DeactivateClient(c, motif);
                Ui.Notify("Cabinet désactivé.");
                _selectedId = "";
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Actions praticiens
        // =================================================================

        private void AddPrescripteur()
        {
            Client c = Store.GetClient(_selectedId);
            if (c == null) return;
            Prescripteur p = new Prescripteur();
            p.ClientId = c.Id;
            PrescripteurEditForm f = new PrescripteurEditForm(p, "Nouveau praticien");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SavePrescripteur(p);
                Ui.Notify("Praticien enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void EditSelectedPrescripteur()
        {
            if (_prescGrid.SelectedRows.Count == 0) { Ui.NotifyError("Sélectionnez un praticien."); return; }
            Prescripteur p = _prescGrid.SelectedRows[0].Tag as Prescripteur;
            if (p == null) return;
            PrescripteurEditForm f = new PrescripteurEditForm(p, "Modifier le praticien");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SavePrescripteur(p);
                Ui.Notify("Praticien enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Actions patients
        // =================================================================

        private void AddPatient()
        {
            Client c = Store.GetClient(_selectedId);
            if (c == null) return;
            Patient p = new Patient();
            p.ClientId = c.Id;
            p.Code = Store.NextPatientCode();
            PatientEditForm f = new PatientEditForm(p, "Nouveau patient");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Patient m = Store.MatchPatient(c.Id, p.Code, p.Nom);
                if (m != null && m.Id != p.Id)
                {
                    Ui.NotifyError("Un patient correspondant existe déjà : " + m.Code + ".");
                    return;
                }
                Store.SavePatient(p);
                Ui.Notify("Patient " + p.Code + " enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void EditSelectedPatient()
        {
            if (_patGrid.SelectedRows.Count == 0) { Ui.NotifyError("Sélectionnez un patient."); return; }
            int idx = _patGrid.SelectedRows[0].Index;
            if (idx < 0 || idx >= _patGrid.Rows.Count) return;
            string code = _patGrid.Rows[idx].Cells[0].Value as string;
            Patient p = null;
            foreach (Patient x in Store.Data.Patients)
            {
                if (x.Code == code) { p = x; break; }
            }
            if (p == null) { Ui.NotifyError("Patient introuvable."); return; }
            PatientEditForm f = new PatientEditForm(p, "Modifier le patient");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Patient m = Store.MatchPatient(p.ClientId, p.Code, p.Nom);
                if (m != null && m.Id != p.Id)
                {
                    Ui.NotifyError("Un patient correspondant existe déjà : " + m.Code + ".");
                    return;
                }
                Store.SavePatient(p);
                Ui.Notify("Patient enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Dialogues de saisie (classes privées imbriquées)
        // =================================================================

        private class ClientEditForm : TvForm
        {
            private Client _c;
            private TextBox _nom;
            private TextBox _contact;
            private TextBox _tel;
            private TextBox _email;
            private TextBox _adrFac;
            private TextBox _cp;
            private TextBox _ville;
            private TextBox _adrLiv;
            private TextBox _siret;
            private TextBox _remise;
            private TextBox _jours;
            private TextBox _notes;

            public ClientEditForm(Client c, string title)
            {
                _c = c;
                Text = title;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(600, 566);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                _nom = Ui.Input(); _nom.Text = c.Nom;
                AddRow(g, "Nom du cabinet", _nom);
                _contact = Ui.Input(); _contact.Text = c.Contact;
                AddRow(g, "Contact", _contact);
                _tel = Ui.Input(); _tel.Text = c.Telephone;
                AddRow(g, "Téléphone", _tel);
                _email = Ui.Input(); _email.Text = c.Email;
                AddRow(g, "Email", _email);
                _adrFac = Ui.Input(); _adrFac.Text = c.AdresseFacturation;
                AddRow(g, "Adresse de facturation", _adrFac);
                _cp = Ui.Input(); _cp.Text = c.CodePostal;
                AddRow(g, "Code postal", _cp);
                _ville = Ui.Input(); _ville.Text = c.Ville;
                AddRow(g, "Ville", _ville);
                _adrLiv = Ui.Input(); _adrLiv.Text = c.AdresseLivraison;
                AddRow(g, "Adresse de livraison", _adrLiv);
                _siret = Ui.Input(); _siret.Text = c.Siret;
                AddRow(g, "SIRET", _siret);
                _remise = Ui.Input(); _remise.Text = PctText(c.RemiseBp);
                AddRow(g, "Remise de facturation (%, vide = 0)", _remise);
                _jours = Ui.Input(); _jours.Text = c.JoursPaiement.ToString();
                AddRow(g, "Délai de paiement (jours)", _jours);
                _notes = Ui.Input(); _notes.Multiline = true; _notes.Height = 70; _notes.Text = c.Notes;
                AddRow(g, "Notes", _notes);
                Controls.Add(g);

                FlowLayoutRow row = new FlowLayoutRow(this);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
                ok.Click += delegate { if (Apply()) { DialogResult = DialogResult.OK; Close(); } };
                row.Add(ok);
                row.Add(cancel);
                AcceptButton = ok;
                CancelButton = cancel;
            }

            private bool Apply()
            {
                string nom = _nom.Text.Trim();
                if (nom.Length < 2) { Ui.NotifyError("Nom du cabinet requis (2 caractères minimum)."); return false; }
                int jours;
                if (!int.TryParse(_jours.Text.Trim(), out jours) || jours < 0)
                {
                    Ui.NotifyError("Délai de paiement invalide.");
                    return false;
                }
                int remise = 0;
                try { remise = (int)Store.ParseDecimalCents(_remise.Text.Trim()); }
                catch (Exception ex) { Ui.NotifyError(ex.Message); return false; }
                if (remise < 0 || remise > 10000) { Ui.NotifyError("Remise invalide (0 à 100 %)."); return false; }
                _c.Nom = nom;
                _c.Contact = _contact.Text.Trim();
                _c.Telephone = _tel.Text.Trim();
                _c.Email = _email.Text.Trim();
                _c.AdresseFacturation = _adrFac.Text.Trim();
                _c.CodePostal = _cp.Text.Trim();
                _c.Ville = _ville.Text.Trim();
                _c.AdresseLivraison = _adrLiv.Text.Trim();
                _c.Siret = _siret.Text.Trim();
                _c.RemiseBp = remise;
                _c.JoursPaiement = jours;
                _c.Notes = _notes.Text.Trim();
                return true;
            }
        }

        private class PrescripteurEditForm : TvForm
        {
            private Prescripteur _p;
            private TextBox _nom;
            private TextBox _rpps;

            public PrescripteurEditForm(Prescripteur p, string title)
            {
                _p = p;
                Text = title;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(460, 208);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                _nom = Ui.Input(); _nom.Text = p.Nom;
                AddRow(g, "Nom du praticien", _nom);
                _rpps = Ui.Input(); _rpps.Text = p.Rpps;
                AddRow(g, "RPPS", _rpps);
                Controls.Add(g);

                FlowLayoutRow row = new FlowLayoutRow(this);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
                ok.Click += delegate { if (Apply()) { DialogResult = DialogResult.OK; Close(); } };
                row.Add(ok);
                row.Add(cancel);
                AcceptButton = ok;
                CancelButton = cancel;
            }

            private bool Apply()
            {
                string nom = _nom.Text.Trim();
                if (nom.Length < 2) { Ui.NotifyError("Nom du praticien requis."); return false; }
                _p.Nom = nom;
                _p.Rpps = _rpps.Text.Trim();
                return true;
            }
        }

        private class PatientEditForm : TvForm
        {
            private Patient _p;
            private TextBox _code;
            private TextBox _ini;
            private TextBox _nom;
            private TextBox _prenom;
            private TextBox _annee;

            public PatientEditForm(Patient p, string title)
            {
                _p = p;
                Text = title;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(460, 342);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                Label note = Ui.Muted("Le patient est identifié par son code unique ; nom et prénom sont facultatifs selon votre réglage de confidentialité.");
                note.Dock = DockStyle.Fill;
                note.Height = 40;
                AddRow(g, "", note);
                g.SetColumnSpan(note, 2);

                _code = Ui.Input(); _code.Text = p.Code;
                AddRow(g, "Code patient", _code);
                _ini = Ui.Input(); _ini.Text = p.Initiales;
                AddRow(g, "Initiales", _ini);
                _nom = Ui.Input(); _nom.Text = p.Nom;
                AddRow(g, "Nom", _nom);
                _prenom = Ui.Input(); _prenom.Text = p.Prenom;
                AddRow(g, "Prénom", _prenom);
                _annee = Ui.Input(); _annee.Text = p.AnneeNaissance > 0 ? p.AnneeNaissance.ToString() : "";
                AddRow(g, "Année de naissance (facultative)", _annee);
                Controls.Add(g);

                FlowLayoutRow row = new FlowLayoutRow(this);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
                ok.Click += delegate { if (Apply()) { DialogResult = DialogResult.OK; Close(); } };
                row.Add(ok);
                row.Add(cancel);
                AcceptButton = ok;
                CancelButton = cancel;
            }

            private bool Apply()
            {
                int annee;
                string a = _annee.Text.Trim();
                if (a.Length == 0) annee = 0;
                else if (!int.TryParse(a, out annee) || annee < 1900 || annee > 2100)
                {
                    Ui.NotifyError("Année de naissance invalide.");
                    return false;
                }
                _p.Code = _code.Text.Trim();
                _p.Initiales = _ini.Text.Trim();
                _p.Nom = _nom.Text.Trim();
                _p.Prenom = _prenom.Text.Trim();
                _p.AnneeNaissance = annee;
                return true;
            }
        }

        // Saisie d'un texte libre obligatoire (motif de désactivation).
        private static string AskText(IWin32Window owner, string title, string label)
        {
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ClientSize = new Size(440, 172);
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Panel;

            TextBox input = Ui.Input();
            input.Dock = DockStyle.Top;
            f.Controls.Add(input);
            Label l = Ui.Muted(label);
            l.Dock = DockStyle.Top;
            l.Padding = new Padding(4, 10, 4, 4);
            f.Controls.Add(l);

            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider");
            ok.Click += delegate
            {
                if (input.Text.Trim().Length == 0) { Ui.NotifyError("Saisie requise."); return; }
                f.DialogResult = DialogResult.OK;
                f.Close();
            };
            row.Add(ok);
            row.Add(cancel);
            if (f.ShowDialog(owner) == DialogResult.OK) return input.Text.Trim();
            return null;
        }

        // =================================================================
        // Aides de mise en page et de format
        // =================================================================

        private static DataGridView NewGrid()
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill;
            g.BackgroundColor = Theme.Panel;
            g.BorderStyle = BorderStyle.None;
            g.Font = new Font("Segoe UI", 9F);
            g.ForeColor = Theme.Text;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Bg;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Bg;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 30;
            g.RowTemplate.Height = 30;
            g.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Theme.Border;
            return g;
        }

        private static void AddCol(DataGridView g, string name, string header, float weight)
        {
            g.Columns.Add(name, header);
            g.Columns[name].FillWeight = weight;
        }

        private static Panel Strip()
        {
            Panel p = new Panel();
            p.Dock = DockStyle.Top;
            p.Height = 48;
            p.BackColor = Theme.Panel;
            return p;
        }

        private static Label ValueLabel()
        {
            Label l = new Label();
            l.AutoSize = true;
            l.Font = new Font("Segoe UI", 9.5F);
            l.ForeColor = Theme.Text;
            l.Margin = new Padding(4, 8, 4, 2);
            return l;
        }

        private static void AddRow(TableLayoutPanel t, string label, Control value)
        {
            int r = t.RowCount;
            Label l = Ui.Muted(label);
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Margin = new Padding(4, 8, 4, 2);
            l.Anchor = AnchorStyles.Left;
            value.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            value.Margin = new Padding(4, 7, 4, 2);
            t.Controls.Add(l, 0, r);
            t.Controls.Add(value, 1, r);
            t.RowCount = r + 1;
        }

        private static string Nz(string s)
        {
            s = (s ?? "").Trim();
            return s.Length == 0 ? "—" : s;
        }

        // 12345 centimes -> "123,45 €"
        private static string Eur(long cents)
        {
            long abs = cents < 0 ? -cents : cents;
            string s = (abs / 100).ToString() + "," + (abs % 100).ToString("00") + " €";
            return cents < 0 ? "-" + s : s;
        }

        // 250 bp -> "2,5" ; 0 -> ""
        private static string PctText(int bp)
        {
            if (bp <= 0) return "";
            int ent = bp / 100;
            int dec = bp % 100;
            string s = ent.ToString();
            if (dec > 0) s = s + "," + dec.ToString("00").TrimEnd('0');
            return s;
        }

        // "2026-04-12" -> "12/04/2026" (les autres formats passent tels quels)
        private static string D(string iso)
        {
            if (iso == null || iso.Length < 10) return "";
            return iso.Substring(8, 2) + "/" + iso.Substring(5, 2) + "/" + iso.Substring(0, 4);
        }

        private static string StatutLabel(string s)
        {
            switch (s)
            {
                case "recu": return "Reçu";
                case "planifie": return "Planifié";
                case "en_cours": return "En cours";
                case "controle": return "Contrôle";
                case "pret": return "Prêt";
                case "livre": return "Livré";
                case "facture": return "Facturé";
                case "annule": return "Annulé";
                default: return s;
            }
        }
    }
}
