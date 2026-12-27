using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MalasBangun
{
    // =========================================================================
    // Menu 1: MINTA TOLONG (Help-Seeker View - Senior-Friendly & Celeron-Safe)
    // =========================================================================
    class HelpSeekerForm : Form
    {
        private readonly AppConfig _config;
        private readonly Action _onBackHome;

        private Label _lblStatusBadge;
        private Label _lblGuidance;
        private Panel _codePanel;
        private Label _lblCodeValue;
        private Label _lblConnectionMode;
        private Button _btnPrimary;

        private SimpleWebSocketClient _ws;
        private PointerOverlayForm _pointerOverlay;
        private Thread _captureThread;
        private volatile bool _isSharing;
        private volatile bool _hasHelper;
        private volatile int _capMaxWidth = 768;
        private volatile int _capFps = 8;
        private volatile int _capJpegQuality = 50;

        public HelpSeekerForm(AppConfig config, Action onBackHome)
        {
            _config = config;
            _onBackHome = onBackHome;

            this.Text = "MalasBangun - Minta Tolong";
            this.BackColor = ThemePalette.Bg;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(510, 500);
            this.KeyPreview = true;
            this.Font = new Font("Segoe UI", 11f, FontStyle.Regular);

            _pointerOverlay = new PointerOverlayForm();

            BuildUI();

            this.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape && _isSharing)
                {
                    StopSharing("Anda menekan tombol ESC untuk berhenti.");
                }
            };

            this.FormClosing += delegate
            {
                StopSharing("");
                try { _pointerOverlay.Close(); } catch { }
            };
        }

        private void BuildUI()
        {
            int pad = 24;
            int contentW = this.ClientSize.Width - (pad * 2);

            // Top bar: Back button + Settings button
            Button btnBack = new Button();
            btnBack.Text = "Kembali ke Menu Utama";
            btnBack.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnBack.BackColor = ThemePalette.Card;
            btnBack.ForeColor = ThemePalette.Ink;
            btnBack.FlatStyle = FlatStyle.Flat;
            btnBack.FlatAppearance.BorderColor = ThemePalette.BorderStrong;
            btnBack.Cursor = Cursors.Hand;
            btnBack.Location = new Point(pad, 16);
            btnBack.Size = new Size(206, 44);
            btnBack.Click += delegate
            {
                StopSharing("");
                if (_onBackHome != null) _onBackHome();
                this.Close();
            };
            this.Controls.Add(btnBack);

            Button btnSettings = new Button();
            btnSettings.Text = "Pengaturan Server";
            btnSettings.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            btnSettings.BackColor = ThemePalette.CardMuted;
            btnSettings.ForeColor = ThemePalette.Ink;
            btnSettings.FlatStyle = FlatStyle.Flat;
            btnSettings.FlatAppearance.BorderColor = ThemePalette.Border;
            btnSettings.Cursor = Cursors.Hand;
            btnSettings.Location = new Point(this.ClientSize.Width - pad - 172, 16);
            btnSettings.Size = new Size(172, 44);
            btnSettings.Click += delegate
            {
                using (ServerSettingsDialog dlg = new ServerSettingsDialog(_config))
                {
                    dlg.ShowDialog(this);
                }
            };
            this.Controls.Add(btnSettings);

            // Heading
            Label lblTitle = new Label();
            lblTitle.Text = "Minta Tolong (Bagikan Layar)";
            lblTitle.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            lblTitle.ForeColor = ThemePalette.Ink;
            lblTitle.Location = new Point(pad, 72);
            lblTitle.Size = new Size(contentW, 34);
            this.Controls.Add(lblTitle);

            // Status & Plain-Language Guidance Card
            Panel statusCard = new Panel();
            statusCard.BackColor = ThemePalette.Card;
            statusCard.Location = new Point(pad, 114);
            statusCard.Size = new Size(contentW, 116);
            statusCard.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Border, 2f))
                    e.Graphics.DrawRectangle(p, 1, 1, statusCard.Width - 2, statusCard.Height - 2);
            };

            _lblStatusBadge = new Label();
            _lblStatusBadge.Text = "STATUS: SIAP MEMULAI";
            _lblStatusBadge.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            _lblStatusBadge.ForeColor = ThemePalette.Pine;
            _lblStatusBadge.Location = new Point(16, 12);
            _lblStatusBadge.Size = new Size(contentW - 32, 24);
            statusCard.Controls.Add(_lblStatusBadge);

            _lblGuidance = new Label();
            _lblGuidance.Text = "Tekan tombol hijau besar di bawah ini. Laptop Anda akan otomatis terhubung ke pembantu di Wi-Fi rumah, atau menampilkan 6 angka kode bantuan.";
            _lblGuidance.Font = new Font("Segoe UI", 11f, FontStyle.Regular);
            _lblGuidance.ForeColor = ThemePalette.Ink;
            _lblGuidance.Location = new Point(16, 38);
            _lblGuidance.Size = new Size(contentW - 32, 68);
            statusCard.Controls.Add(_lblGuidance);
            this.Controls.Add(statusCard);

            // Giant 6-Digit Room Code Panel
            _codePanel = new Panel();
            _codePanel.BackColor = ThemePalette.CardMuted;
            _codePanel.Location = new Point(pad, 244);
            _codePanel.Size = new Size(contentW, 118);
            _codePanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Border, 2f))
                    e.Graphics.DrawRectangle(p, 1, 1, _codePanel.Width - 2, _codePanel.Height - 2);
            };

            Label lblCodeCaption = new Label();
            lblCodeCaption.Text = "KODE BANTUAN ANDA";
            lblCodeCaption.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            lblCodeCaption.ForeColor = ThemePalette.InkMuted;
            lblCodeCaption.TextAlign = ContentAlignment.MiddleCenter;
            lblCodeCaption.Location = new Point(10, 10);
            lblCodeCaption.Size = new Size(contentW - 20, 22);
            _codePanel.Controls.Add(lblCodeCaption);

            _lblCodeValue = new Label();
            _lblCodeValue.Text = "--- ---";
            _lblCodeValue.Font = new Font("Segoe UI", 34f, FontStyle.Bold);
            _lblCodeValue.ForeColor = ThemePalette.Ink;
            _lblCodeValue.TextAlign = ContentAlignment.MiddleCenter;
            _lblCodeValue.Location = new Point(10, 32);
            _lblCodeValue.Size = new Size(contentW - 20, 56);
            _codePanel.Controls.Add(_lblCodeValue);

            _lblConnectionMode = new Label();
            _lblConnectionMode.Text = "Belum tersambung";
            _lblConnectionMode.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _lblConnectionMode.ForeColor = ThemePalette.InkMuted;
            _lblConnectionMode.TextAlign = ContentAlignment.MiddleCenter;
            _lblConnectionMode.Location = new Point(10, 90);
            _lblConnectionMode.Size = new Size(contentW - 20, 22);
            _codePanel.Controls.Add(_lblConnectionMode);
            this.Controls.Add(_codePanel);

            // Giant 68px Primary Action Button
            _btnPrimary = new Button();
            _btnPrimary.Text = "MINTA TOLONG SEKARANG";
            _btnPrimary.Font = new Font("Segoe UI", 14.5f, FontStyle.Bold);
            _btnPrimary.BackColor = ThemePalette.Pine;
            _btnPrimary.ForeColor = Color.White;
            _btnPrimary.FlatStyle = FlatStyle.Flat;
            _btnPrimary.FlatAppearance.BorderSize = 0;
            _btnPrimary.Cursor = Cursors.Hand;
            _btnPrimary.Location = new Point(pad, 378);
            _btnPrimary.Size = new Size(contentW, 68);
            _btnPrimary.Click += delegate
            {
                if (_isSharing) StopSharing("Berbagi layar dihentikan.");
                else StartSharing();
            };
            this.Controls.Add(_btnPrimary);

            Label lblEscHint = new Label();
            lblEscHint.Text = "Privasi aman: Anda bisa tekan tombol ESC di keyboard kapan saja untuk berhenti.";
            lblEscHint.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            lblEscHint.ForeColor = ThemePalette.InkMuted;
            lblEscHint.TextAlign = ContentAlignment.MiddleCenter;
            lblEscHint.Location = new Point(pad, 456);
            lblEscHint.Size = new Size(contentW, 24);
            this.Controls.Add(lblEscHint);
        }

        private void UiInvoke(Action action)
        {
            if (this.IsDisposed) return;
            if (this.InvokeRequired)
            {
                try { this.BeginInvoke(action); } catch { }
            }
            else
            {
                action();
            }
        }

        private void StartSharing()
        {
            _isSharing = true;
            _hasHelper = false;
            _btnPrimary.Enabled = false;
            _btnPrimary.Text = "MENCARI PEMBANTU...";
            _lblStatusBadge.Text = "STATUS: MENCARI LAPTOP PEMBANTU...";
            _lblStatusBadge.ForeColor = ThemePalette.AmberInk;
            _lblGuidance.Text = "Mohon tunggu sebentar. Pastikan orang yang membantu sudah membuka menu BANTU di aplikasi MalasBangun mereka.";
            _lblCodeValue.Text = "...";
            _lblConnectionMode.Text = "Mencari di Wi-Fi rumah...";

            string customUrl = (_config.ServerUrl ?? "").Trim();
            bool preferLan = _config.PreferLanFirst;

            Thread connectThread = new Thread(delegate()
            {
                try
                {
                    string targetWsUrl = null;
                    string modeLabel = "";

                    if (preferLan || string.IsNullOrEmpty(customUrl))
                    {
                        string discovered = AppConfig.DiscoverLanServer();
                        if (!string.IsNullOrEmpty(discovered))
                        {
                            targetWsUrl = discovered;
                            modeLabel = "Tersambung via Wi-Fi Rumah (Otomatis)";
                        }
                    }

                    if (string.IsNullOrEmpty(targetWsUrl) && !string.IsNullOrEmpty(customUrl))
                    {
                        targetWsUrl = AppConfig.NormalizeWsUrl(customUrl);
                        modeLabel = targetWsUrl.StartsWith("wss://", StringComparison.OrdinalIgnoreCase)
                            ? "Tersambung via Internet (Aman)"
                            : "Tersambung ke Server Alamat Manual";
                    }

                    if (string.IsNullOrEmpty(targetWsUrl))
                    {
                        targetWsUrl = "ws://127.0.0.1:" + EmbeddedLanServer.DEFAULT_PORT + "/ws";
                        modeLabel = "Tersambung ke Server Lokal (PC ini)";
                    }

                    SimpleWebSocketClient client = new SimpleWebSocketClient();
                    client.OnTextMessage += HandleServerMessage;
                    client.OnClosed += delegate
                    {
                        UiInvoke(delegate()
                        {
                            if (_isSharing)
                            {
                                StopSharing("Koneksi terputus. Tekan tombol hijau lagi jika masih membutuhkan bantuan.");
                            }
                        });
                    };

                    client.Connect(targetWsUrl);
                    _ws = client;

                    Rectangle bounds = Screen.PrimaryScreen.Bounds;
                    string regJson = string.Format(
                        "{{\"type\":\"register_host\",\"deviceName\":\"{0}\",\"osVersion\":\"{1}\",\"screenWidth\":{2},\"screenHeight\":{3}}}",
                        MiniJson.Escape(Environment.MachineName),
                        MiniJson.Escape(Environment.OSVersion.VersionString),
                        bounds.Width,
                        bounds.Height);
                    client.SendText(regJson);

                    string finalMode = modeLabel;
                    UiInvoke(delegate()
                    {
                        _btnPrimary.Enabled = true;
                        _btnPrimary.Text = "BERHENTI BERBAGI LAYAR";
                        _btnPrimary.BackColor = ThemePalette.Danger;
                        _lblConnectionMode.Text = finalMode;
                    });

                    _captureThread = new Thread(CaptureLoop);
                    _captureThread.IsBackground = true;
                    _captureThread.Start();
                }
                catch
                {
                    UiInvoke(delegate()
                    {
                        StopSharing("Belum menemukan laptop pembantu. Minta orang yang membantu membuka MalasBangun lalu pilih menu BANTU terlebih dahulu (atau isi alamat server di Pengaturan jika beda Wi-Fi).");
                    });
                }
            });
            connectThread.IsBackground = true;
            connectThread.Start();
        }

        private void HandleServerMessage(string rawJson)
        {
            Dictionary<string, object> msg = MiniJson.ParseObject(rawJson);
            string type = MiniJson.GetString(msg, "type", "");

            if (type == "registered")
            {
                string code = MiniJson.GetString(msg, "code", "000000");
                string formatted = code.Length == 6 ? (code.Substring(0, 3) + " " + code.Substring(3)) : code;
                UiInvoke(delegate()
                {
                    _codePanel.BackColor = ThemePalette.CardMuted;
                    _lblStatusBadge.Text = "STATUS: MENUNGGU PEMBANTU MASUK";
                    _lblStatusBadge.ForeColor = ThemePalette.Pine;
                    _lblGuidance.Text = "Sebutkan 6 angka di bawah ke orang yang membantu. Jika satu Wi-Fi rumah, nama laptop Anda juga langsung muncul di layar mereka.";
                    _lblCodeValue.Text = formatted;
                });
            }
            else if (type == "helper_joined")
            {
                string helperName = MiniJson.GetString(msg, "helperName", "Pembantu");
                _hasHelper = true;
                UiInvoke(delegate()
                {
                    _codePanel.BackColor = ThemePalette.AmberBg;
                    _lblStatusBadge.Text = "SEDANG DIBANTU OLEH: " + helperName.ToUpper();
                    _lblStatusBadge.ForeColor = ThemePalette.AmberInk;
                    _lblGuidance.Text = "Layar Anda sedang dilihat oleh " + helperName + ". Tekan tombol merah di bawah atau tombol ESC kapan saja untuk berhenti.";
                });
            }
            else if (type == "helper_left")
            {
                _hasHelper = false;
                UiInvoke(delegate()
                {
                    _codePanel.BackColor = ThemePalette.CardMuted;
                    _lblStatusBadge.Text = "STATUS: MENUNGGU PEMBANTU MASUK";
                    _lblStatusBadge.ForeColor = ThemePalette.Pine;
                    _lblGuidance.Text = "Pembantu telah selesai. Kode bantuan Anda masih aktif jika masih perlu bantuan, atau tekan tombol merah untuk berhenti.";
                });
            }
            else if (type == "mouse")
            {
                if (!_hasHelper) return;
                NativeInput.MouseAction(
                    MiniJson.GetString(msg, "action", "move"),
                    MiniJson.GetDouble(msg, "x", 0.5),
                    MiniJson.GetDouble(msg, "y", 0.5),
                    MiniJson.GetString(msg, "button", "left"),
                    MiniJson.GetInt(msg, "delta", 0));
            }
            else if (type == "key")
            {
                if (!_hasHelper) return;
                NativeInput.KeyAction(MiniJson.GetString(msg, "action", "down"), MiniJson.GetInt(msg, "vk", 0));
            }
            else if (type == "combo")
            {
                if (!_hasHelper) return;
                NativeInput.KeyCombo(MiniJson.GetIntList(msg, "keys"));
            }
            else if (type == "pointer")
            {
                if (!_hasHelper) return;
                double x = MiniJson.GetDouble(msg, "x", 0.5);
                double y = MiniJson.GetDouble(msg, "y", 0.5);
                string label = MiniJson.GetString(msg, "label", "KLIK DI SINI");
                UiInvoke(delegate() { _pointerOverlay.ShowPointerAt(x, y, label); });
            }
            else if (type == "quality")
            {
                _capMaxWidth = Math.Max(480, Math.Min(1600, MiniJson.GetInt(msg, "maxWidth", 768)));
                _capFps = Math.Max(3, Math.Min(20, MiniJson.GetInt(msg, "fps", 8)));
                _capJpegQuality = Math.Max(25, Math.Min(90, MiniJson.GetInt(msg, "jpegQuality", 50)));
            }
            else if (type == "ping")
            {
                double t = MiniJson.GetDouble(msg, "t", 0);
                if (_ws != null && _ws.IsConnected)
                {
                    _ws.SendText("{\"type\":\"pong\",\"t\":" + t.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "}");
                }
            }
        }

        public void StopSharing(string statusMessage)
        {
            _isSharing = false;
            _hasHelper = false;

            SimpleWebSocketClient oldWs = _ws;
            _ws = null;
            if (oldWs != null)
            {
                try { oldWs.SendText("{\"type\":\"end_session\"}"); } catch { }
                try { oldWs.Close(); } catch { }
            }

            UiInvoke(delegate()
            {
                _pointerOverlay.Hide();
                _codePanel.BackColor = ThemePalette.CardMuted;
                _btnPrimary.Enabled = true;
                _btnPrimary.Text = "MINTA TOLONG SEKARANG";
                _btnPrimary.BackColor = ThemePalette.Pine;
                _lblCodeValue.Text = "--- ---";
                _lblStatusBadge.Text = "STATUS: SIAP MEMULAI";
                _lblStatusBadge.ForeColor = ThemePalette.Pine;
                _lblConnectionMode.Text = "Belum tersambung";
                _lblGuidance.Text = string.IsNullOrEmpty(statusMessage)
                    ? "Tekan tombol hijau besar di bawah ini. Laptop Anda akan otomatis terhubung ke pembantu di Wi-Fi rumah, atau menampilkan 6 angka kode bantuan."
                    : statusMessage;
            });
        }

        private void CaptureLoop()
        {
            ImageCodecInfo jpegCodec = GetJpegCodec();
            if (jpegCodec == null) return;

            Bitmap rawBmp = null;
            Bitmap scaledBmp = null;
            MemoryStream ms = new MemoryStream(65536);
            ulong lastHash = 0;
            DateTime lastSentUtc = DateTime.MinValue;
            int lastRawW = 0, lastRawH = 0, lastScaledW = 0, lastScaledH = 0;

            try
            {
                while (_isSharing)
                {
                    if (!_hasHelper || _ws == null || !_ws.IsConnected)
                    {
                        lastHash = 0;
                        Thread.Sleep(250);
                        continue;
                    }

                    DateTime frameStart = DateTime.UtcNow;
                    Rectangle bounds = Screen.PrimaryScreen.Bounds;
                    int rawW = bounds.Width;
                    int rawH = bounds.Height;
                    int targetMaxW = _capMaxWidth;

                    int scaledW = rawW;
                    int scaledH = rawH;
                    if (rawW > targetMaxW)
                    {
                        double ratio = (double)targetMaxW / rawW;
                        scaledW = targetMaxW;
                        scaledH = Math.Max(240, (int)Math.Round(rawH * ratio));
                    }

                    if (rawBmp == null || rawW != lastRawW || rawH != lastRawH)
                    {
                        if (rawBmp != null) rawBmp.Dispose();
                        rawBmp = new Bitmap(rawW, rawH, PixelFormat.Format24bppRgb);
                        lastRawW = rawW;
                        lastRawH = rawH;
                    }

                    if (scaledBmp == null || scaledW != lastScaledW || scaledH != lastScaledH)
                    {
                        if (scaledBmp != null) scaledBmp.Dispose();
                        scaledBmp = new Bitmap(scaledW, scaledH, PixelFormat.Format24bppRgb);
                        lastScaledW = scaledW;
                        lastScaledH = scaledH;
                    }

                    using (Graphics g = Graphics.FromImage(rawBmp))
                    {
                        g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
                        try
                        {
                            Point cur = Cursor.Position;
                            int cx = cur.X - bounds.X;
                            int cy = cur.Y - bounds.Y;
                            if (cx >= 0 && cy >= 0 && cx < rawW && cy < rawH)
                            {
                                Point[] arrow = new Point[] {
                                    new Point(cx, cy),
                                    new Point(cx, cy + 16),
                                    new Point(cx + 4, cy + 12),
                                    new Point(cx + 11, cy + 12)
                                };
                                g.FillPolygon(Brushes.White, arrow);
                                g.DrawPolygon(Pens.Black, arrow);
                            }
                        }
                        catch { }
                    }

                    using (Graphics sg = Graphics.FromImage(scaledBmp))
                    {
                        sg.InterpolationMode = InterpolationMode.Bilinear;
                        sg.CompositingQuality = CompositingQuality.HighSpeed;
                        sg.DrawImage(rawBmp, 0, 0, scaledW, scaledH);
                    }

                    ulong hash = ComputeFastBitmapHash(scaledBmp);
                    bool forceKeyframe = (DateTime.UtcNow - lastSentUtc).TotalMilliseconds > 2500;
                    if (hash != lastHash || forceKeyframe)
                    {
                        lastHash = hash;
                        lastSentUtc = DateTime.UtcNow;

                        ms.SetLength(0);
                        using (EncoderParameters ep = new EncoderParameters(1))
                        {
                            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)_capJpegQuality);
                            scaledBmp.Save(ms, jpegCodec, ep);
                        }

                        byte[] jpegBuf = ms.GetBuffer();
                        int jpegLen = (int)ms.Length;
                        if (_ws != null && _ws.IsConnected && _hasHelper)
                        {
                            _ws.SendBinary(jpegBuf, 0, jpegLen);
                        }
                    }

                    int intervalMs = Math.Max(50, 1000 / Math.Max(1, _capFps));
                    int elapsedMs = (int)(DateTime.UtcNow - frameStart).TotalMilliseconds;
                    int sleepMs = intervalMs - elapsedMs;
                    if (sleepMs > 10) Thread.Sleep(sleepMs);
                }
            }
            catch { }
            finally
            {
                if (rawBmp != null) rawBmp.Dispose();
                if (scaledBmp != null) scaledBmp.Dispose();
                ms.Dispose();
            }
        }

        private static ulong ComputeFastBitmapHash(Bitmap bmp)
        {
            ulong hash = 14695981039346656037UL;
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                int stride = data.Stride;
                byte[] rowBuf = new byte[Math.Abs(stride)];
                int stepY = Math.Max(1, bmp.Height / 20);
                int stepX = Math.Max(3, (bmp.Width / 20) * 3);

                for (int y = 0; y < bmp.Height; y += stepY)
                {
                    IntPtr rowPtr = new IntPtr(data.Scan0.ToInt64() + (long)y * stride);
                    Marshal.Copy(rowPtr, rowBuf, 0, rowBuf.Length);
                    for (int x = 0; x + 2 < rowBuf.Length; x += stepX)
                    {
                        hash ^= rowBuf[x];
                        hash *= 1099511628211UL;
                        hash ^= rowBuf[x + 1];
                        hash *= 1099511628211UL;
                    }
                }
            }
            finally
            {
                bmp.UnlockBits(data);
            }
            return hash;
        }

        private static ImageCodecInfo GetJpegCodec()
        {
            ImageCodecInfo[] codecs = ImageCodecInfo.GetImageEncoders();
            for (int i = 0; i < codecs.Length; i++)
            {
                if (codecs[i].MimeType == "image/jpeg") return codecs[i];
            }
            return null;
        }
    }
}
