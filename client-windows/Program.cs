using System;
using System.Drawing;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MalasBangun
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | SecurityProtocolType.Tls;
            }
            catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new HomeForm());
        }
    }

    // =========================================================================
    // Home Screen: Monochrome shadcn-inspired Shell + Senior-Friendly 2-Menu UX
    // =========================================================================
    class HomeForm : Form
    {
        private readonly AppConfig _config;
        private StatusPill _statusPill;

        public HomeForm()
        {
            _config = AppConfig.Load();

            this.Text = "MalasBangun";
            this.BackColor = ThemePalette.Wash;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(564, 536);
            this.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);

            BuildUI();
            UpdateModeSummary();
        }

        private void BuildUI()
        {
            int pad = 28;
            int contentW = this.ClientSize.Width - (pad * 2);

            // Clean White Header Band (shadcn Canvas level 0)
            Panel headerBand = new Panel();
            headerBand.BackColor = ThemePalette.Surface;
            headerBand.Location = new Point(0, 0);
            headerBand.Size = new Size(this.ClientSize.Width, 134);
            headerBand.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Edge, 1f))
                    e.Graphics.DrawLine(p, 0, headerBand.Height - 1, headerBand.Width, headerBand.Height - 1);
            };

            _statusPill = new StatusPill();
            _statusPill.Location = new Point(pad, 20);
            _statusPill.Size = new Size(292, 28);
            headerBand.Controls.Add(_statusPill);

            Label lblBrand = new Label();
            lblBrand.Text = "MalasBangun";
            lblBrand.Font = new Font("Segoe UI", 24f, FontStyle.Bold);
            lblBrand.ForeColor = ThemePalette.Ink;
            lblBrand.BackColor = ThemePalette.Surface;
            lblBrand.Location = new Point(pad - 2, 54);
            lblBrand.AutoSize = true;
            headerBand.Controls.Add(lblBrand);

            Label lblSub = new Label();
            lblSub.Text = "Bantuan layar jarak jauh. Pilih peran Anda untuk mulai.";
            lblSub.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);
            lblSub.ForeColor = ThemePalette.Muted;
            lblSub.BackColor = ThemePalette.Surface;
            lblSub.Location = new Point(pad, 98);
            lblSub.Size = new Size(contentW, 24);
            headerBand.Controls.Add(lblSub);

            this.Controls.Add(headerBand);

            // Menu 1: Minta Tolong Card
            ChoiceCard cardMintaTolong = new ChoiceCard();
            cardMintaTolong.StepTag = "1";
            cardMintaTolong.CardTitle = "Minta Tolong";
            cardMintaTolong.CardSubtitle = "Bagikan layar laptop ini agar dibantu orang lain. Bisa dihentikan kapan saja.";
            cardMintaTolong.ActionLabel = "Buka Minta Tolong";
            cardMintaTolong.IsPrimaryStyle = true;
            cardMintaTolong.Location = new Point(pad, 158);
            cardMintaTolong.Size = new Size(contentW, 138);
            cardMintaTolong.Click += delegate { OpenMintaTolong(); };
            this.Controls.Add(cardMintaTolong);

            // Menu 2: Bantu Card
            ChoiceCard cardBantu = new ChoiceCard();
            cardBantu.StepTag = "2";
            cardBantu.CardTitle = "Bantu Laptop Lain";
            cardBantu.CardSubtitle = "Lihat layar, kendalikan mouse, atau beri lingkaran panduan dari laptop ini.";
            cardBantu.ActionLabel = "Buka Menu Bantu";
            cardBantu.IsPrimaryStyle = false;
            cardBantu.Location = new Point(pad, 312);
            cardBantu.Size = new Size(contentW, 138);
            cardBantu.Click += delegate { OpenBantu(); };
            this.Controls.Add(cardBantu);

            // Understated Footer Action Row
            Label lblFoot = new Label();
            lblFoot.Text = "Wi-Fi rumah otomatis tanpa kuota.\r\nBeda kota otomatis lewat Internet.";
            lblFoot.Font = new Font("Segoe UI", 9.2f, FontStyle.Regular);
            lblFoot.ForeColor = ThemePalette.MutedOnWash;
            lblFoot.BackColor = ThemePalette.Wash;
            lblFoot.Location = new Point(pad, 470);
            lblFoot.Size = new Size(340, 40);
            lblFoot.TextAlign = ContentAlignment.MiddleLeft;
            this.Controls.Add(lblFoot);

            ShadcnButton btnSettings = new ShadcnButton();
            btnSettings.Text = "Pengaturan Server";
            btnSettings.Variant = ButtonVariant.Outline;
            btnSettings.CornerRadius = 8;
            btnSettings.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            btnSettings.Location = new Point(this.ClientSize.Width - pad - 154, 474);
            btnSettings.Size = new Size(154, 38);
            btnSettings.Click += delegate
            {
                using (ServerSettingsDialog dlg = new ServerSettingsDialog(_config))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        UpdateModeSummary();
                    }
                }
            };
            this.Controls.Add(btnSettings);
        }

        private void UpdateModeSummary()
        {
            string url = (_config.ServerUrl ?? "").Trim();
            if (string.IsNullOrEmpty(url))
            {
                _statusPill.Text = "Wi-Fi Rumah Siap (Otomatis)";
                _statusPill.DotColor = ThemePalette.StatusGreen;
            }
            else if (_config.PreferLanFirst)
            {
                _statusPill.Text = "Hybrid: Wi-Fi Rumah & Internet Siap";
                _statusPill.DotColor = ThemePalette.StatusGreen;
            }
            else
            {
                _statusPill.Text = "Mode Internet Relay Aktif";
                _statusPill.DotColor = ThemePalette.StatusGreen;
            }
        }

        private void OpenMintaTolong()
        {
            this.Hide();
            HelpSeekerForm form = new HelpSeekerForm(_config, delegate
            {
                UpdateModeSummary();
                this.Show();
            });
            form.FormClosed += delegate
            {
                if (!this.Visible && !this.IsDisposed) this.Close();
            };
            form.Show();
        }

        private void OpenBantu()
        {
            this.Hide();
            HelperForm form = new HelperForm(_config, delegate
            {
                UpdateModeSummary();
                this.Show();
            });
            form.FormClosed += delegate
            {
                if (!this.Visible && !this.IsDisposed) this.Close();
            };
            form.Show();
        }
    }
}
