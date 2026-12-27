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
    // Home Screen: Two Big Unmistakable Menus ("MINTA TOLONG" & "BANTU")
    // Zero npm start, Zero terminal, Senior-Friendly (gehirngerecht.digital)
    // =========================================================================
    class HomeForm : Form
    {
        private readonly AppConfig _config;
        private Label _lblModeSummary;

        public HomeForm()
        {
            _config = AppConfig.Load();

            this.Text = "MalasBangun - Bantuan Layar Jarak Jauh";
            this.BackColor = ThemePalette.Bg;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(560, 496);
            this.Font = new Font("Segoe UI", 11f, FontStyle.Regular);

            BuildUI();
            UpdateModeSummary();
        }

        private void BuildUI()
        {
            int pad = 28;
            int contentW = this.ClientSize.Width - (pad * 2);

            Label lblBrand = new Label();
            lblBrand.Text = "MalasBangun";
            lblBrand.Font = new Font("Segoe UI", 24f, FontStyle.Bold);
            lblBrand.ForeColor = ThemePalette.Ink;
            lblBrand.Location = new Point(pad, 22);
            lblBrand.AutoSize = true;
            this.Controls.Add(lblBrand);

            Label lblSub = new Label();
            lblSub.Text = "Pilih salah satu menu besar di bawah ini sesuai kebutuhan Anda:";
            lblSub.Font = new Font("Segoe UI", 11f, FontStyle.Regular);
            lblSub.ForeColor = ThemePalette.InkMuted;
            lblSub.Location = new Point(pad, 68);
            lblSub.Size = new Size(contentW, 26);
            this.Controls.Add(lblSub);

            // Menu 1: MINTA TOLONG (Giant 126px Pine Green Button)
            Button btnMintaTolong = new Button();
            btnMintaTolong.Text = "1. MINTA TOLONG\r\nBagikan layar laptop ini agar dibantu orang lain";
            btnMintaTolong.Font = new Font("Segoe UI", 14.5f, FontStyle.Bold);
            btnMintaTolong.BackColor = ThemePalette.Pine;
            btnMintaTolong.ForeColor = Color.White;
            btnMintaTolong.FlatStyle = FlatStyle.Flat;
            btnMintaTolong.FlatAppearance.BorderSize = 0;
            btnMintaTolong.TextAlign = ContentAlignment.MiddleLeft;
            btnMintaTolong.Padding = new Padding(22, 0, 22, 0);
            btnMintaTolong.Cursor = Cursors.Hand;
            btnMintaTolong.Location = new Point(pad, 112);
            btnMintaTolong.Size = new Size(contentW, 122);
            btnMintaTolong.Click += delegate { OpenMintaTolong(); };
            this.Controls.Add(btnMintaTolong);

            // Menu 2: BANTU (Giant 122px Crisp Framed Button)
            Button btnBantu = new Button();
            btnBantu.Text = "2. BANTU\r\nLihat dan bantu layar laptop lain dari sini";
            btnBantu.Font = new Font("Segoe UI", 14.5f, FontStyle.Bold);
            btnBantu.BackColor = ThemePalette.Card;
            btnBantu.ForeColor = ThemePalette.Ink;
            btnBantu.FlatStyle = FlatStyle.Flat;
            btnBantu.FlatAppearance.BorderColor = ThemePalette.Pine;
            btnBantu.FlatAppearance.BorderSize = 2;
            btnBantu.TextAlign = ContentAlignment.MiddleLeft;
            btnBantu.Padding = new Padding(22, 0, 22, 0);
            btnBantu.Cursor = Cursors.Hand;
            btnBantu.Location = new Point(pad, 250);
            btnBantu.Size = new Size(contentW, 122);
            btnBantu.Click += delegate { OpenBantu(); };
            this.Controls.Add(btnBantu);

            // Bottom Connection Mode Summary + Optional Server Settings
            _lblModeSummary = new Label();
            _lblModeSummary.Font = new Font("Segoe UI", 9.8f, FontStyle.Regular);
            _lblModeSummary.ForeColor = ThemePalette.InkMuted;
            _lblModeSummary.TextAlign = ContentAlignment.MiddleCenter;
            _lblModeSummary.Location = new Point(pad, 392);
            _lblModeSummary.Size = new Size(contentW, 24);
            this.Controls.Add(_lblModeSummary);

            Button btnSettings = new Button();
            btnSettings.Text = "Pengaturan Server (Opsional untuk Beda Wi-Fi / Internet)";
            btnSettings.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            btnSettings.BackColor = ThemePalette.CardMuted;
            btnSettings.ForeColor = ThemePalette.Ink;
            btnSettings.FlatStyle = FlatStyle.Flat;
            btnSettings.FlatAppearance.BorderColor = ThemePalette.BorderStrong;
            btnSettings.Cursor = Cursors.Hand;
            btnSettings.Location = new Point(pad, 424);
            btnSettings.Size = new Size(contentW, 46);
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
                _lblModeSummary.Text = "Mode aktif: Wi-Fi Rumah Otomatis (tanpa perlu internet atau terminal)";
            }
            else if (_config.PreferLanFirst)
            {
                _lblModeSummary.Text = "Mode aktif: Hybrid (Wi-Fi Rumah dulu, lalu " + url + ")";
            }
            else
            {
                _lblModeSummary.Text = "Mode aktif: Internet Relay (" + url + ")";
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
                if (!this.Visible && !this.IsDisposed)
                {
                    this.Close();
                }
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
                if (!this.Visible && !this.IsDisposed)
                {
                    this.Close();
                }
            };
            form.Show();
        }
    }
}
