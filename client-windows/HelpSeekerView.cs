using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    // Menu 1: MINTA TOLONG (shadcn Monochrome Card + Senior-Friendly Readout)
    // =========================================================================
    class HelpSeekerForm : Form
    {
        private readonly AppConfig _config;
        private readonly Action _onBackHome;
        private readonly ToolTip _toolTip;

        private StatusPill _statusPill;
        private Label _lblGuidance;
        private RoundedCard _codeBox;
        private Label _lblCodeValue;
        private Label _lblConnectionMode;
        private ShadcnButton _btnCopyCode;
        private ShadcnButton _btnPrimary;

        private SimpleWebSocketClient _ws;
        private PointerOverlayForm _pointerOverlay;
        private FileTransferEngine _fileEngine;
        private ShadcnButton _btnOpenFiles;
        private Thread _captureThread;
        private string _activeRawCode = "";
        private volatile bool _isSharing;
        private volatile bool _hasHelper;
        private volatile int _capMaxWidth = 1024;
        private volatile int _capFps = 18;
        private volatile int _capJpegQuality = 52;

        public HelpSeekerForm(AppConfig config, Action onBackHome)
        {
            _config = config;
            _onBackHome = onBackHome;
            _toolTip = new ToolTip();

            this.Text = "MalasBangun - Minta Tolong";
            this.BackColor = ThemePalette.Wash;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(540, 540);
            this.KeyPreview = true;
            this.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);

            _pointerOverlay = new PointerOverlayForm();
            _fileEngine = new FileTransferEngine();
            _fileEngine.OnProgress += delegate(string label, int done, int total)
            {
                int pct = total > 0 ? (int)Math.Round(done * 100.0 / total) : 0;
                UiInvoke(delegate()
                {
                    _lblConnectionMode.Text = label + " (" + pct + "%)";
                });
            };
            _fileEngine.OnFileReceived += delegate(string fileName, string savedPath)
            {
                UiInvoke(delegate()
                {
                    _lblGuidance.Text = "File \"" + fileName + "\" berhasil diterima dan disimpan di Desktop\\File dari MalasBangun.";
                    _lblConnectionMode.Text = "File masuk: " + fileName;
                    if (_btnOpenFiles != null) _btnOpenFiles.Visible = true;
                });
            };

            BuildUI();
            this.Shown += delegate { this.ActiveControl = null; };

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
                try { _fileEngine.Dispose(); } catch { }
                try { _pointerOverlay.Close(); } catch { }
            };
        }

        private void BuildUI()
        {
            int pad = 24;
            int contentW = this.ClientSize.Width - (pad * 2);

            // Clean White Top Header (62px)
            Panel header = new Panel();
            header.BackColor = ThemePalette.Surface;
            header.Location = new Point(0, 0);
            header.Size = new Size(this.ClientSize.Width, 64);
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Edge, 1f))
                    e.Graphics.DrawLine(p, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            BackIconButton btnBack = new BackIconButton();
            btnBack.Location = new Point(pad, 14);
            btnBack.Size = new Size(36, 36);
            btnBack.Click += delegate
            {
                StopSharing("");
                if (_onBackHome != null) _onBackHome();
                this.Close();
            };
            _toolTip.SetToolTip(btnBack, "Kembali ke Menu Utama");
            header.Controls.Add(btnBack);

            Label lblHeaderTitle = new Label();
            lblHeaderTitle.Text = "Minta Tolong";
            lblHeaderTitle.Font = new Font("Segoe UI", 13.5f, FontStyle.Bold);
            lblHeaderTitle.ForeColor = ThemePalette.Ink;
            lblHeaderTitle.BackColor = ThemePalette.Surface;
            lblHeaderTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblHeaderTitle.Location = new Point(72, 16);
            lblHeaderTitle.Size = new Size(this.ClientSize.Width - 144, 32);
            header.Controls.Add(lblHeaderTitle);

            GearIconButton btnSettings = new GearIconButton();
            btnSettings.Location = new Point(this.ClientSize.Width - pad - 36, 14);
            btnSettings.Size = new Size(36, 36);
            btnSettings.Click += delegate
            {
                using (ServerSettingsDialog dlg = new ServerSettingsDialog(_config))
                {
                    dlg.ShowDialog(this);
                }
            };
            _toolTip.SetToolTip(btnSettings, "Pengaturan Server");
            header.Controls.Add(btnSettings);
            this.Controls.Add(header);

            // Main Focal White Card (16px radius)
            RoundedCard mainCard = new RoundedCard();
            mainCard.CornerRadius = 16;
            mainCard.FillColor = ThemePalette.Surface;
            mainCard.BorderColor = ThemePalette.Edge;
            mainCard.Location = new Point(pad, 88);
            mainCard.Size = new Size(contentW, 424);

            int innerPad = 24;
            int innerW = contentW - (innerPad * 2);

            _statusPill = new StatusPill();
            _statusPill.Text = "Siap memulai berbagi layar";
            _statusPill.DotColor = ThemePalette.Muted;
            _statusPill.FillColor = ThemePalette.Wash;
            _statusPill.TextColor = ThemePalette.ControlInk;
            _statusPill.Location = new Point(innerPad, 22);
            _statusPill.Size = new Size(innerW, 32);
            mainCard.Controls.Add(_statusPill);

            _lblGuidance = new Label();
            _lblGuidance.Text = "Tekan tombol hitam di bawah ini. Laptop Anda akan otomatis mencari pembantu di Wi-Fi rumah, atau tersambung lewat Internet dan menampilkan 6 angka kode bantuan.";
            _lblGuidance.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);
            _lblGuidance.ForeColor = ThemePalette.Muted;
            _lblGuidance.BackColor = ThemePalette.Surface;
            _lblGuidance.Location = new Point(innerPad, 64);
            _lblGuidance.Size = new Size(innerW, 66);
            mainCard.Controls.Add(_lblGuidance);

            // Nested Code Readout Panel (#F5F5F5 wash, 12px radius)
            _codeBox = new RoundedCard();
            _codeBox.CornerRadius = 12;
            _codeBox.FillColor = ThemePalette.Wash;
            _codeBox.BorderColor = ThemePalette.Edge;
            _codeBox.Location = new Point(innerPad, 140);
            _codeBox.Size = new Size(innerW, 142);

            Label lblCodeCaption = new Label();
            lblCodeCaption.Text = "Kode Bantuan Anda";
            lblCodeCaption.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            lblCodeCaption.ForeColor = ThemePalette.MutedOnWash;
            lblCodeCaption.BackColor = ThemePalette.Wash;
            lblCodeCaption.TextAlign = ContentAlignment.MiddleCenter;
            lblCodeCaption.Location = new Point(12, 12);
            lblCodeCaption.Size = new Size(innerW - 24, 22);
            _codeBox.Controls.Add(lblCodeCaption);

            _lblCodeValue = new Label();
            _lblCodeValue.Text = "--- ---";
            _lblCodeValue.Font = new Font("Segoe UI", 34f, FontStyle.Bold);
            _lblCodeValue.ForeColor = ThemePalette.Ink;
            _lblCodeValue.BackColor = ThemePalette.Wash;
            _lblCodeValue.TextAlign = ContentAlignment.MiddleCenter;
            _lblCodeValue.Location = new Point(12, 34);
            _lblCodeValue.Size = new Size(innerW - 24, 56);
            _codeBox.Controls.Add(_lblCodeValue);

            _lblConnectionMode = new Label();
            _lblConnectionMode.Text = "Belum tersambung";
            _lblConnectionMode.Font = new Font("Segoe UI", 9.2f, FontStyle.Regular);
            _lblConnectionMode.ForeColor = ThemePalette.MutedOnWash;
            _lblConnectionMode.BackColor = ThemePalette.Wash;
            _lblConnectionMode.TextAlign = ContentAlignment.MiddleLeft;
            _lblConnectionMode.Location = new Point(16, 102);
            _lblConnectionMode.Size = new Size(innerW - 156, 24);
            _codeBox.Controls.Add(_lblConnectionMode);

            _btnCopyCode = new ShadcnButton();
            _btnCopyCode.Text = "Salin Kode";
            _btnCopyCode.Variant = ButtonVariant.Outline;
            _btnCopyCode.CornerRadius = 8;
            _btnCopyCode.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnCopyCode.Enabled = false;
            _btnCopyCode.Location = new Point(innerW - 130, 96);
            _btnCopyCode.Size = new Size(116, 34);
            _btnCopyCode.Click += delegate
            {
                if (!string.IsNullOrEmpty(_activeRawCode))
                {
                    try
                    {
                        Clipboard.SetText(_activeRawCode);
                        _btnCopyCode.Text = "Kode Disalin";
                        System.Windows.Forms.Timer resetT = new System.Windows.Forms.Timer { Interval = 2000 };
                        resetT.Tick += delegate
                        {
                            resetT.Stop();
                            resetT.Dispose();
                            if (!_btnCopyCode.IsDisposed) _btnCopyCode.Text = "Salin Kode";
                        };
                        resetT.Start();
                    }
                    catch { }
                }
            };
            _codeBox.Controls.Add(_btnCopyCode);
            mainCard.Controls.Add(_codeBox);

            // Primary Solid Black CTA (58px tall for senior accessibility)
            _btnPrimary = new ShadcnButton();
            _btnPrimary.Text = "Minta Tolong Sekarang";
            _btnPrimary.Variant = ButtonVariant.Primary;
            _btnPrimary.CornerRadius = 12;
            _btnPrimary.Font = new Font("Segoe UI", 13.5f, FontStyle.Bold);
            _btnPrimary.Location = new Point(innerPad, 302);
            _btnPrimary.Size = new Size(innerW, 58);
            _btnPrimary.Click += delegate
            {
                if (_isSharing) StopSharing("Berbagi layar dihentikan.");
                else StartSharing();
            };
            mainCard.Controls.Add(_btnPrimary);

            Label lblEscHint = new Label();
            lblEscHint.Text = "Tekan tombol merah di atas atau tombol ESC kapan saja untuk berhenti.";
            lblEscHint.Font = new Font("Segoe UI", 9.2f, FontStyle.Regular);
            lblEscHint.ForeColor = ThemePalette.Muted;
            lblEscHint.BackColor = ThemePalette.Surface;
            lblEscHint.TextAlign = ContentAlignment.MiddleCenter;
            lblEscHint.Location = new Point(innerPad, 368);
            lblEscHint.Size = new Size(innerW, 24);
            mainCard.Controls.Add(lblEscHint);

            _btnOpenFiles = new ShadcnButton();
            _btnOpenFiles.Text = "Buka Folder File Masuk";
            _btnOpenFiles.Variant = ButtonVariant.Secondary;
            _btnOpenFiles.CornerRadius = 8;
            _btnOpenFiles.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            _btnOpenFiles.Visible = false;
            _btnOpenFiles.Location = new Point((contentW - 210) / 2, 392);
            _btnOpenFiles.Size = new Size(210, 32);
            _btnOpenFiles.Click += delegate
            {
                try { Process.Start("explorer.exe", FileTransferEngine.GetDefaultHostReceiveFolder()); } catch { }
            };
            mainCard.Controls.Add(_btnOpenFiles);

            this.Controls.Add(mainCard);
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
            _activeRawCode = "";
            _btnPrimary.Enabled = false;
            _btnPrimary.Text = "Menghubungkan...";
            _btnCopyCode.Enabled = false;
            _statusPill.Text = "Mencari laptop pembantu...";
            _statusPill.DotColor = ThemePalette.Amber;
            _statusPill.FillColor = ThemePalette.Wash;
            _statusPill.TextColor = ThemePalette.ControlInk;
            _lblGuidance.Text = "Mohon tunggu sebentar. Aplikasi sedang mengecek Wi-Fi rumah, lalu menyambung ke server Internet jika diperlukan.";
            _lblCodeValue.Text = "...";
            _lblConnectionMode.Text = "Mencari koneksi...";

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
                            modeLabel = "Tersambung via Wi-Fi Rumah";
                        }
                    }

                    if (string.IsNullOrEmpty(targetWsUrl) && !string.IsNullOrEmpty(customUrl))
                    {
                        targetWsUrl = AppConfig.NormalizeWsUrl(customUrl);
                        modeLabel = targetWsUrl.StartsWith("wss://", StringComparison.OrdinalIgnoreCase)
                            ? "Tersambung via Internet (Aman)"
                            : "Tersambung ke Server Manual";
                    }

                    if (string.IsNullOrEmpty(targetWsUrl))
                    {
                        targetWsUrl = "ws://127.0.0.1:" + EmbeddedLanServer.DEFAULT_PORT + "/ws";
                        modeLabel = "Tersambung ke Server Lokal";
                    }

                    SimpleWebSocketClient client = new SimpleWebSocketClient();
                    client.OnTextMessage += HandleServerMessage;
                    client.OnClosed += delegate
                    {
                        UiInvoke(delegate()
                        {
                            if (_isSharing)
                            {
                                StopSharing("Koneksi terputus. Tekan tombol di bawah untuk menyambungkan ulang.");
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
                        _btnPrimary.Variant = ButtonVariant.Danger;
                        _btnPrimary.Text = "Berhenti Berbagi Layar";
                        _lblConnectionMode.Text = finalMode;
                    });

                    _captureThread = new Thread(CaptureLoop);
                    _captureThread.IsBackground = true;
                    _captureThread.Start();
                }
                catch (Exception ex)
                {
                    string reason = ex.Message;
                    UiInvoke(delegate()
                    {
                        StopSharing("Belum berhasil tersambung (" + reason + "). Pastikan Wi-Fi atau Internet aktif lalu coba lagi.");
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
                _activeRawCode = code;
                UiInvoke(delegate()
                {
                    _codeBox.FillColor = ThemePalette.Wash;
                    _codeBox.Invalidate();
                    _statusPill.Text = "Menunggu pembantu terhubung";
                    _statusPill.DotColor = ThemePalette.StatusGreen;
                    _statusPill.FillColor = ThemePalette.Wash;
                    _statusPill.TextColor = ThemePalette.ControlInk;
                    _lblGuidance.Text = "Sebutkan atau kirim 6 angka di bawah ke orang yang membantu Anda. Jika satu Wi-Fi rumah, laptop Anda juga langsung muncul di layar mereka.";
                    _lblCodeValue.Text = formatted;
                    _lblCodeValue.BackColor = ThemePalette.Wash;
                    _btnCopyCode.Enabled = true;
                });
            }
            else if (type == "helper_joined")
            {
                string helperName = MiniJson.GetString(msg, "helperName", "Pembantu");
                _hasHelper = true;
                UiInvoke(delegate()
                {
                    _statusPill.Text = "Sedang dibantu oleh: " + helperName;
                    _statusPill.DotColor = ThemePalette.Amber;
                    _statusPill.FillColor = ThemePalette.AmberBg;
                    _statusPill.TextColor = ThemePalette.AmberInk;
                    _lblGuidance.Text = "Layar Anda sedang dilihat oleh " + helperName + ". Tekan tombol merah di bawah atau tombol ESC kapan saja untuk berhenti.";
                });
            }
            else if (type == "helper_left")
            {
                _hasHelper = false;
                UiInvoke(delegate()
                {
                    _statusPill.Text = "Menunggu pembantu terhubung";
                    _statusPill.DotColor = ThemePalette.StatusGreen;
                    _statusPill.FillColor = ThemePalette.Wash;
                    _statusPill.TextColor = ThemePalette.ControlInk;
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
                _capMaxWidth = Math.Max(480, Math.Min(1600, MiniJson.GetInt(msg, "maxWidth", 1024)));
                _capFps = Math.Max(4, Math.Min(30, MiniJson.GetInt(msg, "fps", 18)));
                _capJpegQuality = Math.Max(25, Math.Min(90, MiniJson.GetInt(msg, "jpegQuality", 52)));
            }
            else if (type == "ping")
            {
                double t = MiniJson.GetDouble(msg, "t", 0);
                if (_ws != null && _ws.IsConnected)
                {
                    _ws.SendText("{\"type\":\"pong\",\"t\":" + t.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "}");
                }
            }
            else if (type == "fs_list")
            {
                if (!_hasHelper || _ws == null || !_ws.IsConnected) return;
                string reqPath = MiniJson.GetString(msg, "path", "DESKTOP");
                string listJson = FileTransferEngine.BuildDirectoryListJson(reqPath);
                _ws.SendText(listJson);
            }
            else if (type == "fs_pull")
            {
                if (!_hasHelper || _ws == null || !_ws.IsConnected) return;
                string pullPath = MiniJson.GetString(msg, "path", "");
                _fileEngine.SendFileAsync(_ws, pullPath);
            }
            else if (type == "file_start" || type == "file_chunk" || type == "file_end" || type == "file_ack")
            {
                if (!_hasHelper) return;
                _fileEngine.HandleProtocolMessage(_ws, msg, FileTransferEngine.GetDefaultHostReceiveFolder());
            }
        }

        public void StopSharing(string statusMessage)
        {
            _isSharing = false;
            _hasHelper = false;
            _activeRawCode = "";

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
                _btnPrimary.Enabled = true;
                _btnPrimary.Variant = ButtonVariant.Primary;
                _btnPrimary.Text = "Minta Tolong Sekarang";
                _btnCopyCode.Enabled = false;
                _btnCopyCode.Text = "Salin Kode";
                _lblCodeValue.Text = "--- ---";
                _statusPill.Text = "Siap memulai berbagi layar";
                _statusPill.DotColor = ThemePalette.Muted;
                _statusPill.FillColor = ThemePalette.Wash;
                _statusPill.TextColor = ThemePalette.ControlInk;
                _lblConnectionMode.Text = "Belum tersambung";
                _lblGuidance.Text = string.IsNullOrEmpty(statusMessage)
                    ? "Tekan tombol hitam di bawah ini. Laptop Anda akan otomatis mencari pembantu di Wi-Fi rumah, atau tersambung lewat Internet dan menampilkan 6 angka kode bantuan."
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
            EncoderParameters ep = new EncoderParameters(1);
            int lastEncodedQ = -1;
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
                        Thread.Sleep(200);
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
                        sg.CompositingMode = CompositingMode.SourceCopy;
                        sg.CompositingQuality = CompositingQuality.HighSpeed;
                        sg.InterpolationMode = InterpolationMode.Low;
                        sg.SmoothingMode = SmoothingMode.None;
                        sg.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                        sg.DrawImage(rawBmp, 0, 0, scaledW, scaledH);
                    }

                    ulong hash = ComputeFastBitmapHash(scaledBmp);
                    bool forceKeyframe = (DateTime.UtcNow - lastSentUtc).TotalMilliseconds > 2000;
                    if (hash != lastHash || forceKeyframe)
                    {
                        lastHash = hash;
                        lastSentUtc = DateTime.UtcNow;

                        int q = _capJpegQuality;
                        if (q != lastEncodedQ)
                        {
                            if (ep.Param[0] != null) ep.Param[0].Dispose();
                            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)q);
                            lastEncodedQ = q;
                        }

                        ms.SetLength(0);
                        scaledBmp.Save(ms, jpegCodec, ep);

                        byte[] jpegBuf = ms.GetBuffer();
                        int jpegLen = (int)ms.Length;
                        if (_ws != null && _ws.IsConnected && _hasHelper)
                        {
                            _ws.SendBinary(jpegBuf, 0, jpegLen);
                        }
                    }

                    int intervalMs = Math.Max(30, 1000 / Math.Max(1, _capFps));
                    int elapsedMs = (int)(DateTime.UtcNow - frameStart).TotalMilliseconds;
                    int sleepMs = intervalMs - elapsedMs;
                    if (sleepMs > 4) Thread.Sleep(sleepMs);
                }
            }
            catch { }
            finally
            {
                if (rawBmp != null) rawBmp.Dispose();
                if (scaledBmp != null) scaledBmp.Dispose();
                ep.Dispose();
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
