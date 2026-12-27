using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace MalasBangun
{
    // =========================================================================
    // Minimal Self-Contained JSON Helper (Zero System.Web.Extensions Dependency)
    // =========================================================================
    static class MiniJson
    {
        public static string Escape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 32) sb.AppendFormat("\\u{0:x4}", (int)c);
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            if (string.IsNullOrEmpty(json)) return new Dictionary<string, object>();
            int idx = 0;
            object val = ParseValue(json, ref idx);
            Dictionary<string, object> dict = val as Dictionary<string, object>;
            return dict ?? new Dictionary<string, object>();
        }

        private static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        private static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{') return ParseDict(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return ParseString(s, ref i);
            if (c == 't' && i + 4 <= s.Length && s.Substring(i, 4) == "true") { i += 4; return true; }
            if (c == 'f' && i + 5 <= s.Length && s.Substring(i, 5) == "false") { i += 5; return false; }
            if (c == 'n' && i + 4 <= s.Length && s.Substring(i, 4) == "null") { i += 4; return null; }
            return ParseNumber(s, ref i);
        }

        private static Dictionary<string, object> ParseDict(string s, ref int i)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            i++;
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == '}') { i++; break; }
                string key = ParseString(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ':') i++;
                object val = ParseValue(s, ref i);
                d[key] = val;
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') i++;
            }
            return d;
        }

        private static List<object> ParseArray(string s, ref int i)
        {
            List<object> list = new List<object>();
            i++;
            while (i < s.Length)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == ']') { i++; break; }
                list.Add(ParseValue(s, ref i));
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ',') i++;
            }
            return list;
        }

        private static string ParseString(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') return "";
            i++;
            StringBuilder sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') break;
                if (c == '\\' && i < s.Length)
                {
                    char esc = s[i++];
                    if (esc == '"') sb.Append('"');
                    else if (esc == '\\') sb.Append('\\');
                    else if (esc == '/') sb.Append('/');
                    else if (esc == 'n') sb.Append('\n');
                    else if (esc == 'r') sb.Append('\r');
                    else if (esc == 't') sb.Append('\t');
                    else if (esc == 'u' && i + 4 <= s.Length)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i, 4), System.Globalization.NumberStyles.HexNumber, null, out code))
                        {
                            sb.Append((char)code);
                        }
                        i += 4;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static double ParseNumber(string s, ref int i)
        {
            int start = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E'))
            {
                i++;
            }
            string numStr = s.Substring(start, i - start);
            double res;
            if (double.TryParse(numStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out res))
                return res;
            return 0.0;
        }

        public static string GetString(Dictionary<string, object> d, string key, string fallback)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return v.ToString();
            return fallback;
        }

        public static bool GetBool(Dictionary<string, object> d, string key, bool fallback)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v is bool) return (bool)v;
            return fallback;
        }

        public static double GetDouble(Dictionary<string, object> d, string key, double fallback)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null)
            {
                if (v is double) return (double)v;
                double parsed;
                if (double.TryParse(v.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed))
                    return parsed;
            }
            return fallback;
        }

        public static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            return (int)Math.Round(GetDouble(d, key, fallback));
        }

        public static List<int> GetIntList(Dictionary<string, object> d, string key)
        {
            List<int> result = new List<int>();
            object v;
            if (d != null && d.TryGetValue(key, out v))
            {
                List<object> arr = v as List<object>;
                if (arr != null)
                {
                    for (int i = 0; i < arr.Count; i++)
                    {
                        if (arr[i] is double) result.Add((int)Math.Round((double)arr[i]));
                    }
                }
            }
            return result;
        }

        public static List<Dictionary<string, object>> GetObjectList(Dictionary<string, object> d, string key)
        {
            List<Dictionary<string, object>> result = new List<Dictionary<string, object>>();
            object v;
            if (d != null && d.TryGetValue(key, out v))
            {
                List<object> arr = v as List<object>;
                if (arr != null)
                {
                    for (int i = 0; i < arr.Count; i++)
                    {
                        Dictionary<string, object> item = arr[i] as Dictionary<string, object>;
                        if (item != null) result.Add(item);
                    }
                }
            }
            return result;
        }
    }

    // =========================================================================
    // Shared RFC 6455 Framing Helper
    // =========================================================================
    static class WsFraming
    {
        public static bool ReadExact(Stream s, byte[] buffer, int offset, int count)
        {
            int total = 0;
            while (total < count)
            {
                int n = s.Read(buffer, offset + total, count - total);
                if (n <= 0) return false;
                total += n;
            }
            return true;
        }

        public static string ReadHttpHeaders(Stream s)
        {
            MemoryStream ms = new MemoryStream();
            byte[] buf = new byte[1];
            int state = 0;
            while (ms.Length < 8192)
            {
                int n = s.Read(buf, 0, 1);
                if (n <= 0) throw new IOException("Koneksi terputus saat handshake.");
                ms.WriteByte(buf[0]);
                byte b = buf[0];
                if (state == 0 && b == '\r') state = 1;
                else if (state == 1 && b == '\n') state = 2;
                else if (state == 2 && b == '\r') state = 3;
                else if (state == 3 && b == '\n') break;
                else state = 0;
            }
            return Encoding.ASCII.GetString(ms.ToArray());
        }

        public static byte[] BuildFrame(byte opcode, byte[] payload, int offset, int length, bool maskFrame, RNGCryptoServiceProvider rng)
        {
            int maskLen = maskFrame ? 4 : 0;
            int extLen = length <= 125 ? 0 : (length <= 65535 ? 2 : 8);
            byte[] frame = new byte[2 + extLen + maskLen + length];
            int pos = 0;
            frame[pos++] = (byte)(0x80 | opcode);

            byte maskBit = maskFrame ? (byte)0x80 : (byte)0x00;
            if (length <= 125)
            {
                frame[pos++] = (byte)(maskBit | length);
            }
            else if (length <= 65535)
            {
                frame[pos++] = (byte)(maskBit | 126);
                frame[pos++] = (byte)((length >> 8) & 0xFF);
                frame[pos++] = (byte)(length & 0xFF);
            }
            else
            {
                frame[pos++] = (byte)(maskBit | 127);
                ulong ulen = (ulong)length;
                for (int i = 7; i >= 0; i--)
                {
                    frame[pos++] = (byte)((ulen >> (i * 8)) & 0xFF);
                }
            }

            if (maskFrame)
            {
                byte[] mask = new byte[4];
                rng.GetBytes(mask);
                frame[pos++] = mask[0];
                frame[pos++] = mask[1];
                frame[pos++] = mask[2];
                frame[pos++] = mask[3];
                for (int i = 0; i < length; i++)
                {
                    frame[pos + i] = (byte)(payload[offset + i] ^ mask[i & 3]);
                }
            }
            else if (length > 0)
            {
                Buffer.BlockCopy(payload, offset, frame, pos, length);
            }

            return frame;
        }

        public static bool ReadFrame(Stream s, out byte opcode, out byte[] payload)
        {
            opcode = 0;
            payload = null;
            byte[] header = new byte[2];
            if (!ReadExact(s, header, 0, 2)) return false;

            opcode = (byte)(header[0] & 0x0F);
            bool masked = (header[1] & 0x80) != 0;
            ulong payloadLen = (ulong)(header[1] & 0x7F);

            if (payloadLen == 126)
            {
                byte[] ext = new byte[2];
                if (!ReadExact(s, ext, 0, 2)) return false;
                payloadLen = (ulong)((ext[0] << 8) | ext[1]);
            }
            else if (payloadLen == 127)
            {
                byte[] ext = new byte[8];
                if (!ReadExact(s, ext, 0, 8)) return false;
                payloadLen = 0;
                for (int i = 0; i < 8; i++) payloadLen = (payloadLen << 8) | ext[i];
            }

            byte[] maskKey = null;
            if (masked)
            {
                maskKey = new byte[4];
                if (!ReadExact(s, maskKey, 0, 4)) return false;
            }

            if (payloadLen > 8 * 1024 * 1024) return false;
            payload = new byte[(int)payloadLen];
            if (payloadLen > 0 && !ReadExact(s, payload, 0, (int)payloadLen)) return false;

            if (masked && maskKey != null)
            {
                for (int i = 0; i < payload.Length; i++)
                {
                    payload[i] = (byte)(payload[i] ^ maskKey[i & 3]);
                }
            }
            return true;
        }
    }

    // =========================================================================
    // RFC 6455 WebSocket Client (Win7/8/10/11, ws:// & wss:// TLS 1.2)
    // =========================================================================
    class SimpleWebSocketClient : IDisposable
    {
        private TcpClient _tcp;
        private Stream _stream;
        private readonly object _sendLock = new object();
        private readonly RNGCryptoServiceProvider _rng = new RNGCryptoServiceProvider();
        private volatile bool _connected;

        public bool IsConnected { get { return _connected; } }

        public event Action<string> OnTextMessage;
        public event Action<byte[]> OnBinaryMessage;
        public event Action<string> OnClosed;

        public void Connect(string wsUrl)
        {
            Uri uri = new Uri(wsUrl);
            bool isSecure = uri.Scheme.Equals("wss", StringComparison.OrdinalIgnoreCase);
            int port = uri.Port > 0 ? uri.Port : (isSecure ? 443 : 80);
            string pathAndQuery = string.IsNullOrEmpty(uri.PathAndQuery) ? "/ws" : uri.PathAndQuery;

            // Resolve IPv4 addresses first (avoids IPv6 blackholes on Indonesian ISPs) and allow 15s timeout
            IPAddress[] allAddrs = Dns.GetHostAddresses(uri.Host);
            List<IPAddress> ordered = new List<IPAddress>();
            for (int i = 0; i < allAddrs.Length; i++)
                if (allAddrs[i].AddressFamily == AddressFamily.InterNetwork) ordered.Add(allAddrs[i]);
            for (int i = 0; i < allAddrs.Length; i++)
                if (allAddrs[i].AddressFamily != AddressFamily.InterNetwork) ordered.Add(allAddrs[i]);

            Exception lastErr = null;
            TcpClient connectedTcp = null;
            int perAddrTimeoutMs = ordered.Count > 1 ? 6000 : 15000;

            for (int i = 0; i < ordered.Count; i++)
            {
                TcpClient candidate = new TcpClient(ordered[i].AddressFamily);
                candidate.NoDelay = true;
                try
                {
                    IAsyncResult ar = candidate.BeginConnect(ordered[i], port, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(perAddrTimeoutMs, false))
                    {
                        candidate.EndConnect(ar);
                        connectedTcp = candidate;
                        break;
                    }
                    candidate.Close();
                    lastErr = new TimeoutException("Server lambat merespons (" + ordered[i].ToString() + ").");
                }
                catch (Exception ex)
                {
                    try { candidate.Close(); } catch { }
                    lastErr = ex;
                }
            }

            if (connectedTcp == null)
            {
                throw lastErr ?? new TimeoutException("Tidak dapat menghubungi server dalam 15 detik.");
            }
            _tcp = connectedTcp;

            Stream baseStream = _tcp.GetStream();
            baseStream.ReadTimeout = 15000;
            baseStream.WriteTimeout = 15000;
            if (isSecure)
            {
                SslStream ssl = new SslStream(baseStream, false);
                // Force TLS 1.2 (3072) explicitly on .NET 4.0+ SslStream (required by modern HTTPS/WSS hosts)
                ssl.AuthenticateAsClient(uri.Host, null, (System.Security.Authentication.SslProtocols)3072, false);
                _stream = ssl;
            }
            else
            {
                _stream = baseStream;
            }

            byte[] keyBytes = new byte[16];
            _rng.GetBytes(keyBytes);
            string wsKey = Convert.ToBase64String(keyBytes);

            string hostHeader = uri.IsDefaultPort ? uri.Host : (uri.Host + ":" + port);
            string handshake = string.Format(
                "GET {0} HTTP/1.1\r\n" +
                "Host: {1}\r\n" +
                "Upgrade: websocket\r\n" +
                "Connection: Upgrade\r\n" +
                "Sec-WebSocket-Key: {2}\r\n" +
                "Sec-WebSocket-Version: 13\r\n\r\n",
                pathAndQuery, hostHeader, wsKey);

            byte[] reqBytes = Encoding.ASCII.GetBytes(handshake);
            _stream.Write(reqBytes, 0, reqBytes.Length);
            _stream.Flush();

            string resp = WsFraming.ReadHttpHeaders(_stream);
            if (!resp.StartsWith("HTTP/1.1 101") && !resp.StartsWith("HTTP/1.0 101"))
            {
                throw new Exception("Server menolak koneksi WebSocket.");
            }

            // Clear handshake timeouts once WebSocket is open for long-lived idle sessions
            try
            {
                baseStream.ReadTimeout = Timeout.Infinite;
                baseStream.WriteTimeout = 15000;
            }
            catch { }

            _connected = true;

            Thread readThread = new Thread(ReceiveLoop);
            readThread.IsBackground = true;
            readThread.Start();
        }

        public void SendText(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            SendFrame(0x01, data, 0, data.Length);
        }

        public void SendBinary(byte[] data, int offset, int count)
        {
            SendFrame(0x02, data, offset, count);
        }

        private void SendFrame(byte opcode, byte[] payload, int offset, int length)
        {
            if (!_connected || _stream == null) return;
            lock (_sendLock)
            {
                if (!_connected || _stream == null) return;
                try
                {
                    byte[] frame = WsFraming.BuildFrame(opcode, payload, offset, length, true, _rng);
                    _stream.Write(frame, 0, frame.Length);
                }
                catch (Exception ex)
                {
                    CloseInternal("Koneksi terputus: " + ex.Message);
                }
            }
        }

        private void ReceiveLoop()
        {
            string closeReason = "Koneksi ditutup.";
            try
            {
                while (_connected)
                {
                    byte opcode;
                    byte[] payload;
                    if (!WsFraming.ReadFrame(_stream, out opcode, out payload)) break;

                    if (opcode == 0x08)
                    {
                        closeReason = "Server menutup koneksi.";
                        break;
                    }
                    else if (opcode == 0x09)
                    {
                        SendFrame(0x0A, payload, 0, payload.Length);
                    }
                    else if (opcode == 0x01)
                    {
                        string text = Encoding.UTF8.GetString(payload);
                        Action<string> handler = OnTextMessage;
                        if (handler != null) handler(text);
                    }
                    else if (opcode == 0x02)
                    {
                        Action<byte[]> binHandler = OnBinaryMessage;
                        if (binHandler != null) binHandler(payload);
                    }
                }
            }
            catch (Exception ex)
            {
                closeReason = "Koneksi terputus (" + ex.Message + ")";
            }
            finally
            {
                CloseInternal(closeReason);
            }
        }

        private void CloseInternal(string reason)
        {
            bool wasConnected = _connected;
            _connected = false;
            try { if (_stream != null) _stream.Close(); } catch { }
            try { if (_tcp != null) _tcp.Close(); } catch { }
            _stream = null;
            _tcp = null;

            if (wasConnected)
            {
                Action<string> handler = OnClosed;
                if (handler != null) handler(reason);
            }
        }

        public void Close()
        {
            try { if (_connected) SendFrame(0x08, new byte[0], 0, 0); } catch { }
            CloseInternal("Sesi dihentikan.");
        }

        public void Dispose()
        {
            Close();
        }
    }

    // =========================================================================
    // Embedded Zero-Terminal LAN Relay Server (Runs inside MalasBangun.exe!)
    // Allows "Bantu" & "Minta Tolong" on Same Wi-Fi with ZERO npm start!
    // =========================================================================
    class EmbeddedLanServer : IDisposable
    {
        public const int DEFAULT_PORT = 3847;
        public const int UDP_PORT = 45678;

        private class ClientPeer
        {
            public TcpClient Tcp;
            public NetworkStream Stream;
            public readonly object SendLock = new object();
            public volatile bool Alive = true;
            public string Role = "";
            public string RoomCode = "";

            public void SendText(string text)
            {
                byte[] data = Encoding.UTF8.GetBytes(text);
                SendRaw(0x01, data, 0, data.Length);
            }

            public void SendBinary(byte[] data)
            {
                SendRaw(0x02, data, 0, data.Length);
            }

            private void SendRaw(byte opcode, byte[] payload, int offset, int length)
            {
                if (!Alive) return;
                lock (SendLock)
                {
                    if (!Alive) return;
                    try
                    {
                        byte[] frame = WsFraming.BuildFrame(opcode, payload, offset, length, false, null);
                        Stream.Write(frame, 0, frame.Length);
                    }
                    catch
                    {
                        Alive = false;
                    }
                }
            }

            public void Close()
            {
                Alive = false;
                try { Stream.Close(); } catch { }
                try { Tcp.Close(); } catch { }
            }
        }

        private class RoomState
        {
            public string Code;
            public ClientPeer Host;
            public ClientPeer Controller;
            public string DeviceName;
            public string OsVersion;
            public int ScreenWidth;
            public int ScreenHeight;
            public long ConnectedAt;
            public string HelperName;
        }

        private TcpListener _listener;
        private UdpClient _udp;
        private volatile bool _running;
        private readonly object _stateLock = new object();
        private readonly Dictionary<string, RoomState> _rooms = new Dictionary<string, RoomState>();
        private readonly List<ClientPeer> _lobbies = new List<ClientPeer>();
        private readonly Random _rand = new Random();

        public bool IsRunning { get { return _running; } }
        public int Port { get { return DEFAULT_PORT; } }

        public bool TryStart()
        {
            if (_running) return true;
            try
            {
                _listener = new TcpListener(IPAddress.Any, DEFAULT_PORT);
                _listener.Start();
                _running = true;

                Thread acceptThread = new Thread(AcceptLoop);
                acceptThread.IsBackground = true;
                acceptThread.Start();

                StartUdpDiscovery();
                return true;
            }
            catch
            {
                // Port 3847 might already be occupied by another MalasBangun instance or node server
                _running = false;
                try { if (_listener != null) _listener.Stop(); } catch { }
                _listener = null;
                return false;
            }
        }

        private void StartUdpDiscovery()
        {
            try
            {
                _udp = new UdpClient(UDP_PORT);
                _udp.EnableBroadcast = true;
                Thread udpThread = new Thread(UdpLoop);
                udpThread.IsBackground = true;
                udpThread.Start();
            }
            catch
            {
                // Non-fatal if another UDP listener exists
            }
        }

        private void UdpLoop()
        {
            byte[] reply = Encoding.UTF8.GetBytes("MALASBANGUN_HERE:" + DEFAULT_PORT);
            while (_running && _udp != null)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _udp.Receive(ref remote);
                    string text = Encoding.UTF8.GetString(data).Trim();
                    if (text == "MALASBANGUN_DISCOVER")
                    {
                        _udp.Send(reply, reply.Length, remote);
                    }
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void AcceptLoop()
        {
            while (_running && _listener != null)
            {
                try
                {
                    TcpClient tcp = _listener.AcceptTcpClient();
                    tcp.NoDelay = true;
                    Thread t = new Thread(HandleClient);
                    t.IsBackground = true;
                    t.Start(tcp);
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleClient(object state)
        {
            TcpClient tcp = (TcpClient)state;
            NetworkStream stream = tcp.GetStream();
            ClientPeer peer = new ClientPeer { Tcp = tcp, Stream = stream };

            try
            {
                string req = WsFraming.ReadHttpHeaders(stream);
                string wsKey = ExtractHeader(req, "Sec-WebSocket-Key");
                if (string.IsNullOrEmpty(wsKey))
                {
                    // Simple HTTP response for quick health check
                    string body = "MalasBangun Embedded LAN Server aktif.";
                    string httpResp = "HTTP/1.1 200 OK\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: " +
                                      Encoding.UTF8.GetByteCount(body) + "\r\nConnection: close\r\n\r\n" + body;
                    byte[] b = Encoding.UTF8.GetBytes(httpResp);
                    stream.Write(b, 0, b.Length);
                    peer.Close();
                    return;
                }

                // Compute RFC 6455 Sec-WebSocket-Accept
                string acceptSrc = wsKey.Trim() + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
                byte[] sha1Bytes;
                using (SHA1 sha1 = SHA1.Create())
                {
                    sha1Bytes = sha1.ComputeHash(Encoding.ASCII.GetBytes(acceptSrc));
                }
                string acceptKey = Convert.ToBase64String(sha1Bytes);

                string upgrade = "HTTP/1.1 101 Switching Protocols\r\n" +
                                 "Upgrade: websocket\r\n" +
                                 "Connection: Upgrade\r\n" +
                                 "Sec-WebSocket-Accept: " + acceptKey + "\r\n\r\n";
                byte[] upgradeBytes = Encoding.ASCII.GetBytes(upgrade);
                stream.Write(upgradeBytes, 0, upgradeBytes.Length);
                stream.Flush();

                while (_running && peer.Alive)
                {
                    byte opcode;
                    byte[] payload;
                    if (!WsFraming.ReadFrame(stream, out opcode, out payload)) break;

                    if (opcode == 0x08) break;
                    else if (opcode == 0x09)
                    {
                        byte[] pong = WsFraming.BuildFrame(0x0A, payload, 0, payload.Length, false, null);
                        lock (peer.SendLock) { stream.Write(pong, 0, pong.Length); }
                    }
                    else if (opcode == 0x02)
                    {
                        ForwardBinaryFrame(peer, payload);
                    }
                    else if (opcode == 0x01)
                    {
                        string text = Encoding.UTF8.GetString(payload);
                        ProcessTextMessage(peer, text);
                    }
                }
            }
            catch { }
            finally
            {
                OnPeerDisconnected(peer);
                peer.Close();
            }
        }

        private static string ExtractHeader(string rawHeaders, string headerName)
        {
            string[] lines = rawHeaders.Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0)
                {
                    string name = lines[i].Substring(0, colon).Trim();
                    if (name.Equals(headerName, StringComparison.OrdinalIgnoreCase))
                        return lines[i].Substring(colon + 1).Trim();
                }
            }
            return null;
        }

        private void ForwardBinaryFrame(ClientPeer sender, byte[] data)
        {
            ClientPeer target = null;
            lock (_stateLock)
            {
                if (sender.Role == "host" && !string.IsNullOrEmpty(sender.RoomCode))
                {
                    RoomState room;
                    if (_rooms.TryGetValue(sender.RoomCode, out room) && room.Controller != null && room.Controller.Alive)
                    {
                        target = room.Controller;
                    }
                }
            }
            if (target != null)
            {
                target.SendBinary(data);
            }
        }

        private void ProcessTextMessage(ClientPeer peer, string rawJson)
        {
            Dictionary<string, object> msg = MiniJson.ParseObject(rawJson);
            string type = MiniJson.GetString(msg, "type", "");

            if (type == "subscribe_lobby")
            {
                string lobbyPayload;
                lock (_stateLock)
                {
                    peer.Role = "lobby";
                    if (!_lobbies.Contains(peer)) _lobbies.Add(peer);
                    lobbyPayload = "{\"type\":\"lobby_ready\",\"publicRelay\":false,\"hosts\":" + BuildHostsJsonLocked() + "}";
                }
                peer.SendText(lobbyPayload);
            }
            else if (type == "register_host")
            {
                string assignedCode;
                lock (_stateLock)
                {
                    RemoveOldHostLocked(peer);
                    assignedCode = GenerateCodeLocked();
                    RoomState room = new RoomState
                    {
                        Code = assignedCode,
                        Host = peer,
                        Controller = null,
                        DeviceName = MiniJson.GetString(msg, "deviceName", "Laptop"),
                        OsVersion = MiniJson.GetString(msg, "osVersion", "Windows"),
                        ScreenWidth = MiniJson.GetInt(msg, "screenWidth", 1366),
                        ScreenHeight = MiniJson.GetInt(msg, "screenHeight", 768),
                        ConnectedAt = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalMilliseconds,
                        HelperName = null
                    };
                    peer.Role = "host";
                    peer.RoomCode = assignedCode;
                    _rooms[assignedCode] = room;
                }
                peer.SendText("{\"type\":\"registered\",\"code\":\"" + assignedCode + "\",\"publicRelay\":false}");
                BroadcastLanHosts();
            }
            else if (type == "join_room")
            {
                string rawCode = MiniJson.GetString(msg, "code", "");
                StringBuilder digits = new StringBuilder();
                for (int i = 0; i < rawCode.Length; i++) if (char.IsDigit(rawCode[i])) digits.Append(rawCode[i]);
                string cleanCode = digits.ToString();
                string helperName = MiniJson.GetString(msg, "helperName", "Pembantu");
                if (string.IsNullOrEmpty(helperName)) helperName = "Pembantu";

                if (cleanCode.Length != 6)
                {
                    peer.SendText("{\"type\":\"error\",\"code\":\"INVALID_CODE\",\"message\":\"Kode bantuan harus 6 angka.\"}");
                    return;
                }

                ClientPeer hostToNotify = null;
                string sessionStartedJson = null;
                string errorJson = null;

                lock (_stateLock)
                {
                    RoomState room;
                    if (!_rooms.TryGetValue(cleanCode, out room) || room.Host == null || !room.Host.Alive)
                    {
                        errorJson = "{\"type\":\"error\",\"code\":\"ROOM_NOT_FOUND\",\"message\":\"Kode " +
                                    cleanCode.Substring(0, 3) + " " + cleanCode.Substring(3) +
                                    " tidak ditemukan. Pastikan laptop tujuan sudah menekan Minta Tolong.\"}";
                    }
                    else if (room.Controller != null && room.Controller.Alive && room.Controller != peer)
                    {
                        errorJson = "{\"type\":\"error\",\"code\":\"ROOM_BUSY\",\"message\":\"Laptop ini sedang dibantu oleh " +
                                    MiniJson.Escape(room.HelperName ?? "orang lain") + ".\"}";
                    }
                    else
                    {
                        _lobbies.Remove(peer);
                        peer.Role = "controller";
                        peer.RoomCode = cleanCode;
                        room.Controller = peer;
                        room.HelperName = helperName;
                        hostToNotify = room.Host;
                        sessionStartedJson = string.Format(
                            "{{\"type\":\"session_started\",\"code\":\"{0}\",\"deviceName\":\"{1}\",\"osVersion\":\"{2}\",\"screenWidth\":{3},\"screenHeight\":{4}}}",
                            room.Code, MiniJson.Escape(room.DeviceName), MiniJson.Escape(room.OsVersion), room.ScreenWidth, room.ScreenHeight);
                    }
                }

                if (errorJson != null)
                {
                    peer.SendText(errorJson);
                    return;
                }

                peer.SendText(sessionStartedJson);
                if (hostToNotify != null)
                {
                    hostToNotify.SendText("{\"type\":\"helper_joined\",\"helperName\":\"" + MiniJson.Escape(helperName) + "\"}");
                }
                BroadcastLanHosts();
            }
            else if (type == "mouse" || type == "key" || type == "combo" || type == "pointer" || type == "quality" || type == "fs_list" || type == "fs_pull")
            {
                ClientPeer hostTarget = null;
                lock (_stateLock)
                {
                    RoomState room;
                    if (peer.Role == "controller" && _rooms.TryGetValue(peer.RoomCode, out room))
                    {
                        hostTarget = room.Host;
                    }
                }
                if (hostTarget != null) hostTarget.SendText(rawJson);
            }
            else if (type == "fs_list_result")
            {
                ClientPeer ctrlTarget = null;
                lock (_stateLock)
                {
                    RoomState room;
                    if (peer.Role == "host" && _rooms.TryGetValue(peer.RoomCode, out room))
                    {
                        ctrlTarget = room.Controller;
                    }
                }
                if (ctrlTarget != null) ctrlTarget.SendText(rawJson);
            }
            else if (type == "file_start" || type == "file_chunk" || type == "file_end" || type == "file_ack")
            {
                ClientPeer target = null;
                lock (_stateLock)
                {
                    RoomState room;
                    if (!string.IsNullOrEmpty(peer.RoomCode) && _rooms.TryGetValue(peer.RoomCode, out room))
                    {
                        if (peer.Role == "controller") target = room.Host;
                        else if (peer.Role == "host") target = room.Controller;
                    }
                }
                if (target != null) target.SendText(rawJson);
            }
            else if (type == "ping")
            {
                ClientPeer hostTarget = null;
                lock (_stateLock)
                {
                    RoomState room;
                    if (peer.Role == "controller" && _rooms.TryGetValue(peer.RoomCode, out room))
                    {
                        hostTarget = room.Host;
                    }
                }
                if (hostTarget != null) hostTarget.SendText(rawJson);
                else peer.SendText(rawJson.Replace("\"ping\"", "\"pong\""));
            }
            else if (type == "pong")
            {
                ClientPeer ctrlTarget = null;
                lock (_stateLock)
                {
                    RoomState room;
                    if (peer.Role == "host" && _rooms.TryGetValue(peer.RoomCode, out room))
                    {
                        ctrlTarget = room.Controller;
                    }
                }
                if (ctrlTarget != null) ctrlTarget.SendText(rawJson);
            }
            else if (type == "end_session")
            {
                ClientPeer other = null;
                string otherMsg = null;
                string selfMsg = null;
                lock (_stateLock)
                {
                    RoomState room;
                    if (!string.IsNullOrEmpty(peer.RoomCode) && _rooms.TryGetValue(peer.RoomCode, out room))
                    {
                        if (peer.Role == "controller" && room.Controller == peer)
                        {
                            room.Controller = null;
                            room.HelperName = null;
                            peer.RoomCode = "";
                            peer.Role = "lobby";
                            if (!_lobbies.Contains(peer)) _lobbies.Add(peer);
                            other = room.Host;
                            otherMsg = "{\"type\":\"helper_left\"}";
                            selfMsg = "{\"type\":\"session_ended\",\"reason\":\"Anda mengakhiri sesi bantuan.\"}";
                        }
                        else if (peer.Role == "host" && room.Host == peer)
                        {
                            if (room.Controller != null)
                            {
                                other = room.Controller;
                                other.RoomCode = "";
                                other.Role = "lobby";
                                if (!_lobbies.Contains(other)) _lobbies.Add(other);
                                otherMsg = "{\"type\":\"session_ended\",\"reason\":\"" + MiniJson.Escape(room.DeviceName) + " menghentikan berbagi layar.\"}";
                            }
                            _rooms.Remove(peer.RoomCode);
                            peer.RoomCode = "";
                        }
                    }
                }
                if (other != null && otherMsg != null) other.SendText(otherMsg);
                if (selfMsg != null) peer.SendText(selfMsg);
                BroadcastLanHosts();
            }
        }

        private void OnPeerDisconnected(ClientPeer peer)
        {
            ClientPeer other = null;
            string otherMsg = null;
            bool changed = false;

            lock (_stateLock)
            {
                _lobbies.Remove(peer);
                RoomState room;
                if (!string.IsNullOrEmpty(peer.RoomCode) && _rooms.TryGetValue(peer.RoomCode, out room))
                {
                    if (peer.Role == "host" && room.Host == peer)
                    {
                        if (room.Controller != null)
                        {
                            other = room.Controller;
                            other.RoomCode = "";
                            other.Role = "lobby";
                            if (!_lobbies.Contains(other)) _lobbies.Add(other);
                            otherMsg = "{\"type\":\"session_ended\",\"reason\":\"Koneksi ke " + MiniJson.Escape(room.DeviceName) + " terputus.\"}";
                        }
                        _rooms.Remove(peer.RoomCode);
                        changed = true;
                    }
                    else if (peer.Role == "controller" && room.Controller == peer)
                    {
                        room.Controller = null;
                        room.HelperName = null;
                        other = room.Host;
                        otherMsg = "{\"type\":\"helper_left\"}";
                        changed = true;
                    }
                }
            }

            if (other != null && otherMsg != null) other.SendText(otherMsg);
            if (changed) BroadcastLanHosts();
        }

        private void RemoveOldHostLocked(ClientPeer peer)
        {
            if (string.IsNullOrEmpty(peer.RoomCode)) return;
            RoomState old;
            if (_rooms.TryGetValue(peer.RoomCode, out old) && old.Host == peer)
            {
                _rooms.Remove(peer.RoomCode);
            }
        }

        private string GenerateCodeLocked()
        {
            for (int i = 0; i < 1000; i++)
            {
                string code = _rand.Next(100000, 1000000).ToString();
                if (!_rooms.ContainsKey(code)) return code;
            }
            return (DateTime.UtcNow.Ticks % 900000 + 100000).ToString();
        }

        private string BuildHostsJsonLocked()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[");
            bool first = true;
            foreach (RoomState r in _rooms.Values)
            {
                if (!first) sb.Append(",");
                first = false;
                bool busy = r.Controller != null && r.Controller.Alive;
                sb.AppendFormat(
                    "{{\"code\":\"{0}\",\"deviceName\":\"{1}\",\"osVersion\":\"{2}\",\"screenWidth\":{3},\"screenHeight\":{4},\"connectedAt\":{5},\"busy\":{6},\"helperName\":{7}}}",
                    r.Code,
                    MiniJson.Escape(r.DeviceName),
                    MiniJson.Escape(r.OsVersion),
                    r.ScreenWidth,
                    r.ScreenHeight,
                    r.ConnectedAt,
                    busy ? "true" : "false",
                    r.HelperName != null ? ("\"" + MiniJson.Escape(r.HelperName) + "\"") : "null");
            }
            sb.Append("]");
            return sb.ToString();
        }

        private void BroadcastLanHosts()
        {
            List<ClientPeer> targets;
            string payload;
            lock (_stateLock)
            {
                payload = "{\"type\":\"lan_hosts\",\"hosts\":" + BuildHostsJsonLocked() + "}";
                targets = new List<ClientPeer>(_lobbies);
            }
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i].Alive) targets[i].SendText(payload);
            }
        }

        public void Stop()
        {
            _running = false;
            try { if (_udp != null) _udp.Close(); } catch { }
            try { if (_listener != null) _listener.Stop(); } catch { }
            _udp = null;
            _listener = null;

            List<ClientPeer> toClose = new List<ClientPeer>();
            lock (_stateLock)
            {
                foreach (RoomState r in _rooms.Values)
                {
                    if (r.Host != null) toClose.Add(r.Host);
                    if (r.Controller != null) toClose.Add(r.Controller);
                }
                toClose.AddRange(_lobbies);
                _rooms.Clear();
                _lobbies.Clear();
            }
            for (int i = 0; i < toClose.Count; i++) toClose[i].Close();
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
