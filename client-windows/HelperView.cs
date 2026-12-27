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
                using (Font f = new Font("Segoe UI", 12.5f, FontStyle.Bold))
                using (Brush b = new SolidBrush(ThemePalette.Inverse))
                {
                    StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(_placeholderText, f, b, this.ClientRectangle, sf);
                }
                return;
            }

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

            g.CompositingMode = CompositingMode.SourceCopy;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.Low;
            g.DrawImage(_currentFrame, _drawRect);

            if (_pointerEchoNorm.HasValue)
            {
                int px = _drawRect.X + (int)Math.Round(_pointerEchoNorm.Value.X * _drawRect.Width);
                int py = _drawRect.Y + (int)Math.Round(_pointerEchoNorm.Value.Y * _drawRect.Height);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Pen wp = new Pen(Color.White, 6f)) g.DrawEllipse(wp, px - 24, py - 24, 48, 48);
                using (Pen rp = new Pen(ThemePalette.Danger, 3.5f)) g.DrawEllipse(rp, px - 24, py - 24, 48, 48);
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
    // Active Remote Session Window (shadcn Minimal Chrome + Live Preview Frame)
    // =========================================================================
    class RemoteSessionForm : Form
    {
        private readonly SimpleWebSocketClient _ws;
        private readonly string _deviceName;
        private readonly string _roomCode;

        private RemoteScreenCanvas _canvas;
        private SegmentedSwitch _modeSwitch;
        private Panel _pointerBar;
        private RoundedTextBox _txtPointerLabel;
        private ComboBox _cmbQuality;
        private Label _lblTelemetry;
        private Label _lblActionHint;
        private FileTransferEngine _fileEngine;
        private RemoteFileBrowserDialog _fileBrowser;

        private bool _pointerMode;
        private long _lastMoveTick;
        private int _frameCounter;
        private long _byteCounter;
        private int _lastLatencyMs = -1;
        private byte[] _pendingFrameBytes;
        private int _decodeScheduled;
        private readonly System.Windows.Forms.Timer _statsTimer;
        private readonly System.Windows.Forms.Timer _pingTimer;

        public event Action SessionClosedByUser;

        public RemoteSessionForm(SimpleWebSocketClient ws, string deviceName, string roomCode)
        {
            _ws = ws;
            _deviceName = deviceName;
            _roomCode = roomCode;

            string fmtCode = roomCode.Length == 6 ? (roomCode.Substring(0, 3) + " " + roomCode.Substring(3)) : roomCode;
            this.Text = "MalasBangun - Membantu " + deviceName + " (" + fmtCode + ")";
            this.BackColor = ThemePalette.Wash;
            this.ForeColor = ThemePalette.Ink;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Size = new Size(1140, 760);
            this.MinimumSize = new Size(860, 580);
            this.Font = new Font("Segoe UI", 9.8f, FontStyle.Regular);

            BuildUI(fmtCode);

            _fileEngine = new FileTransferEngine();
            _fileEngine.OnProgress += delegate(string label, int done, int total)
            {
                int pct = total > 0 ? (int)Math.Round(done * 100.0 / total) : 0;
                string txt = label + " (" + pct + "%)...";
                if (!this.IsDisposed)
                {
                    this.BeginInvoke((Action)delegate
                    {
                        _lblActionHint.Text = txt;
                        if (_fileBrowser != null && !_fileBrowser.IsDisposed) _fileBrowser.SetTransferStatus(txt);
                    });
                }
            };
            _fileEngine.OnSendCompleted += delegate(string fileName, bool ok, string detail)
            {
                string txt = ok
                    ? ("File \"" + fileName + "\" berhasil dikirim. " + detail)
                    : detail;
                if (!this.IsDisposed)
                {
                    this.BeginInvoke((Action)delegate { _lblActionHint.Text = txt; });
                }
            };
            _fileEngine.OnFileReceived += delegate(string fileName, string savedPath)
            {
                string txt = "File \"" + fileName + "\" berhasil diambil ke: " + savedPath;
                if (!this.IsDisposed)
                {
                    this.BeginInvoke((Action)delegate
                    {
                        _lblActionHint.Text = txt;
                        if (_fileBrowser != null && !_fileBrowser.IsDisposed) _fileBrowser.SetTransferStatus(txt);
                    });
                }
            };

            _statsTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _statsTimer.Tick += delegate
            {
                int fps = Interlocked.Exchange(ref _frameCounter, 0);
                long bytes = Interlocked.Exchange(ref _byteCounter, 0);
                int kbps = (int)Math.Round(bytes / 1024.0);
                string latPart = _lastLatencyMs > 0 ? ("  |  " + _lastLatencyMs + " ms") : "";
                _lblTelemetry.Text = "Kode " + fmtCode + "  |  " + fps + " FPS  |  " + kbps + " KB/dtk" + latPart;
            };
            _statsTimer.Start();

            _pingTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            _pingTimer.Tick += delegate
            {
                if (_ws != null && _ws.IsConnected)
                {
                    long nowMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
                    _ws.SendText("{\"type\":\"ping\",\"t\":" + nowMs + "}");
                }
            };
            _pingTimer.Start();

            SendQuality(1024, 18, 52);

            this.FormClosing += delegate
            {
                _statsTimer.Stop();
                _pingTimer.Stop();
                try { if (_fileBrowser != null && !_fileBrowser.IsDisposed) _fileBrowser.Close(); } catch { }
                try { if (_fileEngine != null) _fileEngine.Dispose(); } catch { }
                Action cb = SessionClosedByUser;
                if (cb != null) cb();
            };
        }

        private void BuildUI(string fmtCode)
        {
            // Minimal White Chrome Top Toolbar (shadcn Preview Frame style)
            Panel topPanel = new Panel();
            topPanel.Dock = DockStyle.Top;
            topPanel.Height = 114;
            topPanel.BackColor = ThemePalette.Surface;
            topPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Edge, 1f))
                    e.Graphics.DrawLine(p, 0, topPanel.Height - 1, topPanel.Width, topPanel.Height - 1);
            };

            // Row 1: Identity + Mode SegmentedSwitch + Quality + Akhiri Sesi
            Label lblTitle = new Label();
            lblTitle.Text = _deviceName;
            lblTitle.Font = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            lblTitle.ForeColor = ThemePalette.Ink;
            lblTitle.BackColor = ThemePalette.Surface;
            lblTitle.Location = new Point(18, 12);
            lblTitle.AutoSize = true;
            topPanel.Controls.Add(lblTitle);

            _lblTelemetry = new Label();
            _lblTelemetry.Text = "Kode " + fmtCode + "  |  0 FPS  |  0 KB/dtk";
            _lblTelemetry.Font = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            _lblTelemetry.ForeColor = ThemePalette.Muted;
            _lblTelemetry.BackColor = ThemePalette.Surface;
            _lblTelemetry.Location = new Point(18, 36);
            _lblTelemetry.AutoSize = true;
            topPanel.Controls.Add(_lblTelemetry);

            _modeSwitch = new SegmentedSwitch();
            _modeSwitch.LeftLabel = "Kontrol Penuh";
            _modeSwitch.RightLabel = "Mode Tunjuk";
            _modeSwitch.SelectedIndex = 0;
            _modeSwitch.Location = new Point(290, 14);
            _modeSwitch.Size = new Size(270, 40);
            _modeSwitch.SelectedIndexChanged += delegate(int idx)
            {
                SetInteractionMode(idx == 1);
            };
            topPanel.Controls.Add(_modeSwitch);

            Label lblQual = new Label();
            lblQual.Text = "Kualitas:";
            lblQual.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            lblQual.ForeColor = ThemePalette.Muted;
            lblQual.BackColor = ThemePalette.Surface;
            lblQual.Location = new Point(578, 25);
            lblQual.AutoSize = true;
            topPanel.Controls.Add(lblQual);

            _cmbQuality = new ComboBox();
            _cmbQuality.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbQuality.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _cmbQuality.Items.Add("Lancar (Rekomendasi)");
            _cmbQuality.Items.Add("Hemat CPU (Laptop Jadul)");
            _cmbQuality.Items.Add("Sangat Lancar (Wi-Fi)");
            _cmbQuality.Items.Add("Jernih (Teks Kecil)");
            _cmbQuality.SelectedIndex = 0;
            _cmbQuality.Location = new Point(642, 20);
            _cmbQuality.Size = new Size(205, 30);
            _cmbQuality.SelectedIndexChanged += delegate
            {
                if (_cmbQuality.SelectedIndex == 0) SendQuality(1024, 18, 52);
                else if (_cmbQuality.SelectedIndex == 1) SendQuality(800, 12, 42);
                else if (_cmbQuality.SelectedIndex == 2) SendQuality(1152, 25, 55);
                else SendQuality(1366, 15, 76);
            };
            topPanel.Controls.Add(_cmbQuality);

            ShadcnButton btnEnd = new ShadcnButton();
            btnEnd.Text = "Akhiri Sesi";
            btnEnd.Variant = ButtonVariant.Danger;
            btnEnd.CornerRadius = 8;
            btnEnd.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            btnEnd.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnEnd.Size = new Size(134, 40);
            btnEnd.Location = new Point(topPanel.Width - 152, 14);
            btnEnd.Click += delegate { this.Close(); };
            topPanel.Controls.Add(btnEnd);

            // Row 2: Compact Neutral Quick Keys + File Transfer Buttons
            FlowLayoutPanel quickFlow = new FlowLayoutPanel();
            quickFlow.BackColor = ThemePalette.Surface;
            quickFlow.Location = new Point(16, 66);
            quickFlow.Size = new Size(810, 38);
            quickFlow.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            quickFlow.WrapContents = false;

            AddQuickComboButton(quickFlow, "Start (Win)", new int[] { 0x5B });
            AddQuickComboButton(quickFlow, "Salin (Ctrl+C)", new int[] { 0x11, 0x43 });
            AddQuickComboButton(quickFlow, "Tempel (Ctrl+V)", new int[] { 0x11, 0x56 });
            AddQuickComboButton(quickFlow, "Urungkan (Ctrl+Z)", new int[] { 0x11, 0x5A });
            AddQuickComboButton(quickFlow, "Ganti Jendela (Alt+Tab)", new int[] { 0x12, 0x09 });
            AddQuickComboButton(quickFlow, "Desktop (Win+D)", new int[] { 0x5B, 0x44 });
            topPanel.Controls.Add(quickFlow);

            ShadcnButton btnPullFile = new ShadcnButton();
            btnPullFile.Text = "Ambil File";
            btnPullFile.Variant = ButtonVariant.Outline;
            btnPullFile.CornerRadius = 8;
            btnPullFile.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            btnPullFile.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnPullFile.Size = new Size(112, 34);
            btnPullFile.Location = new Point(topPanel.Width - 252, 66);
            btnPullFile.Click += delegate { OpenRemoteFileBrowser(); };
            topPanel.Controls.Add(btnPullFile);

            ShadcnButton btnSendFile = new ShadcnButton();
            btnSendFile.Text = "Kirim File";
            btnSendFile.Variant = ButtonVariant.Primary;
            btnSendFile.CornerRadius = 8;
            btnSendFile.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            btnSendFile.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSendFile.Size = new Size(114, 34);
            btnSendFile.Location = new Point(topPanel.Width - 132, 66);
            btnSendFile.Click += delegate { PickAndSendFile(); };
            topPanel.Controls.Add(btnSendFile);

            // Contextual Pointer Guide Bar (Visible ONLY in Mode Tunjuk)
            _pointerBar = new Panel();
            _pointerBar.Dock = DockStyle.Top;
            _pointerBar.Height = 50;
            _pointerBar.BackColor = ThemePalette.AmberBg;
            _pointerBar.Visible = false;

            Label lblPtr = new Label();
            lblPtr.Text = "Mode Tunjuk Aktif: Klik layar bawah untuk memunculkan lingkaran merah. Teks panduan:";
            lblPtr.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lblPtr.ForeColor = ThemePalette.AmberInk;
            lblPtr.BackColor = ThemePalette.AmberBg;
            lblPtr.Location = new Point(18, 15);
            lblPtr.AutoSize = true;
            _pointerBar.Controls.Add(lblPtr);

            _txtPointerLabel = new RoundedTextBox();
            _txtPointerLabel.Text = "Klik di sini";
            _txtPointerLabel.Inner.MaxLength = 24;
            _txtPointerLabel.Inner.Font = new Font("Segoe UI", 9.8f, FontStyle.Regular);
            _txtPointerLabel.Location = new Point(606, 7);
            _txtPointerLabel.Size = new Size(210, 36);
            _txtPointerLabel.LayoutInner();
            _pointerBar.Controls.Add(_txtPointerLabel);

            // Bottom Minimal Status Bar
            Panel bottomBar = new Panel();
            bottomBar.Dock = DockStyle.Bottom;
            bottomBar.Height = 32;
            bottomBar.BackColor = ThemePalette.Surface;
            bottomBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Edge, 1f))
                    e.Graphics.DrawLine(p, 0, 0, bottomBar.Width, 0);
            };

            _lblActionHint = new Label();
            _lblActionHint.Text = "Kontrol Penuh aktif: klik dan ketik langsung di layar untuk mengendalikan laptop tujuan.";
            _lblActionHint.ForeColor = ThemePalette.Muted;
            _lblActionHint.BackColor = ThemePalette.Surface;
            _lblActionHint.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _lblActionHint.Location = new Point(18, 7);
            _lblActionHint.AutoSize = true;
            bottomBar.Controls.Add(_lblActionHint);

            // Center Live Canvas
            _canvas = new RemoteScreenCanvas();
            _canvas.Dock = DockStyle.Fill;
            _canvas.SetPlaceholder("Menunggu gambar layar pertama dari " + _deviceName + "...");
            _canvas.MouseMove += Canvas_MouseMove;
            _canvas.MouseDown += Canvas_MouseDown;
            _canvas.MouseUp += Canvas_MouseUp;
            _canvas.MouseWheel += Canvas_MouseWheel;
            _canvas.KeyDown += Canvas_KeyDown;
            _canvas.KeyUp += Canvas_KeyUp;

            this.Controls.Add(_canvas);
            this.Controls.Add(_pointerBar);
            this.Controls.Add(topPanel);
            this.Controls.Add(bottomBar);

            SetInteractionMode(false);
        }

        private void AddQuickComboButton(FlowLayoutPanel panel, string label, int[] vks)
        {
            ShadcnButton btn = new ShadcnButton();
            btn.Text = label;
            btn.Variant = ButtonVariant.Secondary;
            btn.CornerRadius = 8;
            btn.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            btn.Margin = new Padding(0, 2, 8, 2);
            Size sz = TextRenderer.MeasureText(label, btn.Font);
            btn.Size = new Size(sz.Width + 22, 32);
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
            _canvas.Cursor = pointerMode ? Cursors.Hand : Cursors.Cross;
            _lblActionHint.Text = pointerMode
                ? "Mode Tunjuk aktif: klik layar untuk memunculkan lingkaran merah panduan tanpa menggerakkan mouse tujuan."
                : "Kontrol Penuh aktif: klik dan ketik langsung di layar untuk mengendalikan laptop tujuan.";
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

            // Latest-frame slot: drop stale queued frames if UI is still painting previous frame
            Interlocked.Exchange(ref _pendingFrameBytes, jpegBytes);
            if (Interlocked.CompareExchange(ref _decodeScheduled, 1, 0) != 0) return;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    while (!this.IsDisposed)
                    {
                        byte[] data = Interlocked.Exchange(ref _pendingFrameBytes, null);
                        if (data == null) break;

                        Bitmap decoded = null;
                        try
                        {
                            using (MemoryStream ms = new MemoryStream(data))
                            using (Image tmp = Image.FromStream(ms, false, false))
                            {
                                decoded = new Bitmap(tmp);
                            }
                        }
                        catch { }

                        if (decoded != null)
                        {
                            if (!this.IsDisposed)
                            {
                                Bitmap frameToShow = decoded;
                                try
                                {
                                    this.BeginInvoke((Action)delegate
                                    {
                                        if (!this.IsDisposed) _canvas.UpdateFrame(frameToShow);
                                        else frameToShow.Dispose();
                                    });
                                }
                                catch { frameToShow.Dispose(); }
                            }
                            else
                            {
                                decoded.Dispose();
                            }
                        }
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref _decodeScheduled, 0);
                    if (_pendingFrameBytes != null && !this.IsDisposed)
                    {
                        byte[] retry = Interlocked.Exchange(ref _pendingFrameBytes, null);
                        if (retry != null) OnBinaryFrame(retry);
                    }
                }
            });
        }

        public void OnPong(long sentMs)
        {
            long nowMs = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds;
            _lastLatencyMs = (int)Math.Max(1, nowMs - sentMs);
        }

        private void PickAndSendFile()
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Pilih file yang akan dikirim ke " + _deviceName + " (maks 50 MB)";
                ofd.Filter = "Semua File (*.*)|*.*";
                if (ofd.ShowDialog(this) == DialogResult.OK)
                {
                    _lblActionHint.Text = "Menyiapkan pengiriman " + Path.GetFileName(ofd.FileName) + "...";
                    _fileEngine.SendFileAsync(_ws, ofd.FileName);
                }
            }
        }

        private void OpenRemoteFileBrowser()
        {
            if (_fileBrowser != null && !_fileBrowser.IsDisposed)
            {
                _fileBrowser.BringToFront();
                return;
            }
            _fileBrowser = new RemoteFileBrowserDialog(_ws, _deviceName);
            _fileBrowser.FormClosed += delegate { _fileBrowser = null; };
            _fileBrowser.Show(this);
        }

        public void OnSessionProtocolMessage(Dictionary<string, object> msg)
        {
            string type = MiniJson.GetString(msg, "type", "");
            if (type == "fs_list_result")
            {
                string path = MiniJson.GetString(msg, "path", "");
                string parent = MiniJson.GetString(msg, "parent", "DRIVES");
                List<Dictionary<string, object>> entries = MiniJson.GetObjectList(msg, "entries");
                if (!this.IsDisposed)
                {
                    this.BeginInvoke((Action)delegate
                    {
                        if (_fileBrowser != null && !_fileBrowser.IsDisposed)
                            _fileBrowser.PopulateDirectory(path, parent, entries);
                    });
                }
                return;
            }

            if (type == "file_start" || type == "file_chunk" || type == "file_end" || type == "file_ack")
            {
                _fileEngine.HandleProtocolMessage(_ws, msg, FileTransferEngine.GetDefaultHelperReceiveFolder());
            }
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
    // Menu 2: BANTU (shadcn Monochrome Two-Panel Lobby + Segmented Mode Switch)
    // =========================================================================
    class HelperForm : Form
    {
        private readonly AppConfig _config;
        private readonly Action _onBackHome;
        private readonly ToolTip _toolTip;

        private EmbeddedLanServer _embeddedServer;
        private SimpleWebSocketClient _ws;
        private RemoteSessionForm _sessionForm;

        private StatusPill _statusPill;
        private SegmentedSwitch _networkSwitch;
        private RoundedTextBox _txtHelperName;
        private RoundedTextBox _txtCode;
        private ShadcnButton _btnJoin;
        private RoundedCard _feedbackCard;
        private Label _lblFeedback;
        private RoundedCard _leftCard;
        private RoundedCard _rightCard;
        private FlowLayoutPanel _lanListPanel;
        private bool _formattingCode;

        public HelperForm(AppConfig config, Action onBackHome)
        {
            _config = config;
            _onBackHome = onBackHome;
            _toolTip = new ToolTip();

            this.Text = "MalasBangun - Bantu Laptop Lain";
            this.BackColor = ThemePalette.Wash;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(900, 590);
            this.Font = new Font("Segoe UI", 10.5f, FontStyle.Regular);

            BuildUI();

            this.Shown += delegate
            {
                this.ActiveControl = null;
                ConnectHelperBackend();
            };
            this.FormClosing += delegate { ShutdownBackend(); };
        }

        private void BuildUI()
        {
            int pad = 24;

            // Clean White Header Bar (64px)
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
                ShutdownBackend();
                if (_onBackHome != null) _onBackHome();
                this.Close();
            };
            _toolTip.SetToolTip(btnBack, "Kembali ke Menu Utama");
            header.Controls.Add(btnBack);

            _networkSwitch = new SegmentedSwitch();
            _networkSwitch.LeftLabel = "Wi-Fi Rumah";
            _networkSwitch.RightLabel = "Internet";
            _networkSwitch.Location = new Point(76, 12);
            _networkSwitch.Size = new Size(256, 40);
            _networkSwitch.SelectedIndexChanged += delegate(int idx)
            {
                bool wantInternet = (idx == 1);
                if (wantInternet && string.IsNullOrEmpty((_config.ServerUrl ?? "").Trim()))
                {
                    using (ServerSettingsDialog dlg = new ServerSettingsDialog(_config))
                    {
                        if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty((_config.ServerUrl ?? "").Trim()))
                        {
                            _networkSwitch.SelectedIndex = 0;
                            return;
                        }
                    }
                }
                _config.PreferLanFirst = !wantInternet;
                _config.Save();
                ConnectHelperBackend();
            };
            header.Controls.Add(_networkSwitch);

            _statusPill = new StatusPill();
            _statusPill.Text = "Menyiapkan koneksi...";
            _statusPill.DotColor = ThemePalette.Amber;
            _statusPill.Location = new Point(350, 17);
            _statusPill.Size = new Size(340, 30);
            header.Controls.Add(_statusPill);

            GearIconButton btnSettings = new GearIconButton();
            btnSettings.Location = new Point(this.ClientSize.Width - pad - 36, 14);
            btnSettings.Size = new Size(36, 36);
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
            _toolTip.SetToolTip(btnSettings, "Pengaturan Server");
            header.Controls.Add(btnSettings);
            this.Controls.Add(header);

            // Title Row
            Label lblTitle = new Label();
            lblTitle.Text = "Bantu Laptop Lain";
            lblTitle.Font = new Font("Segoe UI", 18f, FontStyle.Bold);
            lblTitle.ForeColor = ThemePalette.Ink;
            lblTitle.BackColor = ThemePalette.Wash;
            lblTitle.Location = new Point(pad, 80);
            lblTitle.AutoSize = true;
            this.Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = "Masukkan 6 angka kode bantuan atau pilih perangkat yang muncul di Wi-Fi rumah.";
            lblSub.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            lblSub.ForeColor = ThemePalette.MutedOnWash;
            lblSub.BackColor = ThemePalette.Wash;
            lblSub.Location = new Point(pad, 114);
            lblSub.Size = new Size(852, 22);
            this.Controls.Add(lblSub);

            // Feedback Banner (Hidden unless message present)
            _feedbackCard = new RoundedCard();
            _feedbackCard.CornerRadius = 10;
            _feedbackCard.Visible = false;
            _feedbackCard.Location = new Point(pad, 144);
            _feedbackCard.Size = new Size(852, 42);
            _lblFeedback = new Label();
            _lblFeedback.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblFeedback.Location = new Point(14, 10);
            _lblFeedback.Size = new Size(824, 22);
            _feedbackCard.Controls.Add(_lblFeedback);
            this.Controls.Add(_feedbackCard);

            // Left Card: Connect via 6-Digit Room Code (16px radius)
            _leftCard = new RoundedCard();
            _leftCard.CornerRadius = 16;
            _leftCard.FillColor = ThemePalette.Surface;
            _leftCard.BorderColor = ThemePalette.Edge;
            _leftCard.Location = new Point(pad, 152);
            _leftCard.Size = new Size(424, 368);
            RoundedCard leftCard = _leftCard;

            Label lblLeftTitle = new Label();
            lblLeftTitle.Text = "Sambungkan dengan Kode 6 Angka";
            lblLeftTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            lblLeftTitle.ForeColor = ThemePalette.Ink;
            lblLeftTitle.BackColor = ThemePalette.Surface;
            lblLeftTitle.Location = new Point(22, 20);
            lblLeftTitle.Size = new Size(380, 26);
            leftCard.Controls.Add(lblLeftTitle);

            Label lblLeftDesc = new Label();
            lblLeftDesc.Text = "Minta pemilik laptop menekan Minta Tolong, lalu ketik 6 angka besar yang muncul.";
            lblLeftDesc.ForeColor = ThemePalette.Muted;
            lblLeftDesc.BackColor = ThemePalette.Surface;
            lblLeftDesc.Font = new Font("Segoe UI", 9.6f, FontStyle.Regular);
            lblLeftDesc.Location = new Point(22, 50);
            lblLeftDesc.Size = new Size(380, 40);
            leftCard.Controls.Add(lblLeftDesc);

            Label lblName = new Label();
            lblName.Text = "Nama Anda (tampil di layar yang dibantu)";
            lblName.Font = new Font("Segoe UI", 9.4f, FontStyle.Bold);
            lblName.ForeColor = ThemePalette.ControlInk;
            lblName.BackColor = ThemePalette.Surface;
            lblName.Location = new Point(22, 100);
            lblName.Size = new Size(380, 20);
            leftCard.Controls.Add(lblName);

            _txtHelperName = new RoundedTextBox();
            _txtHelperName.Text = _config.HelperName ?? "";
            _txtHelperName.Location = new Point(22, 124);
            _txtHelperName.Size = new Size(380, 42);
            _txtHelperName.Inner.TextChanged += delegate
            {
                _config.HelperName = _txtHelperName.Text.Trim();
            };
            leftCard.Controls.Add(_txtHelperName);

            Label lblCode = new Label();
            lblCode.Text = "Kode Bantuan 6 Angka";
            lblCode.Font = new Font("Segoe UI", 9.4f, FontStyle.Bold);
            lblCode.ForeColor = ThemePalette.ControlInk;
            lblCode.BackColor = ThemePalette.Surface;
            lblCode.Location = new Point(22, 178);
            lblCode.Size = new Size(380, 20);
            leftCard.Controls.Add(lblCode);

            _txtCode = new RoundedTextBox();
            _txtCode.Location = new Point(22, 202);
            _txtCode.Size = new Size(380, 62);
            _txtCode.Inner.Font = new Font("Segoe UI", 24f, FontStyle.Bold);
            _txtCode.Inner.TextAlign = HorizontalAlignment.Center;
            _txtCode.Inner.MaxLength = 7;
            _txtCode.LayoutInner();
            _txtCode.Inner.TextChanged += delegate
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
                _txtCode.Inner.SelectionStart = fmt.Length;
                _formattingCode = false;
            };
            leftCard.Controls.Add(_txtCode);

            _btnJoin = new ShadcnButton();
            _btnJoin.Text = "Mulai Membantu Layar";
            _btnJoin.Variant = ButtonVariant.Primary;
            _btnJoin.CornerRadius = 10;
            _btnJoin.Font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
            _btnJoin.Location = new Point(22, 286);
            _btnJoin.Size = new Size(380, 52);
            _btnJoin.Click += delegate { JoinByInputCode(); };
            leftCard.Controls.Add(_btnJoin);

            this.Controls.Add(leftCard);

            // Right Card: Nearby Wi-Fi Devices (16px radius)
            _rightCard = new RoundedCard();
            _rightCard.CornerRadius = 16;
            _rightCard.FillColor = ThemePalette.Surface;
            _rightCard.BorderColor = ThemePalette.Edge;
            _rightCard.Location = new Point(pad + 444, 152);
            _rightCard.Size = new Size(408, 368);
            RoundedCard rightCard = _rightCard;

            Label lblRightTitle = new Label();
            lblRightTitle.Text = "Perangkat di Wi-Fi yang Sama";
            lblRightTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            lblRightTitle.ForeColor = ThemePalette.Ink;
            lblRightTitle.BackColor = ThemePalette.Surface;
            lblRightTitle.Location = new Point(22, 20);
            lblRightTitle.Size = new Size(364, 26);
            rightCard.Controls.Add(lblRightTitle);

            Label lblRightDesc = new Label();
            lblRightDesc.Text = "Laptop di rumah yang menekan Minta Tolong langsung muncul di sini tanpa mengetik kode.";
            lblRightDesc.ForeColor = ThemePalette.Muted;
            lblRightDesc.BackColor = ThemePalette.Surface;
            lblRightDesc.Font = new Font("Segoe UI", 9.6f, FontStyle.Regular);
            lblRightDesc.Location = new Point(22, 50);
            lblRightDesc.Size = new Size(364, 40);
            rightCard.Controls.Add(lblRightDesc);

            _lanListPanel = new FlowLayoutPanel();
            _lanListPanel.BackColor = ThemePalette.Surface;
            _lanListPanel.Location = new Point(20, 102);
            _lanListPanel.Size = new Size(368, 244);
            _lanListPanel.AutoScroll = true;
            _lanListPanel.FlowDirection = FlowDirection.TopDown;
            _lanListPanel.WrapContents = false;
            rightCard.Controls.Add(_lanListPanel);

            this.Controls.Add(rightCard);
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
            if (string.IsNullOrEmpty(text))
            {
                _feedbackCard.Visible = false;
                if (_leftCard != null) _leftCard.Top = 152;
                if (_rightCard != null) _rightCard.Top = 152;
                return;
            }
            _feedbackCard.FillColor = isError ? ThemePalette.DangerSoft : ThemePalette.AmberBg;
            _feedbackCard.BorderColor = isError ? ThemePalette.Danger : ThemePalette.Amber;
            _lblFeedback.Text = text;
            _lblFeedback.BackColor = _feedbackCard.FillColor;
            _lblFeedback.ForeColor = isError ? ThemePalette.DangerSoftInk : ThemePalette.AmberInk;
            _feedbackCard.Visible = true;
            _feedbackCard.Invalidate();
            if (_leftCard != null) _leftCard.Top = 198;
            if (_rightCard != null) _rightCard.Top = 198;
        }

        private void ConnectHelperBackend()
        {
            ShutdownBackend();
            ShowFeedback("", false);

            string customUrl = (_config.ServerUrl ?? "").Trim();
            bool useRemoteRelay = !string.IsNullOrEmpty(customUrl) && !_config.PreferLanFirst;
            _networkSwitch.SelectedIndex = useRemoteRelay ? 1 : 0;

            _statusPill.Text = useRemoteRelay ? "Menyambung ke Internet..." : "Menyiapkan Wi-Fi rumah...";
            _statusPill.DotColor = ThemePalette.Amber;

            Thread t = new Thread(delegate()
            {
                try
                {
                    string targetWsUrl;
                    string statusText;

                    if (useRemoteRelay)
                    {
                        targetWsUrl = AppConfig.NormalizeWsUrl(customUrl);
                        statusText = "Terhubung: Mode Internet";
                    }
                    else
                    {
                        _embeddedServer = new EmbeddedLanServer();
                        bool startedHere = _embeddedServer.TryStart();
                        targetWsUrl = "ws://127.0.0.1:" + EmbeddedLanServer.DEFAULT_PORT + "/ws";
                        statusText = startedHere
                            ? "Terhubung: Wi-Fi Rumah Siap"
                            : "Terhubung: Server Lokal Wi-Fi";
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
                            _statusPill.Text = "Koneksi server terputus";
                            _statusPill.DotColor = ThemePalette.Danger;
                            CloseActiveSessionForm();
                        });
                    };

                    ws.Connect(targetWsUrl);
                    _ws = ws;
                    ws.SendText("{\"type\":\"subscribe_lobby\"}");

                    string finalStatus = statusText;
                    UiInvoke(delegate()
                    {
                        _statusPill.Text = finalStatus;
                        _statusPill.DotColor = ThemePalette.StatusGreen;
                    });
                }
                catch (Exception ex)
                {
                    string err = ex.Message;
                    UiInvoke(delegate()
                    {
                        _statusPill.Text = "Gagal menyambung ke server";
                        _statusPill.DotColor = ThemePalette.Danger;
                        ShowFeedback("Tidak dapat menyambung ke server (" + err + "). Periksa koneksi atau Pengaturan.", true);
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
            else if (type == "fs_list_result" || type == "file_start" || type == "file_chunk" || type == "file_end" || type == "file_ack")
            {
                RemoteSessionForm sf = _sessionForm;
                if (sf != null && !sf.IsDisposed) sf.OnSessionProtocolMessage(msg);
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
                ShowFeedback("Server belum terhubung. Coba pindah mode atau periksa koneksi Internet.", true);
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
            RoundedCard box = new RoundedCard();
            box.CornerRadius = 12;
            box.FillColor = ThemePalette.Wash;
            box.BorderColor = ThemePalette.Edge;
            box.DashedBorder = true;
            box.Size = new Size(348, 152);

            Label lbl = new Label();
            lbl.Text = message;
            lbl.ForeColor = ThemePalette.MutedOnWash;
            lbl.BackColor = ThemePalette.Wash;
            lbl.Font = new Font("Segoe UI", 9.6f, FontStyle.Regular);
            lbl.Location = new Point(16, 16);
            lbl.Size = new Size(316, 120);
            box.Controls.Add(lbl);

            _lanListPanel.Controls.Add(box);
        }

        private void RenderLanHosts(List<Dictionary<string, object>> hosts, bool isPublicRelay)
        {
            if (isPublicRelay)
            {
                RenderEmptyLanState("Mode Internet aktif.\n\nDemi privasi antar pengguna di Internet, daftar perangkat disembunyikan. Ketik 6 angka kode bantuan di kotak sebelah kiri untuk terhubung.");
                return;
            }
            if (hosts == null || hosts.Count == 0)
            {
                RenderEmptyLanState("Belum ada laptop yang meminta tolong.\n\nBuka MalasBangun.exe di laptop tujuan, pilih Minta Tolong, lalu tekan Minta Tolong Sekarang. Perangkat akan otomatis muncul di sini.");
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

                RoundedCard card = new RoundedCard();
                card.CornerRadius = 12;
                card.FillColor = ThemePalette.Wash;
                card.BorderColor = ThemePalette.Edge;
                card.Size = new Size(348, 98);
                card.Margin = new Padding(0, 0, 0, 10);

                Label lblName = new Label();
                lblName.Text = dev;
                lblName.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
                lblName.ForeColor = ThemePalette.Ink;
                lblName.BackColor = ThemePalette.Wash;
                lblName.Location = new Point(14, 10);
                lblName.Size = new Size(320, 22);
                card.Controls.Add(lblName);

                Label lblInfo = new Label();
                lblInfo.Text = "Kode " + fmtCode + "  |  " + sw + "x" + sh;
                lblInfo.ForeColor = ThemePalette.MutedOnWash;
                lblInfo.BackColor = ThemePalette.Wash;
                lblInfo.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
                lblInfo.Location = new Point(14, 33);
                lblInfo.Size = new Size(320, 18);
                card.Controls.Add(lblInfo);

                ShadcnButton btnHelp = new ShadcnButton();
                btnHelp.Text = busy ? "Sedang Dibantu" : "Bantu Laptop Ini";
                btnHelp.Variant = ButtonVariant.Primary;
                btnHelp.CornerRadius = 8;
                btnHelp.Enabled = !busy;
                btnHelp.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
                btnHelp.Location = new Point(14, 56);
                btnHelp.Size = new Size(164, 32);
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
