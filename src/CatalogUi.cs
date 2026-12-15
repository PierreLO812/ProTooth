// Établi — AGPL-3.0
// Page Catalogue (M4) : produits, tarifs par client, paliers de remise,
// kits (matériaux + modèles d'étapes) et modèles d'étapes. Les prix sont
// des listes locales saisies par le laboratoire (aucun prix "officiel").
// Toute écriture passe par le Store (RBAC + audit) ; l'import CSV de
// reprise relève de l'assistant d'import (M17), pas de cette page.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Etabli
{
    public class CatalogPage : UserControl
    {
        private bool _canWrite;
        private bool _loading;
        private string _selectedProduitId = "";

        private TextBox _search;
        private TabControl _tabs;

        private DataGridView _prodGrid;
        private FlatButton _btnNewProd;
        private FlatButton _btnEditProd;
        private FlatButton _btnOffProd;

        private ComboBox _tarifClient;
        private DataGridView _tarifGrid;
        private FlatButton _btnTarif;

        private DataGridView _palierGrid;
        private FlatButton _btnNewPalier;
        private FlatButton _btnEditPalier;

        private DataGridView _kitGrid;
        private FlatButton _btnNewKit;
        private FlatButton _btnEditKit;

        private DataGridView _etapeGrid;
        private FlatButton _btnNewEtape;
        private FlatButton _btnEditEtape;

        private static readonly string[] Familles = new string[]
            { "fixe", "amovible", "implant", "ortho", "gouttiere", "reparation", "autre" };
        private static readonly int[] TvaBps = new int[] { 2000, 1000, 550, 0 };
        private static readonly string[] Regimes = new string[]
            { "exonere_261_4_1", "normal", "franchise_293b", "autre" };

        public CatalogPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            BuildTabs();
            BuildToolbar();
            RefreshData();
        }

        // Recharge tout depuis le Store (appelé par la coque et après
        // chaque mutation réussie).
        public void RefreshData()
        {
            _canWrite = Store.Can("settings.write");
            LoadProducts();
            LoadTarifCombo();
            LoadPaliers();
            LoadKits();
            LoadEtapes();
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

            Label l = Ui.Muted("Rechercher (code ou alias) :");
            l.Location = new Point(16, 20);
            bar.Controls.Add(l);

            _search = Ui.Input();
            _search.Location = new Point(200, 14);
            _search.Width = 180;
            _search.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { FindProduct(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            bar.Controls.Add(_search);

            FlatButton find = FlatButton.SecondaryBtn("Trouver");
            find.Location = new Point(395, 12);
            find.Width = 90;
            find.Click += delegate { FindProduct(); };
            bar.Controls.Add(find);

            FlatButton csv = FlatButton.SecondaryBtn("Export CSV");
            csv.Location = new Point(500, 12);
            csv.Width = 120;
            csv.Click += delegate { ExportCsv(); };
            bar.Controls.Add(csv);

            FlatButton sample = FlatButton.GhostBtn("Catalogue d'exemple");
            sample.Location = new Point(635, 12);
            sample.Width = 165;
            sample.Click += delegate { InstallSample(); };
            bar.Controls.Add(sample);

            Controls.Add(bar);
        }

        private void BuildTabs()
        {
            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Font = new Font("Segoe UI", 9.5f);
            _tabs.TabPages.Add(BuildProductsTab());
            _tabs.TabPages.Add(BuildTarifsTab());
            _tabs.TabPages.Add(BuildPaliersTab());
            _tabs.TabPages.Add(BuildKitsTab());
            _tabs.TabPages.Add(BuildEtapesTab());
            Controls.Add(_tabs);
        }

        private TabPage BuildProductsTab()
        {
            TabPage page = new TabPage("Produits");
            page.BackColor = Theme.Panel;
            _prodGrid = NewGrid();
            AddCol(_prodGrid, "code", "Code", 12);
            AddCol(_prodGrid, "lib", "Libellé", 28);
            AddCol(_prodGrid, "fam", "Famille", 12);
            AddCol(_prodGrid, "prix", "Prix HT", 11);
            AddCol(_prodGrid, "tva", "TVA", 8);
            AddCol(_prodGrid, "reg", "Régime TVA", 14);
            AddCol(_prodGrid, "unite", "Unité", 8);
            AddCol(_prodGrid, "delai", "Délai (h)", 7);
            _prodGrid.SelectionChanged += delegate
            {
                if (_loading) return;
                if (_prodGrid.SelectedRows.Count == 0) return;
                Produit p = _prodGrid.SelectedRows[0].Tag as Produit;
                if (p != null) _selectedProduitId = p.Id;
            };
            _prodGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                Produit p = _prodGrid.Rows[e.RowIndex].Tag as Produit;
                if (p != null) EditProduit(p);
            };
            page.Controls.Add(_prodGrid);

            Panel strip = Strip();
            _btnNewProd = FlatButton.PrimaryBtn("Nouveau produit");
            _btnNewProd.Location = new Point(12, 8);
            _btnNewProd.Width = 140;
            _btnNewProd.Click += delegate { NewProduit(); };
            strip.Controls.Add(_btnNewProd);

            _btnEditProd = FlatButton.SecondaryBtn("Modifier");
            _btnEditProd.Location = new Point(165, 8);
            _btnEditProd.Width = 95;
            _btnEditProd.Click += delegate
            {
                Produit p = Store.GetProduit(_selectedProduitId);
                if (p == null) { Ui.NotifyError("Sélectionnez un produit."); return; }
                EditProduit(p);
            };
            strip.Controls.Add(_btnEditProd);

            _btnOffProd = FlatButton.DangerBtn("Désactiver");
            _btnOffProd.Location = new Point(273, 8);
            _btnOffProd.Width = 105;
            _btnOffProd.Click += delegate { DeactivateProduit(); };
            strip.Controls.Add(_btnOffProd);
            page.Controls.Add(strip);
            return page;
        }

        private TabPage BuildTarifsTab()
        {
            TabPage page = new TabPage("Tarifs clients");
            page.BackColor = Theme.Panel;
            _tarifGrid = NewGrid();
            AddCol(_tarifGrid, "code", "Code", 14);
            AddCol(_tarifGrid, "lib", "Libellé", 34);
            AddCol(_tarifGrid, "cat", "Prix catalogue", 18);
            AddCol(_tarifGrid, "cli", "Prix client", 18);
            AddCol(_tarifGrid, "info", "", 16);
            _tarifGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                Produit p = _tarifGrid.Rows[e.RowIndex].Tag as Produit;
                if (p != null) EditTarif(p);
            };
            page.Controls.Add(_tarifGrid);

            Panel strip = Strip();
            Label l = Ui.Muted("Cabinet :");
            l.Location = new Point(12, 14);
            strip.Controls.Add(l);

            _tarifClient = Ui.Combo();
            _tarifClient.Location = new Point(85, 10);
            _tarifClient.Width = 280;
            _tarifClient.SelectedIndexChanged += delegate { LoadTarifs(); };
            strip.Controls.Add(_tarifClient);

            _btnTarif = FlatButton.PrimaryBtn("Définir / modifier un tarif");
            _btnTarif.Location = new Point(380, 8);
            _btnTarif.Width = 210;
            _btnTarif.Click += delegate
            {
                Produit p = SelectedTarifProduct();
                if (p == null) { Ui.NotifyError("Sélectionnez un produit dans la liste."); return; }
                EditTarif(p);
            };
            strip.Controls.Add(_btnTarif);
            page.Controls.Add(strip);
            return page;
        }

        private TabPage BuildPaliersTab()
        {
            TabPage page = new TabPage("Paliers de remise");
            page.BackColor = Theme.Panel;
            _palierGrid = NewGrid();
            AddCol(_palierGrid, "cli", "Client", 46);
            AddCol(_palierGrid, "seuil", "Seuil (CA HT)", 26);
            AddCol(_palierGrid, "rem", "Remise", 28);
            _palierGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                PalierRemise p = _palierGrid.Rows[e.RowIndex].Tag as PalierRemise;
                if (p != null) EditPalier(p);
            };
            page.Controls.Add(_palierGrid);

            Panel strip = Strip();
            _btnNewPalier = FlatButton.PrimaryBtn("Nouveau palier");
            _btnNewPalier.Location = new Point(12, 8);
            _btnNewPalier.Width = 130;
            _btnNewPalier.Click += delegate
            {
                PalierRemise p = new PalierRemise();
                EditPalier(p);
            };
            strip.Controls.Add(_btnNewPalier);

            _btnEditPalier = FlatButton.SecondaryBtn("Modifier");
            _btnEditPalier.Location = new Point(155, 8);
            _btnEditPalier.Width = 95;
            _btnEditPalier.Click += delegate
            {
                if (_palierGrid.SelectedRows.Count == 0) { Ui.NotifyError("Sélectionnez un palier."); return; }
                PalierRemise p = _palierGrid.SelectedRows[0].Tag as PalierRemise;
                if (p != null) EditPalier(p);
            };
            strip.Controls.Add(_btnEditPalier);
            page.Controls.Add(strip);
            return page;
        }

        private TabPage BuildKitsTab()
        {
            TabPage page = new TabPage("Kits");
            page.BackColor = Theme.Panel;
            _kitGrid = NewGrid();
            AddCol(_kitGrid, "lib", "Kit", 40);
            AddCol(_kitGrid, "mat", "Matériaux", 15);
            AddCol(_kitGrid, "et", "Étapes", 14);
            AddCol(_kitGrid, "prod", "Produits liés", 31);
            _kitGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                Kit k = _kitGrid.Rows[e.RowIndex].Tag as Kit;
                if (k != null) EditKit(k);
            };
            page.Controls.Add(_kitGrid);

            Panel strip = Strip();
            _btnNewKit = FlatButton.PrimaryBtn("Nouveau kit");
            _btnNewKit.Location = new Point(12, 8);
            _btnNewKit.Width = 110;
            _btnNewKit.Click += delegate { EditKit(new Kit()); };
            strip.Controls.Add(_btnNewKit);

            _btnEditKit = FlatButton.SecondaryBtn("Modifier");
            _btnEditKit.Location = new Point(135, 8);
            _btnEditKit.Width = 95;
            _btnEditKit.Click += delegate
            {
                if (_kitGrid.SelectedRows.Count == 0) { Ui.NotifyError("Sélectionnez un kit."); return; }
                Kit k = _kitGrid.SelectedRows[0].Tag as Kit;
                if (k != null) EditKit(k);
            };
            strip.Controls.Add(_btnEditKit);
            page.Controls.Add(strip);
            return page;
        }

        private TabPage BuildEtapesTab()
        {
            TabPage page = new TabPage("Modèles d'étapes");
            page.BackColor = Theme.Panel;
            _etapeGrid = NewGrid();
            AddCol(_etapeGrid, "prod", "Produit", 22);
            AddCol(_etapeGrid, "ord", "Ordre", 8);
            AddCol(_etapeGrid, "lib", "Libellé", 28);
            AddCol(_etapeGrid, "poste", "Poste", 15);
            AddCol(_etapeGrid, "dur", "Durée (min)", 13);
            AddCol(_etapeGrid, "st", "Sous-traitable", 14);
            _etapeGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                ModeleEtape m = _etapeGrid.Rows[e.RowIndex].Tag as ModeleEtape;
                if (m != null) EditEtape(m);
            };
            page.Controls.Add(_etapeGrid);

            Panel strip = Strip();
            _btnNewEtape = FlatButton.PrimaryBtn("Nouveau modèle");
            _btnNewEtape.Location = new Point(12, 8);
            _btnNewEtape.Width = 130;
            _btnNewEtape.Click += delegate { EditEtape(new ModeleEtape()); };
            strip.Controls.Add(_btnNewEtape);

            _btnEditEtape = FlatButton.SecondaryBtn("Modifier");
            _btnEditEtape.Location = new Point(155, 8);
            _btnEditEtape.Width = 95;
            _btnEditEtape.Click += delegate
            {
                if (_etapeGrid.SelectedRows.Count == 0) { Ui.NotifyError("Sélectionnez un modèle d'étape."); return; }
                ModeleEtape m = _etapeGrid.SelectedRows[0].Tag as ModeleEtape;
                if (m != null) EditEtape(m);
            };
            strip.Controls.Add(_btnEditEtape);
            page.Controls.Add(strip);
            return page;
        }

        // =================================================================
        // Chargement des données
        // =================================================================

        private void LoadProducts()
        {
            List<Produit> list = Store.ActiveProduits();
            _loading = true;
            _prodGrid.Rows.Clear();
            foreach (Produit p in list)
            {
                int i = _prodGrid.Rows.Add(p.Code, p.Libelle, FamilleLabel(p.Famille), Eur(p.PrixHtCents),
                    TvaText(p.TvaBp), RegimeLabel(p.RegimeTva), p.UnitePar == "dent" ? "Par dent" : "Par ensemble",
                    p.DureeStdHeures.ToString());
                _prodGrid.Rows[i].Tag = p;
            }
            int idx = -1;
            for (int i = 0; i < _prodGrid.Rows.Count; i++)
            {
                Produit r = _prodGrid.Rows[i].Tag as Produit;
                if (r != null && r.Id == _selectedProduitId) { idx = i; break; }
            }
            if (idx < 0 && _prodGrid.Rows.Count > 0)
            {
                idx = 0;
                Produit first = _prodGrid.Rows[0].Tag as Produit;
                if (first != null) _selectedProduitId = first.Id;
            }
            if (_prodGrid.Rows.Count == 0) _selectedProduitId = "";
            if (idx >= 0) _prodGrid.CurrentCell = _prodGrid.Rows[idx].Cells[0];
            _loading = false;
            _btnNewProd.Enabled = _canWrite;
            _btnEditProd.Enabled = _canWrite && _selectedProduitId.Length > 0;
            _btnOffProd.Enabled = _canWrite && _selectedProduitId.Length > 0;
        }

        private void LoadTarifCombo()
        {
            _loading = true;
            object sel = SelectedObj(_tarifClient);
            _tarifClient.Items.Clear();
            foreach (Client c in Store.SearchClients(""))
            {
                _tarifClient.Items.Add(new ComboItem(c.Nom, c));
            }
            if (_tarifClient.Items.Count > 0)
            {
                _tarifClient.SelectedIndex = 0;
                if (sel != null)
                {
                    for (int i = 0; i < _tarifClient.Items.Count; i++)
                    {
                        ComboItem it = _tarifClient.Items[i] as ComboItem;
                        if (it != null && object.Equals(it.Obj, sel)) { _tarifClient.SelectedIndex = i; break; }
                    }
                }
            }
            _loading = false;
            LoadTarifs();
        }

        private void LoadTarifs()
        {
            Client c = SelectedObj(_tarifClient) as Client;
            _tarifGrid.Rows.Clear();
            _btnTarif.Enabled = _canWrite && c != null;
            if (c == null) return;
            foreach (Produit p in Store.ActiveProduits())
            {
                long cli = -1;
                foreach (TarifClient t in Store.Data.TarifsClient)
                {
                    if (t.ClientId == c.Id && t.ProduitId == p.Id) { cli = t.PrixHtCents; break; }
                }
                int i = _tarifGrid.Rows.Add(p.Code, p.Libelle, Eur(p.PrixHtCents),
                    cli >= 0 ? Eur(cli) : "", cli >= 0 ? "Tarif spécial" : "");
                _tarifGrid.Rows[i].Tag = p;
            }
        }

        private void LoadPaliers()
        {
            _palierGrid.Rows.Clear();
            foreach (PalierRemise p in Store.Data.Paliers)
            {
                string cli = "Tous les clients";
                if (p.ClientId.Length > 0)
                {
                    string n = Store.ClientName(p.ClientId);
                    cli = n.Length > 0 ? n : p.ClientId;
                }
                int i = _palierGrid.Rows.Add(cli, Eur(p.SeuilCents), PctText(p.RemiseBp) + " %");
                _palierGrid.Rows[i].Tag = p;
            }
            _btnNewPalier.Enabled = _canWrite;
            _btnEditPalier.Enabled = _canWrite && _palierGrid.Rows.Count > 0;
        }

        private void LoadKits()
        {
            _kitGrid.Rows.Clear();
            foreach (Kit k in Store.Data.Kits)
            {
                int used = 0;
                foreach (Produit p in Store.Data.Produits)
                {
                    if (p.KitId == k.Id) used++;
                }
                int i = _kitGrid.Rows.Add(k.Libelle, k.Materiaux.Count.ToString(), k.Etapes.Count.ToString(),
                    used > 0 ? used.ToString() + " produit(s)" : "Aucun produit");
                _kitGrid.Rows[i].Tag = k;
            }
            _btnNewKit.Enabled = _canWrite;
            _btnEditKit.Enabled = _canWrite && _kitGrid.Rows.Count > 0;
        }

        private void LoadEtapes()
        {
            _etapeGrid.Rows.Clear();
            List<ModeleEtape> list = new List<ModeleEtape>(Store.Data.ModelesEtape);
            list.Sort(delegate(ModeleEtape a, ModeleEtape b)
            {
                int c = string.CompareOrdinal(Store.ProductName(a.ProduitId), Store.ProductName(b.ProduitId));
                if (c != 0) return c;
                return a.Ordre.CompareTo(b.Ordre);
            });
            foreach (ModeleEtape m in list)
            {
                int i = _etapeGrid.Rows.Add(Store.ProductName(m.ProduitId), m.Ordre.ToString(), m.Libelle,
                    PosteLabel(m.Poste), m.DureeMin.ToString(), m.SousTraitable ? "Oui" : "—");
                _etapeGrid.Rows[i].Tag = m;
            }
            _btnNewEtape.Enabled = _canWrite;
            _btnEditEtape.Enabled = _canWrite && _etapeGrid.Rows.Count > 0;
        }

        // =================================================================
        // Actions produits
        // =================================================================

        private void NewProduit()
        {
            Produit p = new Produit();
            ProduitEditForm f = new ProduitEditForm(p, "Nouveau produit");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveProduit(p);
                Ui.Notify("Produit enregistré.");
                _selectedProduitId = p.Id;
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void EditProduit(Produit p)
        {
            ProduitEditForm f = new ProduitEditForm(p, "Modifier le produit");
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveProduit(p);
                Ui.Notify("Produit enregistré.");
                _selectedProduitId = p.Id;
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void DeactivateProduit()
        {
            Produit p = Store.GetProduit(_selectedProduitId);
            if (p == null) return;
            string msg = "Le produit \"" + p.Code + " " + p.Libelle + "\" sera désactivé : il ne sera plus " +
                "proposé à la saisie, mais l'historique des travaux et factures le conserve.";
            if (!Ui.Confirm(this, "Désactiver le produit", msg, true)) return;
            try
            {
                p.Actif = false;
                Store.SaveProduit(p);
                Ui.Notify("Produit désactivé.");
                _selectedProduitId = "";
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // Recherche par code exact, puis par alias (saisie rapide).
        private void FindProduct()
        {
            string term = _search.Text.Trim();
            if (term.Length == 0) { Ui.NotifyError("Saisissez un code ou un alias de produit."); return; }
            Produit p = Store.FindProduitByCode(term);
            if (p == null) p = Store.ResolveProduit(term);
            if (p == null) { Ui.NotifyError("Produit introuvable : " + term + "."); return; }
            if (!p.Actif)
            {
                Ui.NotifyError("Le produit " + p.Code + " est désactivé.");
                return;
            }
            _selectedProduitId = p.Id;
            _tabs.SelectedIndex = 0;
            for (int i = 0; i < _prodGrid.Rows.Count; i++)
            {
                Produit r = _prodGrid.Rows[i].Tag as Produit;
                if (r != null && r.Id == p.Id)
                {
                    _prodGrid.CurrentCell = _prodGrid.Rows[i].Cells[0];
                    break;
                }
            }
        }

        // =================================================================
        // Actions tarifs clients
        // =================================================================

        private Produit SelectedTarifProduct()
        {
            if (_tarifGrid.SelectedRows.Count == 0) return null;
            return _tarifGrid.SelectedRows[0].Tag as Produit;
        }

        private void EditTarif(Produit p)
        {
            Client c = SelectedObj(_tarifClient) as Client;
            if (c == null) { Ui.NotifyError("Sélectionnez un cabinet."); return; }
            long current = p.PrixHtCents;
            foreach (TarifClient t in Store.Data.TarifsClient)
            {
                if (t.ClientId == c.Id && t.ProduitId == p.Id) { current = t.PrixHtCents; break; }
            }
            TarifForm f = new TarifForm(c, p, current);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveTarifClient(c.Id, p.Id, f.PrixCents);
                Ui.Notify("Tarif client enregistré.");
                LoadTarifs();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Actions paliers de remise
        // =================================================================

        private void EditPalier(PalierRemise p)
        {
            PalierForm f = new PalierForm(p);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SavePalier(p);
                Ui.Notify("Palier enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Actions kits
        // =================================================================

        private void EditKit(Kit k)
        {
            KitForm f = new KitForm(k);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveKit(k);
                Ui.Notify("Kit enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Actions modèles d'étapes
        // =================================================================

        private void EditEtape(ModeleEtape m)
        {
            EtapeForm f = new EtapeForm(m);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Store.SaveModeleEtape(m);
                Ui.Notify("Modèle d'étape enregistré.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Export CSV et catalogue d'exemple
        // =================================================================

        private void ExportCsv()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "Exporter le catalogue";
            dlg.Filter = "Fichier CSV (*.csv)|*.csv|Tous les fichiers (*.*)|*.*";
            dlg.FileName = "catalogue.csv";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(dlg.FileName, Store.ExportCatalogCsv(), Encoding.UTF8);
                Ui.Notify("Catalogue exporté : " + dlg.FileName);
                try { Shell.Open(dlg.FileName); }
                catch (Exception) { Ui.Notify("Ouvrez le fichier depuis son emplacement."); }
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        private void InstallSample()
        {
            if (!_canWrite) { Ui.NotifyError("Votre rôle ne permet pas de modifier le catalogue."); return; }
            string msg = "Installer le catalogue d'exemple ? Environ 25 produits courants seront ajoutés " +
                "(s'ils n'existent pas déjà) avec des prix à 0,00 € à renseigner par vos soins. " +
                "Aucun produit existant n'est modifié.";
            if (!Ui.Confirm(this, "Catalogue d'exemple", msg)) return;
            try
            {
                Store.InstallSampleCatalog();
                Ui.Notify("Catalogue d'exemple installé.");
                RefreshData();
            }
            catch (Exception ex) { Ui.NotifyError(ex.Message); }
        }

        // =================================================================
        // Dialogues de saisie (classes privées imbriquées)
        // =================================================================

        private class ProduitEditForm : TvForm
        {
            private Produit _p;
            private TextBox _code;
            private TextBox _lib;
            private ComboBox _famille;
            private TextBox _prix;
            private ComboBox _tva;
            private ComboBox _regime;
            private ComboBox _unite;
            private TextBox _delai;
            private TextBox _aliases;
            private CheckBox _surMesure;
            private CheckBox _implantable;
            private CheckBox _actif;

            public ProduitEditForm(Produit p, string title)
            {
                _p = p;
                Text = title;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(620, 530);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                _code = Ui.Input(); _code.Text = p.Code;
                AddRow(g, "Code", _code);
                _lib = Ui.Input(); _lib.Text = p.Libelle;
                AddRow(g, "Libellé", _lib);

                _famille = Ui.Combo();
                for (int i = 0; i < Familles.Length; i++)
                {
                    _famille.Items.Add(new ComboItem(FamilleLabel(Familles[i]), Familles[i]));
                }
                SelectByObj(_famille, p.Famille);
                AddRow(g, "Famille", _famille);

                _prix = Ui.Input(); _prix.Text = Eur(p.PrixHtCents);
                AddRow(g, "Prix HT (euros, vide = 0)", _prix);

                _tva = Ui.Combo();
                for (int i = 0; i < TvaBps.Length; i++)
                {
                    _tva.Items.Add(new ComboItem(TvaText(TvaBps[i]), TvaBps[i]));
                }
                SelectByObj(_tva, p.TvaBp);
                AddRow(g, "Taux de TVA", _tva);

                _regime = Ui.Combo();
                for (int i = 0; i < Regimes.Length; i++)
                {
                    _regime.Items.Add(new ComboItem(RegimeLabel(Regimes[i]), Regimes[i]));
                }
                SelectByObj(_regime, p.RegimeTva);
                AddRow(g, "Régime de TVA", _regime);

                _unite = Ui.Combo();
                _unite.Items.Add(new ComboItem("Par dent", "dent"));
                _unite.Items.Add(new ComboItem("Par ensemble (bridge, châssis...)", "ensemble"));
                SelectByObj(_unite, p.UnitePar);
                AddRow(g, "Unité de facturation", _unite);

                _delai = Ui.Input(); _delai.Text = p.DureeStdHeures.ToString();
                AddRow(g, "Délai standard (heures)", _delai);

                _aliases = Ui.Input();
                string[] arr = p.Aliases.ToArray();
                _aliases.Text = string.Join(", ", arr);
                AddRow(g, "Alias de saisie rapide (séparés par des virgules)", _aliases);

                FlowLayoutPanel opts = new FlowLayoutPanel();
                opts.Dock = DockStyle.Fill;
                opts.Height = 30;
                opts.WrapContents = false;
                _surMesure = new CheckBox();
                _surMesure.Text = "Dispositif sur mesure";
                _surMesure.Checked = p.DispositifSurMesure;
                _surMesure.Font = new Font("Segoe UI", 9.5f);
                _implantable = new CheckBox();
                _implantable.Text = "Implantable (conservation 15 ans)";
                _implantable.Checked = p.Implantable;
                _implantable.Font = new Font("Segoe UI", 9.5f);
                _actif = new CheckBox();
                _actif.Text = "Actif";
                _actif.Checked = p.Actif;
                _actif.Font = new Font("Segoe UI", 9.5f);
                opts.Controls.Add(_surMesure);
                opts.Controls.Add(_implantable);
                opts.Controls.Add(_actif);
                AddRow(g, "Options", opts);
                Controls.Add(g);

                Label note = Ui.Muted("Prix saisi par le laboratoire (liste locale). Laisser à 0,00 € tant que le prix n'est pas fixé.");
                note.Dock = DockStyle.Bottom;
                note.Height = 34;
                note.Padding = new Padding(16, 4, 16, 4);
                note.BackColor = Theme.Bg;
                Controls.Add(note);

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
                string code = _code.Text.Trim();
                string lib = _lib.Text.Trim();
                if (code.Length < 1 || lib.Length < 2)
                {
                    Ui.NotifyError("Code et libellé du produit requis.");
                    return false;
                }
                long prix = 0;
                try { prix = Store.ParseDecimalCents(_prix.Text.Trim()); }
                catch (Exception ex) { Ui.NotifyError(ex.Message); return false; }
                if (prix < 0) { Ui.NotifyError("Prix invalide."); return false; }
                int delai;
                if (!int.TryParse(_delai.Text.Trim(), out delai) || delai < 0 || delai > 10000)
                {
                    Ui.NotifyError("Délai standard invalide.");
                    return false;
                }
                ComboItem fam = _famille.SelectedItem as ComboItem;
                ComboItem tva = _tva.SelectedItem as ComboItem;
                ComboItem reg = _regime.SelectedItem as ComboItem;
                ComboItem uni = _unite.SelectedItem as ComboItem;
                if (fam == null || tva == null || reg == null || uni == null)
                {
                    Ui.NotifyError("Complétez tous les champs de liste.");
                    return false;
                }
                _p.Code = code;
                _p.Libelle = lib;
                _p.Famille = (string)fam.Obj;
                _p.PrixHtCents = prix;
                _p.TvaBp = (int)tva.Obj;
                _p.RegimeTva = (string)reg.Obj;
                _p.UnitePar = (string)uni.Obj;
                _p.DureeStdHeures = delai;
                _p.DispositifSurMesure = _surMesure.Checked;
                _p.Implantable = _implantable.Checked;
                _p.Actif = _actif.Checked;
                _p.Aliases.Clear();
                string[] parts = _aliases.Text.Split(',');
                foreach (string a in parts)
                {
                    string alias = a.Trim();
                    if (alias.Length > 0 && !_p.Aliases.Contains(alias)) _p.Aliases.Add(alias);
                }
                return true;
            }
        }

        private class TarifForm : TvForm
        {
            public long PrixCents;

            public TarifForm(Client c, Produit p, long prixCourant)
            {
                Text = "Tarif du cabinet " + c.Nom;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(480, 250);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                Label prod = new Label();
                prod.Text = p.Code + " — " + p.Libelle;
                prod.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                prod.ForeColor = Theme.Text;
                prod.AutoSize = true;
                prod.Margin = new Padding(4, 8, 4, 8);
                g.Controls.Add(prod, 0, 0);
                g.SetColumnSpan(prod, 2);
                g.RowCount = 1;

                Label cat = Ui.Muted("Prix catalogue : " + Eur(p.PrixHtCents));
                g.Controls.Add(cat, 0, 1);
                g.SetColumnSpan(cat, 2);
                g.RowCount = 2;

                TextBox prix = Ui.Input();
                prix.Text = Eur(prixCourant);
                AddRow(g, "Prix HT spécial du cabinet (euros)", prix);
                Controls.Add(g);

                FlowLayoutRow row = new FlowLayoutRow(this);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
                ok.Click += delegate
                {
                    long v = 0;
                    try { v = Store.ParseDecimalCents(prix.Text.Trim()); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); return; }
                    if (v < 0) { Ui.NotifyError("Prix invalide."); return; }
                    PrixCents = v;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                row.Add(ok);
                row.Add(cancel);
                AcceptButton = ok;
                CancelButton = cancel;
            }
        }

        private class PalierForm : TvForm
        {
            private PalierRemise _p;
            private ComboBox _cli;
            private TextBox _seuil;
            private TextBox _remise;

            public PalierForm(PalierRemise p)
            {
                _p = p;
                Text = string.IsNullOrEmpty(p.Id) ? "Nouveau palier de remise" : "Modifier le palier de remise";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(480, 280);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                _cli = Ui.Combo();
                _cli.Items.Add(new ComboItem("Tous les clients (palier général)", ""));
                foreach (Client c in Store.SearchClients(""))
                {
                    _cli.Items.Add(new ComboItem(c.Nom, c.Id));
                }
                SelectByObj(_cli, p.ClientId);
                AddRow(g, "Client concerné", _cli);

                _seuil = Ui.Input();
                _seuil.Text = Eur(p.SeuilCents);
                AddRow(g, "Seuil de chiffre d'affaires HT (euros)", _seuil);

                _remise = Ui.Input();
                _remise.Text = PctText(p.RemiseBp);
                AddRow(g, "Remise au-delà du seuil (%, ex. 2,5)", _remise);
                Controls.Add(g);

                FlowLayoutRow row = new FlowLayoutRow(this);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
                ok.Click += delegate
                {
                    long seuil = 0;
                    try { seuil = Store.ParseDecimalCents(_seuil.Text.Trim()); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); return; }
                    int remise = 0;
                    try { remise = (int)Store.ParseDecimalCents(_remise.Text.Trim()); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); return; }
                    if (seuil <= 0) { Ui.NotifyError("Le seuil doit être positif."); return; }
                    if (remise <= 0 || remise > 10000) { Ui.NotifyError("Remise invalide (entre 0 et 100 %)."); return; }
                    ComboItem cli = _cli.SelectedItem as ComboItem;
                    if (cli == null) { Ui.NotifyError("Sélectionnez un client."); return; }
                    _p.ClientId = (string)cli.Obj;
                    _p.SeuilCents = seuil;
                    _p.RemiseBp = remise;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                row.Add(ok);
                row.Add(cancel);
                AcceptButton = ok;
                CancelButton = cancel;
            }
        }

        private class KitForm : TvForm
        {
            private Kit _k;
            private TextBox _lib;
            private ListBox _mats;
            private CheckedListBox _etapes;

            public KitForm(Kit k)
            {
                _k = k;
                Text = string.IsNullOrEmpty(k.Id) ? "Nouveau kit" : "Modifier le kit";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(740, 500);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                _lib = Ui.Input(); _lib.Text = k.Libelle;
                AddRow(g, "Libellé du kit", _lib);
                Controls.Add(g);

                Panel body = new Panel();
                body.Dock = DockStyle.Fill;
                body.Padding = new Padding(16, 4, 16, 4);
                Controls.Add(body);

                Panel left = new Panel();
                left.Dock = DockStyle.Left;
                left.Width = 350;
                _mats = new ListBox();
                _mats.Dock = DockStyle.Fill;
                _mats.Font = new Font("Segoe UI", 9.5f);
                _mats.ItemHeight = 24;
                foreach (KitMateriau km in k.Materiaux)
                {
                    _mats.Items.Add(new ComboItem(KitMatText(km), km));
                }
                left.Controls.Add(_mats);

                Label lMat = Ui.Muted("Matériaux du kit (quantité par kit)");
                lMat.Dock = DockStyle.Top;
                lMat.Height = 24;
                lMat.Padding = new Padding(0, 4, 0, 0);
                left.Controls.Add(lMat);

                Panel matStrip = new Panel();
                matStrip.Dock = DockStyle.Bottom;
                matStrip.Height = 44;
                FlatButton addMat = FlatButton.SecondaryBtn("Ajouter un matériau");
                addMat.Location = new Point(0, 6);
                addMat.Width = 150;
                addMat.Click += delegate { AddMaterial(); };
                matStrip.Controls.Add(addMat);
                FlatButton delMat = FlatButton.SecondaryBtn("Retirer");
                delMat.Location = new Point(160, 6);
                delMat.Width = 90;
                delMat.Click += delegate
                {
                    int idx = _mats.SelectedIndex;
                    if (idx < 0) { Ui.NotifyError("Sélectionnez un matériau."); return; }
                    _mats.Items.RemoveAt(idx);
                };
                matStrip.Controls.Add(delMat);
                left.Controls.Add(matStrip);
                body.Controls.Add(left);

                Panel right = new Panel();
                right.Dock = DockStyle.Fill;
                right.Padding = new Padding(12, 0, 0, 0);
                _etapes = new CheckedListBox();
                _etapes.Dock = DockStyle.Fill;
                _etapes.Font = new Font("Segoe UI", 9.5f);
                _etapes.CheckOnClick = true;
                foreach (ModeleEtape m in Store.Data.ModelesEtape)
                {
                    int i = _etapes.Items.Add(new ComboItem(EtapeText(m), m));
                    if (k.Etapes.Contains(m.Id)) _etapes.SetItemChecked(i, true);
                }
                right.Controls.Add(_etapes);
                Label lEt = Ui.Muted("Modèles d'étapes inclus dans le kit");
                lEt.Dock = DockStyle.Top;
                lEt.Height = 24;
                lEt.Padding = new Padding(0, 4, 0, 0);
                right.Controls.Add(lEt);
                body.Controls.Add(right);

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

            private void AddMaterial()
            {
                KitMateriauForm f = new KitMateriauForm();
                if (f.ShowDialog(this) != DialogResult.OK) return;
                _mats.Items.Add(new ComboItem(KitMatText(f.Value), f.Value));
            }

            private bool Apply()
            {
                string lib = _lib.Text.Trim();
                if (lib.Length < 2) { Ui.NotifyError("Libellé du kit requis."); return false; }
                _k.Libelle = lib;
                _k.Materiaux.Clear();
                foreach (object item in _mats.Items)
                {
                    ComboItem it = item as ComboItem;
                    KitMateriau km = it != null ? it.Obj as KitMateriau : null;
                    if (km != null) _k.Materiaux.Add(km);
                }
                _k.Etapes.Clear();
                for (int i = 0; i < _etapes.Items.Count; i++)
                {
                    if (!_etapes.GetItemChecked(i)) continue;
                    ComboItem it = _etapes.Items[i] as ComboItem;
                    ModeleEtape m = it != null ? it.Obj as ModeleEtape : null;
                    if (m != null) _k.Etapes.Add(m.Id);
                }
                return true;
            }
        }

        private class KitMateriauForm : TvForm
        {
            public KitMateriau Value;
            private ComboBox _mat;
            private TextBox _qty;

            public KitMateriauForm()
            {
                Text = "Matière du kit";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(500, 240);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                _mat = Ui.Combo();
                foreach (Materiau m in Store.Data.Materiaux)
                {
                    if (!m.Actif) continue;
                    _mat.Items.Add(new ComboItem(MatLabel(m), m));
                }
                if (_mat.Items.Count > 0) _mat.SelectedIndex = 0;
                AddRow(g, "Matériau", _mat);

                _qty = Ui.Input();
                _qty.Text = "1";
                AddRow(g, "Quantité par kit (unités, ex. 12,5)", _qty);
                Controls.Add(g);

                FlowLayoutRow row = new FlowLayoutRow(this);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Ajouter");
                ok.Click += delegate
                {
                    ComboItem it = _mat.SelectedItem as ComboItem;
                    Materiau m = it != null ? it.Obj as Materiau : null;
                    if (m == null) { Ui.NotifyError("Sélectionnez un matériau."); return; }
                    long milli = 0;
                    try { milli = ParseUnitsMilli(_qty.Text.Trim()); }
                    catch (Exception ex) { Ui.NotifyError(ex.Message); return; }
                    if (milli <= 0) { Ui.NotifyError("Quantité invalide."); return; }
                    Value = new KitMateriau();
                    Value.MateriauId = m.Id;
                    Value.QuantiteMilli = milli;
                    DialogResult = DialogResult.OK;
                    Close();
                };
                row.Add(ok);
                row.Add(cancel);
                AcceptButton = ok;
                CancelButton = cancel;
            }
        }

        private class EtapeForm : TvForm
        {
            private ModeleEtape _m;
            private ComboBox _produit;
            private NumericUpDown _ordre;
            private TextBox _lib;
            private ComboBox _poste;
            private NumericUpDown _duree;
            private CheckBox _sousTraitable;

            public EtapeForm(ModeleEtape m)
            {
                _m = m;
                Text = string.IsNullOrEmpty(m.Id) ? "Nouveau modèle d'étape" : "Modifier le modèle d'étape";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                StartPosition = FormStartPosition.CenterParent;
                ShowInTaskbar = false;
                MinimizeBox = false;
                MaximizeBox = false;
                ClientSize = new Size(520, 380);
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Theme.Panel;

                TableLayoutPanel g = new TableLayoutPanel();
                g.Dock = DockStyle.Top;
                g.AutoSize = true;
                g.Padding = new Padding(16, 16, 16, 8);
                g.ColumnCount = 2;
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
                g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

                _produit = Ui.Combo();
                foreach (Produit p in Store.ActiveProduits())
                {
                    _produit.Items.Add(new ComboItem(p.Code + " — " + p.Libelle, p));
                }
                SelectByObj(_produit, Store.GetProduit(m.ProduitId));
                AddRow(g, "Produit", _produit);

                _ordre = new NumericUpDown();
                _ordre.Font = new Font("Segoe UI", 10f);
                _ordre.Minimum = 0;
                _ordre.Maximum = 99;
                _ordre.Value = m.Ordre;
                AddRow(g, "Ordre d'exécution", _ordre);

                _lib = Ui.Input(); _lib.Text = m.Libelle;
                AddRow(g, "Libellé de l'étape", _lib);

                _poste = Ui.Combo();
                for (int i = 0; i < Store.Postes.Length; i++)
                {
                    _poste.Items.Add(new ComboItem(PosteLabel(Store.Postes[i]), Store.Postes[i]));
                }
                SelectByObj(_poste, m.Poste);
                AddRow(g, "Poste", _poste);

                _duree = new NumericUpDown();
                _duree.Font = new Font("Segoe UI", 10f);
                _duree.Minimum = 0;
                _duree.Maximum = 100000;
                _duree.Value = m.DureeMin;
                AddRow(g, "Durée indicative (minutes)", _duree);

                _sousTraitable = new CheckBox();
                _sousTraitable.Text = "Étape sous-traitable";
                _sousTraitable.Checked = m.SousTraitable;
                _sousTraitable.Font = new Font("Segoe UI", 9.5f);
                AddRow(g, "Sous-traitance", _sousTraitable);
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
                ComboItem prod = _produit.SelectedItem as ComboItem;
                Produit p = prod != null ? prod.Obj as Produit : null;
                if (p == null) { Ui.NotifyError("Sélectionnez un produit."); return false; }
                string lib = _lib.Text.Trim();
                if (lib.Length < 2) { Ui.NotifyError("Libellé de l'étape requis."); return false; }
                ComboItem poste = _poste.SelectedItem as ComboItem;
                if (poste == null) { Ui.NotifyError("Sélectionnez un poste."); return false; }
                _m.ProduitId = p.Id;
                _m.Ordre = (int)_ordre.Value;
                _m.Libelle = lib;
                _m.Poste = (string)poste.Obj;
                _m.DureeMin = (int)_duree.Value;
                _m.SousTraitable = _sousTraitable.Checked;
                return true;
            }
        }

        // =================================================================
        // Aides de mise en page et de format
        // =================================================================

        private class ComboItem
        {
            public string Text;
            public object Obj;
            public ComboItem(string text, object obj) { Text = text; Obj = obj; }
            public override string ToString() { return Text; }
        }

        private static object SelectedObj(ComboBox c)
        {
            ComboItem it = c.SelectedItem as ComboItem;
            return it != null ? it.Obj : null;
        }

        private static void SelectByObj(ComboBox c, object obj)
        {
            for (int i = 0; i < c.Items.Count; i++)
            {
                ComboItem it = c.Items[i] as ComboItem;
                if (it != null && object.Equals(it.Obj, obj)) { c.SelectedIndex = i; return; }
            }
            if (c.Items.Count > 0) c.SelectedIndex = 0;
        }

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

        // 2000 -> "20 %"
        private static string TvaText(int bp)
        {
            if (bp <= 0) return "0 %";
            return PctText(bp) + " %";
        }

        private static string FamilleLabel(string f)
        {
            switch (f)
            {
                case "fixe": return "Prothèse fixe";
                case "amovible": return "Prothèse amovible";
                case "implant": return "Implantologie";
                case "ortho": return "Orthodontie";
                case "gouttiere": return "Gouttières";
                case "reparation": return "Réparations";
                default: return "Autre";
            }
        }

        private static string RegimeLabel(string r)
        {
            switch (r)
            {
                case "exonere_261_4_1": return "Exonéré (261-4-1° CGI)";
                case "normal": return "Normal";
                case "franchise_293b": return "Franchise (293 B CGI)";
                default: return "Autre";
            }
        }

        private static string PosteLabel(string p)
        {
            switch (p)
            {
                case "cao": return "CAO";
                case "usinage": return "Usinage / fraisage";
                case "impression": return "Impression";
                case "ceramique": return "Céramique";
                case "finition": return "Finition";
                case "controle": return "Contrôle";
                case "expedition": return "Expédition";
                default: return p;
            }
        }

        private static string MatLabel(Materiau m)
        {
            string s = m.Libelle;
            if (m.Fabricant.Length > 0) s = m.Fabricant + " " + s;
            if (m.Reference.Length > 0) s = s + " (" + m.Reference + ")";
            return s;
        }

        // 1500 milliemes -> "1,5"
        private static string QtyText(long milli)
        {
            if (milli <= 0) return "0";
            long ent = milli / 1000;
            long dec = milli % 1000;
            string s = ent.ToString();
            if (dec > 0) s = s + "," + dec.ToString("000").TrimEnd('0');
            return s;
        }

        // "12,5" unites -> 12500 milliemes ; leve une exception si illisible.
        private static long ParseUnitsMilli(string s)
        {
            return Store.ParseDecimalCents(s) * 10;
        }

        private static string KitMatText(KitMateriau km)
        {
            Materiau m = Store.GetMateriau(km.MateriauId);
            string nom = m != null ? MatLabel(m) : km.MateriauId;
            return QtyText(km.QuantiteMilli) + " × " + nom;
        }

        private static string EtapeText(ModeleEtape m)
        {
            string prod = Store.ProductName(m.ProduitId);
            if (prod.Length == 0) prod = "(produit supprimé)";
            return prod + " — " + m.Ordre + ". " + m.Libelle + " (" + PosteLabel(m.Poste) + ")";
        }
    }
}
