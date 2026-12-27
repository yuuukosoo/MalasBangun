using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MalasBangun
{
    // =========================================================================
    // Streaming Chunked File Transfer Engine (RAM-safe for 2GB RAM Laptops)
    // =========================================================================
    class FileTransferEngine : IDisposable
    {
        public const long MAX_FILE_BYTES = 50L * 1024L * 1024L; // 50 MB limit
        public const int CHUNK_SIZE = 48 * 1024;                // 48 KB raw -> ~64 KB Base64

        private readonly object _rxLock = new object();
        private FileStream _rxStream;
        private string _rxId = "";
        private string _rxName = "";
        private string _rxFinalPath = "";
        private int _rxTotalChunks;
        private int _rxReceivedChunks;
        private volatile bool _sending;

        public bool IsSending { get { return _sending; } }

        public event Action<string, int, int> OnProgress;          // (statusText, done, total)
        public event Action<string, string> OnFileReceived;        // (fileName, savedPath)
        public event Action<string, bool, string> OnSendCompleted; // (fileName, ok, detail)

        public static string GetDefaultHostReceiveFolder()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string dir = Path.Combine(desktop, "File dari MalasBangun");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        public static string GetDefaultHelperReceiveFolder()
        {
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string downloads = Path.Combine(profile, "Downloads");
            if (!Directory.Exists(downloads))
                downloads = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string dir = Path.Combine(downloads, "MalasBangun");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return dir;
        }

        private static string SanitizeFileName(string name)
        {
            string clean = Path.GetFileName((name ?? "file.bin").Trim());
            if (string.IsNullOrEmpty(clean)) clean = "file.bin";
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++)
                clean = clean.Replace(invalid[i], '_');
            return clean;
        }

        private static string GetUniqueFilePath(string folder, string fileName)
        {
            string safe = SanitizeFileName(fileName);
            string candidate = Path.Combine(folder, safe);
            if (!File.Exists(candidate)) return candidate;

            string baseName = Path.GetFileNameWithoutExtension(safe);
            string ext = Path.GetExtension(safe);
            for (int i = 1; i < 1000; i++)
            {
                candidate = Path.Combine(folder, string.Format("{0} ({1}){2}", baseName, i, ext));
                if (!File.Exists(candidate)) return candidate;
            }
            return Path.Combine(folder, baseName + "_" + DateTime.Now.Ticks + ext);
        }

        public void SendFileAsync(SimpleWebSocketClient ws, string localFilePath)
        {
            if (ws == null || !ws.IsConnected)
            {
                FireSendCompleted("", false, "Koneksi belum aktif.");
                return;
            }
            if (_sending)
            {
                FireSendCompleted("", false, "Masih ada pengiriman file yang sedang berlangsung.");
                return;
            }
            if (!File.Exists(localFilePath))
            {
                FireSendCompleted(Path.GetFileName(localFilePath), false, "File tidak ditemukan.");
                return;
            }

            FileInfo fi = new FileInfo(localFilePath);
            if (fi.Length > MAX_FILE_BYTES)
            {
                FireSendCompleted(fi.Name, false, "Ukuran file melebihi batas 50 MB.");
                return;
            }

            _sending = true;
            Thread t = new Thread(delegate()
            {
                string transferId = Guid.NewGuid().ToString("N").Substring(0, 10);
                string fileName = fi.Name;
                try
                {
                    int totalChunks = (int)((fi.Length + CHUNK_SIZE - 1) / CHUNK_SIZE);
                    if (totalChunks == 0) totalChunks = 1;

                    ws.SendText(string.Format(
                        "{{\"type\":\"file_start\",\"id\":\"{0}\",\"name\":\"{1}\",\"size\":{2},\"totalChunks\":{3}}}",
                        transferId, MiniJson.Escape(fileName), fi.Length, totalChunks));

                    byte[] buf = new byte[CHUNK_SIZE];
                    int chunkIndex = 0;

                    using (FileStream fs = new FileStream(localFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        if (fi.Length == 0)
                        {
                            ws.SendText(string.Format(
                                "{{\"type\":\"file_chunk\",\"id\":\"{0}\",\"index\":0,\"data\":\"\"}}",
                                transferId));
                            FireProgress("Mengirim " + fileName, 1, 1);
                        }
                        else
                        {
                            int read;
                            while ((read = fs.Read(buf, 0, buf.Length)) > 0)
                            {
                                if (!ws.IsConnected) throw new IOException("Koneksi terputus saat mengirim file.");
                                string b64 = Convert.ToBase64String(buf, 0, read);
                                ws.SendText(string.Format(
                                    "{{\"type\":\"file_chunk\",\"id\":\"{0}\",\"index\":{1},\"data\":\"{2}\"}}",
                                    transferId, chunkIndex, b64));
                                chunkIndex++;
                                FireProgress("Mengirim " + fileName, chunkIndex, totalChunks);
                                Thread.Sleep(8);
                            }
                        }
                    }

                    ws.SendText(string.Format(
                        "{{\"type\":\"file_end\",\"id\":\"{0}\",\"ok\":true}}",
                        transferId));
                    FireSendCompleted(fileName, true, "Menunggu konfirmasi penyimpanan...");
                }
                catch (Exception ex)
                {
                    try
                    {
                        if (ws.IsConnected)
                            ws.SendText(string.Format("{{\"type\":\"file_end\",\"id\":\"{0}\",\"ok\":false,\"error\":\"{1}\"}}", transferId, MiniJson.Escape(ex.Message)));
                    }
                    catch { }
                    FireSendCompleted(fileName, false, "Gagal mengirim file: " + ex.Message);
                }
                finally
                {
                    _sending = false;
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public bool HandleProtocolMessage(SimpleWebSocketClient ws, Dictionary<string, object> msg, string receiveFolder)
        {
            string type = MiniJson.GetString(msg, "type", "");

            if (type == "file_start")
            {
                lock (_rxLock)
                {
                    AbortReceiveLocked();
                    string id = MiniJson.GetString(msg, "id", "");
                    string name = SanitizeFileName(MiniJson.GetString(msg, "name", "file.bin"));
                    long size = (long)Math.Round(MiniJson.GetDouble(msg, "size", 0));
                    int totalChunks = Math.Max(1, MiniJson.GetInt(msg, "totalChunks", 1));

                    if (size > MAX_FILE_BYTES)
                    {
                        SendAck(ws, id, false, "", "Ukuran file melebihi batas 50 MB.");
                        return true;
                    }

                    try
                    {
                        if (!Directory.Exists(receiveFolder)) Directory.CreateDirectory(receiveFolder);
                        _rxFinalPath = GetUniqueFilePath(receiveFolder, name);
                        _rxStream = new FileStream(_rxFinalPath, FileMode.Create, FileAccess.Write, FileShare.None);
                        _rxId = id;
                        _rxName = Path.GetFileName(_rxFinalPath);
                        _rxTotalChunks = totalChunks;
                        _rxReceivedChunks = 0;
                        FireProgress("Menerima " + _rxName, 0, _rxTotalChunks);
                    }
                    catch (Exception ex)
                    {
                        AbortReceiveLocked();
                        SendAck(ws, id, false, "", "Tidak dapat menyimpan file: " + ex.Message);
                    }
                }
                return true;
            }

            if (type == "file_chunk")
            {
                lock (_rxLock)
                {
                    string id = MiniJson.GetString(msg, "id", "");
                    if (_rxStream == null || id != _rxId) return true;
                    try
                    {
                        string b64 = MiniJson.GetString(msg, "data", "");
                        if (!string.IsNullOrEmpty(b64))
                        {
                            byte[] raw = Convert.FromBase64String(b64);
                            _rxStream.Write(raw, 0, raw.Length);
                        }
                        _rxReceivedChunks++;
                        FireProgress("Menerima " + _rxName, _rxReceivedChunks, _rxTotalChunks);
                    }
                    catch (Exception ex)
                    {
                        string failId = _rxId;
                        AbortReceiveLocked();
                        SendAck(ws, failId, false, "", "Gagal menulis potongan file: " + ex.Message);
                    }
                }
                return true;
            }

            if (type == "file_end")
            {
                string savedName = "";
                string savedPath = "";
                string finishId = MiniJson.GetString(msg, "id", "");
                bool senderOk = MiniJson.GetBool(msg, "ok", true);
                bool receivedSuccess = false;

                lock (_rxLock)
                {
                    if (_rxStream != null && finishId == _rxId)
                    {
                        if (senderOk)
                        {
                            try
                            {
                                _rxStream.Flush();
                                _rxStream.Close();
                                _rxStream = null;
                                savedName = _rxName;
                                savedPath = _rxFinalPath;
                                receivedSuccess = true;
                            }
                            catch (Exception ex)
                            {
                                AbortReceiveLocked();
                                SendAck(ws, finishId, false, "", ex.Message);
                            }
                        }
                        else
                        {
                            AbortReceiveLocked();
                        }
                    }
                }

                if (receivedSuccess)
                {
                    SendAck(ws, finishId, true, savedPath, "");
                    Action<string, string> cb = OnFileReceived;
                    if (cb != null) cb(savedName, savedPath);
                }
                return true;
            }

            if (type == "file_ack")
            {
                bool ok = MiniJson.GetBool(msg, "ok", false);
                string savedPath = MiniJson.GetString(msg, "savedPath", "");
                string err = MiniJson.GetString(msg, "error", "");
                string name = string.IsNullOrEmpty(savedPath) ? "file" : Path.GetFileName(savedPath);
                FireSendCompleted(name, ok, ok ? ("Tersimpan di: " + savedPath) : ("Gagal: " + err));
                return true;
            }

            return false;
        }

        public static string BuildDirectoryListJson(string requestedPath)
        {
            string req = (requestedPath ?? "").Trim();
            string resolved = req;

            if (string.IsNullOrEmpty(req) || req.Equals("DESKTOP", StringComparison.OrdinalIgnoreCase))
            {
                resolved = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            }
            else if (req.Equals("DOCUMENTS", StringComparison.OrdinalIgnoreCase))
            {
                resolved = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
            else if (req.Equals("DOWNLOADS", StringComparison.OrdinalIgnoreCase))
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                resolved = Path.Combine(profile, "Downloads");
                if (!Directory.Exists(resolved))
                    resolved = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            }
            else if (req.Equals("DRIVES", StringComparison.OrdinalIgnoreCase))
            {
                StringBuilder dsb = new StringBuilder();
                dsb.Append("{\"type\":\"fs_list_result\",\"path\":\"DRIVES\",\"parent\":\"\",\"entries\":[");
                DriveInfo[] drives = DriveInfo.GetDrives();
                bool first = true;
                for (int i = 0; i < drives.Length; i++)
                {
                    if (!drives[i].IsReady) continue;
                    if (!first) dsb.Append(",");
                    first = false;
                    dsb.AppendFormat("{{\"name\":\"{0}\",\"fullPath\":\"{1}\",\"isDir\":true,\"size\":0}}",
                        MiniJson.Escape(drives[i].Name), MiniJson.Escape(drives[i].RootDirectory.FullName));
                }
                dsb.Append("]}");
                return dsb.ToString();
            }

            string parentPath = "DRIVES";
            try
            {
                DirectoryInfo parent = Directory.GetParent(resolved);
                if (parent != null) parentPath = parent.FullName;
            }
            catch { }

            StringBuilder sb = new StringBuilder();
            sb.AppendFormat("{{\"type\":\"fs_list_result\",\"path\":\"{0}\",\"parent\":\"{1}\",\"entries\":[",
                MiniJson.Escape(resolved), MiniJson.Escape(parentPath));

            bool firstEntry = true;
            try
            {
                string[] dirs = Directory.GetDirectories(resolved);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                int count = 0;
                for (int i = 0; i < dirs.Length && count < 200; i++)
                {
                    string name = Path.GetFileName(dirs[i]);
                    if (string.IsNullOrEmpty(name)) continue;
                    if (!firstEntry) sb.Append(",");
                    firstEntry = false;
                    sb.AppendFormat("{{\"name\":\"{0}\",\"fullPath\":\"{1}\",\"isDir\":true,\"size\":0}}",
                        MiniJson.Escape(name), MiniJson.Escape(dirs[i]));
                    count++;
                }

                string[] files = Directory.GetFiles(resolved);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < files.Length && count < 400; i++)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(files[i]);
                        if (!firstEntry) sb.Append(",");
                        firstEntry = false;
                        sb.AppendFormat("{{\"name\":\"{0}\",\"fullPath\":\"{1}\",\"isDir\":false,\"size\":{2}}}",
                            MiniJson.Escape(fi.Name), MiniJson.Escape(fi.FullName), fi.Length);
                        count++;
                    }
                    catch { }
                }
            }
            catch { }

            sb.Append("]}");
            return sb.ToString();
        }

        private static void SendAck(SimpleWebSocketClient ws, string id, bool ok, string savedPath, string error)
        {
            if (ws == null || !ws.IsConnected) return;
            ws.SendText(string.Format(
                "{{\"type\":\"file_ack\",\"id\":\"{0}\",\"ok\":{1},\"savedPath\":\"{2}\",\"error\":\"{3}\"}}",
                MiniJson.Escape(id), ok ? "true" : "false", MiniJson.Escape(savedPath), MiniJson.Escape(error)));
        }

        private void FireProgress(string text, int done, int total)
        {
            Action<string, int, int> cb = OnProgress;
            if (cb != null) cb(text, done, total);
        }

        private void FireSendCompleted(string name, bool ok, string detail)
        {
            Action<string, bool, string> cb = OnSendCompleted;
            if (cb != null) cb(name, ok, detail);
        }

        private void AbortReceiveLocked()
        {
            if (_rxStream != null)
            {
                try { _rxStream.Close(); } catch { }
                _rxStream = null;
                try { if (!string.IsNullOrEmpty(_rxFinalPath) && File.Exists(_rxFinalPath)) File.Delete(_rxFinalPath); } catch { }
            }
            _rxId = "";
            _rxName = "";
            _rxFinalPath = "";
        }

        public void Dispose()
        {
            lock (_rxLock) { AbortReceiveLocked(); }
        }
    }

    // =========================================================================
    // Remote File Browser Dialog (Ambil File dari Laptop Klien ke Laptop Pembantu)
    // =========================================================================
    class RemoteFileBrowserDialog : Form
    {
        private readonly SimpleWebSocketClient _ws;
        private readonly string _deviceName;
        private readonly Label _lblPath;
        private readonly ListView _listView;
        private readonly Label _lblStatus;
        private readonly ShadcnButton _btnDownload;
        private readonly ShadcnButton _btnOpenLocal;
        private string _parentPath = "DRIVES";

        public RemoteFileBrowserDialog(SimpleWebSocketClient ws, string deviceName)
        {
            _ws = ws;
            _deviceName = deviceName;

            this.Text = "Ambil File dari " + deviceName + " - MalasBangun";
            this.BackColor = ThemePalette.Wash;
            this.ForeColor = ThemePalette.Ink;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size(720, 520);
            this.Font = new Font("Segoe UI", 9.8f, FontStyle.Regular);
            this.KeyPreview = true;
            this.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) this.Close();
            };

            // Top Shortcut Bar
            Panel topBar = new Panel();
            topBar.BackColor = ThemePalette.Surface;
            topBar.Location = new Point(0, 0);
            topBar.Size = new Size(720, 58);
            topBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(ThemePalette.Edge, 1f))
                    e.Graphics.DrawLine(p, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };

            AddShortcutBtn(topBar, "Desktop", "DESKTOP", 18, 92);
            AddShortcutBtn(topBar, "Documents", "DOCUMENTS", 118, 108);
            AddShortcutBtn(topBar, "Downloads", "DOWNLOADS", 234, 108);
            AddShortcutBtn(topBar, "Drive", "DRIVES", 350, 76);

            ShadcnButton btnUp = new ShadcnButton();
            btnUp.Text = "Folder Atas";
            btnUp.Variant = ButtonVariant.Outline;
            btnUp.CornerRadius = 8;
            btnUp.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            btnUp.Location = new Point(588, 11);
            btnUp.Size = new Size(114, 36);
            btnUp.Click += delegate
            {
                if (!string.IsNullOrEmpty(_parentPath)) RequestList(_parentPath);
            };
            topBar.Controls.Add(btnUp);
            this.Controls.Add(topBar);

            // Current Path Label
            _lblPath = new Label();
            _lblPath.Text = "Memuat daftar file dari " + deviceName + "...";
            _lblPath.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblPath.ForeColor = ThemePalette.ControlInk;
            _lblPath.BackColor = ThemePalette.Wash;
            _lblPath.Location = new Point(18, 68);
            _lblPath.Size = new Size(684, 22);
            this.Controls.Add(_lblPath);

            // File ListView
            _listView = new ListView();
            _listView.View = View.Details;
            _listView.FullRowSelect = true;
            _listView.MultiSelect = false;
            _listView.GridLines = false;
            _listView.BorderStyle = BorderStyle.FixedSingle;
            _listView.BackColor = ThemePalette.Surface;
            _listView.ForeColor = ThemePalette.Ink;
            _listView.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
            _listView.Location = new Point(18, 96);
            _listView.Size = new Size(684, 336);
            _listView.Columns.Add("Nama File / Folder", 430);
            _listView.Columns.Add("Jenis", 110);
            _listView.Columns.Add("Ukuran", 115);
            _listView.DoubleClick += delegate { OpenSelectedFolderOrDownload(); };
            _listView.SelectedIndexChanged += delegate { UpdateDownloadBtnState(); };
            this.Controls.Add(_listView);

            // Status & Action Footer
            _lblStatus = new Label();
            _lblStatus.Text = "Klik 2x folder untuk membuka. Pilih file lalu tekan Ambil File Ini.";
            _lblStatus.ForeColor = ThemePalette.MutedOnWash;
            _lblStatus.BackColor = ThemePalette.Wash;
            _lblStatus.Font = new Font("Segoe UI", 9.2f, FontStyle.Regular);
            _lblStatus.Location = new Point(18, 440);
            _lblStatus.Size = new Size(684, 20);
            this.Controls.Add(_lblStatus);

            _btnOpenLocal = new ShadcnButton();
            _btnOpenLocal.Text = "Buka Folder Unduhan";
            _btnOpenLocal.Variant = ButtonVariant.Outline;
            _btnOpenLocal.CornerRadius = 8;
            _btnOpenLocal.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            _btnOpenLocal.Location = new Point(18, 466);
            _btnOpenLocal.Size = new Size(188, 40);
            _btnOpenLocal.Click += delegate
            {
                try { Process.Start("explorer.exe", FileTransferEngine.GetDefaultHelperReceiveFolder()); } catch { }
            };
            this.Controls.Add(_btnOpenLocal);

            _btnDownload = new ShadcnButton();
            _btnDownload.Text = "Ambil File Ini";
            _btnDownload.Variant = ButtonVariant.Primary;
            _btnDownload.CornerRadius = 8;
            _btnDownload.Enabled = false;
            _btnDownload.Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            _btnDownload.Location = new Point(522, 466);
            _btnDownload.Size = new Size(180, 40);
            _btnDownload.Click += delegate { TriggerDownloadSelected(); };
            this.Controls.Add(_btnDownload);

            this.Shown += delegate { RequestList("DESKTOP"); };
        }

        private void AddShortcutBtn(Panel parent, string label, string pathKey, int x, int w)
        {
            ShadcnButton btn = new ShadcnButton();
            btn.Text = label;
            btn.Variant = ButtonVariant.Secondary;
            btn.CornerRadius = 8;
            btn.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            btn.Location = new Point(x, 11);
            btn.Size = new Size(w, 36);
            btn.Click += delegate { RequestList(pathKey); };
            parent.Controls.Add(btn);
        }

        private void RequestList(string path)
        {
            if (_ws == null || !_ws.IsConnected) return;
            _lblStatus.Text = "Memuat isi folder...";
            _ws.SendText("{\"type\":\"fs_list\",\"path\":\"" + MiniJson.Escape(path) + "\"}");
        }

        public void PopulateDirectory(string currentPath, string parentPath, List<Dictionary<string, object>> entries)
        {
            if (this.IsDisposed) return;
            _parentPath = parentPath ?? "DRIVES";
            _lblPath.Text = "Lokasi di " + _deviceName + ": " + (currentPath == "DRIVES" ? "Daftar Drive" : currentPath);
            _listView.BeginUpdate();
            _listView.Items.Clear();

            for (int i = 0; i < entries.Count; i++)
            {
                Dictionary<string, object> item = entries[i];
                string name = MiniJson.GetString(item, "name", "");
                string fullPath = MiniJson.GetString(item, "fullPath", "");
                bool isDir = MiniJson.GetBool(item, "isDir", false);
                long size = (long)Math.Round(MiniJson.GetDouble(item, "size", 0));

                ListViewItem lvi = new ListViewItem(isDir ? ("[Folder] " + name) : name);
                lvi.SubItems.Add(isDir ? "Folder" : "File");
                lvi.SubItems.Add(isDir ? "" : FormatSize(size));
                lvi.Tag = new EntryTag { FullPath = fullPath, IsDir = isDir, Size = size, Name = name };
                _listView.Items.Add(lvi);
            }

            _listView.EndUpdate();
            _lblStatus.Text = entries.Count == 0
                ? "Folder ini kosong."
                : ("Menampilkan " + entries.Count + " item. Pilih file lalu klik Ambil File Ini (maks 50 MB).");
            UpdateDownloadBtnState();
        }

        public void SetTransferStatus(string text)
        {
            if (this.IsDisposed) return;
            _lblStatus.Text = text;
        }

        private void UpdateDownloadBtnState()
        {
            if (_listView.SelectedItems.Count == 0)
            {
                _btnDownload.Enabled = false;
                return;
            }
            EntryTag tag = _listView.SelectedItems[0].Tag as EntryTag;
            _btnDownload.Enabled = (tag != null && !tag.IsDir);
        }

        private void OpenSelectedFolderOrDownload()
        {
            if (_listView.SelectedItems.Count == 0) return;
            EntryTag tag = _listView.SelectedItems[0].Tag as EntryTag;
            if (tag == null) return;
            if (tag.IsDir) RequestList(tag.FullPath);
            else TriggerDownloadSelected();
        }

        private void TriggerDownloadSelected()
        {
            if (_listView.SelectedItems.Count == 0 || _ws == null || !_ws.IsConnected) return;
            EntryTag tag = _listView.SelectedItems[0].Tag as EntryTag;
            if (tag == null || tag.IsDir) return;
            if (tag.Size > FileTransferEngine.MAX_FILE_BYTES)
            {
                _lblStatus.Text = "File " + tag.Name + " melebihi batas ukuran 50 MB.";
                return;
            }
            _lblStatus.Text = "Meminta file " + tag.Name + " dari " + _deviceName + "...";
            _ws.SendText("{\"type\":\"fs_pull\",\"path\":\"" + MiniJson.Escape(tag.FullPath) + "\"}");
        }

        private static string FormatSize(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return kb.ToString("0.0") + " KB";
            return (kb / 1024.0).ToString("0.00") + " MB";
        }

        private class EntryTag
        {
            public string FullPath;
            public bool IsDir;
            public long Size;
            public string Name;
        }
    }
}
