using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MalasBangun
{
    // =========================================================================
    // Monochrome Neutral Palette (shadcn.com-DESIGN.md + WCAG AA Contrast)
    // =========================================================================
    static class ThemePalette
    {
        // Core Monochrome Neutrals
        public static readonly Color Surface = Color.FromArgb(255, 255, 255);       // #FFFFFF Canvas & Soft Panels
        public static readonly Color Wash = Color.FromArgb(245, 245, 245);          // #F5F5F5 Interface Wash & Stage
        public static readonly Color WashHover = Color.FromArgb(234, 234, 234);     // #EAEAEA Secondary Hover
        public static readonly Color Edge = Color.FromArgb(229, 229, 229);          // #E5E5E5 Hairline Border
        public static readonly Color EdgeStrong = Color.FromArgb(163, 163, 163);    // #A3A3A3 Hover/Focus Hairline
        public static readonly Color Ink = Color.FromArgb(10, 10, 10);              // #0A0A0A Primary Ink & Black Actions
        public static readonly Color ControlInk = Color.FromArgb(23, 23, 23);       // #171717 Secondary Action Ink
        public static readonly Color Muted = Color.FromArgb(102, 102, 102);         // #666666 Muted Copy on White (5.7:1)
        public static readonly Color MutedOnWash = Color.FromArgb(82, 82, 82);      // #525252 Muted Copy on #F5F5F5 (7.1:1)
        public static readonly Color Inverse = Color.FromArgb(250, 250, 250);       // #FAFAFA Text on Black Actions
        public static readonly Color CanvasDark = Color.FromArgb(10, 10, 10);       // #0A0A0A Remote Screen Backing

        // Chromatic Colors Strictly Reserved for Functional Status & Actions
        public static readonly Color StatusGreen = Color.FromArgb(22, 163, 74);     // #16A34A Live/Connected Signal Dot
        public static readonly Color Amber = Color.FromArgb(180, 83, 9);            // #B45309 Mode Tunjuk Active
        public static readonly Color AmberBg = Color.FromArgb(254, 243, 199);       // #FEF3C7 Active Helper / Pointer Strip
        public static readonly Color AmberInk = Color.FromArgb(120, 53, 15);        // #78350F High-Contrast Amber Ink
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);          // #DC2626 Stop / Disconnect
        public static readonly Color DangerSoft = Color.FromArgb(254, 226, 226);    // #FEE2E2 Error Banner Bg
        public static readonly Color DangerSoftInk = Color.FromArgb(127, 29, 29);   // #7F1D1D Error Banner Ink
    }

    // =========================================================================
    // Persistent User Configuration (malasbangun.cfg next to MalasBangun.exe)
    // =========================================================================
    class AppConfig
    {
        public string ServerUrl = BuildConfig.BUILTIN_RELAY_URL;
        public bool PreferLanFirst = true;
        public string HelperName = Environment.UserName;

        private static string ConfigPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "malasbangun.cfg"); }
        }

        public static AppConfig Load()
        {
            AppConfig cfg = new AppConfig();
            try
            {
                if (!File.Exists(ConfigPath)) return cfg;
                string[] lines = File.ReadAllLines(ConfigPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.StartsWith("server=", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = line.Substring(7).Trim();
                        cfg.ServerUrl = string.IsNullOrEmpty(val) ? BuildConfig.BUILTIN_RELAY_URL : val;
                    }
                    else if (line.StartsWith("preferLan=", StringComparison.OrdinalIgnoreCase))
                        cfg.PreferLanFirst = line.Substring(10).Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
                    else if (line.StartsWith("helperName=", StringComparison.OrdinalIgnoreCase))
                    {
                        string hn = line.Substring(11).Trim();
                        if (!string.IsNullOrEmpty(hn)) cfg.HelperName = hn;
                    }
                }
            }
            catch { }
            return cfg;
        }

        public void Save()
        {
            try
            {
                string content = "server=" + (ServerUrl ?? "").Trim() + Environment.NewLine +
                                 "preferLan=" + (PreferLanFirst ? "true" : "false") + Environment.NewLine +
                                 "helperName=" + (HelperName ?? "").Trim() + Environment.NewLine;
                File.WriteAllText(ConfigPath, content, Encoding.UTF8);
            }
            catch { }
        }

        public static string NormalizeWsUrl(string input)
        {
            string u = (input ?? "").Trim();
            if (u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                u = "wss://" + u.Substring(8);
            else if (u.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                u = "ws://" + u.Substring(7);
            else if (!u.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) && !u.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
                u = "ws://" + u;

            if (u.EndsWith("/")) u = u.Substring(0, u.Length - 1);
            if (!u.EndsWith("/ws", StringComparison.OrdinalIgnoreCase)) u = u + "/ws";
            return u;
        }

        public static string DiscoverLanServer()
        {
            UdpClient udp = null;
            try
            {
                udp = new UdpClient();
                udp.EnableBroadcast = true;
                udp.Client.ReceiveTimeout = 800;
                byte[] query = Encoding.UTF8.GetBytes("MALASBANGUN_DISCOVER");
                IPEndPoint bcast = new IPEndPoint(IPAddress.Broadcast, EmbeddedLanServer.UDP_PORT);

                for (int attempt = 0; attempt < 2; attempt++)
                {
                    udp.Send(query, query.Length, bcast);
                    try
                    {
                        IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                        byte[] resp = udp.Receive(ref remote);
                        string text = Encoding.UTF8.GetString(resp).Trim();
                        if (text.StartsWith("MALASBANGUN_HERE:"))
                        {
                            string portPart = text.Substring("MALASBANGUN_HERE:".Length).Trim();
                            return "ws://" + remote.Address.ToString() + ":" + portPart + "/ws";
                        }
                    }
                    catch (SocketException)
                    {
                        // Timeout, retry once
                    }
                }
            }
            catch { }
            finally
            {
                try { if (udp != null) udp.Close(); } catch { }
            }
            return null;
        }
    }

    // =========================================================================
    // Win32 Native Input Helper (Mouse + Keyboard)
    // =========================================================================
    static class NativeInput
    {
        [DllImport("user32.dll")]
        private static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, int dwData, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;

        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        public static void MoveMouse(double normX, double normY)
        {
            Rectangle bounds = Screen.PrimaryScreen.Bounds;
            int x = bounds.X + (int)Math.Round(Clamp(normX, 0.0, 1.0) * (bounds.Width - 1));
            int y = bounds.Y + (int)Math.Round(Clamp(normY, 0.0, 1.0) * (bounds.Height - 1));
            SetCursorPos(x, y);
        }

        public static void MouseAction(string action, double normX, double normY, string button, int delta)
        {
            MoveMouse(normX, normY);
            if (action == "down")
            {
                if (button == "right") mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, UIntPtr.Zero);
                else if (button == "middle") mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, UIntPtr.Zero);
                else mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
            }
            else if (action == "up")
            {
                if (button == "right") mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, UIntPtr.Zero);
                else if (button == "middle") mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, UIntPtr.Zero);
                else mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
            }
            else if (action == "wheel")
            {
                mouse_event(MOUSEEVENTF_WHEEL, 0, 0, delta, UIntPtr.Zero);
            }
        }

        private static bool IsExtendedKey(byte vk)
        {
            return (vk >= 0x21 && vk <= 0x2E)
                || vk == 0x5B || vk == 0x5C
                || vk == 0xA3 || vk == 0xA5
                || vk == 0x6F;
        }

        public static void KeyAction(string action, int vkCode)
        {
            if (vkCode <= 0 || vkCode > 255) return;
            byte vk = (byte)vkCode;
            byte scan = (byte)MapVirtualKey(vk, 0);
            uint flags = IsExtendedKey(vk) ? KEYEVENTF_EXTENDEDKEY : 0;
            if (action == "up") flags |= KEYEVENTF_KEYUP;
            keybd_event(vk, scan, flags, UIntPtr.Zero);
        }

        public static void KeyCombo(List<int> vks)
        {
            if (vks == null || vks.Count == 0) return;
            for (int i = 0; i < vks.Count; i++)
            {
                KeyAction("down", vks[i]);
                Thread.Sleep(15);
            }
            Thread.Sleep(25);
            for (int i = vks.Count - 1; i >= 0; i--)
            {
                KeyAction("up", vks[i]);
                Thread.Sleep(10);
            }
        }

        private static double Clamp(double val, double min, double max)
        {
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }
    }

    // =========================================================================
    // Translucent Click-Through Pointer Guide Overlay (Senior Visual Guide)
    // =========================================================================
    class PointerOverlayForm : Form
    {
        private readonly System.Windows.Forms.Timer _hideTimer;
        private string _labelText = "KLIK DI SINI";

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x20 | 0x8 | 0x80 | 0x08000000;
                return cp;
            }
        }

        public PointerOverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.BackColor = Color.Magenta;
            this.TransparencyKey = Color.Magenta;
            this.Size = new Size(260, 154);
            this.DoubleBuffered = true;

            _hideTimer = new System.Windows.Forms.Timer();
            _hideTimer.Interval = 4500;
            _hideTimer.Tick += delegate
            {
                _hideTimer.Stop();
                this.Hide();
            };
        }

        public void ShowPointerAt(double normX, double normY, string label)
        {
            Rectangle bounds = Screen.PrimaryScreen.Bounds;
            int px = bounds.X + (int)Math.Round(normX * (bounds.Width - 1));
            int py = bounds.Y + (int)Math.Round(normY * (bounds.Height - 1));

            _labelText = string.IsNullOrEmpty(label) ? "KLIK DI SINI" : label.Trim().ToUpper();
            if (_labelText.Length > 26) _labelText = _labelText.Substring(0, 26);

            this.Location = new Point(px - 130, py - 56);
            this.Invalidate();
            if (!this.Visible) this.Show();
            _hideTimer.Stop();
            _hideTimer.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle ringRect = new Rectangle(90, 16, 80, 80);
            using (Pen whitePen = new Pen(Color.White, 12f)) g.DrawEllipse(whitePen, ringRect);
            using (Pen redPen = new Pen(Color.FromArgb(200, 25, 25), 7f)) g.DrawEllipse(redPen, ringRect);
            using (Brush dotBrush = new SolidBrush(Color.FromArgb(200, 25, 25))) g.FillEllipse(dotBrush, 124, 50, 12, 12);

            using (Font labelFont = new Font("Segoe UI", 12f, FontStyle.Bold))
            {
                SizeF textSize = g.MeasureString(_labelText, labelFont);
                int boxW = Math.Min(250, (int)Math.Ceiling(textSize.Width) + 24);
                int boxH = (int)Math.Ceiling(textSize.Height) + 12;
                int boxX = (this.Width - boxW) / 2;
                int boxY = 104;

                using (Brush bg = new SolidBrush(Color.FromArgb(26, 29, 25)))
                using (Pen border = new Pen(Color.White, 2f))
                {
                    g.FillRectangle(bg, boxX, boxY, boxW, boxH);
                    g.DrawRectangle(border, boxX, boxY, boxW, boxH);
                }
                using (Brush textBrush = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(_labelText, labelFont, textBrush, new RectangleF(boxX, boxY, boxW, boxH), sf);
                }
            }
        }
    }

    // =========================================================================
    // Settings Dialog (Internet Relay URL & Hybrid Preference)
    // =========================================================================
    class ServerSettingsDialog : Form
    {
        private readonly RoundedTextBox _txtUrl;
        private readonly CheckBox _chkPreferLan;
        private readonly AppConfig _config;

        public ServerSettingsDialog(AppConfig config)
        {
            _config = config;
            this.Text = "Pengaturan Server - MalasBangun";
            this.BackColor = ThemePalette.Surface;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size(512, 296);
            this.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            this.KeyPreview = true;
            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { this.DialogResult = DialogResult.Cancel; this.Close(); }
            };

            Label lblTitle = new Label();
            lblTitle.Text = "Pengaturan Server Internet";
            lblTitle.Font = new Font("Segoe UI", 13.5f, FontStyle.Bold);
            lblTitle.ForeColor = ThemePalette.Ink;
            lblTitle.Location = new Point(24, 20);
            lblTitle.Size = new Size(464, 28);
            this.Controls.Add(lblTitle);

            Label lblDesc = new Label();
            lblDesc.Text = "Server Internet bawaan sudah tertanam otomatis di aplikasi ini. Ubah kolom di bawah hanya jika Anda ingin memakai server pribadi lain.";
            lblDesc.ForeColor = ThemePalette.Muted;
            lblDesc.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            lblDesc.Location = new Point(24, 52);
            lblDesc.Size = new Size(464, 48);
            this.Controls.Add(lblDesc);

            _txtUrl = new RoundedTextBox();
            _txtUrl.Text = _config.ServerUrl ?? "";
            _txtUrl.Location = new Point(24, 112);
            _txtUrl.Size = new Size(464, 44);
            this.Controls.Add(_txtUrl);

            _chkPreferLan = new CheckBox();
            _chkPreferLan.Text = "Utamakan Wi-Fi rumah dulu sebelum lewat Internet";
            _chkPreferLan.Checked = _config.PreferLanFirst;
            _chkPreferLan.ForeColor = ThemePalette.ControlInk;
            _chkPreferLan.Location = new Point(24, 170);
            _chkPreferLan.Size = new Size(464, 26);
            this.Controls.Add(_chkPreferLan);

            ShadcnButton btnReset = new ShadcnButton();
            btnReset.Text = "Kembalikan Bawaan";
            btnReset.Variant = ButtonVariant.Secondary;
            btnReset.CornerRadius = 10;
            btnReset.Location = new Point(24, 222);
            btnReset.Size = new Size(190, 44);
            btnReset.Click += delegate
            {
                _txtUrl.Text = BuildConfig.BUILTIN_RELAY_URL;
                _chkPreferLan.Checked = true;
            };
            this.Controls.Add(btnReset);

            ShadcnButton btnSave = new ShadcnButton();
            btnSave.Text = "Simpan Pengaturan";
            btnSave.Variant = ButtonVariant.Primary;
            btnSave.CornerRadius = 10;
            btnSave.Location = new Point(288, 222);
            btnSave.Size = new Size(200, 44);
            btnSave.Click += delegate
            {
                _config.ServerUrl = _txtUrl.Text.Trim();
                _config.PreferLanFirst = _chkPreferLan.Checked;
                _config.Save();
                this.DialogResult = DialogResult.OK;
                this.Close();
            };
            this.Controls.Add(btnSave);
        }
    }
}
