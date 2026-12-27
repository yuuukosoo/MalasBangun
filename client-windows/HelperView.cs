using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MalasBangun
{
    // =========================================================================
    // Double-Buffered Screen Canvas Control for Smooth Native Rendering
    // =========================================================================
    class RemoteScreenCanvas : Control
    {
        private Image _currentFrame;
        private Rectangle _drawRect = Rectangle.Empty;
        private PointF? _pointerEchoNorm;
        private readonly System.Windows.Forms.Timer _echoTimer;
        private string _placeholderText = "Menunggu gambar layar pertama...";

        public Rectangle DrawRect { get { return _drawRect; } }

        public RemoteScreenCanvas()
        {
            this.DoubleBuffered = true;
            this.SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
            this.BackColor = ThemePalette.CanvasDark;
            this.TabStop = true;

            _echoTimer = new System.Windows.Forms.Timer();
            _echoTimer.Interval = 1500;
            _echoTimer.Tick += delegate
            {
                _echoTimer.Stop();
                _pointerEchoNorm = null;
                this.Invalidate();
            };
        }

        public void SetPlaceholder(string text)
        {
            _placeholderText = text;
            this.Invalidate();
        }

        public void UpdateFrame(Image newImage)
        {
            Image old = _currentFrame;
            _currentFrame = newImage;
            this.Invalidate();
            if (old != null) old.Dispose();
        }

        public void ShowLocalPointerEcho(double normX, double normY)
        {
            _pointerEchoNorm = new PointF((float)normX, (float)normY);
            _echoTimer.Stop();
            _echoTimer.Start();
            this.Invalidate();
        }

        public bool TryClientToNormalized(int clientX, int clientY, out double normX, out double normY)
        {
            normX = 0;
            normY = 0;
            if (_drawRect.Width <= 0 || _drawRect.Height <= 0) return false;
            normX = (double)(clientX - _drawRect.X) / _drawRect.Width;
            normY = (double)(clientY - _drawRect.Y) / _drawRect.Height;
            if (normX < 0) normX = 0;
            if (normX > 1) normX = 1;
            if (normY < 0) normY = 0;
            if (normY > 1) normY = 1;
            return true;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            return true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(ThemePalette.CanvasDark);

            if (_currentFrame == null)
            {
                using (Font f = new Font("Segoe UI", 13f, FontStyle.Bold))
                using (Brush b = new SolidBrush(Color.FromArgb(245, 242, 235)))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(_placeholderText, f, b, this.ClientRectangle, sf);
                }
                return;
            }

            // Compute aspect-preserving letterboxed rectangle
            double imgRatio = (double)_currentFrame.Width / _currentFrame.Height;
            double boxRatio = (double)this.ClientSize.Width / Math.Max(1, this.ClientSize.Height);
            int drawW, drawH;
            if (boxRatio > imgRatio)
            {
                drawH = this.ClientSize.Height;
                drawW = (int)Math.Round(drawH * imgRatio);
            }
            else
            {
                drawW = this.ClientSize.Width;
                drawH = (int)Math.Round(drawW / imgRatio);
            }
            int drawX = (this.ClientSize.Width - drawW) / 2;
            int drawY = (this.ClientSize.Height - drawH) / 2;
            _drawRect = new Rectangle(drawX, drawY, drawW, drawH);

            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(_currentFrame, _drawRect);

            if (_pointerEchoNorm.HasValue)
            {
                int px = _drawRect.X + (int)Math.Round(_pointerEchoNorm.Value.X * _drawRect.Width);
                int py = _drawRect.Y + (int)Math.Round(_pointerEchoNorm.Value.Y * _drawRect.Height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen wp = new Pen(Color.White, 6f)) g.DrawEllipse(wp, px - 24, py - 24, 48, 48);
                using (Pen rp = new Pen(Color.FromArgb(220, 38, 38), 3.5f)) g.DrawEllipse(rp, px - 24, py - 24, 48, 48);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_currentFrame != null) _currentFrame.Dispose();
                _echoTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // Active Remote Session Window (Kontrol Penuh + Mode Tunjuk + Kualitas)
    // =========================================================================
    class RemoteSessionForm : Form
    {
        private readonly SimpleWebSocketClient _ws;
        private readonly string _deviceName;
        private readonly string _roomCode;

        private RemoteScreenCanvas _canvas;
        private Button _btnModeControl;
        private Button _btnModePointer;
        private Panel _pointerBar;
        private TextBox _txtPointerLabel;
        private ComboBox _cmbQuality;
        private Label _lblTelemetry;
        private Label _lblActionHint;

        private bool _pointerMode;
        private long _lastMoveTick;
        private int _frameCounter;
        private long _byteCounter;
        private int _lastLatencyMs = -1;
        private readonly System.Windows.Forms.Timer _statsTimer;
        private readonly System.Windows.Forms.Timer _pingTimer;

        public event Action SessionClosedByUser;

        public RemoteSessionForm(SimpleWebSocketClient ws, string deviceName, string roomCode)
        {
            _ws = ws;
            _deviceName = deviceName;
            _roomCode = roomCode;

            string fmtCode = roomCode.Length == 6 ? (roomCode.Substring(0, 3) + " " + roomCode.Substring(3)) : roomCode;
            this.Text = "MalasBangun - Membantu " + deviceName + " (Kode " + fmtCode + ")";
            this.BackColor = ThemePalette.Bg;
            this.ForeColor = ThemePalette.Ink;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Size = new Size(1100, 740);
            this.MinimumSize = new Size(820, 560);
            this.Font = new Font("Segoe UI", 10f, FontStyle.Regular);

            BuildUI(fmtCode);

            _statsTimer = new System.Windows.Forms.Timer();
            _statsTimer.Interval = 1000;
            _statsTimer.Tick += delegate
            {
                int fps = Interlocked.Exchange(ref _frameCounter, 0);
                long bytes = Interlocked.Exchange(ref _byteCounter, 0);
                int kbps = (int)Math.Round(bytes / 1024.0);
                string latPart = _lastLatencyMs > 0 ? ("  |  Latensi " + _lastLatencyMs + " ms") : "";
                _lblTelemetry.Text = "Kode " + fmtCode + "  |  " + fps + " FPS  |  " + kbps + " KB/dtk" + latPart;
            };
            _statsTimer.Start();

            _pingTimer = new System.Windows.Forms.Timer();
            _pingTimer.Interval = 3000;
            _pingTimer.Tick += delegate
            {
                if (_ws != null && _ws.IsConnected)
                {
                    long nowMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
                    _ws.SendText("{\"type\":\"ping\",\"t\":" + nowMs + "}");
                }
            };
            _pingTimer.Start();

            // Send default "Laptop Jadul" quality immediately
            SendQuality(768, 7, 45);

            this.FormClosing += delegate
            {
                _statsTimer.Stop();
                _pingTimer.Stop();
                Action cb = SessionClosedByUser;
                if (cb != null) cb();
            };
        }

        private void BuildUI(string fmtCode)
        {
            // Top Toolbar Panel
            Panel topPanel = new Panel();
            topPanel.Dock = DockStyle.Top;
            topPanel.Height = 148;
            topPanel.BackColor = ThemePalette.Card;
            topPanel.Padding = new Padding(14, 10, 14, 8);

            // Row 1: Device Title + Telemetry + Akhiri Sesi
            Label lblTitle = new Label();
            lblTitle.Text = "Membantu: " + _deviceName;
            lblTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            lblTitle.ForeColor = ThemePalette.Ink;
            lblTitle.Location = new Point(14, 10);
            lblTitle.AutoSize = true;
            topPanel.Controls.Add(lblTitle);

            _lblTelemetry = new Label();
            _lblTelemetry.Text = "Kode " + fmtCode + "  |  0 FPS  |  0 KB/dtk";
            _lblTelemetry.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblTelemetry.ForeColor = ThemePalette.InkMuted;
            _lblTelemetry.Location = new Point(14, 38);
            _lblTelemetry.AutoSize = true;
            topPanel.Controls.Add(_lblTelemetry);

            Button btnEnd = new Button();
            btnEnd.Text = "Akhiri Sesi Bantuan";
            btnEnd.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
            btnEnd.BackColor = ThemePalette.Danger;
            btnEnd.ForeColor = Color.White;
            btnEnd.FlatStyle = FlatStyle.Flat;
            btnEnd.FlatAppearance.BorderSize = 0;
            btnEnd.Cursor = Cursors.Hand;
            btnEnd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnEnd.Size = new Size(190, 44);
            btnEnd.Location = new Point(topPanel.Width - 204, 10);
            btnEnd.Click += delegate { this.Close(); };
            topPanel.Controls.Add(btnEnd);

            // Row 2: Mode Switcher + Quality Preset
            _btnModeControl = new Button();
            _btnModeControl.Text = "Kontrol Penuh (Mouse & Keyboard)";
            _btnModeControl.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnModeControl.FlatStyle = FlatStyle.Flat;
            _btnModeControl.Cursor = Cursors.Hand;
            _btnModeControl.Location = new Point(14, 66);
            _btnModeControl.Size = new Size(256, 38);
            _btnModeControl.Click += delegate { SetInteractionMode(false); };
            topPanel.Controls.Add(_btnModeControl);

            _btnModePointer = new Button();
            _btnModePointer.Text = "Mode Tunjuk (Lingkaran Panduan)";
            _btnModePointer.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnModePointer.FlatStyle = FlatStyle.Flat;
            _btnModePointer.Cursor = Cursors.Hand;
            _btnModePointer.Location = new Point(276, 66);
            _btnModePointer.Size = new Size(256, 38);
            _btnModePointer.Click += delegate { SetInteractionMode(true); };
            topPanel.Controls.Add(_btnModePointer);

            Label lblQual = new Label();
            lblQual.Text = "Kualitas:";
            lblQual.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblQual.Location = new Point(550, 74);
            lblQual.AutoSize = true;
            topPanel.Controls.Add(lblQual);

            _cmbQuality = new ComboBox();
            _cmbQuality.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbQuality.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _cmbQuality.Items.Add("Laptop Jadul (Hemat CPU)");
            _cmbQuality.Items.Add("Seimbang");
            _cmbQuality.Items.Add("Jernih");
            _cmbQuality.SelectedIndex = 0;
            _cmbQuality.Location = new Point(618, 70);
            _cmbQuality.Size = new Size(210, 30);
            _cmbQuality.SelectedIndexChanged += delegate
            {
                if (_cmbQuality.SelectedIndex == 0) SendQuality(768, 7, 45);
                else if (_cmbQuality.SelectedIndex == 1) SendQuality(1024, 12, 60);
                else SendQuality(1366, 15, 78);
            };
            topPanel.Controls.Add(_cmbQuality);

            // Row 3: Quick Keyboard Shortcuts
            FlowLayoutPanel quickFlow = new FlowLayoutPanel();
            quickFlow.Location = new Point(14, 110);
            quickFlow.Size = new Size(1050, 34);
            quickFlow.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            quickFlow.WrapContents = false;

            AddQuickComboButton(quickFlow, "Start (Win)", new int[] { 0x5B });
            AddQuickComboButton(quickFlow, "Salin (Ctrl+C)", new int[] { 0x11, 0x43 });
            AddQuickComboButton(quickFlow, "Tempel (Ctrl+V)", new int[] { 0x11, 0x56 });
            AddQuickComboButton(quickFlow, "Urungkan (Ctrl+Z)", new int[] { 0x11, 0x5A });
            AddQuickComboButton(quickFlow, "Ganti Jendela (Alt+Tab)", new int[] { 0x12, 0x09 });
            AddQuickComboButton(quickFlow, "Desktop (Win+D)", new int[] { 0x5B, 0x44 });
            topPanel.Controls.Add(quickFlow);

            // Pointer Label Bar (visible only in Mode Tunjuk)
            _pointerBar = new Panel();
            _pointerBar.Dock = DockStyle.Top;
            _pointerBar.Height = 46;
            _pointerBar.BackColor = ThemePalette.AmberBg;
            _pointerBar.Visible = false;

            Label lblPtr = new Label();
            lblPtr.Text = "Mode Tunjuk Aktif: Klik di gambar layar bawah untuk memunculkan lingkaran merah. Teks panduan:";
            lblPtr.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblPtr.ForeColor = ThemePalette.AmberInk;
            lblPtr.Location = new Point(14, 13);
            lblPtr.AutoSize = true;
            _pointerBar.Controls.Add(lblPtr);

            _txtPointerLabel = new TextBox();
            _txtPointerLabel.Text = "Klik di sini";
            _txtPointerLabel.MaxLength = 24;
            _txtPointerLabel.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            _txtPointerLabel.Location = new Point(628, 9);
            _txtPointerLabel.Size = new Size(200, 28);
            _pointerBar.Controls.Add(_txtPointerLabel);

            // Bottom Hint Bar
            Panel bottomBar = new Panel();
            bottomBar.Dock = DockStyle.Bottom;
            bottomBar.Height = 30;
            bottomBar.BackColor = ThemePalette.CardMuted;

            _lblActionHint = new Label();
            _lblActionHint.Text = "Mode Kontrol Penuh aktif: klik dan ketik langsung di layar untuk mengendalikan laptop tujuan.";
            _lblActionHint.ForeColor = ThemePalette.InkMuted;
            _lblActionHint.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _lblActionHint.Location = new Point(14, 6);
            _lblActionHint.AutoSize = true;
            bottomBar.Controls.Add(_lblActionHint);

            // Center Live Remote Screen Canvas
            _canvas = new RemoteScreenCanvas();
            _canvas.Dock = DockStyle.Fill;
            _canvas.SetPlaceholder("Menunggu gambar layar pertama dari " + _deviceName + "...");
            _canvas.MouseMove += Canvas_MouseMove;
            _canvas.MouseDown += Canvas_MouseDown;
            _canvas.MouseUp += Canvas_MouseUp;
            _canvas.MouseWheel += Canvas_MouseWheel;
            _canvas.KeyDown += Canvas_KeyDown;
            _canvas.KeyUp += Canvas_KeyUp;

            // Dock order matters in WinForms: Fill first, then Top/Bottom
            this.Controls.Add(_canvas);
            this.Controls.Add(_pointerBar);
            this.Controls.Add(topPanel);
            this.Controls.Add(bottomBar);

            SetInteractionMode(false);
        }

        private void AddQuickComboButton(FlowLayoutPanel panel, string label, int[] vks)
        {
            Button btn = new Button();
            btn.Text = label;
            btn.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            btn.BackColor = ThemePalette.CardMuted;
            btn.ForeColor = ThemePalette.Ink;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = ThemePalette.Border;
            btn.Cursor = Cursors.Hand;
            btn.AutoSize = true;
            btn.Height = 30;
            btn.Padding = new Padding(6, 0, 6, 0);
            btn.Click += delegate
            {
                if (_ws != null && _ws.IsConnected)
                {
                    StringBuilder sb = new StringBuilder("{\"type\":\"combo\",\"keys\":[");
                    for (int i = 0; i < vks.Length; i++)
                    {
                        if (i > 0) sb.Append(",");
                        sb.Append(vks[i]);
                    }
                    sb.Append("]}");
                    _ws.SendText(sb.ToString());
                    _lblActionHint.Text = "Perintah " + label + " dikirim ke " + _deviceName + ".";
                }
                _canvas.Focus();
            };
            panel.Controls.Add(btn);
        }

        private void SetInteractionMode(bool pointerMode)
        {
            _pointerMode = pointerMode;
            _pointerBar.Visible = pointerMode;

            if (pointerMode)
            {
                _btnModePointer.BackColor = ThemePalette.Terracotta;
                _btnModePointer.ForeColor = Color.White;
                _btnModePointer.FlatAppearance.BorderSize = 0;
                _btnModeControl.BackColor = ThemePalette.Card;
                _btnModeControl.ForeColor = ThemePalette.Ink;
                _btnModeControl.FlatAppearance.BorderColor = ThemePalette.BorderStrong;
                _btnModeControl.FlatAppearance.BorderSize = 1;
                _canvas.Cursor = Cursors.Hand;
                _lblActionHint.Text = "Mode Tunjuk aktif: klik layar untuk memunculkan lingkaran merah panduan tanpa menggerakkan mouse tujuan.";
            }
            else
            {
                _btnModeControl.BackColor = ThemePalette.Pine;
                _btnModeControl.ForeColor = Color.White;
                _btnModeControl.FlatAppearance.BorderSize = 0;
                _btnModePointer.BackColor = ThemePalette.Card;
                _btnModePointer.ForeColor = ThemePalette.Ink;
                _btnModePointer.FlatAppearance.BorderColor = ThemePalette.BorderStrong;
                _btnModePointer.FlatAppearance.BorderSize = 1;
                _canvas.Cursor = Cursors.Cross;
                _lblActionHint.Text = "Mode Kontrol Penuh aktif: klik dan ketik langsung di layar untuk mengendalikan laptop tujuan.";
            }
        }

        private void SendQuality(int maxWidth, int fps, int jpegQuality)
        {
            if (_ws != null && _ws.IsConnected)
            {
                _ws.SendText(string.Format(
                    "{{\"type\":\"quality\",\"maxWidth\":{0},\"fps\":{1},\"jpegQuality\":{2}}}",
                    maxWidth, fps, jpegQuality));
            }
        }

        public void OnBinaryFrame(byte[] jpegBytes)
        {
            Interlocked.Increment(ref _frameCounter);
            Interlocked.Add(ref _byteCounter, jpegBytes.Length);

            try
            {
                MemoryStream ms = new MemoryStream(jpegBytes);
                Bitmap bmp = new Bitmap(ms);
                if (!this.IsDisposed)
                {
                    this.BeginInvoke((Action)delegate
                    {
                        if (!this.IsDisposed) _canvas.UpdateFrame(bmp);
                        else bmp.Dispose();
                    });
                }
                else
                {
                    bmp.Dispose();
                }
            }
            catch { }
        }

        public void OnPong(long sentMs)
        {
            long nowMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            int rtt = (int)Math.Max(1, nowMs - sentMs);
            _lastLatencyMs = rtt;
        }

        private void Canvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (_pointerMode || _ws == null || !_ws.IsConnected) return;
            long now = Environment.TickCount;
            if (now - _lastMoveTick < 32) return;
            _lastMoveTick = now;

            double nx, ny;
            if (!_canvas.TryClientToNormalized(e.X, e.Y, out nx, out ny)) return;
            _ws.SendText(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{{\"type\":\"mouse\",\"action\":\"move\",\"x\":{0:0.0000},\"y\":{1:0.0000}}}", nx, ny));
        }

        private void Canvas_MouseDown(object sender, MouseEventArgs e)
        {
            _canvas.Focus();
            if (_ws == null || !_ws.IsConnected) return;

            double nx, ny;
            if (!_canvas.TryClientToNormalized(e.X, e.Y, out nx, out ny)) return;

            if (_pointerMode)
            {
                string label = (_txtPointerLabel.Text ?? "").Trim();
                if (string.IsNullOrEmpty(label)) label = "Klik di sini";
                _ws.SendText(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{{\"type\":\"pointer\",\"x\":{0:0.0000},\"y\":{1:0.0000},\"label\":\"{2}\"}}",
                    nx, ny, MiniJson.Escape(label)));
                _canvas.ShowLocalPointerEcho(nx, ny);
                _lblActionHint.Text = "Lingkaran panduan \"" + label + "\" dikirim ke layar " + _deviceName + ".";
                return;
            }

            string btn = e.Button == MouseButtons.Right ? "right" : (e.Button == MouseButtons.Middle ? "middle" : "left");
            _ws.SendText(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{{\"type\":\"mouse\",\"action\":\"down\",\"x\":{0:0.0000},\"y\":{1:0.0000},\"button\":\"{2}\"}}", nx, ny, btn));
        }

        private void Canvas_MouseUp(object sender, MouseEventArgs e)
        {
            if (_pointerMode || _ws == null || !_ws.IsConnected) return;
            double nx, ny;
            if (!_canvas.TryClientToNormalized(e.X, e.Y, out nx, out ny)) return;
            string btn = e.Button == MouseButtons.Right ? "right" : (e.Button == MouseButtons.Middle ? "middle" : "left");
            _ws.SendText(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{{\"type\":\"mouse\",\"action\":\"up\",\"x\":{0:0.0000},\"y\":{1:0.0000},\"button\":\"{2}\"}}", nx, ny, btn));
        }

        private void Canvas_MouseWheel(object sender, MouseEventArgs e)
        {
            if (_pointerMode || _ws == null || !_ws.IsConnected) return;
            double nx, ny;
            if (!_canvas.TryClientToNormalized(e.X, e.Y, out nx, out ny)) return;
            int delta = e.Delta > 0 ? 120 : -120;
            _ws.SendText(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{{\"type\":\"mouse\",\"action\":\"wheel\",\"x\":{0:0.0000},\"y\":{1:0.0000},\"delta\":{2}}}", nx, ny, delta));
        }

        private void Canvas_KeyDown(object sender, KeyEventArgs e)
        {
            if (_pointerMode || _ws == null || !_ws.IsConnected) return;
            e.SuppressKeyPress = true;
            e.Handled = true;
            _ws.SendText("{\"type\":\"key\",\"action\":\"down\",\"vk\":" + e.KeyValue + "}");
        }

        private void Canvas_KeyUp(object sender, KeyEventArgs e)
        {
            if (_pointerMode || _ws == null || !_ws.IsConnected) return;
            e.SuppressKeyPress = true;
            e.Handled = true;
            _ws.SendText("{\"type\":\"key\",\"action\":\"up\",\"vk\":" + e.KeyValue + "}");
        }
    }

    // =========================================================================
    // Menu 2: BANTU (Helper Lobby - Auto-Starts Embedded LAN Server!)
    // =========================================================================
    class HelperForm : Form
    {
        private readonly AppConfig _config;
        private readonly Action _onBackHome;

        private EmbeddedLanServer _embeddedServer;
        private SimpleWebSocketClient _ws;
        private RemoteSessionForm _sessionForm;

        private Label _lblServerStatus;
        private Button _btnSwitchMode;
        private TextBox _txtHelperName;
        private TextBox _txtCode;
        private Button _btnJoin;
        private Label _lblFeedback;
        private FlowLayoutPanel _lanListPanel;
        private bool _formattingCode;

        public HelperForm(AppConfig config, Action onBackHome)
        {
            _config = config;
            _onBackHome = onBackHome;

            this.Text = "MalasBangun - Bantu Laptop Lain";
            this.BackColor = ThemePalette.Bg;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(880, 560);
            this.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);

            BuildUI();

            this.Shown += delegate { ConnectHelperBackend(); };
            this.FormClosing += delegate { ShutdownBackend(); };
        }

        private void BuildUI()
        {
            int pad = 24;

            // Top bar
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
                ShutdownBackend();
                if (_onBackHome != null) _onBackHome();
                this.Close();
            };
            this.Controls.Add(btnBack);

            _lblServerStatus = new Label();
            _lblServerStatus.Text = "Menyiapkan koneksi...";
            _lblServerStatus.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            _lblServerStatus.ForeColor = ThemePalette.Pine;
            _lblServerStatus.TextAlign = ContentAlignment.MiddleLeft;
            _lblServerStatus.Location = new Point(242, 24);
            _lblServerStatus.Size = new Size(265, 28);
            this.Controls.Add(_lblServerStatus);

            _btnSwitchMode = new Button();
            _btnSwitchMode.Text = "Pindah ke Internet";
            _btnSwitchMode.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnSwitchMode.BackColor = ThemePalette.Card;
            _btnSwitchMode.ForeColor = ThemePalette.Ink;
            _btnSwitchMode.FlatStyle = FlatStyle.Flat;
            _btnSwitchMode.FlatAppearance.BorderColor = ThemePalette.BorderStrong;
            _btnSwitchMode.Cursor = Cursors.Hand;
            _btnSwitchMode.Location = new Point(512, 16);
            _btnSwitchMode.Size = new Size(164, 44);
            _btnSwitchMode.Click += delegate
            {
                string url = (_config.ServerUrl ?? "").Trim();
                if (string.IsNullOrEmpty(url))
                {
                    using (ServerSettingsDialog dlg = new ServerSettingsDialog(_config))
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty((_config.ServerUrl ?? "").Trim()))
                        {
                            _config.PreferLanFirst = false;
                            _config.Save();
                            ConnectHelperBackend();
                        }
                    }
                    return;
                }
                _config.PreferLanFirst = !_config.PreferLanFirst;
                _config.Save();
                ConnectHelperBackend();
            };
            this.Controls.Add(_btnSwitchMode);

            Button btnSettings = new Button();
            btnSettings.Text = "Pengaturan Server";
            btnSettings.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            btnSettings.BackColor = ThemePalette.CardMuted;
            btnSettings.ForeColor = ThemePalette.Ink;
            btnSettings.FlatStyle = FlatStyle.Flat;
            btnSettings.FlatAppearance.BorderColor = ThemePalette.Border;
            btnSettings.Cursor = Cursors.Hand;
            btnSettings.Location = new Point(this.ClientSize.Width - pad - 168, 16);
            btnSettings.Size = new Size(168, 44);
            btnSettings.Click += delegate
            {
                using (ServerSettingsDialog dlg = new ServerSettingsDialog(_config))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        ConnectHelperBackend();
                    }
                }
            };
            this.Controls.Add(btnSettings);

            // Heading
            Label lblTitle = new Label();
            lblTitle.Text = "Bantu Laptop Lain Tanpa Perlu Bangun";
            lblTitle.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            lblTitle.Location = new Point(pad, 74);
            lblTitle.Size = new Size(832, 34);
            this.Controls.Add(lblTitle);

            // Feedback Banner
            _lblFeedback = new Label();
            _lblFeedback.Text = "";
            _lblFeedback.Visible = false;
            _lblFeedback.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _lblFeedback.Padding = new Padding(12, 8, 12, 8);
            _lblFeedback.Location = new Point(pad, 114);
            _lblFeedback.Size = new Size(832, 40);
            this.Controls.Add(_lblFeedback);

            // Left Panel: Join by 6-Digit Code
            Panel leftPanel = new Panel();
            leftPanel.BackColor = ThemePalette.Card;
            leftPanel.Location = new Point(pad, 164);
            leftPanel.Size = new Size(410, 366);
            leftPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Pine, 2f))
                    e.Graphics.DrawRectangle(p, 1, 1, leftPanel.Width - 2, leftPanel.Height - 2);
            };

            Label lblLeftTitle = new Label();
            lblLeftTitle.Text = "Sambungkan dengan Kode 6 Angka";
            lblLeftTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            lblLeftTitle.Location = new Point(20, 18);
            lblLeftTitle.Size = new Size(370, 28);
            leftPanel.Controls.Add(lblLeftTitle);

            Label lblLeftDesc = new Label();
            lblLeftDesc.Text = "Minta pemilik laptop menekan Minta Tolong, lalu ketik 6 angka besar yang muncul.";
            lblLeftDesc.ForeColor = ThemePalette.InkMuted;
            lblLeftDesc.Font = new Font("Segoe UI", 9.8f, FontStyle.Regular);
            lblLeftDesc.Location = new Point(20, 48);
            lblLeftDesc.Size = new Size(370, 42);
            leftPanel.Controls.Add(lblLeftDesc);

            Label lblName = new Label();
            lblName.Text = "Nama Anda (tampil di layar yang dibantu):";
            lblName.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            lblName.Location = new Point(20, 102);
            lblName.Size = new Size(370, 22);
            leftPanel.Controls.Add(lblName);

            _txtHelperName = new TextBox();
            _txtHelperName.Text = _config.HelperName ?? "";
            _txtHelperName.Font = new Font("Segoe UI", 11f, FontStyle.Regular);
            _txtHelperName.Location = new Point(20, 128);
            _txtHelperName.Size = new Size(370, 32);
            _txtHelperName.TextChanged += delegate
            {
                _config.HelperName = _txtHelperName.Text.Trim();
            };
            leftPanel.Controls.Add(_txtHelperName);

            Label lblCode = new Label();
            lblCode.Text = "Kode Bantuan 6 Angka:";
            lblCode.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            lblCode.Location = new Point(20, 174);
            lblCode.Size = new Size(370, 22);
            leftPanel.Controls.Add(lblCode);

            _txtCode = new TextBox();
            _txtCode.Font = new Font("Segoe UI", 24f, FontStyle.Bold);
            _txtCode.TextAlign = HorizontalAlignment.Center;
            _txtCode.MaxLength = 7;
            _txtCode.Location = new Point(20, 200);
            _txtCode.Size = new Size(370, 56);
            _txtCode.TextChanged += delegate
            {
                if (_formattingCode) return;
                _formattingCode = true;
                StringBuilder d = new StringBuilder();
                string raw = _txtCode.Text;
                for (int i = 0; i < raw.Length && d.Length < 6; i++)
                    if (char.IsDigit(raw[i])) d.Append(raw[i]);
                string s = d.ToString();
                string fmt = s.Length > 3 ? (s.Substring(0, 3) + " " + s.Substring(3)) : s;
                _txtCode.Text = fmt;
                _txtCode.SelectionStart = fmt.Length;
                _formattingCode = false;
            };
            leftPanel.Controls.Add(_txtCode);

            _btnJoin = new Button();
            _btnJoin.Text = "MULAI MEMBANTU LAYAR";
            _btnJoin.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            _btnJoin.BackColor = ThemePalette.Pine;
            _btnJoin.ForeColor = Color.White;
            _btnJoin.FlatStyle = FlatStyle.Flat;
            _btnJoin.FlatAppearance.BorderSize = 0;
            _btnJoin.Cursor = Cursors.Hand;
            _btnJoin.Location = new Point(20, 282);
            _btnJoin.Size = new Size(370, 58);
            _btnJoin.Click += delegate { JoinByInputCode(); };
            leftPanel.Controls.Add(_btnJoin);

            this.Controls.Add(leftPanel);

            // Right Panel: Nearby Wi-Fi Devices
            Panel rightPanel = new Panel();
            rightPanel.BackColor = ThemePalette.Card;
            rightPanel.Location = new Point(pad + 430, 164);
            rightPanel.Size = new Size(402, 366);
            rightPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Border, 2f))
                    e.Graphics.DrawRectangle(p, 1, 1, rightPanel.Width - 2, rightPanel.Height - 2);
            };

            Label lblRightTitle = new Label();
            lblRightTitle.Text = "Perangkat di Wi-Fi yang Sama";
            lblRightTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            lblRightTitle.Location = new Point(20, 18);
            lblRightTitle.Size = new Size(362, 28);
            rightPanel.Controls.Add(lblRightTitle);

            Label lblRightDesc = new Label();
            lblRightDesc.Text = "Laptop di rumah yang menekan Minta Tolong otomatis muncul di sini tanpa perlu membaca kode.";
            lblRightDesc.ForeColor = ThemePalette.InkMuted;
            lblRightDesc.Font = new Font("Segoe UI", 9.8f, FontStyle.Regular);
            lblRightDesc.Location = new Point(20, 48);
            lblRightDesc.Size = new Size(362, 42);
            rightPanel.Controls.Add(lblRightDesc);

            _lanListPanel = new FlowLayoutPanel();
            _lanListPanel.Location = new Point(18, 102);
            _lanListPanel.Size = new Size(366, 246);
            _lanListPanel.AutoScroll = true;
            _lanListPanel.FlowDirection = FlowDirection.TopDown;
            _lanListPanel.WrapContents = false;
            rightPanel.Controls.Add(_lanListPanel);

            this.Controls.Add(rightPanel);
            RenderEmptyLanState("Menyiapkan daftar perangkat Wi-Fi rumah...");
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

        private void ShowFeedback(string text, bool isError)
        {
            _lblFeedback.Text = text;
            _lblFeedback.BackColor = isError ? ThemePalette.DangerSoft : ThemePalette.AmberBg;
            _lblFeedback.ForeColor = isError ? ThemePalette.DangerSoftInk : ThemePalette.AmberInk;
            _lblFeedback.Visible = !string.IsNullOrEmpty(text);
        }

        private void ConnectHelperBackend()
        {
            ShutdownBackend();
            ShowFeedback("", false);
            _lblServerStatus.Text = "Menyiapkan server lokal otomatis...";
            _lblServerStatus.ForeColor = ThemePalette.AmberInk;

            string customUrl = (_config.ServerUrl ?? "").Trim();
            bool useRemoteRelay = !string.IsNullOrEmpty(customUrl) && !_config.PreferLanFirst;
            _btnSwitchMode.Text = useRemoteRelay ? "Pindah ke Wi-Fi Rumah" : "Pindah ke Internet";

            Thread t = new Thread(delegate()
            {
                try
                {
                    string targetWsUrl;
                    string statusText;

                    if (useRemoteRelay)
                    {
                        targetWsUrl = AppConfig.NormalizeWsUrl(customUrl);
                        statusText = "Aktif: Mode Internet (Relay Publik)";
                    }
                    else
                    {
                        // Zero-terminal magic: start embedded LAN server silently inside MalasBangun.exe!
                        _embeddedServer = new EmbeddedLanServer();
                        bool startedHere = _embeddedServer.TryStart();
                        targetWsUrl = "ws://127.0.0.1:" + EmbeddedLanServer.DEFAULT_PORT + "/ws";
                        statusText = startedHere
                            ? "Aktif: Wi-Fi Rumah Siap (Server Otomatis Aktif)"
                            : "Aktif: Terhubung ke Server Lokal Wi-Fi";
                    }

                    SimpleWebSocketClient ws = new SimpleWebSocketClient();
                    ws.OnTextMessage += HandleHelperMessage;
                    ws.OnBinaryMessage += delegate(byte[] frame)
                    {
                        RemoteSessionForm sf = _sessionForm;
                        if (sf != null && !sf.IsDisposed) sf.OnBinaryFrame(frame);
                    };
                    ws.OnClosed += delegate
                    {
                        UiInvoke(delegate()
                        {
                            _lblServerStatus.Text = "Koneksi server terputus.";
                            _lblServerStatus.ForeColor = ThemePalette.Danger;
                            CloseActiveSessionForm();
                        });
                    };

                    ws.Connect(targetWsUrl);
                    _ws = ws;
                    ws.SendText("{\"type\":\"subscribe_lobby\"}");

                    string finalStatus = statusText;
                    UiInvoke(delegate()
                    {
                        _lblServerStatus.Text = finalStatus;
                        _lblServerStatus.ForeColor = ThemePalette.Pine;
                    });
                }
                catch (Exception ex)
                {
                    string err = ex.Message;
                    UiInvoke(delegate()
                    {
                        _lblServerStatus.Text = "Gagal menyambung ke server.";
                        _lblServerStatus.ForeColor = ThemePalette.Danger;
                        ShowFeedback("Tidak dapat menyambung ke server (" + err + "). Periksa Pengaturan Server.", true);
                        RenderEmptyLanState("Server belum terhubung.");
                    });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void HandleHelperMessage(string rawJson)
        {
            Dictionary<string, object> msg = MiniJson.ParseObject(rawJson);
            string type = MiniJson.GetString(msg, "type", "");

            if (type == "lobby_ready" || type == "lan_hosts")
            {
                bool isPublic = MiniJson.GetBool(msg, "publicRelay", false);
                List<Dictionary<string, object>> hosts = MiniJson.GetObjectList(msg, "hosts");
                UiInvoke(delegate() { RenderLanHosts(hosts, isPublic); });
            }
            else if (type == "session_started")
            {
                string code = MiniJson.GetString(msg, "code", "");
                string dev = MiniJson.GetString(msg, "deviceName", "Laptop Tujuan");
                UiInvoke(delegate()
                {
                    ShowFeedback("", false);
                    OpenSessionWindow(dev, code);
                });
            }
            else if (type == "session_ended")
            {
                string reason = MiniJson.GetString(msg, "reason", "Sesi bantuan berakhir.");
                UiInvoke(delegate()
                {
                    CloseActiveSessionForm();
                    ShowFeedback(reason, false);
                });
            }
            else if (type == "pong")
            {
                long sentMs = (long)Math.Round(MiniJson.GetDouble(msg, "t", 0));
                RemoteSessionForm sf = _sessionForm;
                if (sf != null && !sf.IsDisposed && sentMs > 0) sf.OnPong(sentMs);
            }
            else if (type == "error")
            {
                string errMsg = MiniJson.GetString(msg, "message", "Gagal terhubung.");
                UiInvoke(delegate() { ShowFeedback(errMsg, true); });
            }
        }

        private void JoinByInputCode()
        {
            StringBuilder d = new StringBuilder();
            string raw = _txtCode.Text ?? "";
            for (int i = 0; i < raw.Length; i++) if (char.IsDigit(raw[i])) d.Append(raw[i]);
            string cleanCode = d.ToString();
            if (cleanCode.Length != 6)
            {
                ShowFeedback("Masukkan 6 angka kode bantuan yang tampil di laptop tujuan.", true);
                return;
            }
            JoinRoom(cleanCode);
        }

        private void JoinRoom(string code)
        {
            if (_ws == null || !_ws.IsConnected)
            {
                ShowFeedback("Server belum terhubung. Coba buka Pengaturan Server lalu simpan.", true);
                return;
            }
            _config.HelperName = (_txtHelperName.Text ?? "").Trim();
            _config.Save();
            string helperName = string.IsNullOrEmpty(_config.HelperName) ? "Pembantu" : _config.HelperName;
            ShowFeedback("Menyambungkan ke kode " + code.Substring(0, 3) + " " + code.Substring(3) + "...", false);
            _ws.SendText(string.Format(
                "{{\"type\":\"join_room\",\"code\":\"{0}\",\"helperName\":\"{1}\"}}",
                code, MiniJson.Escape(helperName)));
        }

        private void OpenSessionWindow(string deviceName, string code)
        {
            CloseActiveSessionForm();
            _sessionForm = new RemoteSessionForm(_ws, deviceName, code);
            _sessionForm.SessionClosedByUser += delegate
            {
                if (_ws != null && _ws.IsConnected)
                {
                    _ws.SendText("{\"type\":\"end_session\"}");
                }
                _sessionForm = null;
            };
            _sessionForm.Show(this);
        }

        private void CloseActiveSessionForm()
        {
            RemoteSessionForm sf = _sessionForm;
            _sessionForm = null;
            if (sf != null && !sf.IsDisposed)
            {
                try { sf.Close(); } catch { }
            }
        }

        private void RenderEmptyLanState(string message)
        {
            _lanListPanel.Controls.Clear();
            Panel box = new Panel();
            box.Width = 344;
            box.Height = 140;
            box.BackColor = ThemePalette.CardMuted;
            box.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.BorderStrong, 1.5f))
                {
                    p.DashStyle = DashStyle.Dash;
                    e.Graphics.DrawRectangle(p, 1, 1, box.Width - 2, box.Height - 2);
                }
            };

            Label lbl = new Label();
            lbl.Text = message;
            lbl.ForeColor = ThemePalette.InkMuted;
            lbl.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            lbl.Location = new Point(14, 14);
            lbl.Size = new Size(316, 112);
            box.Controls.Add(lbl);

            _lanListPanel.Controls.Add(box);
        }

        private void RenderLanHosts(List<Dictionary<string, object>> hosts, bool isPublicRelay)
        {
            if (isPublicRelay)
            {
                RenderEmptyLanState("Mode Internet Privat aktif. Demi privasi antar pengguna di Internet, gunakan Kode 6 Angka di kotak sebelah kiri untuk terhubung.");
                return;
            }
            if (hosts == null || hosts.Count == 0)
            {
                RenderEmptyLanState("Belum ada laptop yang meminta tolong.\n\nBuka MalasBangun.exe di laptop tujuan, pilih MINTA TOLONG, lalu tekan tombol hijau. Laptop tersebut langsung muncul di sini.");
                return;
            }

            _lanListPanel.Controls.Clear();
            for (int i = 0; i < hosts.Count; i++)
            {
                Dictionary<string, object> h = hosts[i];
                string code = MiniJson.GetString(h, "code", "");
                string dev = MiniJson.GetString(h, "deviceName", "Laptop");
                int sw = MiniJson.GetInt(h, "screenWidth", 1366);
                int sh = MiniJson.GetInt(h, "screenHeight", 768);
                bool busy = MiniJson.GetBool(h, "busy", false);
                string fmtCode = code.Length == 6 ? (code.Substring(0, 3) + " " + code.Substring(3)) : code;

                Panel card = new Panel();
                card.Width = 344;
                card.Height = 96;
                card.BackColor = ThemePalette.CardMuted;
                card.Margin = new Padding(0, 0, 0, 10);
                card.Paint += delegate(object s, PaintEventArgs e)
                {
                    using (Pen p = new Pen(ThemePalette.Border, 1.5f))
                        e.Graphics.DrawRectangle(p, 1, 1, card.Width - 2, card.Height - 2);
                };

                Label lblName = new Label();
                lblName.Text = dev;
                lblName.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
                lblName.Location = new Point(12, 10);
                lblName.Size = new Size(320, 22);
                card.Controls.Add(lblName);

                Label lblInfo = new Label();
                lblInfo.Text = "Kode: " + fmtCode + "  |  Layar " + sw + "x" + sh;
                lblInfo.ForeColor = ThemePalette.InkMuted;
                lblInfo.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
                lblInfo.Location = new Point(12, 34);
                lblInfo.Size = new Size(320, 18);
                card.Controls.Add(lblInfo);

                Button btnHelp = new Button();
                btnHelp.Text = busy ? "Sedang Dibantu" : "Bantu Laptop Ini";
                btnHelp.Enabled = !busy;
                btnHelp.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                btnHelp.BackColor = busy ? ThemePalette.Border : ThemePalette.Pine;
                btnHelp.ForeColor = Color.White;
                btnHelp.FlatStyle = FlatStyle.Flat;
                btnHelp.FlatAppearance.BorderSize = 0;
                btnHelp.Cursor = Cursors.Hand;
                btnHelp.Location = new Point(12, 56);
                btnHelp.Size = new Size(180, 32);
                string capturedCode = code;
                btnHelp.Click += delegate { JoinRoom(capturedCode); };
                card.Controls.Add(btnHelp);

                _lanListPanel.Controls.Add(card);
            }
        }

        public void ShutdownBackend()
        {
            CloseActiveSessionForm();
            SimpleWebSocketClient oldWs = _ws;
            _ws = null;
            if (oldWs != null) { try { oldWs.Close(); } catch { } }

            EmbeddedLanServer oldSrv = _embeddedServer;
            _embeddedServer = null;
            if (oldSrv != null) { try { oldSrv.Stop(); } catch { } }
        }
    }
}
