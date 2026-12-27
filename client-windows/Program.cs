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
    // Home Screen: Ultra-Clean Minimalist Monochrome Layout
    // Centered Title + Top-Right Status Dot & Settings Icon + 2 Clean Action Cards
    // =========================================================================
    class HomeForm : Form
    {
        private readonly AppConfig _config;
        private readonly ToolTip _toolTip;
        private StatusDot _statusDot;

        public HomeForm()
        {
            _config = AppConfig.Load();
            _toolTip = new ToolTip();

            this.Text = "MalasBangun";
            this.BackColor = ThemePalette.Surface;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(440, 360);
            this.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);

            BuildUI();
            UpdateModeSummary();

            // Avoid drawing focus ring on first button until user navigates via keyboard
            this.Shown += delegate { this.ActiveControl = null; };
        }

        private void BuildUI()
        {
            int pad = 32;
            int contentW = this.ClientSize.Width - (pad * 2);

            // Top-right utility cluster: green status circle + settings gear icon
            GearIconButton btnSettings = new GearIconButton();
            btnSettings.Location = new Point(this.ClientSize.Width - 20 - 36, 16);
            btnSettings.Size = new Size(36, 36);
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
            _toolTip.SetToolTip(btnSettings, "Pengaturan Server");
            this.Controls.Add(btnSettings);

            _statusDot = new StatusDot();
            _statusDot.Location = new Point(btnSettings.Left - 24, 26);
            _statusDot.Size = new Size(16, 16);
            this.Controls.Add(_statusDot);

            // Centered Title: MalasBangun (no subtitle)
            Label lblBrand = new Label();
            lblBrand.Text = "MalasBangun";
            lblBrand.Font = new Font("Segoe UI", 25f, FontStyle.Bold);
            lblBrand.ForeColor = ThemePalette.Ink;
            lblBrand.BackColor = ThemePalette.Surface;
            lblBrand.TextAlign = ContentAlignment.MiddleCenter;
            lblBrand.Location = new Point(pad, 62);
            lblBrand.Size = new Size(contentW, 50);
            this.Controls.Add(lblBrand);

            // Action 1: Minta Tolong (full clickable rounded card/button, centered text)
            ShadcnButton btnMintaTolong = new ShadcnButton();
            btnMintaTolong.Text = "Minta Tolong";
            btnMintaTolong.Variant = ButtonVariant.Primary;
            btnMintaTolong.CornerRadius = 16;
            btnMintaTolong.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            btnMintaTolong.Location = new Point(pad, 138);
            btnMintaTolong.Size = new Size(contentW, 82);
            btnMintaTolong.Click += delegate { OpenMintaTolong(); };
            this.Controls.Add(btnMintaTolong);

            // Action 2: Bantu Laptop Lain (full clickable rounded card/button, centered text)
            ShadcnButton btnBantu = new ShadcnButton();
            btnBantu.Text = "Bantu Laptop Lain";
            btnBantu.Variant = ButtonVariant.Outline;
            btnBantu.CornerRadius = 16;
            btnBantu.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            btnBantu.Location = new Point(pad, 236);
            btnBantu.Size = new Size(contentW, 82);
            btnBantu.Click += delegate { OpenBantu(); };
            this.Controls.Add(btnBantu);
        }

        private void UpdateModeSummary()
        {
            string url = (_config.ServerUrl ?? "").Trim();
            string statusDesc;
            if (string.IsNullOrEmpty(url))
            {
                statusDesc = "Wi-Fi Rumah Siap (Otomatis)";
            }
            else if (_config.PreferLanFirst)
            {
                statusDesc = "Hybrid: Wi-Fi Rumah & Internet Siap";
            }
            else
            {
                statusDesc = "Mode Internet Relay Aktif";
            }
            _statusDot.DotColor = ThemePalette.StatusGreen;
            _statusDot.AccessibleName = statusDesc;
            _toolTip.SetToolTip(_statusDot, statusDesc);
        }

        private void OpenMintaTolong()
        {
            this.Hide();
            HelpSeekerForm form = new HelpSeekerForm(_config, delegate
            {
                UpdateModeSummary();
                this.Show();
                this.ActiveControl = null;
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
                this.ActiveControl = null;
            });
            form.FormClosed += delegate
            {
                if (!this.Visible && !this.IsDisposed) this.Close();
            };
            form.Show();
        }
    }
}
