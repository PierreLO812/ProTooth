// Établi — AGPL-3.0
// Travaux : schema dentaire cliquable, editeur de ligne, liste des
// travaux (recherche instantanee, grille virtualisee pour 20 000 items).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Etabli
{
    // ------------------------------------------------------------------
    // Schema dentaire cliquable : 32 dents adultes + 20 temporaires (FDI).
    // ------------------------------------------------------------------
    public class TeethPicker : Panel
    {
        private HashSet<int> _selected = new HashSet<int>();

        public TeethPicker()
        {
            BackColor = Theme.Panel;
            Height = 190;
            Build(true);
        }

        private void Build(bool adulte)
        {
            Controls.Clear();

            CheckBox child = new CheckBox();
            child.Text = "Dents temporaires (enfant)";
            child.AutoSize = true;
            child.Margin = new Padding(0, 2, 0, 4);
            child.Checked = !adulte;
            child.ForeColor = Theme.Text;
            child.CheckedChanged += delegate
            {
                _selected.Clear();
                Build(!child.Checked);
                if (SelectionChanged != null) SelectionChanged();
            };

            int[][] rows = adulte
                ? new int[][] {
                    new int[] { 18, 17, 16, 15, 14, 13, 12, 11 },
                    new int[] { 21, 22, 23, 24, 25, 26, 27, 28 },
                    new int[] { 48, 47, 46, 45, 44, 43, 42, 41 },
                    new int[] { 31, 32, 33, 34, 35, 36, 37, 38 } }
                : new int[][] {
                    new int[] { 55, 54, 53, 52, 51 },
                    new int[] { 61, 62, 63, 64, 65 },
                    new int[] { 85, 84, 83, 82, 81 },
                    new int[] { 71, 72, 73, 74, 75 } };

            TableLayoutPanel tbl = new TableLayoutPanel();
            tbl.ColumnCount = 1;
            tbl.RowCount = rows.Length;
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int r = 0; r < rows.Length; r++) tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 25f));
            tbl.Padding = new Padding(8, 2, 8, 2);

            for (int r = 0; r < rows.Length; r++)
            {
                FlowLayoutPanel row = new FlowLayoutPanel();
                row.Dock = DockStyle.Fill;
                row.FlowDirection = FlowDirection.LeftToRight;
                row.WrapContents = false;
                row.Margin = new Padding(0);
                foreach (int tooth in rows[r])
                {
                    Button b = new Button();
                    b.Text = tooth.ToString();
                    b.Width = 40;
                    b.Height = 28;
                    b.Margin = new Padding(2);
                    b.FlatStyle = FlatStyle.Flat;
                    b.FlatAppearance.BorderColor = Theme.Border;
                    b.Font = Theme.SmallFont;
                    b.BackColor = _selected.Contains(tooth) ? Theme.Primary : Theme.Bg;
                    b.ForeColor = _selected.Contains(tooth) ? Color.White : Theme.Text;
                    b.Cursor = Cursors.Hand;
                    b.Tag = tooth;
                    b.Click += delegate
                    {
                        int n = tooth;
                        if (_selected.Contains(n)) _selected.Remove(n); else _selected.Add(n);
                        b.BackColor = _selected.Contains(n) ? Theme.Primary : Theme.Bg;
                        b.ForeColor = _selected.Contains(n) ? Color.White : Theme.Text;
                        if (SelectionChanged != null) SelectionChanged();
                    };
                    row.Controls.Add(b);
                }
                tbl.Controls.Add(row, 0, r);
            }

            Ui.Stack(this, tbl, new Control[] { child }, null);
        }

        public event Action SelectionChanged;

        public string SelectedTeeth
        {
            get
            {
                List<int> list = new List<int>(_selected);
                list.Sort();
                string s = "";
                foreach (int n in list) s += (s.Length > 0 ? "," : "") + n;
                return s;
            }
        }

        public void SetSelected(string dents)
        {
            _selected.Clear();
            foreach (string tok in (dents ?? "").Split(new char[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int n;
                if (int.TryParse(tok, out n) && QuickEntry.IsValidToothNum(n)) _selected.Add(n);
            }
            bool adulte = true;
            foreach (int n in _selected) if (n >= 51) adulte = false;
            Build(adulte);
            if (SelectionChanged != null) SelectionChanged();
        }
    }

    // ------------------------------------------------------------------
    // Editeur de ligne de travail.
    // ------------------------------------------------------------------
    public class LineEditorDialog : TvForm
    {
        private TextBox _produit, _designation, _materiau, _notes, _qty;
        private ComboBox _teinte;
        private TeethPicker _teeth;
        private Label _produitHint;
        private Produit _resolved;
        private bool _qtyManual;
        private bool _updatingQty;

        // Nouvelle ligne : retourne la LigneTravail non encore ajoutee.
        public static LigneTravail AddNew(IWin32Window owner)
        {
            using (LineEditorDialog dlg = new LineEditorDialog(null))
            {
                if (dlg.ShowDialog(owner) == DialogResult.OK)
                {
                    LigneTravail l = new LigneTravail();
                    l.ProduitId = dlg._resolved != null ? dlg._resolved.Id : "";
                    l.Designation = dlg._resolved != null ? dlg._resolved.Libelle : dlg._designation.Text.Trim();
                    l.Dents = dlg._teeth.SelectedTeeth;
                    l.Teinte = dlg._teinte.Text;
                    l.Materiau = dlg._materiau.Text.Trim();
                    int q;
                    int.TryParse(dlg._qty.Text.Trim(), out q);
                    l.Quantite = q < 1 ? 1 : q;
                    l.Notes = dlg._notes.Text.Trim();
                    return l;
                }
                return null;
            }
        }

        // Modification : seuls dents/teinte/materiau/quantite/notes changent.
        public static void Edit(IWin32Window owner, LigneTravail ligne)
        {
            using (LineEditorDialog dlg = new LineEditorDialog(ligne))
            {
                if (dlg.ShowDialog(owner) == DialogResult.OK)
                {
                    int q;
                    int.TryParse(dlg._qty.Text.Trim(), out q);
                    if (q < 1) q = 1;
                    Store.EditLine(ligne, dlg._teeth.SelectedTeeth, dlg._teinte.Text, dlg._materiau.Text.Trim(), q, dlg._notes.Text.Trim());
                }
            }
        }

        public LineEditorDialog(LigneTravail existing)
        {
            Text = existing == null ? "Nouvelle ligne" : "Modifier la ligne";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            ClientSize = new Size(560, 620);
            BackColor = Theme.Bg;
            Font = Theme.BodyFont;

            if (existing != null && !string.IsNullOrEmpty(existing.ProduitId))
                _resolved = Store.GetProduit(existing.ProduitId);

            Panel body = new Panel();
            body.Padding = new Padding(16);
            body.AutoScroll = true;

            List<Control> rows = new List<Control>();

            _produit = Ui.Input();
            _produit.Text = existing == null ? "" : (existing.ProduitId.Length > 0 && Store.GetProduit(existing.ProduitId) != null ? Store.GetProduit(existing.ProduitId).Code : "");
            _produit.Enabled = existing == null;
            _produit.TextChanged += delegate { Resolve(); };
            _produitHint = new Label();
            _produitHint.Text = "";
            _produitHint.AutoSize = false;
            _produitHint.Height = 20;
            _produitHint.Font = Theme.SmallFont;
            _produitHint.ForeColor = Theme.Muted;
            if (existing == null)
            {
                rows.Add(Ui.Field("Produit (code ou alias du catalogue)", _produit));
                rows.Add(_produitHint);
            }

            _designation = Ui.Input();
            _designation.Text = existing == null ? "" : existing.Designation;
            _designation.ReadOnly = existing != null && existing.ProduitId.Length > 0;
            rows.Add(Ui.Field(existing == null ? "Ou désignation libre (« à qualifier », sans prix)" : "Désignation", _designation));

            _teeth = new TeethPicker();
            _teeth.Height = 190;
            if (existing != null) _teeth.SetSelected(existing.Dents);
            _teeth.SelectionChanged += delegate { UpdateAutoQty(); };
            rows.Add(Ui.Field("Dents (FDI, cliquables)", _teeth));

            _teinte = Ui.Combo();
            _teinte.Items.AddRange(new object[] { "", "A1", "A2", "A3", "A3.5", "A4", "B1", "B2", "B3", "B4", "C1", "C2", "C3", "C4", "D2", "D3", "D4", "1M1", "2M1", "2M2", "3M1", "3M2", "3M3", "4M2", "5M3", "BL1", "BL2", "BL3", "BL4" });
            if (existing != null && existing.Teinte.Length > 0) _teinte.Text = existing.Teinte;
            rows.Add(Ui.Field("Teinte", _teinte));

            _materiau = Ui.Input();
            _materiau.Text = existing == null ? "" : existing.Materiau;
            rows.Add(Ui.Field("Matériau (alias ou texte libre)", _materiau));

            _qty = Ui.Input();
            _updatingQty = true;
            _qty.Text = existing == null ? "1" : existing.Quantite.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _updatingQty = false;
            _qty.TextChanged += delegate { if (!_updatingQty) _qtyManual = true; };
            rows.Add(Ui.Field("Quantité", _qty));

            _notes = Ui.Input();
            _notes.Text = existing == null ? "" : existing.Notes;
            rows.Add(Ui.Field("Notes", _notes));

            Ui.Form(body, rows.ToArray());

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Height = 52;
            row.Padding = new Padding(12, 8, 12, 8);
            row.BackColor = Theme.Bg;
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider");
            ok.Click += delegate { Ok(existing); };
            row.Controls.Add(ok);
            row.Controls.Add(cancel);

            Ui.Stack(this, body, null, new Control[] { row });

            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
                if (e.KeyCode == Keys.Enter) { Ok(existing); e.Handled = true; e.SuppressKeyPress = true; }
            };
            if (existing == null) ActiveControl = _produit;
        }

        private void UpdateAutoQty()
        {
            if (_qtyManual || _qty == null || _teeth == null) return;
            if (_resolved != null && _resolved.UnitePar == "dent")
            {
                int tc = Store.ParseToothCount(_teeth.SelectedTeeth);
                if (tc > 0)
                {
                    _updatingQty = true;
                    _qty.Text = tc.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    _updatingQty = false;
                }
            }
        }

        private void Resolve()
        {
            string term = _produit.Text.Trim();
            if (term.Length == 0) { _resolved = null; _produitHint.Text = ""; return; }
            _resolved = Store.ResolveProduit(term);
            _produitHint.Text = _resolved != null
                ? _resolved.Libelle + " - " + UiGrid.Eur(_resolved.PrixHtCents) + " HT"
                : "Produit inconnu (ligne libre « à qualifier »).";
            UpdateAutoQty();
        }

        private void Ok(LigneTravail existing)
        {
            if (existing == null && _resolved == null && _designation.Text.Trim().Length == 0)
            {
                Ui.Error(this, "Choisissez un produit du catalogue ou saisissez une désignation.");
                return;
            }
            int q;
            if (!int.TryParse(_qty.Text.Trim(), out q) || q < 1)
            {
                Ui.Error(this, "Quantité invalide (1 minimum).");
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // ------------------------------------------------------------------
    // Liste des travaux : recherche instantanee, filtres, grille
    // virtualisee (20 000 travaux sans ralentissement).
    // ------------------------------------------------------------------
    public class WorkListPage : UserControl
    {
        private TextBox _search;
        private ComboBox _statut;
        private CheckBox _retard;
        private DataGridView _grid;
        private Panel _contentHost;
        private EmptyStatePanel _emptyState;
        private List<Travail> _list = new List<Travail>();

        public event Action<Travail> OpenWork;
        public Action RequestQuickEntry;

        private static string[] StatutKeys = new string[] { "recu", "planifie", "en_cours", "controle", "pret", "livre", "facture", "annule" };
        private static string[] StatutLabels = new string[] { "Reçu", "Planifié", "En cours", "Contrôle", "Prêt", "Livré", "Facturé", "Annulé" };

        public static string StatutKeyOf(string label)
        {
            for (int i = 0; i < StatutKeys.Length; i++)
            {
                if (StatutLabels[i] == label) return StatutKeys[i];
            }
            return "";
        }

        public WorkListPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            Label hint;
            Panel top = Ui.PageHeader("Travaux", "Recherche : numéro, cabinet, patient, produit, lot (Ctrl+F)", out hint);

            FlowLayoutPanel bar = Ui.Toolbar();
            Label l1 = Ui.Muted("Rechercher :");
            l1.Padding = new Padding(0, 6, 4, 0);
            _search = Ui.Input();
            _search.Name = "work.search";
            _search.AccessibleName = "Rechercher un travail";
            _search.Width = 240;
            Ui.SetPlaceholder(_search, "N°, cabinet, patient, produit, lot…");
            _search.TextChanged += delegate { RefreshData(); };
            _statut = Ui.Combo();
            _statut.AccessibleName = "Filtrer par statut";
            _statut.Width = 140;
            _statut.Items.Add("Tous");
            foreach (string s in StatutLabels) _statut.Items.Add(s);
            _statut.SelectedIndex = 0;
            _statut.SelectedIndexChanged += delegate { RefreshData(); };
            _retard = new CheckBox();
            _retard.Text = "En retard";
            _retard.AutoSize = true;
            _retard.Padding = new Padding(6, 5, 6, 0);
            _retard.ForeColor = Theme.Text;
            _retard.CheckedChanged += delegate { RefreshData(); };
            FlatButton nouveau = FlatButton.PrimaryBtn("Nouveau travail (Ctrl+N)");
            nouveau.Name = "work.new";
            nouveau.Click += delegate { if (RequestQuickEntry != null) RequestQuickEntry(); };
            bar.Controls.Add(l1);
            bar.Controls.Add(_search);
            bar.Controls.Add(_statut);
            bar.Controls.Add(_retard);
            bar.Controls.Add(nouveau);

            _grid = new DataGridView();
            _grid.Name = "work.grid";
            _grid.AccessibleName = "Liste des travaux";
            UiGrid.Setup(_grid);
            _grid.Dock = DockStyle.Fill;
            _grid.VirtualMode = true;
            _grid.ColumnCount = 6;
            _grid.Columns[0].Name = "numero"; _grid.Columns[0].HeaderText = "N°";
            _grid.Columns[1].Name = "client"; _grid.Columns[1].HeaderText = "Cabinet";
            _grid.Columns[2].Name = "patient"; _grid.Columns[2].HeaderText = "Patient";
            _grid.Columns[3].Name = "statut"; _grid.Columns[3].HeaderText = "Statut";
            _grid.Columns[4].Name = "livraison"; _grid.Columns[4].HeaderText = "Livraison promise";
            _grid.Columns[5].Name = "retard"; _grid.Columns[5].HeaderText = "";
            _grid.CellValueNeeded += GridValue;
            _grid.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
            {
                if (e.ColumnIndex == 3)
                {
                    object v = _grid.Rows[e.RowIndex].Cells[3].Value;
                    e.CellStyle.ForeColor = UiGrid.StatusColor(StatutKeyOf(v != null ? v.ToString() : ""));
                }
                if (e.ColumnIndex == 5)
                {
                    object v = _grid.Rows[e.RowIndex].Cells[5].Value;
                    if (v != null && v.ToString().Length > 0)
                    {
                        e.CellStyle.ForeColor = Theme.IsDark ? Theme.Text : Theme.Danger;
                        e.CellStyle.Font = Theme.BodyBoldFont;
                    }
                }
            };
            _grid.CellDoubleClick += delegate { OpenSelected(); };
            _grid.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { OpenSelected(); e.Handled = true; } };

            _contentHost = new Panel();
            _contentHost.Dock = DockStyle.Fill;
            _contentHost.BackColor = Theme.Bg;

            _emptyState = new EmptyStatePanel(
                "Aucun travail",
                "Créez un nouveau travail ou modifiez vos filtres de recherche.",
                "Nouveau travail (Ctrl+N)",
                delegate { if (RequestQuickEntry != null) RequestQuickEntry(); });
            _emptyState.Name = "work.empty";
            _emptyState.Dock = DockStyle.Fill;
            _emptyState.Visible = false;

            _contentHost.Controls.Add(_grid);
            _contentHost.Controls.Add(_emptyState);

            Ui.Stack(this, _contentHost, new Control[] { top, bar }, null);

            RefreshData();
        }

        private void GridValue(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _list.Count) return;
            Travail t = _list[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case 0: e.Value = t.Numero; break;
                case 1: e.Value = Store.ClientName(t.ClientId); break;
                case 2:
                    Patient p = Store.GetPatient(t.PatientId);
                    e.Value = p != null ? (p.Nom.Length > 0 ? p.Nom : p.Code) : "";
                    break;
                case 3: e.Value = UiGrid.StatusLabel(t.Statut); break;
                case 4: e.Value = UiGrid.DateFr(t.DateLivraisonPromise); break;
                case 5:
                    if (t.Statut != "livre" && t.Statut != "facture" && t.Statut != "annule"
                        && t.DateLivraisonPromise.Length > 0
                        && string.Compare(t.DateLivraisonPromise, Clock.Today()) < 0) e.Value = "en retard";
                    break;
            }
        }

        public void RefreshData()
        {
            string term = _search.Text.Trim();
            string statutKey = _statut.SelectedIndex > 0 ? StatutKeys[_statut.SelectedIndex - 1] : "";
            List<Travail> list;
            if (term.Length > 0) list = Store.SearchWorks(term, 500);
            else
            {
                list = new List<Travail>(Store.Data.Travaux);
                list.Reverse();
            }
            _list = new List<Travail>();
            foreach (Travail t in list)
            {
                if (statutKey.Length > 0 && t.Statut != statutKey) continue;
                if (_retard.Checked)
                {
                    if (t.Statut == "livre" || t.Statut == "facture" || t.Statut == "annule") continue;
                    if (t.DateLivraisonPromise.Length == 0 || string.Compare(t.DateLivraisonPromise, Clock.Today()) >= 0) continue;
                }
                _list.Add(t);
            }
            bool empty = _list.Count == 0;
            _grid.Visible = !empty;
            _emptyState.Visible = empty;
            _grid.RowCount = _list.Count;
            _grid.Invalidate();
        }

        public void FocusSearch()
        {
            ActiveControl = _search;
            _search.Focus();
            _search.SelectAll();
        }

        private void OpenSelected()
        {
            if (_grid.CurrentCell == null) return;
            Travail t = _list[_grid.CurrentCell.RowIndex];
            if (OpenWork != null) OpenWork(t);
        }
    }
}
