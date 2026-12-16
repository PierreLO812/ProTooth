// Établi — AGPL-3.0
// Poste d'atelier (mode --atelier) : fenetre plein ecran minimaliste.
// Scanner/taper un numero de travail, choisir l'operateur (PIN 4
// chiffres), Démarrer / Pause / Terminer / Problème. N'ecrit jamais dans
// data.etdb : chaque action produit un evenement chiffre pour le poste
// principal.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Etabli
{
    public class AtelierForm : TvForm
    {
        private AtelierPairing _pair;
        private string _operatorId;
        private TextBox _work;
        private Label _status;

        public AtelierForm()
        {
            Text = AppInfo.ProductName + " - poste d'atelier";
            ClientSize = new Size(1024, 720);
            WindowState = FormWindowState.Maximized;
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.FromArgb(15, 23, 42);
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                if (e.KeyCode == Keys.F11)
                {
                    FormBorderStyle = FormBorderStyle == FormBorderStyle.None ? FormBorderStyle.Sizable : FormBorderStyle.None;
                }
            };

            _pair = Atelier.LoadLocalPairing();
            if (_pair == null) BuildPairingScreen();
            else BuildMainScreen();
        }

        // ---------------- ecran de jumelage ----------------

        private void BuildPairingScreen()
        {
            TableLayoutPanel wrap = new TableLayoutPanel();
            wrap.Dock = DockStyle.Fill;
            wrap.ColumnCount = 3;
            wrap.RowCount = 3;
            wrap.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            wrap.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 640f));
            wrap.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            wrap.RowStyles.Add(new RowStyle(SizeType.Percent, 20f));
            wrap.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            wrap.RowStyles.Add(new RowStyle(SizeType.Percent, 80f));
            wrap.BackColor = BackColor;
            Controls.Add(wrap);

            Panel card = new Panel();
            card.Dock = DockStyle.Fill;
            card.Padding = new Padding(28, 20, 28, 20);
            card.BackColor = Color.FromArgb(30, 41, 59);
            card.AutoSize = true;
            card.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            wrap.Controls.Add(card, 1, 1);

            Label title = new Label();
            title.Text = "Jumelage du poste d'atelier";
            title.Font = Theme.FontOf(16f, FontStyle.Bold);
            title.ForeColor = Color.White;
            title.AutoSize = false;
            title.Height = 40;
            title.TextAlign = ContentAlignment.MiddleCenter;

            Label info = new Label();
            info.Text = "Importez le fichier atelier.etpair fourni par le gérant depuis le poste principal.\r\n" +
                "Ce poste d'atelier n'accède jamais aux données : il enregistre des pointages signés pour le poste principal.";
            info.Font = Theme.BodyFont;
            info.ForeColor = Color.FromArgb(148, 163, 184);
            info.AutoSize = false;
            info.Height = 48;
            info.TextAlign = ContentAlignment.MiddleCenter;

            Label pl = new Label();
            pl.Text = "Phrase de protection :";
            pl.Font = Theme.BodyFont;
            pl.ForeColor = Color.FromArgb(203, 213, 225);
            pl.AutoSize = false;
            pl.Height = 26;
            pl.Padding = new Padding(0, 6, 0, 0);

            TextBox pass = new TextBox();
            pass.Name = "atelier.pass";
            pass.AccessibleName = "Phrase de protection";
            pass.Height = 34;
            pass.Font = Theme.FontOf(12f, FontStyle.Regular);
            pass.UseSystemPasswordChar = true;
            pass.TextAlign = HorizontalAlignment.Center;

            Label fl = new Label();
            fl.Text = "Fichier de jumelage :";
            fl.Font = Theme.BodyFont;
            fl.ForeColor = Color.FromArgb(203, 213, 225);
            fl.AutoSize = false;
            fl.Height = 28;
            fl.Padding = new Padding(0, 8, 0, 0);

            TableLayoutPanel fileRow = new TableLayoutPanel();
            fileRow.ColumnCount = 2;
            fileRow.RowCount = 1;
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            fileRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            fileRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            fileRow.Height = 36;
            fileRow.Margin = new Padding(0);
            fileRow.Padding = new Padding(0);

            TextBox file = new TextBox();
            file.Name = "atelier.file";
            file.AccessibleName = "Fichier de jumelage";
            file.Dock = DockStyle.Fill;
            file.Font = Theme.FontOf(11f, FontStyle.Regular);
            file.ReadOnly = true;
            file.Margin = new Padding(0, 2, 0, 2);

            FlatButton pick = FlatButton.SecondaryBtn("Choisir le fichier…");
            pick.Name = "atelier.pick";
            pick.Dock = DockStyle.Fill;
            pick.Margin = new Padding(8, 0, 0, 0);
            pick.Click += delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Filter = "Fichier de jumelage (*.etpair)|*.etpair|Tous les fichiers (*.*)|*.*";
                    if (d.ShowDialog(this) == DialogResult.OK) file.Text = d.FileName;
                }
            };
            fileRow.Controls.Add(file, 0, 0);
            fileRow.Controls.Add(pick, 1, 0);

            Panel btnWrap = new Panel();
            btnWrap.Height = 64;
            btnWrap.Padding = new Padding(0, 18, 0, 0);
            FlatButton ok = FlatButton.PrimaryBtn("Jumeler ce poste");
            ok.Name = "atelier.pair";
            ok.Dock = DockStyle.Fill;
            ok.Click += delegate
            {
                try
                {
                    if (file.Text.Length == 0) throw new Exception("Choisissez le fichier de jumelage.");
                    Atelier.ImportPairing(file.Text, pass.Text);
                    _pair = Atelier.LoadLocalPairing();
                    Controls.Clear();
                    BuildMainScreen();
                }
                catch (Exception ex)
                {
                    Ui.NotifyError(ex.Message);
                }
            };
            btnWrap.Controls.Add(ok);

            Ui.Form(card, title, info, pl, pass, fl, fileRow, btnWrap);
        }

        // ---------------- ecran principal ----------------

        private void BuildMainScreen()
        {
            Controls.Clear();

            Label head = new Label();
            head.Text = "Pointage atelier";
            head.Font = Theme.FontOf(16f, FontStyle.Bold);
            head.ForeColor = Color.White;
            head.AutoSize = false;
            head.Height = 60;
            head.TextAlign = ContentAlignment.MiddleCenter;
            head.BackColor = Color.FromArgb(11, 94, 117);

            _status = new Label();
            _status.Text = "";
            _status.Font = Theme.BodyFont;
            _status.ForeColor = Color.FromArgb(148, 163, 184);
            _status.AutoSize = false;
            _status.Height = 50;
            _status.TextAlign = ContentAlignment.MiddleCenter;

            Panel body = new Panel();
            body.Padding = new Padding(40);
            body.AutoScroll = true;

            // operateurs
            Label ol = new Label();
            ol.Text = "Opérateur :";
            ol.Font = Theme.BodyFont;
            ol.ForeColor = Color.FromArgb(148, 163, 184);
            ol.AutoSize = false;
            ol.Height = 28;

            FlowLayoutPanel ops = new FlowLayoutPanel();
            ops.AutoSize = true;
            ops.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            ops.MinimumSize = new Size(0, 72);
            ops.FlowDirection = FlowDirection.LeftToRight;
            ops.WrapContents = true;
            ops.Padding = new Padding(0, 4, 0, 4);
            foreach (AtelierOperator op in _pair.Operators)
            {
                FlatButton b = FlatButton.Styled(op.Initials, Theme.Primary, Color.White);
                b.MinimumSize = new Size(90, 54);
                b.Font = Theme.TitleFont;
                string opId = op.UserId;
                b.Click += delegate
                {
                    _operatorId = opId;
                    foreach (Control c in ops.Controls)
                    {
                        ((FlatButton)c).BaseBackColor = Theme.Primary;
                    }
                    b.BaseBackColor = Theme.PrimaryDark;
                    UpdateStatus("Opérateur : " + op.Initials + " - entrez votre PIN puis scannez le travail.");
                };
                ops.Controls.Add(b);
            }

            // PIN
            Label pl = new Label();
            pl.Text = "PIN (4 chiffres) :";
            pl.Font = Theme.BodyFont;
            pl.ForeColor = Color.FromArgb(148, 163, 184);
            pl.AutoSize = false;
            pl.Height = 32;
            pl.Padding = new Padding(0, 10, 0, 0);

            TextBox pin = new TextBox();
            pin.Height = 44;
            pin.Font = Theme.FontOf(18f, FontStyle.Regular);
            pin.MaxLength = 4;
            pin.UseSystemPasswordChar = true;
            pin.TextAlign = HorizontalAlignment.Center;
            pin.KeyPress += delegate(object s, KeyPressEventArgs e)
            {
                if (e.KeyChar >= '0' && e.KeyChar <= '9') return;
                if (e.KeyChar == (char)8) return;
                e.Handled = true;
            };

            // numero de travail (scan)
            Label wl = new Label();
            wl.Text = "Numéro de travail (scannez ou tapez, Entrée pour valider) :";
            wl.Font = Theme.BodyFont;
            wl.ForeColor = Color.FromArgb(148, 163, 184);
            wl.AutoSize = false;
            wl.Height = 34;
            wl.Padding = new Padding(0, 14, 0, 0);

            _work = new TextBox();
            _work.Height = 54;
            _work.Font = Theme.DisplayFont;
            _work.TextAlign = HorizontalAlignment.Center;
            _work.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    ValidateEntry(pin);
                }
            };

            // actions
            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.AutoSize = true;
            actions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            actions.MinimumSize = new Size(0, 90);
            actions.FlowDirection = FlowDirection.LeftToRight;
            actions.WrapContents = true;
            actions.Padding = new Padding(0, 12, 0, 0);
            AddAction(actions, "Démarrer", Theme.Ok, "demarrer", pin);
            AddAction(actions, "Pause", Theme.Warn, "pause", pin);
            AddAction(actions, "Terminé", Theme.Primary, "terminer", pin);
            AddAction(actions, "Problème", Theme.Danger, "probleme", pin);

            Ui.Form(body, ol, ops, pl, pin, wl, _work, actions);
            Ui.Stack(this, body, new Control[] { head }, new Control[] { _status });

            UpdateStatus("Choisissez l'opérateur, entrez le PIN, scannez le travail puis l'action.");
        }

        private void AddAction(FlowLayoutPanel parent, string label, Color color, string action, TextBox pin)
        {
            FlatButton b = FlatButton.Styled(label, color, Color.White);
            b.MinimumSize = new Size(150, 64);
            b.Font = Theme.FontOf(13f, FontStyle.Bold);
            b.Click += delegate { DoAction(action, pin); };
            parent.Controls.Add(b);
        }

        private void ValidateEntry(TextBox pin)
        {
            if (_operatorId == null) { UpdateStatus("Choisissez d'abord l'opérateur."); return; }
            if (pin.Text.Length != 4) { UpdateStatus("Entrez votre PIN (4 chiffres)."); pin.Focus(); return; }
            if (!Atelier.CheckPin(_pair, _operatorId, pin.Text))
            {
                UpdateStatus("PIN incorrect.");
                pin.SelectAll();
                return;
            }
            pin.Text = "";
            UpdateStatus("Travail " + _work.Text.Trim() + " reconnu - choisissez l'action.");
        }

        private void DoAction(string action, TextBox pin)
        {
            string numero = _work.Text.Trim();
            if (numero.Length == 0) { UpdateStatus("Scannez ou tapez le numéro de travail."); _work.Focus(); return; }
            if (_operatorId == null) { UpdateStatus("Choisissez d'abord l'opérateur."); return; }
            if (pin.Text.Length != 4 || !Atelier.CheckPin(_pair, _operatorId, pin.Text))
            {
                UpdateStatus("PIN incorrect.");
                pin.SelectAll();
                pin.Focus();
                return;
            }
            try
            {
                Atelier.WriteEvent(_pair, _operatorId, numero, action);
                UpdateStatus("Pointage \"" + action + "\" enregistré pour " + numero + ". Transmission au poste principal dans les 30 s.");
                _work.Text = "";
                pin.Text = "";
                _work.Focus();
            }
            catch (Exception ex)
            {
                UpdateStatus("Echec : " + ex.Message);
            }
        }

        private void UpdateStatus(string message)
        {
            if (_status != null) _status.Text = message;
        }
    }
}
