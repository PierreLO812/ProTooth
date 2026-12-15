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
        private string _operatorName;
        private TextBox _work;
        private Label _status;

        public AtelierForm()
        {
            Text = AppInfo.ProductName + " - poste d'atelier";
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
            Panel center = new Panel();
            center.Dock = DockStyle.Fill;
            Controls.Add(center);

            Label title = Ui.Caption("Jumelage du poste d'atelier", true, 16f);
            title.ForeColor = Color.White;
            title.Dock = DockStyle.Top;
            title.Height = 70;
            title.TextAlign = ContentAlignment.MiddleCenter;
            center.Controls.Add(title);

            Label info = Ui.Muted("Importez le fichier atelier.etpair fourni par le gérant depuis le poste principal.\r\n" +
                "Ce poste d'atelier n'accède jamais aux données : il enregistre des pointages signés pour le poste principal.");
            info.ForeColor = Color.FromArgb(148, 163, 184);
            info.Dock = DockStyle.Top;
            info.Height = 60;
            info.TextAlign = ContentAlignment.MiddleCenter;
            center.Controls.Add(info);

            Label fl = Ui.Muted("Fichier de jumelage :");
            fl.ForeColor = Color.FromArgb(148, 163, 184);
            fl.Dock = DockStyle.Top;
            fl.Height = 30;
            fl.TextAlign = ContentAlignment.MiddleCenter;
            center.Controls.Add(fl);
            TextBox file = new TextBox();
            file.Dock = DockStyle.Top;
            file.Height = 34;
            file.Font = new Font("Segoe UI", 11f);
            file.ReadOnly = true;
            center.Controls.Add(file);
            FlatButton pick = FlatButton.SecondaryBtn("Choisir le fichier…");
            pick.Dock = DockStyle.Top;
            pick.Height = 40;
            pick.Click += delegate
            {
                using (OpenFileDialog d = new OpenFileDialog())
                {
                    d.Filter = "Fichier de jumelage (*.etpair)|*.etpair|Tous les fichiers (*.*)|*.*";
                    if (d.ShowDialog(this) == DialogResult.OK) file.Text = d.FileName;
                }
            };
            center.Controls.Add(pick);

            Label pl = Ui.Muted("Phrase de protection :");
            pl.ForeColor = Color.FromArgb(148, 163, 184);
            pl.Dock = DockStyle.Top;
            pl.Height = 30;
            pl.Padding = new Padding(0, 8, 0, 0);
            pl.TextAlign = ContentAlignment.MiddleCenter;
            center.Controls.Add(pl);
            TextBox pass = new TextBox();
            pass.Dock = DockStyle.Top;
            pass.Height = 34;
            pass.Font = new Font("Segoe UI", 12f);
            pass.UseSystemPasswordChar = true;
            pass.TextAlign = HorizontalAlignment.Center;
            center.Controls.Add(pass);

            FlatButton ok = FlatButton.PrimaryBtn("Jumeler ce poste");
            ok.Dock = DockStyle.Top;
            ok.Height = 48;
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
            center.Controls.Add(ok);
        }

        // ---------------- ecran principal ----------------

        private void BuildMainScreen()
        {
            Controls.Clear();

            Label head = Ui.Caption("Pointage atelier", true, 16f);
            head.ForeColor = Color.White;
            head.Dock = DockStyle.Top;
            head.Height = 60;
            head.TextAlign = ContentAlignment.MiddleCenter;
            head.BackColor = Color.FromArgb(11, 94, 117);
            Controls.Add(head);

            _status = Ui.Muted("");
            _status.ForeColor = Color.FromArgb(148, 163, 184);
            _status.Dock = DockStyle.Bottom;
            _status.Height = 50;
            _status.TextAlign = ContentAlignment.MiddleCenter;
            Controls.Add(_status);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(40);
            Controls.Add(body);

            // operateurs
            Label ol = Ui.Muted("Opérateur :");
            ol.ForeColor = Color.FromArgb(148, 163, 184);
            ol.Dock = DockStyle.Top;
            ol.Height = 28;
            body.Controls.Add(ol);
            FlowLayoutPanel ops = new FlowLayoutPanel();
            ops.Dock = DockStyle.Top;
            ops.Height = 70;
            ops.FlowDirection = FlowDirection.LeftToRight;
            ops.Padding = new Padding(0, 4, 0, 4);
            body.Controls.Add(ops);
            foreach (AtelierOperator op in _pair.Operators)
            {
                FlatButton b = FlatButton.Styled(op.Initials, Theme.Primary, Color.White);
                b.Width = 90;
                b.Height = 54;
                b.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
                string opId = op.UserId;
                b.Click += delegate
                {
                    _operatorId = opId;
                    _operatorName = op.Initials;
                    foreach (Control c in ops.Controls)
                    {
                        ((FlatButton)c).BaseBackColor = Theme.Primary;
                    }
                    b.BaseBackColor = Theme.Accent;
                    UpdateStatus("Opérateur : " + op.Initials + " - entrez votre PIN puis scannez le travail.");
                };
                ops.Controls.Add(b);
            }

            // PIN
            Label pl = Ui.Muted("PIN (4 chiffres) :");
            pl.ForeColor = Color.FromArgb(148, 163, 184);
            pl.Dock = DockStyle.Top;
            pl.Height = 28;
            pl.Padding = new Padding(0, 10, 0, 0);
            body.Controls.Add(pl);
            TextBox pin = new TextBox();
            pin.Dock = DockStyle.Top;
            pin.Height = 44;
            pin.Font = new Font("Segoe UI", 18f);
            pin.MaxLength = 4;
            pin.UseSystemPasswordChar = true;
            pin.TextAlign = HorizontalAlignment.Center;
            pin.KeyPress += delegate(object s, KeyPressEventArgs e)
            {
                if (e.KeyChar >= '0' && e.KeyChar <= '9') return;
                if (e.KeyChar == (char)8) return;
                e.Handled = true;
            };
            body.Controls.Add(pin);

            // numero de travail (scan)
            Label wl = Ui.Muted("Numéro de travail (scannez ou tapez, Entrée pour valider) :");
            wl.ForeColor = Color.FromArgb(148, 163, 184);
            wl.Dock = DockStyle.Top;
            wl.Height = 28;
            wl.Padding = new Padding(0, 14, 0, 0);
            body.Controls.Add(wl);
            _work = new TextBox();
            _work.Dock = DockStyle.Top;
            _work.Height = 54;
            _work.Font = new Font("Consolas", 20f);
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
            body.Controls.Add(_work);

            // actions
            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Top;
            actions.Height = 90;
            actions.FlowDirection = FlowDirection.LeftToRight;
            actions.Padding = new Padding(0, 12, 0, 0);
            body.Controls.Add(actions);
            AddAction(actions, "Démarrer", Theme.Ok, "demarrer", pin);
            AddAction(actions, "Pause", Theme.Warn, "pause", pin);
            AddAction(actions, "Terminé", Theme.Accent, "terminer", pin);
            AddAction(actions, "Problème", Theme.Danger, "probleme", pin);

            UpdateStatus("Choisissez l'opérateur, entrez le PIN, scannez le travail puis l'action.");
        }

        private void AddAction(FlowLayoutPanel parent, string label, Color color, string action, TextBox pin)
        {
            FlatButton b = FlatButton.Styled(label, color, Color.White);
            b.Width = 150;
            b.Height = 64;
            b.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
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
