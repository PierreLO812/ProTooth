// Établi — AGPL-3.0
// Coque principale : barre laterale etroite, onglets par module et par
// travail (detachables), barre d'etat licence/verrou, raccourcis clavier,
// palette de commandes, verrouillage de session.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Etabli
{
    public class MainForm : TvForm
    {
        private Panel _side;
        private TabControl _tabs;
        private Label _licLabel, _lockLabel, _userLabel, _dataLabel, _alertLabel;
        private ToolTip _licTip = new ToolTip();
        private FlatButton _askLock;
        private Dictionary<string, UserControl> _pages = new Dictionary<string, UserControl>();
        private Dictionary<string, Button> _navButtons = new Dictionary<string, Button>();
        private List<string[]> _nav = new List<string[]>();
        private List<string> _workTabIds = new List<string>();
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
        private ContextMenuStrip _tabMenu;
        private TabPage _menuTab;
        private Point _dragStart;
        private bool _draggingTab;

        public MainForm()
        {
            Text = AppInfo.ProductName;
            ClientSize = new Size(1300, 820);
            MinimumSize = new Size(1100, 700);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            BackColor = Theme.Bg;
            Icon = AppIcon.Load();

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

            BuildSidebar();
            BuildTabs();
            BuildStatusBar();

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
            _tabs.SelectedIndexChanged += delegate { ActivateCurrent(); };
            BackupEngine.AfterRestore += OnAfterRestore;

            // onglet Aujourd'hui au demarrage
            _tabs.SelectedIndex = 0;
            ActivateCurrent();
            UpdateStatus();
        }

        // ---------------- construction ----------------

        private void BuildSidebar()
        {
            _side = new Panel();
            _side.Dock = DockStyle.Left;
            _side.Width = 176;
            _side.BackColor = Theme.PrimaryDark;
            _side.AutoScroll = true;
            Controls.Add(_side);

            List<Control> items = new List<Control>();
            Label brand = new Label();
            brand.Name = "nav.brand";
            brand.Text = AppInfo.ProductName;
            brand.ForeColor = Color.White;
            brand.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            brand.AutoSize = false;
            brand.Height = 56;
            brand.TextAlign = ContentAlignment.MiddleCenter;
            items.Add(brand);

            for (int i = 0; i < _nav.Count; i++)
            {
                string key = _nav[i][0];
                string label = _nav[i][1];
                Button b = new Button();
                b.Name = "nav." + key;
                b.Text = "  " + label;
                b.Height = 40;
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Theme.Primary;
                b.BackColor = Theme.PrimaryDark;
                b.ForeColor = Color.White;
                b.Font = new Font("Segoe UI", 10f);
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.Cursor = Cursors.Hand;
                b.Click += delegate { NavTo(key); };
                items.Add(b);
                _navButtons[key] = b;
            }
            Ui.Form(_side, items.ToArray());
        }

        private void BuildTabs()
        {
            _tabs = new TabControl();
            _tabs.Name = "main.tabs";
            _tabs.Dock = DockStyle.Fill;
            _tabs.Font = new Font("Segoe UI", 9.5f);
            _tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            _tabs.Padding = new Point(16, 8);
            _tabs.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                using (SolidBrush back = new SolidBrush(selected ? Theme.Primary : Theme.PrimaryDark))
                {
                    e.Graphics.FillRectangle(back, e.Bounds);
                }
                TextRenderer.DrawText(e.Graphics, _tabs.TabPages[e.Index].Text,
                    new Font("Segoe UI", 9.5f, selected ? FontStyle.Bold : FontStyle.Regular),
                    e.Bounds, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };

            foreach (string[] entry in _nav)
            {
                TabPage tp = new TabPage(entry[1]);
                tp.Tag = entry[0];
                _tabs.TabPages.Add(tp);
            }

            _tabMenu = new ContextMenuStrip();
            _tabMenu.Items.Add("Fermer l'onglet (Ctrl+W)", null, delegate { if (_menuTab != null) CloseTab(_menuTab); });
            _tabMenu.Items.Add("Détacher dans une fenêtre", null, delegate { if (_menuTab != null) DetachTab(_menuTab); });

            _tabs.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    _dragStart = e.Location;
                    _draggingTab = true;
                }
            };
            _tabs.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (_draggingTab && e.Button == MouseButtons.Left)
                {
                    if (Math.Abs(e.X - _dragStart.X) > 24 || Math.Abs(e.Y - _dragStart.Y) > 24)
                    {
                        TabPage tp = TabAt(e.Location);
                        if (tp != null && tp.Tag is string && IsWorkTab(tp))
                        {
                            _draggingTab = false;
                            DetachTab(tp);
                        }
                    }
                }
            };
            _tabs.MouseUp += delegate { _draggingTab = false; };
            _tabs.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right)
                {
                    TabPage tp = TabAt(e.Location);
                    if (tp != null && IsWorkTab(tp))
                    {
                        _menuTab = tp;
                        _tabMenu.Show(_tabs, e.Location);
                    }
                }
            };
            Controls.Add(_tabs);
            _tabs.BringToFront();
        }

        private TabPage TabAt(Point p)
        {
            for (int i = 0; i < _tabs.TabPages.Count; i++)
            {
                if (_tabs.GetTabRect(i).Contains(p)) return _tabs.TabPages[i];
            }
            return null;
        }

        private bool IsWorkTab(TabPage tp)
        {
            return tp != null && tp.Tag != null && !(tp.Tag is string);
        }

        private void BuildStatusBar()
        {
            TableLayoutPanel bar = new TableLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 34;
            bar.BackColor = Theme.Panel;
            bar.ColumnCount = 6;
            bar.RowCount = 1;
            bar.Padding = new Padding(4, 0, 4, 0);
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14f));
            bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(bar);

            _licLabel = new Label();
            _licLabel.Dock = DockStyle.Fill;
            _licLabel.AutoSize = false;
            _licLabel.ForeColor = Theme.Text;
            _licLabel.TextAlign = ContentAlignment.MiddleLeft;
            _licLabel.Padding = new Padding(6, 0, 4, 0);
            _licLabel.Font = new Font("Segoe UI", 9f);

            _lockLabel = new Label();
            _lockLabel.Dock = DockStyle.Fill;
            _lockLabel.AutoSize = false;
            _lockLabel.TextAlign = ContentAlignment.MiddleLeft;
            _lockLabel.Font = new Font("Segoe UI", 9f);

            _askLock = FlatButton.SecondaryBtn("Demander la main");
            _askLock.Visible = false;
            _askLock.Margin = new Padding(2, 2, 2, 2);
            _askLock.Click += delegate { AskForLock(); };

            _userLabel = new Label();
            _userLabel.Dock = DockStyle.Fill;
            _userLabel.AutoSize = false;
            _userLabel.TextAlign = ContentAlignment.MiddleLeft;
            _userLabel.Font = new Font("Segoe UI", 9f);

            _alertLabel = new Label();
            _alertLabel.Dock = DockStyle.Fill;
            _alertLabel.AutoSize = false;
            _alertLabel.TextAlign = ContentAlignment.MiddleRight;
            _alertLabel.Padding = new Padding(0, 0, 6, 0);
            _alertLabel.ForeColor = Theme.Danger;
            _alertLabel.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

            _dataLabel = new Label();
            _dataLabel.Dock = DockStyle.Fill;
            _dataLabel.AutoSize = false;
            _dataLabel.TextAlign = ContentAlignment.MiddleLeft;
            _dataLabel.ForeColor = Theme.Muted;
            _dataLabel.Font = new Font("Segoe UI", 9f);

            bar.Controls.Add(_licLabel, 0, 0);
            bar.Controls.Add(_lockLabel, 1, 0);
            bar.Controls.Add(_askLock, 2, 0);
            bar.Controls.Add(_userLabel, 3, 0);
            bar.Controls.Add(_dataLabel, 4, 0);
            bar.Controls.Add(_alertLabel, 5, 0);
            _tabs.BringToFront();
        }

        // ---------------- navigation ----------------

        public void NavTo(string key)
        {
            for (int i = 0; i < _nav.Count; i++)
            {
                if (_nav[i][0] == key)
                {
                    if (_tabs.SelectedIndex != i) _tabs.SelectedIndex = i;
                    else ActivateCurrent();
                    return;
                }
            }
        }

        private void ActivateCurrent()
        {
            TabPage tp = _tabs.SelectedTab;
            if (tp == null) return;
            foreach (KeyValuePair<string, Button> kv in _navButtons)
            {
                kv.Value.BackColor = Theme.PrimaryDark;
            }
            if (tp.Tag is string)
            {
                string key = (string)tp.Tag;
                if (_navButtons.ContainsKey(key)) _navButtons[key].BackColor = Theme.Primary;
                EnsurePage(tp, key);
            }
            RefreshActive();
        }

        private void EnsurePage(TabPage tp, string key)
        {
            if (_pages.ContainsKey(key)) return;
            UserControl page = CreatePage(key);
            if (page == null) return;
            page.Name = "page." + key;
            TvForm.SyncAccessibleIds(page);
            _pages[key] = page;
            tp.Controls.Add(page);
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
            for (int i = _nav.Count; i < _tabs.TabPages.Count; i++)
            {
                TabPage tp = _tabs.TabPages[i];
                if ((string)tp.Tag == t.Id)
                {
                    _tabs.SelectedIndex = i;
                    RefreshActive();
                    return;
                }
            }
            TabPage page = new TabPage(t.Numero);
            page.Tag = t.Id;
            WorkForm wf = new WorkForm(t.Id);
            wf.OpenWork += OpenWorkTab;
            page.Controls.Add(wf);
            _tabs.TabPages.Add(page);
            _workTabIds.Add(t.Id);
            _tabs.SelectedIndex = _tabs.TabPages.Count - 1;
            RefreshActive();
        }

        public void OpenWorkByNumero(string numero)
        {
            Travail t = Store.GetTravailByNumero(numero.Trim());
            if (t == null) { Ui.NotifyError("Travail " + numero + " introuvable."); return; }
            OpenWorkTab(t);
        }

        private void CloseTab(TabPage tp)
        {
            if (!IsWorkTab(tp)) return;
            _lastClosed = (string)tp.Tag;
            _workTabIds.Remove(_lastClosed);
            _tabs.TabPages.Remove(tp);
        }

        private void ReopenLastTab()
        {
            if (_lastClosed == null) return;
            Travail t = Store.GetTravail(_lastClosed);
            if (t != null) OpenWorkTab(t);
            _lastClosed = null;
        }

        private void DetachTab(TabPage tp)
        {
            if (!IsWorkTab(tp)) return;
            string id = (string)tp.Tag;
            WorkForm wf = (WorkForm)tp.Controls[0];
            tp.Controls.Remove(wf);
            _tabs.TabPages.Remove(tp);
            _workTabIds.Remove(id);
            DetachedWorkForm f = new DetachedWorkForm(wf, id, this);
            f.Show(this);
        }

        public void Reattach(WorkForm wf, string travailId)
        {
            OpenWorkTab(Store.GetTravail(travailId));
            wf.Dispose();
        }

        private void RefreshActive()
        {
            TabPage tp = _tabs.SelectedTab;
            if (tp == null) return;
            if (tp.Tag is string)
            {
                string key = (string)tp.Tag;
                UserControl page;
                if (_pages.TryGetValue(key, out page) && page != null)
                {
                    try { page.GetType().InvokeMember("RefreshData",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.InvokeMethod,
                        null, page, null); }
                    catch { }
                }
            }
            else
            {
                WorkForm wf = tp.Controls.Count > 0 ? tp.Controls[0] as WorkForm : null;
                if (wf != null) wf.RefreshAll();
            }
        }

        // ---------------- raccourcis ----------------

        private void ShellKeys(object sender, KeyEventArgs e)
        {
            bool ctrl = e.Control && !e.Shift && !e.Alt;
            bool ctrlShift = e.Control && e.Shift && !e.Alt;
            if (ctrl && e.KeyCode == Keys.N) { ShowQuickEntry(""); e.Handled = true; }
            else if (ctrl && e.KeyCode == Keys.K) { ShowPalette(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.Tab)
            {
                int n = _tabs.TabPages.Count;
                _tabs.SelectedIndex = ctrlShift
                    ? (_tabs.SelectedIndex + n - 1) % n
                    : (_tabs.SelectedIndex + 1) % n;
                e.Handled = true;
            }
            else if (ctrl && e.KeyCode == Keys.W)
            {
                if (IsWorkTab(_tabs.SelectedTab)) CloseTab(_tabs.SelectedTab);
                e.Handled = true;
            }
            else if (ctrlShift && e.KeyCode == Keys.T) { ReopenLastTab(); e.Handled = true; }
            else if (ctrl && e.KeyCode == Keys.Z) { DoUndo(); e.Handled = true; }
            else if (ctrl && e.KeyCode == Keys.M) { NavTo("prod"); e.Handled = true; }
            else if (ctrl && e.KeyCode == Keys.L) { NavTo("materials"); e.Handled = true; }
            else if (ctrl && e.KeyCode == Keys.F)
            {
                NavTo("works");
                UserControl page;
                if (_pages.TryGetValue("works", out page) && page is WorkListPage) ((WorkListPage)page).FocusSearch();
                e.Handled = true;
            }
            else if (ctrl && e.KeyCode == Keys.Oemcomma) { NavTo("settings"); e.Handled = true; }
            else if (e.KeyCode == Keys.F5) { RefreshActive(); UpdateStatus(); e.Handled = true; }
            else if (e.KeyCode == Keys.F11)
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
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F1) { ShowHelp(); e.Handled = true; }
            else if (ctrl && e.KeyCode == Keys.P)
            {
                TabPage tp = _tabs.SelectedTab;
                if (IsWorkTab(tp) && tp.Controls.Count > 0) ((WorkForm)tp.Controls[0]).PrintDefault();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape && IsWorkTab(_tabs.SelectedTab))
            {
                CloseTab(_tabs.SelectedTab);
                e.Handled = true;
            }
        }

        public void ShowQuickEntry(string prefill)
        {
            QuickEntryDialog.Run(this, prefill, delegate(Travail t) { OpenWorkTab(t); RefreshActive(); });
        }

        public void ShowPalette()
        {
            CommandPalette.Run(this, this);
        }

        public void ShowHelp()
        {
            Ui.Info(this,
                "Raccourcis :\r\n" +
                "  Ctrl+N : saisie rapide d'un travail\r\n" +
                "  Ctrl+K : palette de commandes\r\n" +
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
                if (!Store.CanUndo()) { Ui.Notify("Rien à annuler."); return; }
                string desc = Store.UndoDescription();
                if (!Ui.Confirm(this, "Annuler ?", desc, false)) return;
                Store.Undo();
                Ui.Notify("Annulé : " + desc);
            }
            catch (Exception ex)
            {
                Ui.NotifyError(ex.Message);
            }
            RefreshActive();
        }

        // ---------------- barre d'etat / maintenance ----------------

        public void UpdateStatus()
        {
            if (_licLabel == null) return;
            _licLabel.Text = LicenseState.StatusText();
            _licLabel.ForeColor = LicenseState.ReadOnly ? Theme.Danger : Theme.Ok;
            if (_licTip != null) _licTip.SetToolTip(_licLabel, LicenseState.StatusDetail());
            bool writer = NasLock.IsWriter;
            _lockLabel.Text = writer ? "Poste écrivain" : "Lecture seule (verrou d'un autre poste)";
            _lockLabel.ForeColor = writer ? Theme.Ok : Theme.Warn;
            _askLock.Visible = !writer;
            if (Store.CurrentUser != null)
            {
                _userLabel.Text = Store.CurrentUser.DisplayName + " - " + Store.RoleLabel(Store.CurrentUser.Role);
            }
            _dataLabel.Text = Store.DataDir;
            int alerts = Store.UiAlerts != null ? Store.UiAlerts.Count : 0;
            _alertLabel.Text = alerts > 0 ? alerts + " alerte(s)" : "";
        }

        private void AskForLock()
        {
            string reason;
            if (NasLock.Acquire(out reason))
            {
                Ui.Notify("Verrou récupéré : ce poste est maintenant écrivain.");
            }
            else
            {
                Ui.NotifyError("Verrou indisponible : " + reason + "\r\nLe détenteur doit fermer Établi ou attendre l'expiration (2 min).");
            }
            UpdateStatus();
        }

        private void Housekeeping(object sender, EventArgs e)
        {
            if (_closing || IsDisposed || Disposing) return;
            try
            {
                LicenseState.TouchLastSeen();
                if (NasLock.IsWriter)
                {
                    if (!NasLock.EnsureStillWriter())
                    {
                        Store.Alert("Verrou d'écriture perdu : passage en lecture seule.");
                        Ui.NotifyError("Verrou d'écriture perdu : lecture seule. Utilisez « Demander la main ».");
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
            if (_tabs.SelectedTab != null && _tabs.SelectedTab.Tag is string && (string)_tabs.SelectedTab.Tag == "today")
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
                for (int i = _tabs.TabPages.Count - 1; i >= _nav.Count; i--)
                {
                    _tabs.TabPages.RemoveAt(i);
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
                if (Store.CurrentUser != null && !Store.UnreadableContainer)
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

        // ---------------- filtre d'inactivite ----------------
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
    // Fenetre autonome pour un onglet de travail detache (meme Store).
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
            reattach.Click += delegate { Close(); _owner.Reattach(_wf, _id); };
            bar.Controls.Add(reattach);

            Ui.Stack(this, _wf, new Control[] { bar }, null);
        }
    }
}
