// Établi — AGPL-3.0
// Coque principale moderne : barre latérale sombre avec icônes vectorielles GDI+
// (repliable), en-tête unifié avec recherche globale (Ctrl+K), onglets de travaux
// détachables, barre d'état 1 ligne, raccourcis Ctrl+1..9, palette et verrouillage.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Etabli
{
    public class MainForm : TvForm
    {
        private Panel _side;
        private Panel _brandRow;
        private Label _brandLabel;
        private Button _collapseBtn;
        private Panel _header;
        private Label _headerTitle;
        private FlowLayoutPanel _workTabsHost;
        private FlatButton _searchBtn;
        private Label _userPill;
        private Panel _contentHost;
        private TableLayoutPanel _statusBar;
        private Label _licLabel, _lockLabel, _userLabel, _dataLabel, _alertLabel;
        private ToolTip _licTip = new ToolTip();
        private FlatButton _askLock;

        private Dictionary<string, UserControl> _pages = new Dictionary<string, UserControl>();
        private Dictionary<string, SidebarNavButton> _navButtons = new Dictionary<string, SidebarNavButton>();
        private List<string[]> _nav = new List<string[]>();
        private List<WorkTabEntry> _workTabs = new List<WorkTabEntry>();
        private List<string> _workTabIds = new List<string>();
        private string _currentPageKey = "today";
        private string _activeWorkId = "";
        private string _lastClosed;

        private Timer _timer;
        private Timer _idleTimer;
        private IdleFilter _idleFilter;
        private static int _liveTimers;
        internal static int LiveTimerCount { get { return System.Threading.Thread.VolatileRead(ref _liveTimers); } }

        internal static void RegisterTimer(Timer t)
        {
            if (t != null) System.Threading.Interlocked.Increment(ref _liveTimers);
        }

        internal static void DisposeTimer(ref Timer t)
        {
            if (t == null) return;
            Timer cur = t;
            t = null;
            try { cur.Stop(); } catch { }
            try { cur.Dispose(); } catch { }
            System.Threading.Interlocked.Decrement(ref _liveTimers);
        }

        private DateTime _lastInput = DateTime.Now;
        private bool _closing;
        private bool _collapsed;
        private ContextMenuStrip _tabMenu;
        private string _menuWorkId;

        private sealed class WorkTabEntry
        {
            public string Id;
            public string Numero;
            public WorkForm Form;
            public WorkTabChip Chip;
        }

        public string CurrentPageKey { get { return _currentPageKey; } }
        public int WorkTabCount { get { return _workTabs.Count; } }

        public MainForm()
        {
            Text = AppInfo.ProductName;
            ClientSize = new Size(1320, 820);
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            BackColor = Theme.Bg;
            Icon = AppIcon.Load();
            _collapsed = Theme.SidebarCollapsed;

            _nav.Add(new string[] { "today", "Aujourd'hui" });
            _nav.Add(new string[] { "works", "Travaux" });
            _nav.Add(new string[] { "prod", "Production" });
            _nav.Add(new string[] { "recep", "Réception" });
            _nav.Add(new string[] { "clients", "Clients" });
            _nav.Add(new string[] { "catalog", "Catalogue" });
            _nav.Add(new string[] { "materials", "Matériaux" });
            _nav.Add(new string[] { "delivery", "Livraisons" });
            _nav.Add(new string[] { "billing", "Facturation" });
            _nav.Add(new string[] { "stats", "Stats" });
            _nav.Add(new string[] { "exchange", "Échange" });
            _nav.Add(new string[] { "settings", "Paramètres" });

            BuildShell();

            _timer = new Timer();
            _timer.Interval = 30000;
            _timer.Tick += Housekeeping;
            RegisterTimer(_timer);
            _timer.Start();

            _idleTimer = new Timer();
            _idleTimer.Interval = 5000;
            _idleTimer.Tick += delegate { CheckIdle(); };
            RegisterTimer(_idleTimer);
            _idleTimer.Start();

            _idleFilter = new IdleFilter(delegate { _lastInput = DateTime.Now; });
            Application.AddMessageFilter(_idleFilter);

            KeyDown += ShellKeys;
            FormClosing += OnClosingForm;
            Load += delegate { RestoreWorkspace(); };
            BackupEngine.AfterRestore += OnAfterRestore;
            Theme.ThemeChanged += OnThemeChanged;

            NavTo("today");
            UpdateStatus();

            // 1.1.0 : §3.3 — dialogue unique courtoisie / lecture seule (une fois par session).
            Shown += delegate { LicenseNotice.ShowOnce(this); };
        }

        // 1.1.0 : §3.3 — ouvre Paramètres > Licence (depuis le dialogue de licence
        // et le lien « Entrer ma licence »). Branchement uniquement.
        public void OpenLicenseTab()
        {
            NavTo("settings");
            UserControl page;
            if (!_pages.TryGetValue("settings", out page) || page == null) return;
            TabControl tabs = null;
            foreach (Control c in page.Controls)
            {
                TabControl t = c as TabControl;
                if (t != null) { tabs = t; break; }
            }
            if (tabs == null) return;
            for (int i = 0; i < tabs.TabPages.Count; i++)
            {
                if (tabs.TabPages[i].Text != null &&
                    tabs.TabPages[i].Text.IndexOf("Licence", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tabs.SelectedIndex = i;
                    return;
                }
            }
        }

        // ---------------- construction ----------------

        private void BuildShell()
        {
            BuildSidebar();
            BuildStatusBar();
            BuildHeader();

            _contentHost = new Panel();
            _contentHost.Name = "main.content";
            _contentHost.Dock = DockStyle.Fill;
            _contentHost.BackColor = Theme.Bg;
            Controls.Add(_contentHost);

            // Ordre d'ancrage : barre latérale sur toute la hauteur à gauche,
            // en-tête en haut, barre d'état en bas, contenu au centre.
            _side.SendToBack();
            _statusBar.BringToFront();
            _header.BringToFront();
            _contentHost.BringToFront();

            _tabMenu = new ContextMenuStrip();
            _tabMenu.Items.Add("Fermer l'onglet (Ctrl+W)", null, delegate
            {
                if (!string.IsNullOrEmpty(_menuWorkId)) CloseWorkTab(_menuWorkId);
            });
            _tabMenu.Items.Add("Détacher dans une fenêtre", null, delegate
            {
                if (!string.IsNullOrEmpty(_menuWorkId)) DetachWorkTab(_menuWorkId);
            });
        }

        private void BuildSidebar()
        {
            _side = new Panel();
            _side.Name = "main.sidebar";
            _side.Dock = DockStyle.Left;
            _side.Width = _collapsed ? 58 : 212;
            _side.BackColor = Theme.SidebarBg;
            _side.AutoScroll = true;
            _side.Padding = new Padding(0, 0, 0, Theme.S2);
            Controls.Add(_side);

            _brandRow = new Panel();
            _brandRow.Height = 52;
            _brandRow.Dock = DockStyle.Top;
            _brandRow.BackColor = Theme.SidebarBg;
            _brandRow.Padding = new Padding(Theme.S3, 0, Theme.S2, 0);

            _brandLabel = new Label();
            _brandLabel.Name = "nav.brand";
            _brandLabel.Text = AppInfo.ProductName;
            _brandLabel.ForeColor = Theme.SidebarText;
            _brandLabel.Font = Theme.TitleFont;
            _brandLabel.AutoSize = false;
            _brandLabel.Dock = DockStyle.Fill;
            _brandLabel.TextAlign = ContentAlignment.MiddleLeft;
            _brandLabel.Visible = !_collapsed;

            _collapseBtn = new Button();
            _collapseBtn.Name = "nav.collapse";
            _collapseBtn.Text = _collapsed ? "»" : "«";
            _collapseBtn.AccessibleName = "Replier ou déplier la barre latérale";
            _collapseBtn.Width = 30;
            _collapseBtn.Dock = DockStyle.Right;
            _collapseBtn.FlatStyle = FlatStyle.Flat;
            _collapseBtn.FlatAppearance.BorderSize = 0;
            _collapseBtn.FlatAppearance.MouseOverBackColor = Theme.SidebarHover;
            _collapseBtn.BackColor = Theme.SidebarBg;
            _collapseBtn.ForeColor = Theme.SidebarMuted;
            _collapseBtn.Font = Theme.BodyBoldFont;
            _collapseBtn.Cursor = Cursors.Hand;
            _collapseBtn.Click += delegate { ToggleSidebar(); };
            _licTip.SetToolTip(_collapseBtn, "Replier / déplier le menu");

            _brandRow.Controls.Add(_brandLabel);
            _brandRow.Controls.Add(_collapseBtn);

            List<Control> items = new List<Control>();
            items.Add(_brandRow);

            for (int i = 0; i < _nav.Count; i++)
            {
                string key = _nav[i][0];
                string label = _nav[i][1];
                SidebarNavButton b = new SidebarNavButton(key, label, i < 9 ? ("Ctrl+" + (i + 1)) : "");
                b.Name = "nav." + key;
                b.AccessibleName = label;
                b.AccessibleDescription = "nav." + key;
                b.Height = 38;
                b.Collapsed = _collapsed;
                b.Click += delegate { NavTo(key); };
                _licTip.SetToolTip(b, i < 9 ? (label + " (Ctrl+" + (i + 1) + ")") : label);
                items.Add(b);
                _navButtons[key] = b;
            }
            Ui.Form(_side, items.ToArray());
        }

        private void ToggleSidebar()
        {
            _collapsed = !_collapsed;
            _side.Width = _collapsed ? 58 : 212;
            _brandLabel.Visible = !_collapsed;
            _collapseBtn.Text = _collapsed ? "»" : "«";
            foreach (KeyValuePair<string, SidebarNavButton> kv in _navButtons)
            {
                kv.Value.Collapsed = _collapsed;
                kv.Value.Invalidate();
            }
            Theme.SaveUserPref(Theme.Mode, _collapsed);
        }

        private void BuildHeader()
        {
            _header = new Panel();
            _header.Name = "main.header";
            _header.Dock = DockStyle.Top;
            _header.Height = 52;
            _header.Padding = new Padding(0, 6, 0, 6);
            _header.BackColor = Theme.Panel;
            _header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    e.Graphics.DrawLine(p, 0, _header.Height - 1, _header.Width, _header.Height - 1);
                }
            };

            _headerTitle = new Label();
            _headerTitle.Name = "header.title";
            _headerTitle.Text = "Aujourd'hui";
            _headerTitle.Dock = DockStyle.Left;
            _headerTitle.AutoSize = false;
            _headerTitle.MinimumSize = new Size(140, 0);
            _headerTitle.Padding = new Padding(Theme.S4, 0, Theme.S3, 0);
            _headerTitle.Font = Theme.TitleFont;
            _headerTitle.ForeColor = Theme.Text;
            _headerTitle.TextAlign = ContentAlignment.MiddleLeft;
            _headerTitle.TextChanged += delegate { UpdateHeaderTitleWidth(); };
            _headerTitle.FontChanged += delegate { UpdateHeaderTitleWidth(); };
            _header.Layout += delegate { UpdateHeaderTitleWidth(); };
            UpdateHeaderTitleWidth();

            FlowLayoutPanel rightBox = new FlowLayoutPanel();
            rightBox.Dock = DockStyle.Right;
            rightBox.FlowDirection = FlowDirection.RightToLeft;
            rightBox.WrapContents = false;
            rightBox.AutoSize = true;
            rightBox.BackColor = Theme.Panel;
            rightBox.Padding = new Padding(Theme.S2, 3, Theme.S3, 2);

            _userPill = new Label();
            _userPill.Name = "header.user";
            _userPill.Text = "??";
            _userPill.AccessibleName = "Utilisateur connecté";
            _userPill.AutoSize = false;
            _userPill.Size = new Size(34, 34);
            _userPill.BackColor = Theme.Primary;
            _userPill.ForeColor = Color.White;
            _userPill.Font = Theme.SmallBoldFont;
            _userPill.TextAlign = ContentAlignment.MiddleCenter;
            _userPill.Margin = new Padding(Theme.S2, 0, 0, 0);
            _userPill.Cursor = Cursors.Hand;
            _userPill.Click += delegate { LockNow(); };

            _searchBtn = FlatButton.SecondaryBtn("Rechercher…  Ctrl+K");
            _searchBtn.Name = "header.search";
            _searchBtn.IconKey = "search";
            _searchBtn.AccessibleName = "Recherche globale (Ctrl+K)";
            _searchBtn.Height = 34;
            _searchBtn.Margin = new Padding(Theme.S2, 0, 0, 0);
            _searchBtn.FitToText();
            _searchBtn.Click += delegate { ShowPalette(); };

            rightBox.Controls.Add(_userPill);
            rightBox.Controls.Add(_searchBtn);

            _workTabsHost = new FlowLayoutPanel();
            _workTabsHost.Name = "header.worktabs";
            _workTabsHost.Dock = DockStyle.Fill;
            _workTabsHost.FlowDirection = FlowDirection.LeftToRight;
            _workTabsHost.WrapContents = false;
            _workTabsHost.AutoScroll = false;
            _workTabsHost.BackColor = Theme.Panel;
            _workTabsHost.Padding = new Padding(Theme.S1, 4, Theme.S1, 2);

            _header.Controls.Add(_workTabsHost);
            _header.Controls.Add(_headerTitle);
            _header.Controls.Add(rightBox);
            Controls.Add(_header);
        }

        private void BuildStatusBar()
        {
            _statusBar = new TableLayoutPanel();
            _statusBar.Name = "main.statusbar";
            _statusBar.Dock = DockStyle.Bottom;
            _statusBar.AutoSize = true;
            _statusBar.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _statusBar.MinimumSize = new Size(0, 32);
            _statusBar.BackColor = Theme.Panel;
            _statusBar.ColumnCount = 6;
            _statusBar.RowCount = 1;
            _statusBar.Padding = new Padding(Theme.S2, 2, Theme.S2, 2);
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _statusBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _statusBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _statusBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Border, 1f))
                {
                    e.Graphics.DrawLine(p, 0, 0, _statusBar.Width, 0);
                }
            };
            Controls.Add(_statusBar);

            _licLabel = new Label();
            _licLabel.AutoSize = true;
            _licLabel.Anchor = AnchorStyles.Left;
            _licLabel.ForeColor = Theme.Text;
            _licLabel.TextAlign = ContentAlignment.MiddleLeft;
            _licLabel.Margin = new Padding(Theme.S1, 0, Theme.S3, 0);
            _licLabel.Font = Theme.SmallFont;

            _lockLabel = new Label();
            _lockLabel.AutoSize = true;
            _lockLabel.Anchor = AnchorStyles.Left;
            _lockLabel.TextAlign = ContentAlignment.MiddleLeft;
            _lockLabel.Margin = new Padding(0, 0, Theme.S2, 0);
            _lockLabel.Font = Theme.SmallFont;

            _askLock = FlatButton.SecondaryBtn("Demander la main");
            _askLock.Name = "status.asklock";
            _askLock.AccessibleName = "Demander la main en écriture";
            _askLock.Visible = false;
            _askLock.MinimumSize = new Size(0, 24);
            _askLock.Height = 26;
            _askLock.FitToText();
            _askLock.Anchor = AnchorStyles.Left;
            _askLock.Margin = new Padding(0, 0, Theme.S3, 0);
            _askLock.Click += delegate { AskForLock(); };

            _userLabel = new Label();
            _userLabel.AutoSize = true;
            _userLabel.Anchor = AnchorStyles.Left;
            _userLabel.ForeColor = Theme.Text;
            _userLabel.TextAlign = ContentAlignment.MiddleLeft;
            _userLabel.Margin = new Padding(0, 0, Theme.S3, 0);
            _userLabel.Font = Theme.SmallFont;

            _dataLabel = new Label();
            _dataLabel.AutoSize = true;
            _dataLabel.Anchor = AnchorStyles.Left;
            _dataLabel.TextAlign = ContentAlignment.MiddleLeft;
            _dataLabel.ForeColor = Theme.Muted;
            _dataLabel.Margin = new Padding(0, 0, Theme.S2, 0);
            _dataLabel.Font = Theme.SmallFont;

            _alertLabel = new Label();
            _alertLabel.Name = "status.alerts";
            _alertLabel.AutoSize = true;
            _alertLabel.Anchor = AnchorStyles.Right;
            _alertLabel.TextAlign = ContentAlignment.MiddleRight;
            _alertLabel.Margin = new Padding(Theme.S2, 0, Theme.S1, 0);
            _alertLabel.ForeColor = Theme.DangerText;
            _alertLabel.Font = Theme.SmallBoldFont;
            _alertLabel.Cursor = Cursors.Hand;
            _alertLabel.Click += delegate { NavTo("today"); };

            _statusBar.Controls.Add(_licLabel, 0, 0);
            _statusBar.Controls.Add(_lockLabel, 1, 0);
            _statusBar.Controls.Add(_askLock, 2, 0);
            _statusBar.Controls.Add(_userLabel, 3, 0);
            _statusBar.Controls.Add(_dataLabel, 4, 0);
            _statusBar.Controls.Add(_alertLabel, 5, 0);
        }

        // ---------------- navigation ----------------

        private void UpdateHeaderTitleWidth()
        {
            if (_headerTitle == null || _headerTitle.IsDisposed) return;
            Size need = TextRenderer.MeasureText(_headerTitle.Text ?? "", _headerTitle.Font,
                new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int w = Math.Max(140, need.Width + _headerTitle.Padding.Horizontal + 8);
            if (_headerTitle.Width != w) _headerTitle.Width = w;
        }

        public void NavTo(string key)
        {
            string label = "";
            for (int i = 0; i < _nav.Count; i++)
            {
                if (_nav[i][0] == key)
                {
                    label = _nav[i][1];
                    break;
                }
            }
            if (label.Length == 0) return;

            _currentPageKey = key;
            _activeWorkId = "";

            foreach (KeyValuePair<string, SidebarNavButton> kv in _navButtons)
            {
                kv.Value.Active = (kv.Key == key);
            }
            foreach (WorkTabEntry wt in _workTabs)
            {
                if (wt.Chip != null) wt.Chip.Active = false;
            }

            _headerTitle.Text = label;
            UpdateHeaderTitleWidth();
            UserControl page = EnsurePage(key);
            ShowContentControl(page);
            RefreshActive();
        }

        private UserControl EnsurePage(string key)
        {
            UserControl existing;
            if (_pages.TryGetValue(key, out existing) && existing != null) return existing;

            UserControl page = CreatePage(key);
            if (page == null) return null;
            page.Name = "page." + key;
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            TvForm.SyncAccessibleIds(page);
            _pages[key] = page;
            _contentHost.Controls.Add(page);
            return page;
        }

        private void ShowContentControl(Control target)
        {
            if (target == null) return;
            _contentHost.SuspendLayout();
            foreach (Control c in _contentHost.Controls)
            {
                if (!object.ReferenceEquals(c, target) && c.Visible) c.Visible = false;
            }
            if (target.Parent != _contentHost)
            {
                target.Dock = DockStyle.Fill;
                _contentHost.Controls.Add(target);
            }
            target.Visible = true;
            target.BringToFront();
            _contentHost.ResumeLayout(true);
        }

        private UserControl CreatePage(string key)
        {
            switch (key)
            {
                case "today": return new TodayPage();
                case "works":
                    WorkListPage w = new WorkListPage();
                    w.OpenWork += OpenWorkTab;
                    w.RequestQuickEntry += delegate { ShowQuickEntry(""); };
                    return w;
                case "prod":
                    ProductionPage p = new ProductionPage();
                    p.OpenWork += OpenWorkTab;
                    return p;
                case "recep":
                    ReceptionPage r = new ReceptionPage();
                    r.OpenWork += OpenWorkTab;
                    r.RequestQuickEntry += delegate(string prefill) { ShowQuickEntry(prefill); };
                    return r;
                case "clients":
                    ClientsPage cl = new ClientsPage();
                    cl.OpenWork += OpenWorkTab;
                    return cl;
                case "catalog": return new CatalogPage();
                case "materials":
                    MaterialsPage ma = new MaterialsPage();
                    ma.OpenWork += OpenWorkTab;
                    return ma;
                case "delivery":
                    DeliveryPage de = new DeliveryPage();
                    de.OpenWork += OpenWorkTab;
                    return de;
                case "billing": return new BillingPage();
                case "stats": return new StatsPage();
                case "exchange":
                    ExchangePage ex = new ExchangePage();
                    ex.OpenWork += OpenWorkTab;
                    return ex;
                case "settings": return new SettingsPage();
            }
            return null;
        }

        // ---------------- onglets de travail ----------------

        public void OpenWorkTab(Travail t)
        {
            if (t == null) return;
            for (int i = 0; i < _workTabs.Count; i++)
            {
                if (_workTabs[i].Id == t.Id)
                {
                    ActivateWorkTab(t.Id);
                    return;
                }
            }
            WorkForm wf = new WorkForm(t.Id);
            wf.Dock = DockStyle.Fill;
            wf.Visible = false;
            wf.OpenWork += OpenWorkTab;
            _contentHost.Controls.Add(wf);

            WorkTabEntry entry = new WorkTabEntry();
            entry.Id = t.Id;
            entry.Numero = t.Numero;
            entry.Form = wf;

            WorkTabChip chip = new WorkTabChip(t.Id, t.Numero);
            chip.Name = "worktab." + t.Id;
            chip.AccessibleName = "Onglet travail " + t.Numero;
            chip.Activated += delegate { ActivateWorkTab(entry.Id); };
            chip.CloseRequested += delegate { CloseWorkTab(entry.Id); };
            chip.DetachRequested += delegate { DetachWorkTab(entry.Id); };
            chip.ContextRequested += delegate(Point screenPt)
            {
                _menuWorkId = entry.Id;
                _tabMenu.Show(screenPt);
            };
            entry.Chip = chip;

            _workTabs.Add(entry);
            _workTabIds.Add(t.Id);
            _workTabsHost.Controls.Add(chip);
            ActivateWorkTab(t.Id);
        }

        private void ActivateWorkTab(string travailId)
        {
            WorkTabEntry target = null;
            foreach (WorkTabEntry wt in _workTabs)
            {
                bool match = wt.Id == travailId;
                if (wt.Chip != null) wt.Chip.Active = match;
                if (match) target = wt;
            }
            if (target == null) return;

            _activeWorkId = target.Id;
            foreach (KeyValuePair<string, SidebarNavButton> kv in _navButtons)
            {
                kv.Value.Active = false;
            }
            _headerTitle.Text = "Travail " + target.Numero;
            UpdateHeaderTitleWidth();
            ShowContentControl(target.Form);
            RefreshActive();
        }

        public void OpenWorkByNumero(string numero)
        {
            Travail t = Store.GetTravailByNumero(numero.Trim());
            if (t == null) { Ui.Error(this, "Travail " + numero + " introuvable."); return; }
            OpenWorkTab(t);
        }

        private void CloseWorkTab(string travailId)
        {
            for (int i = 0; i < _workTabs.Count; i++)
            {
                if (_workTabs[i].Id != travailId) continue;
                WorkTabEntry wt = _workTabs[i];
                _lastClosed = wt.Id;
                _workTabs.RemoveAt(i);
                _workTabIds.Remove(wt.Id);
                if (wt.Chip != null)
                {
                    _workTabsHost.Controls.Remove(wt.Chip);
                    wt.Chip.Dispose();
                }
                if (wt.Form != null)
                {
                    _contentHost.Controls.Remove(wt.Form);
                    wt.Form.Dispose();
                }
                if (_activeWorkId == wt.Id)
                {
                    if (_workTabs.Count > 0)
                        ActivateWorkTab(_workTabs[Math.Min(i, _workTabs.Count - 1)].Id);
                    else
                        NavTo(_currentPageKey);
                }
                return;
            }
        }

        private void ReopenLastTab()
        {
            if (_lastClosed == null) return;
            Travail t = Store.GetTravail(_lastClosed);
            if (t != null) OpenWorkTab(t);
            _lastClosed = null;
        }

        private void DetachWorkTab(string travailId)
        {
            for (int i = 0; i < _workTabs.Count; i++)
            {
                if (_workTabs[i].Id != travailId) continue;
                WorkTabEntry wt = _workTabs[i];
                _workTabs.RemoveAt(i);
                _workTabIds.Remove(wt.Id);
                if (wt.Chip != null)
                {
                    _workTabsHost.Controls.Remove(wt.Chip);
                    wt.Chip.Dispose();
                }
                if (wt.Form != null)
                {
                    _contentHost.Controls.Remove(wt.Form);
                    wt.Form.Visible = true;
                }
                if (_activeWorkId == wt.Id)
                {
                    if (_workTabs.Count > 0) ActivateWorkTab(_workTabs[0].Id);
                    else NavTo(_currentPageKey);
                }
                DetachedWorkForm f = new DetachedWorkForm(wt.Form, wt.Id, this);
                f.Show(this);
                return;
            }
        }

        public void Reattach(WorkForm wf, string travailId)
        {
            OpenWorkTab(Store.GetTravail(travailId));
            if (wf != null && !wf.IsDisposed) wf.Dispose();
        }

        private void RefreshActive()
        {
            if (!string.IsNullOrEmpty(_activeWorkId))
            {
                foreach (WorkTabEntry wt in _workTabs)
                {
                    if (wt.Id == _activeWorkId && wt.Form != null)
                    {
                        wt.Form.RefreshAll();
                        TvForm.SyncAccessibleIds(wt.Form);
                        return;
                    }
                }
            }
            UserControl page;
            if (_pages.TryGetValue(_currentPageKey, out page) && page != null)
            {
                try
                {
                    page.GetType().InvokeMember("RefreshData",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.InvokeMethod,
                        null, page, null);
                }
                catch { }
                TvForm.SyncAccessibleIds(page);
            }
        }

        // ---------------- thème dynamique ----------------

        private void OnThemeChanged()
        {
            if (_closing || IsDisposed || Disposing) return;
            ApplyThemeToShell();
        }

        private void ApplyThemeToShell()
        {
            Theme.ApplyToTree(this);
            foreach (KeyValuePair<string, UserControl> kv in _pages)
            {
                if (kv.Value == null || kv.Value.IsDisposed) continue;
                if (kv.Key == "today" && kv.Value is TodayPage)
                {
                    ((TodayPage)kv.Value).RefreshData();
                }
                Theme.ApplyToTree(kv.Value);
            }
            foreach (WorkTabEntry wt in _workTabs)
            {
                if (wt.Form != null && !wt.Form.IsDisposed)
                {
                    wt.Form.RefreshAll();
                    Theme.ApplyToTree(wt.Form);
                }
                if (wt.Chip != null && !wt.Chip.IsDisposed) wt.Chip.Invalidate();
            }
            foreach (Form f in OwnedForms)
            {
                if (f != null && !f.IsDisposed)
                {
                    f.BackColor = Theme.Bg;
                    Theme.ApplyToTree(f);
                }
            }
            UpdateHeaderTitleWidth();
            UpdateStatus();
            Invalidate(true);
        }

        // ---------------- raccourcis ----------------

        public bool HandleShortcutForTest(Keys keyData)
        {
            return ProcessShellKeyData(keyData);
        }

        private void ShellKeys(object sender, KeyEventArgs e)
        {
            if (ProcessShellKeyData(e.KeyData))
            {
                e.Handled = true;
            }
        }

        private bool ProcessShellKeyData(Keys keyData)
        {
            Keys modifiers = keyData & Keys.Modifiers;
            Keys code = keyData & Keys.KeyCode;
            bool ctrl = modifiers == Keys.Control;
            bool ctrlShift = modifiers == (Keys.Control | Keys.Shift);

            // Ctrl+1..9 : accès direct aux 9 premiers modules
            if (ctrl && ((code >= Keys.D1 && code <= Keys.D9) || (code >= Keys.NumPad1 && code <= Keys.NumPad9)))
            {
                int idx = (code >= Keys.NumPad1 && code <= Keys.NumPad9)
                    ? (code - Keys.NumPad1)
                    : (code - Keys.D1);
                if (idx >= 0 && idx < _nav.Count)
                {
                    NavTo(_nav[idx][0]);
                    return true;
                }
            }

            if (ctrl && code == Keys.N) { ShowQuickEntry(""); return true; }
            if (ctrl && code == Keys.K) { ShowPalette(); return true; }
            if (modifiers == Keys.Control && code == Keys.Tab)
            {
                CycleNextOrPrev(false);
                return true;
            }
            if (ctrlShift && code == Keys.Tab)
            {
                CycleNextOrPrev(true);
                return true;
            }
            if (ctrl && code == Keys.W)
            {
                if (!string.IsNullOrEmpty(_activeWorkId)) CloseWorkTab(_activeWorkId);
                return true;
            }
            if (ctrlShift && code == Keys.T) { ReopenLastTab(); return true; }
            if (ctrl && code == Keys.Z) { DoUndo(); return true; }
            if (ctrl && code == Keys.M) { NavTo("prod"); return true; }
            if (ctrl && code == Keys.L) { NavTo("materials"); return true; }
            if (ctrl && code == Keys.F)
            {
                NavTo("works");
                UserControl page;
                if (_pages.TryGetValue("works", out page) && page is WorkListPage) ((WorkListPage)page).FocusSearch();
                return true;
            }
            if (ctrl && code == Keys.Oemcomma) { NavTo("settings"); return true; }
            if (modifiers == Keys.None && code == Keys.F5) { RefreshActive(); UpdateStatus(); return true; }
            if (modifiers == Keys.None && code == Keys.F11)
            {
                if (WindowState != FormWindowState.Maximized)
                {
                    WindowState = FormWindowState.Maximized;
                    FormBorderStyle = FormBorderStyle.None;
                }
                else
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    WindowState = FormWindowState.Normal;
                }
                return true;
            }
            if (modifiers == Keys.None && code == Keys.F1) { ShowHelp(); return true; }
            if (ctrl && code == Keys.P)
            {
                if (!string.IsNullOrEmpty(_activeWorkId))
                {
                    foreach (WorkTabEntry wt in _workTabs)
                    {
                        if (wt.Id == _activeWorkId && wt.Form != null) { wt.Form.PrintDefault(); break; }
                    }
                }
                return true;
            }
            if (modifiers == Keys.None && code == Keys.Escape && !string.IsNullOrEmpty(_activeWorkId))
            {
                CloseWorkTab(_activeWorkId);
                return true;
            }
            return false;
        }

        private void CycleNextOrPrev(bool prev)
        {
            if (_workTabs.Count > 0 && !string.IsNullOrEmpty(_activeWorkId))
            {
                int cur = -1;
                for (int i = 0; i < _workTabs.Count; i++)
                {
                    if (_workTabs[i].Id == _activeWorkId) { cur = i; break; }
                }
                int next = prev
                    ? (cur <= 0 ? -1 : cur - 1)
                    : (cur + 1 >= _workTabs.Count ? -1 : cur + 1);
                if (next >= 0) { ActivateWorkTab(_workTabs[next].Id); return; }
                NavTo(_currentPageKey);
                return;
            }
            int navIdx = 0;
            for (int i = 0; i < _nav.Count; i++)
            {
                if (_nav[i][0] == _currentPageKey) { navIdx = i; break; }
            }
            int nextNav = prev ? (navIdx + _nav.Count - 1) % _nav.Count : (navIdx + 1) % _nav.Count;
            NavTo(_nav[nextNav][0]);
        }

        public void ShowQuickEntry(string prefill)
        {
            QuickEntryDialog.Run(this, prefill, delegate(Travail t) { OpenWorkTab(t); });
            RefreshActive();
        }

        public void ShowPalette()
        {
            CommandPalette.Run(this, this);
        }

        public void ShowHelp()
        {
            Ui.Info(this,
                "Raccourcis :\r\n" +
                "  Ctrl+1..9 : accéder directement aux modules\r\n" +
                "  Ctrl+N : saisie rapide d'un travail\r\n" +
                "  Ctrl+K : palette de commandes et recherche globale\r\n" +
                "  Ctrl+F : recherche travaux\r\n" +
                "  Ctrl+M : ma file (production)\r\n" +
                "  Ctrl+L : saisie de lot (scan)\r\n" +
                "  Ctrl+Z : annuler le dernier changement de statut\r\n" +
                "  Ctrl+P : imprimer la fiche courante\r\n" +
                "  Ctrl+Tab / Ctrl+Maj+Tab : onglets\r\n" +
                "  Ctrl+W : fermer l'onglet - Ctrl+Maj+T : rouvrir\r\n" +
                "  F5 : rafraîchir - F11 : plein écran - Ctrl+, : paramètres\r\n" +
                "  Glisser un onglet de travail hors de la fenêtre le détache.\r\n" +
                "La liste complète figure dans docs/raccourcis.md.");
        }

        private void DoUndo()
        {
            try
            {
                if (!Store.CanUndo()) { Ui.ToastInfo("Rien à annuler."); return; }
                string desc = Store.UndoDescription();
                if (!Ui.Confirm(this, "Annuler ?", desc, false)) return;
                Store.Undo();
                Ui.Notify("Annulé : " + desc);
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
            RefreshActive();
        }

        // ---------------- barre d'état / maintenance ----------------

        private static string ComputeInitials(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return "ET";
            string[] parts = displayName.Trim().Split(new char[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "ET";
            if (parts.Length == 1)
                return parts[0].Length >= 2 ? parts[0].Substring(0, 2).ToUpperInvariant() : parts[0].ToUpperInvariant();
            return (parts[0].Substring(0, 1) + parts[parts.Length - 1].Substring(0, 1)).ToUpperInvariant();
        }

        public void UpdateStatus()
        {
            if (_licLabel == null) return;
            _licLabel.Text = LicenseState.StatusText();
            _licLabel.ForeColor = LicenseState.ReadOnly ? Theme.DangerText : Theme.OkText;
            if (_licTip != null) _licTip.SetToolTip(_licLabel, LicenseState.StatusDetail());

            bool writer = NasLock.IsWriter && !LicenseState.ClockAhead;
            _lockLabel.Text = writer
                ? "Poste écrivain"
                : (LicenseState.ClockAhead ? "Poste lecteur (horloge en avance)" : "Lecture seule (autre poste)");
            _lockLabel.ForeColor = writer ? Theme.OkText : Theme.WarnText;
            _askLock.Visible = !writer && !LicenseState.ClockAhead;

            if (Store.CurrentUser != null)
            {
                string full = Store.CurrentUser.DisplayName + " - " + Store.RoleLabel(Store.CurrentUser.Role);
                _userLabel.Text = full;
                _userLabel.ForeColor = Theme.Text;
                if (_userPill != null)
                {
                    _userPill.Text = ComputeInitials(Store.CurrentUser.DisplayName);
                    _userPill.AccessibleName = "Utilisateur : " + full;
                    if (_licTip != null) _licTip.SetToolTip(_userPill, full + " (cliquer pour verrouiller)");
                }
            }
            string dir = (Store.DataDir ?? "").TrimEnd('\\', '/');
            string leaf = dir.Length > 0 ? System.IO.Path.GetFileName(dir) : "";
            _dataLabel.Text = leaf.Length > 0 ? ("Données : " + leaf) : dir;
            _dataLabel.ForeColor = Theme.Muted;
            if (_licTip != null && dir.Length > 0) _licTip.SetToolTip(_dataLabel, Store.DataDir);
            System.Collections.Generic.List<string> snapshot = Store.GetAlertsSnapshot();
            int alerts = snapshot.Count;
            _alertLabel.Text = alerts > 0 ? alerts + " alerte(s)" : "";
            _alertLabel.ForeColor = Theme.DangerText;
            if (_licTip != null)
            {
                _licTip.SetToolTip(_alertLabel, alerts > 0
                    ? string.Join("\n", snapshot.ToArray())
                    : "");
            }
        }

        private void AskForLock()
        {
            if (LicenseState.ClockAhead)
            {
                Ui.Error(this, LicenseState.ClockAheadMessage);
                UpdateStatus();
                return;
            }
            string reason;
            if (NasLock.Acquire(out reason))
            {
                Store.WritesBlocked = false;
                Store.WritesBlockedReason = "";
                Store.RemoveAlertsContaining("verrou");
                Ui.Notify("Verrou récupéré : ce poste est maintenant écrivain.");
            }
            else
            {
                Ui.Error(this, "Verrou indisponible : " + reason + "\r\nLe détenteur doit fermer Établi ou attendre l'expiration (2 min).");
            }
            UpdateStatus();
        }

        private void Housekeeping(object sender, EventArgs e)
        {
            if (_closing || IsDisposed || Disposing) return;
            try
            {
                LicenseState.TouchLastSeen();
                if (NasLock.IsWriter && !LicenseState.ClockAhead)
                {
                    if (!NasLock.EnsureStillWriter())
                    {
                        Store.Alert("Verrou d'écriture perdu : passage en lecture seule.");
                        Ui.Error(this, "Verrou d'écriture perdu : ce poste passe en lecture seule. Utilisez « Demander la main ».");
                    }
                    else
                    {
                        BackupEngine.MaybeScheduled(Clock.Now());
                        Store.IngestPending();
                    }
                }
            }
            catch { }
            if (_closing || IsDisposed || Disposing) return;
            UpdateStatus();
            if (string.IsNullOrEmpty(_activeWorkId) && _currentPageKey == "today")
            {
                RefreshActive();
            }
        }

        private void OnAfterRestore()
        {
            if (_closing || IsDisposed || Disposing) return;
            try
            {
                foreach (Form f in OwnedForms)
                {
                    if (f is DetachedWorkForm) f.Close();
                }
                for (int i = _workTabs.Count - 1; i >= 0; i--)
                {
                    CloseWorkTab(_workTabs[i].Id);
                }
                _workTabIds.Clear();
                _lastClosed = null;
                LicenseState.Evaluate();
                foreach (KeyValuePair<string, UserControl> kv in _pages)
                {
                    if (kv.Value == null) continue;
                    try
                    {
                        kv.Value.GetType().InvokeMember("RefreshData",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.InvokeMethod,
                            null, kv.Value, null);
                    }
                    catch { }
                }
                UpdateStatus();
                if (Store.CurrentUser == null)
                {
                    using (LoginForm login = new LoginForm(false))
                    {
                        if (login.ShowDialog(this) != DialogResult.OK || login.Authenticated == null)
                        {
                            Close();
                            return;
                        }
                    }
                    UpdateStatus();
                }
                RefreshActive();
            }
            catch { }
        }

        public void LockNow()
        {
            if (_closing || IsDisposed || Disposing) return;
            _lastInput = DateTime.Now;
            using (LoginForm lockDlg = new LoginForm(true))
            {
                lockDlg.ShowDialog(this);
            }
            UpdateStatus();
        }

        private void CheckIdle()
        {
            if (_closing || IsDisposed || Disposing || Store.CurrentUser == null) return;
            int minutes = Store.Data.Settings.SessionLockMinutes;
            if (minutes <= 0) minutes = 15;
            if (DateTime.Now - _lastInput > TimeSpan.FromMinutes(minutes))
            {
                _lastInput = DateTime.Now;
                using (LoginForm lockDlg = new LoginForm(true))
                {
                    lockDlg.ShowDialog(this);
                }
                if (!_closing && !IsDisposed) UpdateStatus();
            }
        }

        private void StopRuntimeHooks()
        {
            _closing = true;
            BackupEngine.AfterRestore -= OnAfterRestore;
            Theme.ThemeChanged -= OnThemeChanged;
            if (_idleFilter != null)
            {
                try { Application.RemoveMessageFilter(_idleFilter); } catch { }
                _idleFilter = null;
            }
            DisposeTimer(ref _timer);
            DisposeTimer(ref _idleTimer);
        }

        private void OnClosingForm(object sender, FormClosingEventArgs e)
        {
            if (_closing) return;
            StopRuntimeHooks();
            try
            {
                if (Store.CurrentUser != null && !Store.UnreadableContainer && !LicenseState.ClockAhead)
                {
                    Store.SetWorkspace(Store.CurrentUser.Id, _workTabIds, "");
                }
                NasLock.Release();
                Store.CleanupTempFiles();
            }
            catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopRuntimeHooks();
                if (_licTip != null)
                {
                    try { _licTip.Dispose(); } catch { }
                    _licTip = null;
                }
                if (_tabMenu != null)
                {
                    try { _tabMenu.Dispose(); } catch { }
                    _tabMenu = null;
                }
                foreach (WorkTabEntry wt in _workTabs)
                {
                    if (wt.Form != null && !wt.Form.IsDisposed)
                    {
                        try { wt.Form.Dispose(); } catch { }
                    }
                    if (wt.Chip != null && !wt.Chip.IsDisposed)
                    {
                        try { wt.Chip.Dispose(); } catch { }
                    }
                }
                _workTabs.Clear();
                foreach (KeyValuePair<string, UserControl> kv in _pages)
                {
                    if (kv.Value != null && !kv.Value.IsDisposed)
                    {
                        try { kv.Value.Dispose(); } catch { }
                    }
                }
                _pages.Clear();
            }
            base.Dispose(disposing);
        }

        private void RestoreWorkspace()
        {
            if (Store.CurrentUser == null) return;
            try
            {
                WorkspaceState ws = Store.GetWorkspace(Store.CurrentUser.Id);
                if (ws == null) return;
                foreach (string id in ws.OpenTabs)
                {
                    Travail t = Store.GetTravail(id);
                    if (t != null) OpenWorkTab(t);
                }
            }
            catch { }
        }

        // ---------------- barre latérale owner-drawn ----------------

        private sealed class SidebarNavButton : Button
        {
            public string NavKey { get; private set; }
            public string LabelText { get; private set; }
            public string ShortcutHint { get; private set; }

            private bool _active;
            private bool _collapsed;
            private bool _hover;
            private bool _focused;

            public bool Active
            {
                get { return _active; }
                set { if (_active != value) { _active = value; Invalidate(); } }
            }

            public bool Collapsed
            {
                get { return _collapsed; }
                set { if (_collapsed != value) { _collapsed = value; Invalidate(); } }
            }

            public SidebarNavButton(string key, string label, string shortcutHint)
            {
                NavKey = key;
                LabelText = label;
                ShortcutHint = shortcutHint ?? "";
                Text = label;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                BackColor = Theme.SidebarBg;
                ForeColor = Theme.SidebarText;
                Font = Theme.BodyFont;
                Cursor = Cursors.Hand;
                Margin = new Padding(0);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnGotFocus(EventArgs e) { _focused = true; Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { _focused = false; Invalidate(); base.OnLostFocus(e); }

            private float ResolveScaleFactor()
            {
                float fScale = (Font != null && Font.Size > 0f) ? (Font.Size / 9.5f) : 1.0f;
                float pxScale = Theme.Px(this, 100) / 100.0f;
                float hScale = Height > 0 ? (Height / 38.0f) : 1.0f;
                float s = Math.Max(1.0f, Math.Max(fScale, pxScale));
                if (hScale > s) s = hScale;
                return s;
            }

            public void ComputeLayoutMetrics(out int iconSize, out Rectangle textRect, out Rectangle hintRect, out Font hintFont)
            {
                float scale = ResolveScaleFactor();
                float fontScale = (Font != null && Font.Size > 0f) ? (Font.Size / 9.5f) : 1.0f;
                iconSize = Math.Max(16, (int)Math.Round(16.0f * scale));
                hintFont = Math.Abs(fontScale - 1.0f) > 0.02f
                    ? Theme.FontOf(8.5f * fontScale, FontStyle.Regular)
                    : Theme.SmallFont;

                int padLeft = (int)Math.Round(14.0f * scale);
                int gapIcon = (int)Math.Round(8.0f * scale);
                int padRight = (int)Math.Round(8.0f * scale);
                int gapHint = (int)Math.Round(6.0f * scale);
                int txtX = padLeft + iconSize + gapIcon;

                if (string.IsNullOrEmpty(ShortcutHint) || _collapsed || Width < (int)Math.Round(150.0f * scale))
                {
                    hintRect = Rectangle.Empty;
                    textRect = new Rectangle(txtX, 0, Math.Max(10, Width - txtX - padRight), Height);
                    return;
                }

                Size hintNeed = TextRenderer.MeasureText(ShortcutHint, hintFont,
                    new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                int hintW = hintNeed.Width + Math.Max(4, (int)Math.Round(4.0f * scale));
                int hintX = Math.Max(txtX + gapHint + 10, Width - padRight - hintW);
                hintRect = new Rectangle(hintX, 0, Math.Max(hintW, Width - padRight - hintX), Height);
                int txtW = Math.Max(0, hintRect.Left - gapHint - txtX);
                if (txtX + txtW > hintRect.Left) txtW = Math.Max(0, hintRect.Left - txtX);
                textRect = new Rectangle(txtX, 0, txtW, Height);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                Color bg = _active ? Theme.SidebarActive : (_hover ? Theme.SidebarHover : Theme.SidebarBg);
                using (SolidBrush br = new SolidBrush(bg))
                {
                    g.FillRectangle(br, ClientRectangle);
                }

                // Barre d'accent active à gauche (x=0..4)
                if (_active)
                {
                    using (SolidBrush bar = new SolidBrush(Color.FromArgb(56, 189, 248)))
                    {
                        g.FillRectangle(bar, 0, 4, 4, Math.Max(4, Height - 8));
                    }
                }

                int iconSize;
                Rectangle txtR;
                Rectangle hintR;
                Font hintFont;
                ComputeLayoutMetrics(out iconSize, out txtR, out hintR, out hintFont);

                // Icône vectorielle GDI+ mise à l'échelle
                Color iconColor = _active ? Color.White : Theme.SidebarText;
                int padLeft = (int)Math.Round(14.0f * ResolveScaleFactor());
                int iy = Math.Max(4, (Height - iconSize) / 2);
                UiIcons.Draw(g, NavKey, new Rectangle(padLeft, iy, iconSize, iconSize), iconColor);

                if (!_collapsed)
                {
                    float fScale = (Font != null && Font.Size > 0f) ? (Font.Size / 9.5f) : 1.0f;
                    Font f = Math.Abs(fScale - 1.0f) > 0.02f
                        ? Theme.FontOf(9.5f * fScale, _active ? FontStyle.Bold : FontStyle.Regular)
                        : (_active ? Theme.BodyBoldFont : Theme.BodyFont);
                    TextRenderer.DrawText(g, LabelText, f, txtR, _active ? Color.White : Theme.SidebarText,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

                    if (!hintR.IsEmpty)
                    {
                        TextRenderer.DrawText(g, ShortcutHint, hintFont, hintR, Theme.SidebarMuted,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPadding);
                    }
                }

                if (_focused)
                {
                    using (Pen fp = new Pen(Theme.BorderFocus, 1.5f))
                    {
                        g.DrawRectangle(fp, 2, 2, Math.Max(4, Width - 5), Math.Max(4, Height - 5));
                    }
                }
            }
        }

        // ---------------- pastille d'onglet de travail ----------------

        private sealed class WorkTabChip : Control
        {
            public string TravailId { get; private set; }
            public string Numero { get; private set; }
            private bool _active;
            private bool _hover;
            private bool _hoverClose;
            private Point _dragStart;
            private bool _dragging;

            public event Action Activated;
            public event Action CloseRequested;
            public event Action DetachRequested;
            public event Action<Point> ContextRequested;

            public bool Active
            {
                get { return _active; }
                set { if (_active != value) { _active = value; Invalidate(); } }
            }

            public WorkTabChip(string id, string numero)
            {
                TravailId = id;
                Numero = numero ?? "";
                Text = Numero;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                Font = Theme.SmallBoldFont;
                Cursor = Cursors.Hand;
                Margin = new Padding(0, 0, Theme.S2, 0);
                Size sz = TextRenderer.MeasureText(Numero, Theme.SmallBoldFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                Size = new Size(Math.Max(92, sz.Width + 36), 30);
            }

            private Rectangle CloseRect()
            {
                return new Rectangle(Width - 22, (Height - 18) / 2, 18, 18);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button == MouseButtons.Left)
                {
                    if (CloseRect().Contains(e.Location))
                    {
                        if (CloseRequested != null) CloseRequested();
                        return;
                    }
                    _dragStart = e.Location;
                    _dragging = true;
                    if (Activated != null) Activated();
                }
                else if (e.Button == MouseButtons.Middle)
                {
                    if (CloseRequested != null) CloseRequested();
                }
                else if (e.Button == MouseButtons.Right)
                {
                    if (ContextRequested != null) ContextRequested(PointToScreen(e.Location));
                }
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                bool hc = CloseRect().Contains(e.Location);
                if (hc != _hoverClose) { _hoverClose = hc; Invalidate(); }
                if (_dragging && e.Button == MouseButtons.Left)
                {
                    if (Math.Abs(e.X - _dragStart.X) > 24 || Math.Abs(e.Y - _dragStart.Y) > 24)
                    {
                        _dragging = false;
                        if (DetachRequested != null) DetachRequested();
                    }
                }
            }

            protected override void OnMouseUp(MouseEventArgs e) { _dragging = false; base.OnMouseUp(e); }
            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; _hoverClose = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.Clear(Parent != null ? Parent.BackColor : Theme.Panel);

                Color bg = _active ? Theme.PrimaryLight : (_hover ? Theme.SecondaryHover : Theme.PanelAlt);
                Color bc = _active ? Theme.Primary : Theme.Border;
                Rectangle r = new Rectangle(1, 1, Math.Max(4, Width - 3), Math.Max(4, Height - 3));
                using (GraphicsPath path = Ui.RoundPath(r, Theme.RadiusControl))
                using (SolidBrush br = new SolidBrush(bg))
                using (Pen pen = new Pen(bc, _active ? 1.5f : 1f))
                {
                    g.FillPath(br, path);
                    g.DrawPath(pen, path);
                }

                Rectangle txtR = new Rectangle(8, 0, Math.Max(10, Width - 30), Height);
                TextRenderer.DrawText(g, Numero, Theme.SmallBoldFont, txtR, Theme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

                Rectangle cr = CloseRect();
                Color xCol = _hoverClose ? Theme.Danger : Theme.Muted;
                TextRenderer.DrawText(g, "×", Theme.SmallBoldFont, cr, xCol,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        // ---------------- filtre d'inactivité ----------------
        private class IdleFilter : IMessageFilter
        {
            private Action _ping;
            public IdleFilter(Action ping) { _ping = ping; }
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg >= 0x100 && m.Msg <= 0x108) _ping();
                else if (m.Msg >= 0x200 && m.Msg <= 0x20A) _ping();
                return false;
            }
        }
    }

    // ------------------------------------------------------------------
    // Fenêtre autonome pour un onglet de travail détaché (même Store).
    // ------------------------------------------------------------------
    public class DetachedWorkForm : TvForm
    {
        private WorkForm _wf;
        private string _id;
        private MainForm _owner;

        public DetachedWorkForm(WorkForm wf, string travailId, MainForm owner)
        {
            _wf = wf;
            _id = travailId;
            _owner = owner;
            Travail t = Store.GetTravail(travailId);
            Text = (t != null ? t.Numero : "Travail") + " - " + AppInfo.ProductName;
            ClientSize = new Size(1000, 720);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Height = 46;
            bar.FlowDirection = FlowDirection.LeftToRight;
            bar.Padding = new Padding(8, 6, 8, 6);
            bar.BackColor = Theme.Bg;
            FlatButton reattach = FlatButton.PrimaryBtn("Rattacher à la fenêtre principale");
            reattach.AccessibleName = "Rattacher à la fenêtre principale";
            reattach.Click += delegate { Close(); _owner.Reattach(_wf, _id); };
            bar.Controls.Add(reattach);

            Ui.Stack(this, _wf, new Control[] { bar }, null);
        }
    }
}
