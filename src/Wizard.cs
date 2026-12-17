// Établi — AGPL-3.0
// Connexion (compteur d'echecs, delai progressif), deverrouillage par
// phrase de recuperation, assistant de premier lancement (fiche labo,
// mot de passe maitre avec jauge, phrase de recuperation 12 mots
// montree une fois puis validee par retapage de 2 mots, dossier de
// donnees, catalogue d'exemple, premier utilisateur).
using System;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace Etabli
{
    // ------------------------------------------------------------------
    // Connexion / deverrouillage de session.
    // ------------------------------------------------------------------
    public class LoginForm : TvForm
    {
        private ComboBox _user;
        private TextBox _pass;
        private Label _error;
        private bool _lockMode;
        private System.Collections.Generic.List<User> _users;

        public User Authenticated;

        // lockMode = true : verrouillage de session (pas de sortie sans
        // re-authentification).
        public LoginForm(bool lockMode)
        {
            _lockMode = lockMode;
            Text = lockMode ? "Session verrouillée - " + AppInfo.ProductName : "Connexion - " + AppInfo.ProductName;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(460, 356);
            BackColor = Theme.Bg;
            Font = Theme.BodyFont;
            if (lockMode) ControlBox = false;
            KeyPreview = true;

            Panel header = new Panel();
            header.BackColor = Theme.Panel;
            header.Height = 58;
            header.Padding = new Padding(Theme.S5, Theme.S2, Theme.S5, Theme.S2);
            Label brand = new Label();
            brand.Text = AppInfo.ProductName;
            brand.Font = Theme.TitleFont;
            brand.ForeColor = Theme.Text;
            brand.BackColor = Theme.Panel;
            brand.AutoSize = false;
            brand.Height = 28;
            brand.TextAlign = ContentAlignment.MiddleCenter;
            Label subBrand = new Label();
            subBrand.Text = lockMode ? "Session verrouillée — saisissez votre mot de passe" : "Gestion locale de laboratoire de prothèse";
            subBrand.Font = Theme.SmallFont;
            subBrand.ForeColor = Theme.Muted;
            subBrand.BackColor = Theme.Panel;
            subBrand.AutoSize = false;
            subBrand.Height = 16;
            subBrand.TextAlign = ContentAlignment.MiddleCenter;
            Ui.Form(header, brand, subBrand);

            Panel body = new Panel();
            body.Padding = new Padding(Theme.S5, Theme.S4, Theme.S5, Theme.S2);
            body.BackColor = Theme.Bg;

            _user = Ui.Combo();
            _user.Name = "login.user";
            _user.AccessibleName = "Utilisateur";
            _users = new System.Collections.Generic.List<User>();
            foreach (User u in Store.Data.Users)
            {
                if (u.Actif)
                {
                    _users.Add(u);
                    _user.Items.Add(u.DisplayName + " (" + u.Login + ")");
                }
            }
            if (Store.CurrentUser != null)
            {
                for (int i = 0; i < _users.Count; i++)
                {
                    if (_users[i].Id == Store.CurrentUser.Id) _user.SelectedIndex = i;
                }
            }
            if (_user.SelectedIndex < 0 && _user.Items.Count > 0) _user.SelectedIndex = 0;
            _user.TabIndex = 0;

            _pass = Ui.Input();
            _pass.Name = "login.pass";
            _pass.AccessibleName = "Mot de passe";
            _pass.UseSystemPasswordChar = true;
            Ui.SetPlaceholder(_pass, "Mot de passe");
            _pass.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { TryLogin(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            _pass.TabIndex = 1;

            _error = new Label();
            _error.Name = "login.error";
            _error.Text = "";
            _error.AutoSize = false;
            _error.Height = 36;
            _error.Font = Theme.SmallFont;
            _error.ForeColor = Theme.Danger;
            _error.Padding = new Padding(0, 4, 0, 0);

            Panel card = Ui.Card();
            card.Padding = new Padding(Theme.S4, Theme.S3, Theme.S4, Theme.S2);
            card.Height = 204;
            Ui.Form(card,
                Ui.Field("Utilisateur", _user),
                Ui.Field("Mot de passe", _pass),
                _error);
            Ui.Form(body, card);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Height = 52;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(Theme.S4, Theme.S2, Theme.S4, Theme.S2);
            row.BackColor = Theme.Bg;
            FlatButton ok = FlatButton.PrimaryBtn("Ouvrir la session");
            ok.Name = "login.ok";
            ok.Click += delegate { TryLogin(); };
            row.Controls.Add(ok);
            if (!lockMode)
            {
                FlatButton quit = FlatButton.SecondaryBtn("Quitter");
                quit.Name = "login.quit";
                quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
                row.Controls.Add(quit);
            }

            Ui.Stack(this, body, new Control[] { header }, new Control[] { row });

            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && !_lockMode) { DialogResult = DialogResult.Cancel; Close(); } };
            ActiveControl = _pass;
        }

        private void TryLogin()
        {
            if (_user.SelectedIndex < 0 || _user.SelectedIndex >= _users.Count)
            {
                _error.Text = "Aucun utilisateur sélectionné.";
                return;
            }
            User u = _users[_user.SelectedIndex];
            try
            {
                User connected = Store.Login(u.Login, _pass.Text);
                Authenticated = connected;
                _pass.Text = "";
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                _error.Text = ex.Message;
                _pass.SelectAll();
                _pass.Focus();
            }
        }
    }

    // ------------------------------------------------------------------
    // Deverrouillage par phrase de recuperation (12 mots) quand DPAPI
    // n'est pas disponible (autre poste, autre compte).
    // ------------------------------------------------------------------
    public class PassphrasePrompt : TvForm
    {
        private TextBox _input;
        private Label _error;

        public bool Unlocked;

        public PassphrasePrompt()
        {
            Text = "Récupération - " + AppInfo.ProductName;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(560, 340);
            BackColor = Theme.Bg;
            Font = Theme.BodyFont;

            Panel body = new Panel();
            body.Padding = new Padding(Theme.S5, Theme.S4, Theme.S5, Theme.S2);
            body.BackColor = Theme.Bg;

            Label msg = new Label();
            msg.Text = "La clé de ce poste n'est pas lisible (autre ordinateur ou autre session Windows).\r\n" +
                "Saisissez la phrase de récupération de 12 mots notée lors du premier lancement.";
            msg.AutoSize = false;
            msg.Height = 58;
            msg.Font = Theme.BodyFont;
            msg.ForeColor = Theme.Muted;

            _input = new TextBox();
            _input.Name = "passphrase.input";
            _input.AccessibleName = "Phrase de récupération";
            _input.Multiline = true;
            _input.Height = 80;
            _input.Font = Theme.MonoFont;
            _input.BackColor = Theme.Panel;
            _input.ForeColor = Theme.Text;
            UiFieldBox inputBox = Ui.FieldBox(_input, 0);

            _error = new Label();
            _error.Text = "";
            _error.AutoSize = false;
            _error.Height = 32;
            _error.Font = Theme.SmallFont;
            _error.ForeColor = Theme.Danger;
            _error.Padding = new Padding(0, 6, 0, 0);

            Panel card = Ui.Card();
            card.Padding = new Padding(Theme.S4);
            card.Height = 228;
            Ui.Form(card, msg, inputBox, _error);
            Ui.Form(body, card);

            FlowLayoutPanel row = new FlowLayoutPanel();
            row.Height = 52;
            row.FlowDirection = FlowDirection.RightToLeft;
            row.Padding = new Padding(Theme.S4, Theme.S2, Theme.S4, Theme.S2);
            row.BackColor = Theme.Bg;
            FlatButton ok = FlatButton.PrimaryBtn("Déverrouiller");
            ok.Name = "passphrase.ok";
            ok.Click += delegate { TryUnlock(); };
            FlatButton quit = FlatButton.SecondaryBtn("Quitter");
            quit.Name = "passphrase.quit";
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(quit);

            Ui.Stack(this, body, null, new Control[] { row });
            ActiveControl = _input;
        }

        private void TryUnlock()
        {
            if (Vault.UnlockWithPassphrase(Store.DataDir, _input.Text))
            {
                Unlocked = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _error.Text = "Phrase incorrecte.";
                _input.SelectAll();
            }
        }
    }

    // ------------------------------------------------------------------
    // Barre de progression visuelle 6 étapes de l'assistant.
    // ------------------------------------------------------------------
    internal sealed class WizardStepper : Panel
    {
        private static readonly string[] StepLabels = new string[]
        {
            "Dossier", "Laboratoire", "Gérant", "Phrase", "Validation", "Options"
        };

        private int _currentStep;

        public WizardStepper()
        {
            Name = "wiz.stepper";
            Height = 52;
            BackColor = Theme.Panel;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void SetStep(int step)
        {
            _currentStep = step;
            AccessibleName = "Étape " + (step + 1) + " sur " + StepLabels.Length + " : " +
                (step >= 0 && step < StepLabels.Length ? StepLabels[step] : "");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int n = StepLabels.Length;
            float sc = Math.Max(1.0f, Height / 52.0f);
            int r = Math.Max(8, (int)Math.Round(10 * sc));
            int padX = Math.Max((int)Math.Round(48 * sc), Width / 13);
            int availW = Math.Max(120, Width - padX * 2);
            int stepW = availW / Math.Max(1, n - 1);
            int circleY = Math.Max(r + 4, (int)Math.Round(15 * sc));

            using (Pen baseLine = new Pen(Theme.Border, 2f * sc))
            using (Pen doneLine = new Pen(Theme.Ok, 2f * sc))
            {
                for (int i = 0; i < n - 1; i++)
                {
                    int x1 = padX + i * stepW;
                    int x2 = padX + (i + 1) * stepW;
                    g.DrawLine(i < _currentStep ? doneLine : baseLine, x1, circleY, x2, circleY);
                }
            }

            for (int i = 0; i < n; i++)
            {
                int cx = padX + i * stepW;
                Rectangle cr = new Rectangle(cx - r, circleY - r, r * 2, r * 2);
                bool done = i < _currentStep;
                bool active = i == _currentStep;
                Color fill = done ? Theme.Ok : (active ? Theme.Primary : Theme.Panel);
                Color border = done ? Theme.Ok : (active ? Theme.Primary : Theme.Border);
                Color numFg = (done || active) ? Color.White : Theme.Muted;
                using (SolidBrush br = new SolidBrush(fill)) g.FillEllipse(br, cr);
                using (Pen pn = new Pen(border, 1.5f * sc)) g.DrawEllipse(pn, cr);
                string num = done ? "✓" : (i + 1).ToString();
                TextRenderer.DrawText(g, num, Theme.SmallBoldFont, cr, numFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                Font lblFont = active ? Theme.SmallBoldFont : Theme.SmallFont;
                Size lblSz = TextRenderer.MeasureText(StepLabels[i], lblFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
                int lblW = Math.Max((int)Math.Round(84 * sc), lblSz.Width + (int)Math.Round(12 * sc));
                int lx = cx - lblW / 2;
                if (lx < 2) lx = 2;
                if (lx + lblW > Width - 2) lx = Math.Max(2, Width - 2 - lblW);
                int lblTop = circleY + r + Math.Max(2, (int)Math.Round(3 * sc));
                int lblH = Math.Max(lblSz.Height + 2, Height - lblTop - 2);
                Rectangle lr = new Rectangle(lx, lblTop, lblW, lblH);
                Color lblFg = active ? Theme.PrimaryText : (done ? Theme.Text : Theme.Muted);
                TextRenderer.DrawText(g, StepLabels[i], lblFont, lr, lblFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.SingleLine);
            }

            using (Pen bot = new Pen(Theme.Border, 1f))
            {
                g.DrawLine(bot, 0, Height - 1, Width, Height - 1);
            }
        }
    }

    // ------------------------------------------------------------------
    // Assistant de premier lancement.
    // ------------------------------------------------------------------
    public class FirstRunWizard : TvForm
    {
        private int _step = 0;
        private float _formScale = 1.0f;
        private Panel _body;
        private Label _stepTitle;
        private WizardStepper _stepper;
        private FlatButton _next, _back;

        // etape 0 : dossier
        private TextBox _folder;
        // etape 1 : laboratoire
        private TextBox _rs, _forme, _siret, _adresse, _cp, _ville, _tel, _email;
        // etape 2 : gerant
        private TextBox _login, _displayName, _pass1, _pass2, _initials;
        private Label _strength;
        // etape 3 : passphrase
        private TextBox _phrase;
        private CheckBox _noted;
        private string _passphrase;
        // etape 4 : validation
        private TextBox _word1, _word2;
        private int _idx1, _idx2;
        // etape 5 : options
        private CheckBox _sample;
        private TextBox _inbox;

        public bool Done;

        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            if (factor.Height > 0.05f && Math.Abs(factor.Height - 1.0f) >= 0.01f)
                _formScale *= factor.Height;
        }

        private void ScaleNewBodyIfNeeded()
        {
            if (_body == null || Math.Abs(_formScale - 1.0f) < 0.01f) return;
            _body.SuspendLayout();
            foreach (Control ch in _body.Controls)
                ch.Scale(new SizeF(_formScale, _formScale));
            _body.ResumeLayout(true);
        }

        public FirstRunWizard()
        {
            Text = "Premier lancement - " + AppInfo.ProductName;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(700, 620);
            BackColor = Theme.Bg;
            Font = Theme.BodyFont;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { NextStep(); e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape && _step > 0) { _step--; ShowStep(); ScaleNewBodyIfNeeded(); e.Handled = true; }
            };

            Label brand = new Label();
            brand.Text = AppInfo.ProductName;
            brand.Font = Theme.TitleFont;
            brand.ForeColor = Theme.Text;
            brand.AutoSize = false;
            brand.Height = 42;
            brand.Padding = new Padding(Theme.S5, Theme.S2, Theme.S5, 0);
            brand.BackColor = Theme.Panel;
            brand.TextAlign = ContentAlignment.MiddleLeft;

            _stepper = new WizardStepper();

            _stepTitle = new Label();
            _stepTitle.Text = "";
            _stepTitle.Font = Theme.SectionFont;
            _stepTitle.ForeColor = Theme.PrimaryText;
            _stepTitle.AutoSize = false;
            _stepTitle.Height = 32;
            _stepTitle.Padding = new Padding(Theme.S5, 2, Theme.S5, 4);
            _stepTitle.BackColor = Theme.Panel;
            _stepTitle.TextAlign = ContentAlignment.MiddleLeft;

            _body = new Panel();
            _body.Padding = new Padding(Theme.S5, Theme.S4, Theme.S5, Theme.S3);
            _body.BackColor = Theme.Bg;
            _body.AutoScroll = true;

            FlowLayoutPanel nav = new FlowLayoutPanel();
            nav.Height = 56;
            nav.FlowDirection = FlowDirection.RightToLeft;
            nav.Padding = new Padding(Theme.S4, 10, Theme.S4, Theme.S2);
            nav.BackColor = Theme.Bg;
            _next = FlatButton.PrimaryBtn("Suivant");
            _next.Name = "wiz.next";
            _next.Click += delegate { NextStep(); };
            _back = FlatButton.SecondaryBtn("Précédent");
            _back.Name = "wiz.back";
            _back.Click += delegate { _step--; ShowStep(); ScaleNewBodyIfNeeded(); };
            FlatButton quit = FlatButton.DangerBtn("Quitter");
            quit.Name = "wiz.quit";
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            nav.Controls.Add(_next);
            nav.Controls.Add(_back);
            nav.Controls.Add(quit);

            Ui.Stack(this, _body, new Control[] { brand, _stepper, _stepTitle }, new Control[] { nav });

            ShowStep();
        }

        private static Panel TwoColRow(Control left, Control right)
        {
            TableLayoutPanel row = new TableLayoutPanel();
            row.ColumnCount = 2;
            row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.Height = Math.Max(left.Height, right.Height);
            row.Margin = new Padding(0);
            row.Padding = new Padding(0);
            left.Dock = DockStyle.Fill;
            left.Margin = new Padding(0, 0, Theme.S2, 0);
            right.Dock = DockStyle.Fill;
            right.Margin = new Padding(Theme.S2, 0, 0, 0);
            row.Controls.Add(left, 0, 0);
            row.Controls.Add(right, 1, 0);
            return row;
        }

        private void ShowStep()
        {
            _body.SuspendLayout();
            _body.Controls.Clear();
            _back.Visible = _step > 0;
            _next.Text = _step == 5 ? "Terminer" : "Suivant";
            _next.FitToText();
            if (_stepper != null) _stepper.SetStep(_step);

            if (_step == 0)
            {
                _stepTitle.Text = "Étape 1 sur 6 - Emplacement des données";
                Label intro = new Label();
                intro.Text = "Bienvenue dans " + AppInfo.ProductName + ", logiciel de gestion de laboratoire de prothèse dentaire.\r\n" +
                    "Licence AGPL-3.0 — logiciel local, hors ligne : aucune donnée ne quitte votre poste.\r\n\r\n" +
                    "Choisissez le dossier des données chiffrées (poste local ou dossier réseau). Ce dossier peut être créé.";
                intro.AutoSize = false;
                intro.Height = 114;
                intro.Padding = new Padding(0, 0, 0, Theme.S2);
                intro.Font = Theme.BodyFont;
                intro.ForeColor = Theme.Muted;

                _folder = Ui.Input();
                _folder.Name = "wiz.folder";
                _folder.AccessibleName = "Dossier des données";
                _folder.Text = Boot.DataFolder;
                Ui.SetPlaceholder(_folder, "C:\\Etabli-Donnees");
                FlatButton browse = FlatButton.SecondaryBtn("Parcourir…");
                browse.Name = "wiz.browse";
                browse.Click += delegate
                {
                    using (FolderBrowserDialog d = new FolderBrowserDialog())
                    {
                        d.Description = "Dossier des données chiffrées";
                        if (d.ShowDialog(this) == DialogResult.OK) _folder.Text = d.SelectedPath;
                    }
                };
                Panel folderRow = Ui.FieldWithButton("Dossier des données", _folder, browse);

                Label lic = new Label();
                lic.Text = "Les données sont protégées par chiffrement AES-256. Rien n'est envoyé sur Internet.";
                lic.AutoSize = false;
                lic.Height = 36;
                lic.Font = Theme.SmallFont;
                lic.ForeColor = Theme.Muted;
                lic.TextAlign = ContentAlignment.BottomLeft;

                Ui.Stack(_body, null, new Control[] { intro, folderRow }, new Control[] { lic });
            }
            else if (_step == 1)
            {
                _stepTitle.Text = "Étape 2 sur 6 - Votre laboratoire";
                _rs = Ui.Input(); _rs.Name = "wiz.rs"; _rs.AccessibleName = "Raison sociale"; Ui.SetPlaceholder(_rs, "Ex. Laboratoire Martin");
                _forme = Ui.Input(); _forme.Name = "wiz.forme"; _forme.AccessibleName = "Forme juridique"; Ui.SetPlaceholder(_forme, "SARL, SAS, EI…");
                _siret = Ui.Input(); _siret.Name = "wiz.siret"; _siret.AccessibleName = "SIRET"; Ui.SetPlaceholder(_siret, "14 chiffres");
                _adresse = Ui.Input(); _adresse.Name = "wiz.adresse"; _adresse.AccessibleName = "Adresse";
                _cp = Ui.Input(); _cp.Name = "wiz.cp"; _cp.AccessibleName = "Code postal";
                _ville = Ui.Input(); _ville.Name = "wiz.ville"; _ville.AccessibleName = "Ville";
                _tel = Ui.Input(); _tel.Name = "wiz.tel"; _tel.AccessibleName = "Téléphone";
                _email = Ui.Input(); _email.Name = "wiz.email"; _email.AccessibleName = "Email";

                _rs.TabIndex = 0; _forme.TabIndex = 1; _siret.TabIndex = 2;
                _adresse.TabIndex = 3; _cp.TabIndex = 4; _ville.TabIndex = 5;
                _tel.TabIndex = 6; _email.TabIndex = 7;

                Label addrHint = Ui.Muted("Adresse, code postal et ville sont requis avant la signature de la première déclaration MDR.");
                addrHint.Padding = new Padding(0, 4, 0, 0);
                Ui.Form(_body,
                    TwoColRow(Ui.Field("Raison sociale (obligatoire)", _rs), Ui.Field("Forme juridique (ex. SARL, EI)", _forme)),
                    Ui.Field("SIRET", _siret),
                    Ui.Field("Adresse", _adresse),
                    TwoColRow(Ui.Field("Code postal", _cp), Ui.Field("Ville", _ville)),
                    TwoColRow(Ui.Field("Téléphone", _tel), Ui.Field("Email", _email)),
                    addrHint);
            }
            else if (_step == 2)
            {
                _stepTitle.Text = "Étape 3 sur 6 - Compte gérant";
                _login = Ui.Input(); _login.Name = "wiz.login"; _login.AccessibleName = "Identifiant"; Ui.SetPlaceholder(_login, "Ex. p.martin");
                _displayName = Ui.Input(); _displayName.Name = "wiz.display"; _displayName.AccessibleName = "Nom affiché"; Ui.SetPlaceholder(_displayName, "Ex. Pierre Martin");
                _initials = Ui.Input(); _initials.Name = "wiz.initials"; _initials.AccessibleName = "Initiales"; Ui.SetPlaceholder(_initials, "Ex. PM");
                _pass1 = Ui.Input(); _pass1.Name = "wiz.pass1"; _pass1.AccessibleName = "Mot de passe maître";
                _pass1.UseSystemPasswordChar = true;
                _pass1.TextChanged += delegate { UpdateStrength(); };
                _pass2 = Ui.Input(); _pass2.Name = "wiz.pass2"; _pass2.AccessibleName = "Confirmez le mot de passe";
                _pass2.UseSystemPasswordChar = true;

                _login.TabIndex = 0; _displayName.TabIndex = 1; _initials.TabIndex = 2;
                _pass1.TabIndex = 3; _pass2.TabIndex = 4;

                _strength = new Label();
                _strength.Name = "wiz.strength";
                _strength.Text = "";
                _strength.AutoSize = false;
                _strength.Height = 40;
                _strength.Font = Theme.SmallFont;
                _strength.ForeColor = Theme.Muted;
                _strength.Padding = new Padding(0, 4, 0, 0);

                Ui.Form(_body,
                    TwoColRow(Ui.Field("Identifiant (obligatoire)", _login), Ui.Field("Nom affiché", _displayName)),
                    Ui.Field("Initiales techniques (ex. PL)", _initials),
                    Ui.Field("Mot de passe maître (gérant)", _pass1),
                    Ui.Field("Confirmez le mot de passe", _pass2),
                    _strength);
            }
            else if (_step == 3)
            {
                _stepTitle.Text = "Étape 4 sur 6 - Phrase de récupération (affichée UNE seule fois)";
                Label warn = new Label();
                warn.Text = "Notez ces 12 mots sur papier et conservez-les hors de l'ordinateur.\r\n" +
                    "Ils permettent de rouvrir les données si la clé de ce poste est perdue.\r\n" +
                    "Ils ne seront plus jamais affichés par le logiciel.";
                warn.AutoSize = false;
                warn.Height = 78;
                warn.Padding = new Padding(0, 0, 0, Theme.S2);
                warn.Font = Theme.BodyFont;
                warn.ForeColor = Theme.Danger;

                _phrase = new TextBox();
                _phrase.Name = "wiz.phrase";
                _phrase.AccessibleName = "Phrase de récupération";
                _phrase.Multiline = true;
                _phrase.ReadOnly = true;
                _phrase.Height = 80;
                _phrase.Font = Theme.MonoFont;
                _phrase.BackColor = Theme.Panel;
                _phrase.ForeColor = Theme.Text;
                _phrase.Text = _passphrase ?? "";
                UiFieldBox phraseBox = Ui.FieldBox(_phrase, 0);

                FlowLayoutPanel copyRow = new FlowLayoutPanel();
                copyRow.Height = 46;
                copyRow.Padding = new Padding(0, Theme.S2, 0, Theme.S1);
                copyRow.FlowDirection = FlowDirection.LeftToRight;
                FlatButton copy = FlatButton.SecondaryBtn("Copier dans le presse-papiers");
                copy.Name = "wiz.copy";
                copy.Click += delegate { try { Clipboard.SetText(_passphrase); Ui.Notify("Phrase copiée."); } catch { } };
                copyRow.Controls.Add(copy);

                _noted = new CheckBox();
                _noted.Name = "wiz.noted";
                _noted.Text = "J'ai noté la phrase de récupération en lieu sûr";
                _noted.ForeColor = Theme.Text;
                _noted.AutoSize = true;
                _noted.Margin = new Padding(0, 6, 0, 4);

                Ui.Form(_body, warn, phraseBox, copyRow, _noted);
            }
            else if (_step == 4)
            {
                _stepTitle.Text = "Étape 5 sur 6 - Validation de la phrase";
                Label ask = new Label();
                ask.Text = "Recopiez les mots demandés pour vérifier votre note :";
                ask.AutoSize = false;
                ask.Height = 32;
                ask.Font = Theme.BodyFont;
                ask.ForeColor = Theme.Muted;

                _word1 = Ui.Input(); _word1.Name = "wiz.word1"; _word1.AccessibleName = "Mot numéro " + (_idx1 + 1);
                _word2 = Ui.Input(); _word2.Name = "wiz.word2"; _word2.AccessibleName = "Mot numéro " + (_idx2 + 1);

                Ui.Form(_body,
                    ask,
                    Ui.Field("Mot n° " + (_idx1 + 1), _word1),
                    Ui.Field("Mot n° " + (_idx2 + 1), _word2));
            }
            else if (_step == 5)
            {
                _stepTitle.Text = "Étape 6 sur 6 - Options de démarrage";
                _inbox = Ui.Input();
                _inbox.Name = "wiz.inbox";
                _inbox.AccessibleName = "Dossier de réception des scans";
                _inbox.Text = "";
                FlatButton browse = FlatButton.SecondaryBtn("Parcourir…");
                browse.Name = "wiz.inboxBrowse";
                browse.Click += delegate
                {
                    using (FolderBrowserDialog d = new FolderBrowserDialog())
                    {
                        d.Description = "Dossier surveillé des scans entrants";
                        if (d.ShowDialog(this) == DialogResult.OK) _inbox.Text = d.SelectedPath;
                    }
                };
                Panel inboxRow = Ui.FieldWithButton("Dossier de réception des scans (facultatif, modifiable plus tard)", _inbox, browse);

                _sample = new CheckBox();
                _sample.Name = "wiz.sample";
                _sample.Text = "Installer le catalogue d'exemple (25 produits courants, prix à 0 € à renseigner)";
                _sample.Checked = true;
                _sample.ForeColor = Theme.Text;
                _sample.AutoSize = true;
                _sample.Margin = new Padding(0, Theme.S2, 0, Theme.S1);

                Label fin = Ui.Muted("« Terminer » crée le coffre chiffré, le compte gérant et enregistre les réglages.");
                fin.Padding = new Padding(0, Theme.S3, 0, 0);

                Ui.Form(_body, inboxRow, _sample, fin);
            }

            _body.ResumeLayout(true);

            // focus clavier deterministe (parcours sans souris)
            if (_step == 0 && _folder != null) ActiveControl = _folder;
            else if (_step == 1 && _rs != null) ActiveControl = _rs;
            else if (_step == 2 && _login != null) ActiveControl = _login;
            else if (_step == 3 && _noted != null) ActiveControl = _noted;
            else if (_step == 4 && _word1 != null) ActiveControl = _word1;
            else if (_step == 5 && _sample != null) ActiveControl = _sample;
        }

        private void UpdateStrength()
        {
            string issue = Store.PasswordIssue(_pass1.Text);
            if (issue.Length == 0) _strength.ForeColor = Theme.OkText;
            else _strength.ForeColor = Theme.DangerText;
            _strength.Text = issue.Length == 0 ? "Robustesse : suffisante." : "Robustesse : " + issue;
        }

        private bool StepValid()
        {
            if (_step == 0)
            {
                string f = _folder.Text.Trim();
                if (f.Length == 0) { Ui.Error(this, "Choisissez un dossier de données."); return false; }
                try
                {
                    if (!Directory.Exists(f)) Directory.CreateDirectory(f);
                    string probe = Path.Combine(f, ".etabli-probe");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                }
                catch (Exception ex)
                {
                    Ui.Error(this, "Dossier inaccessible : " + ex.Message);
                    return false;
                }
                return true;
            }
            if (_step == 1)
            {
                if (_rs.Text.Trim().Length < 2) { Ui.Error(this, "La raison sociale est obligatoire."); return false; }
                return true;
            }
            if (_step == 2)
            {
                if (_login.Text.Trim().Length < 2) { Ui.Error(this, "Identifiant obligatoire."); return false; }
                if (_pass1.Text != _pass2.Text) { Ui.Error(this, "Les mots de passe ne correspondent pas."); return false; }
                string issue = Store.PasswordIssue(_pass1.Text);
                if (issue.Length > 0) { Ui.Error(this, "Mot de passe trop faible : " + issue); return false; }
                return true;
            }
            if (_step == 3)
            {
                if (_noted == null || !_noted.Checked) { Ui.Error(this, "Cochez la case après avoir noté la phrase."); return false; }
                return true;
            }
            if (_step == 4)
            {
                string[] words = Vault.NormalizePassphrase(_passphrase).Split(' ');
                string w1 = _word1.Text.Trim().ToLowerInvariant();
                string w2 = _word2.Text.Trim().ToLowerInvariant();
                if (w1 != words[_idx1] || w2 != words[_idx2])
                {
                    Ui.Error(this, "Mots incorrects : recopiez-les depuis votre note.");
                    return false;
                }
                return true;
            }
            return true;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (!Done) Vault.DiscardPending();
        }

        private void NextStep()
        {
            if (!StepValid()) return;
            if (_step == 5) { Finish(); return; }

            if (_step == 0)
            {
                // Prepare la cle maitresse et la phrase EN MEMOIRE sans rien ecrire (B3).
                if (string.IsNullOrEmpty(_passphrase))
                {
                    try
                    {
                        _passphrase = Vault.Prepare();
                    }
                    catch (Exception ex)
                    {
                        Ui.Error(this, "Impossible de préparer le coffre : " + ex.Message);
                        return;
                    }
                    // deux mots au hasard pour la validation
                    byte[] rnd = new byte[2];
                    using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) rng.GetBytes(rnd);
                    _idx1 = rnd[0] % 6;
                    do { _idx2 = (rnd[1] % 6) + 6; } while (_idx2 == _idx1);
                }
            }
            if (_step == 3 && _idx1 == _idx2)
            {
                _idx2 = (_idx1 + 7) % 12;
            }
            _step++;
            ShowStep();
            ScaleNewBodyIfNeeded();
        }

        private void Finish()
        {
            try
            {
                if (Store.Data == null) Store.Data = new AppData();
                string f = _folder.Text.Trim();
                Store.Data.Settings.RaisonSociale = _rs.Text.Trim();
                Store.Data.Settings.FormeJuridique = _forme.Text.Trim();
                Store.Data.Settings.Siret = _siret.Text.Trim();
                Store.Data.Settings.Adresse = _adresse.Text.Trim();
                Store.Data.Settings.CodePostal = _cp.Text.Trim();
                Store.Data.Settings.Ville = _ville.Text.Trim();
                Store.Data.Settings.Telephone = _tel.Text.Trim();
                Store.Data.Settings.Email = _email.Text.Trim();
                Store.Data.Settings.DossierInbox = _inbox.Text.Trim();
                if (string.IsNullOrEmpty(Store.Data.Settings.TrialStartedAt))
                    Store.Data.Settings.TrialStartedAt = Clock.Today();

                string init = _initials.Text.Trim().ToUpperInvariant();
                User gerant = null;
                if (Store.Data.Users.Count == 0)
                {
                    string login = _login.Text.Trim();
                    string disp = _displayName.Text.Trim().Length > 0 ? _displayName.Text.Trim() : login;
                    gerant = Store.CreateInitialUser(login, disp, _pass1.Text, init, false);
                }
                else
                {
                    foreach (User u in Store.Data.Users)
                    {
                        if (u.Role == "gerant") { gerant = u; break; }
                    }
                    if (gerant == null) gerant = Store.Data.Users[0];
                    if (init.Length > 0) gerant.TechnicianInitials = init;
                }
                Store.CurrentUser = gerant;

                if (_sample != null && _sample.Checked) Store.InstallSampleCatalog(false);

                // Ecrit boot.cfg et key.etk uniquement maintenant, juste avant le premier Save() (B3).
                Boot.DataFolder = f;
                Boot.Save();
                Store.DataDir = f;
                if (Vault.HasPending) Vault.Commit(f);

                LicenseState.Evaluate();
                Store.Save();
                Ui.Notify("Configuration terminée. Bienvenue dans " + AppInfo.ProductName + ".");
                Done = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                try { CrashLog.Write(ex); } catch { }
                if (_next != null) _next.Enabled = true;
                Ui.Error(this, "Échec de la configuration : " + ex.Message);
            }
        }
    }
}
