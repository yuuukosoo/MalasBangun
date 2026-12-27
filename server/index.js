'use strict';

const http = require('http');
const fs = require('fs');
const path = require('path');
const os = require('os');
const dgram = require('dgram');
const { WebSocketServer, WebSocket } = require('ws');

const PORT = parseInt(process.env.PORT || '3847', 10);
const UDP_DISCOVERY_PORT = parseInt(process.env.UDP_DISCOVERY_PORT || '45678', 10);
const PUBLIC_RELAY = process.env.PUBLIC_RELAY === 'true';

const ROOT_DIR = path.resolve(__dirname, '..');
const WEB_DIST_DIR = path.join(ROOT_DIR, 'web', 'dist');
const CLIENT_EXE_PATH = path.join(ROOT_DIR, 'dist', 'MalasBangun.exe');

const MIME_TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'application/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.ico': 'image/x-icon',
  '.woff2': 'font/woff2',
  '.exe': 'application/octet-stream',
};

function getLanIPv4Addresses() {
  const nets = os.networkInterfaces();
  const addresses = [];
  for (const name of Object.keys(nets)) {
    for (const net of nets[name] || []) {
      if (net.family === 'IPv4' && !net.internal) {
        addresses.push({ interface: name, address: net.address });
      }
    }
  }
  return addresses;
}

function generateRoomCode(existingRooms) {
  for (let i = 0; i < 1000; i++) {
    const code = String(Math.floor(100000 + Math.random() * 900000));
    if (!existingRooms.has(code)) {
      return code;
    }
  }
  return String(Date.now()).slice(-6);
}

function safeSendJson(ws, payload) {
  if (ws && ws.readyState === WebSocket.OPEN) {
    ws.send(JSON.stringify(payload));
  }
}

// Active rooms: code -> { code, hostWs, controllerWs, deviceName, osVersion, screenWidth, screenHeight, connectedAt, helperName }
const rooms = new Map();
// Lobby browsers subscribed to LAN nearby host list
const lobbySockets = new Set();

function getPublicHostList() {
  if (PUBLIC_RELAY) return [];
  const list = [];
  for (const room of rooms.values()) {
    list.push({
      code: room.code,
      deviceName: room.deviceName,
      osVersion: room.osVersion,
      screenWidth: room.screenWidth,
      screenHeight: room.screenHeight,
      connectedAt: room.connectedAt,
      busy: Boolean(room.controllerWs),
      helperName: room.helperName || null,
    });
  }
  return list;
}

function broadcastLanHosts() {
  if (PUBLIC_RELAY) return;
  const payload = { type: 'lan_hosts', hosts: getPublicHostList() };
  for (const ws of lobbySockets) {
    safeSendJson(ws, payload);
  }
}

// HTTP server: API + client .exe download + static React build
const server = http.createServer((req, res) => {
  const reqUrl = new URL(req.url, `http://${req.headers.host || 'localhost'}`);
  const pathname = decodeURIComponent(reqUrl.pathname);

  // CORS headers for local Vite dev server
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Methods', 'GET, OPTIONS');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type');

  if (req.method === 'OPTIONS') {
    res.writeHead(204);
    res.end();
    return;
  }

  if (pathname === '/api/health') {
    res.writeHead(200, { 'Content-Type': 'application/json; charset=utf-8' });
    res.end(JSON.stringify({ status: 'ok', activeRooms: rooms.size }));
    return;
  }

  if (pathname === '/api/info') {
    let clientAvailable = false;
    let clientSizeBytes = 0;
    try {
      const stat = fs.statSync(CLIENT_EXE_PATH);
      clientAvailable = stat.isFile();
      clientSizeBytes = stat.size;
    } catch (_) {
      clientAvailable = false;
    }
    res.writeHead(200, { 'Content-Type': 'application/json; charset=utf-8' });
    res.end(
      JSON.stringify({
        appName: 'MalasBangun',
        port: PORT,
        udpDiscoveryPort: UDP_DISCOVERY_PORT,
        publicRelay: PUBLIC_RELAY,
        lanAddresses: PUBLIC_RELAY ? [] : getLanIPv4Addresses(),
        clientAvailable,
        clientSizeBytes,
        activeRooms: rooms.size,
      })
    );
    return;
  }

  if (pathname === '/download/MalasBangun.exe' || pathname === '/download/MalasBangun-Client.exe') {
    const downloadName = pathname.endsWith('MalasBangun.exe') ? 'MalasBangun.exe' : 'MalasBangun-Client.exe';
    if (!fs.existsSync(CLIENT_EXE_PATH)) {
      res.writeHead(404, { 'Content-Type': 'application/json; charset=utf-8' });
      res.end(
        JSON.stringify({
          error: 'File MalasBangun.exe belum dibuild. Jalankan npm run build:client terlebih dahulu.',
        })
      );
      return;
    }
    const stat = fs.statSync(CLIENT_EXE_PATH);
    res.writeHead(200, {
      'Content-Type': 'application/octet-stream',
      'Content-Disposition': `attachment; filename="${downloadName}"`,
      'Content-Length': stat.size,
      'Cache-Control': 'no-cache',
    });
    fs.createReadStream(CLIENT_EXE_PATH).pipe(res);
    return;
  }

  // Static files from web/dist
  if (fs.existsSync(WEB_DIST_DIR)) {
    let filePath = path.join(WEB_DIST_DIR, pathname === '/' ? 'index.html' : pathname);
    if (!filePath.startsWith(WEB_DIST_DIR)) {
      res.writeHead(403);
      res.end('Forbidden');
      return;
    }
    if (!fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
      filePath = path.join(WEB_DIST_DIR, 'index.html');
    }
    const ext = path.extname(filePath).toLowerCase();
    res.writeHead(200, { 'Content-Type': MIME_TYPES[ext] || 'application/octet-stream' });
    fs.createReadStream(filePath).pipe(res);
    return;
  }

  res.writeHead(200, { 'Content-Type': 'text/plain; charset=utf-8' });
  res.end('MalasBangun Relay Server berjalan. Jalankan web frontend atau build dengan npm run build:web.');
});

// WebSocket Server
const wss = new WebSocketServer({ server, path: '/ws', maxPayload: 8 * 1024 * 1024 });

wss.on('connection', (ws, req) => {
  ws.isAlive = true;
  ws.role = null;
  ws.roomCode = null;
  ws.remoteIp = req.socket.remoteAddress || 'unknown';

  ws.on('pong', () => {
    ws.isAlive = true;
  });

  ws.on('message', (data, isBinary) => {
    // Fast path: raw JPEG binary frames from host -> paired controller
    if (isBinary) {
      if (ws.role !== 'host' || !ws.roomCode) return;
      const room = rooms.get(ws.roomCode);
      if (!room || !room.controllerWs || room.controllerWs.readyState !== WebSocket.OPEN) return;
      // Drop frame if controller socket send buffer is backed up (> 512 KB) to keep latency low
      if (room.controllerWs.bufferedAmount > 512 * 1024) return;
      room.controllerWs.send(data, { binary: true });
      return;
    }

    let msg;
    try {
      msg = JSON.parse(data.toString('utf8'));
    } catch (_) {
      return;
    }

    if (!msg || typeof msg.type !== 'string') return;

    switch (msg.type) {
      case 'subscribe_lobby': {
        ws.role = 'lobby';
        lobbySockets.add(ws);
        safeSendJson(ws, {
          type: 'lobby_ready',
          publicRelay: PUBLIC_RELAY,
          hosts: getPublicHostList(),
        });
        break;
      }

      case 'register_host': {
        // Clean up previous room if this socket re-registered
        if (ws.roomCode && rooms.has(ws.roomCode)) {
          const oldRoom = rooms.get(ws.roomCode);
          if (oldRoom.hostWs === ws) {
            if (oldRoom.controllerWs) {
              safeSendJson(oldRoom.controllerWs, {
                type: 'session_ended',
                reason: 'Perangkat yang dibantu memulai ulang sesi.',
              });
            }
            rooms.delete(ws.roomCode);
          }
        }

        const code = generateRoomCode(rooms);
        const room = {
          code,
          hostWs: ws,
          controllerWs: null,
          deviceName: String(msg.deviceName || 'Laptop Tanpa Nama').slice(0, 64),
          osVersion: String(msg.osVersion || 'Windows').slice(0, 64),
          screenWidth: Number(msg.screenWidth) || 1366,
          screenHeight: Number(msg.screenHeight) || 768,
          connectedAt: Date.now(),
          helperName: null,
        };

        ws.role = 'host';
        ws.roomCode = code;
        rooms.set(code, room);

        safeSendJson(ws, {
          type: 'registered',
          code,
          publicRelay: PUBLIC_RELAY,
        });
        broadcastLanHosts();
        console.log(`[HOST] ${room.deviceName} terdaftar di kode ${code} (${room.screenWidth}x${room.screenHeight})`);
        break;
      }

      case 'join_room': {
        const cleanCode = String(msg.code || '').replace(/\D/g, '');
        const helperName = String(msg.helperName || 'Pembantu').trim().slice(0, 40) || 'Pembantu';

        if (cleanCode.length !== 6) {
          safeSendJson(ws, {
            type: 'error',
            code: 'INVALID_CODE',
            message: 'Kode bantuan harus terdiri dari 6 angka.',
          });
          return;
        }

        const room = rooms.get(cleanCode);
        if (!room || !room.hostWs || room.hostWs.readyState !== WebSocket.OPEN) {
          safeSendJson(ws, {
            type: 'error',
            code: 'ROOM_NOT_FOUND',
            message: `Kode ${cleanCode.slice(0, 3)} ${cleanCode.slice(3)} tidak ditemukan. Pastikan aplikasi MalasBangun di laptop tujuan sudah menekan tombol Minta Bantuan.`,
          });
          return;
        }

        if (room.controllerWs && room.controllerWs.readyState === WebSocket.OPEN && room.controllerWs !== ws) {
          safeSendJson(ws, {
            type: 'error',
            code: 'ROOM_BUSY',
            message: `Perangkat ini sedang dibantu oleh ${room.helperName || 'orang lain'}.`,
          });
          return;
        }

        // Leave previous room if any
        if (ws.roomCode && ws.roomCode !== cleanCode && rooms.has(ws.roomCode)) {
          const prev = rooms.get(ws.roomCode);
          if (prev.controllerWs === ws) {
            prev.controllerWs = null;
            prev.helperName = null;
            safeSendJson(prev.hostWs, { type: 'helper_left' });
          }
        }

        lobbySockets.delete(ws);
        ws.role = 'controller';
        ws.roomCode = cleanCode;
        room.controllerWs = ws;
        room.helperName = helperName;

        safeSendJson(ws, {
          type: 'session_started',
          code: room.code,
          deviceName: room.deviceName,
          osVersion: room.osVersion,
          screenWidth: room.screenWidth,
          screenHeight: room.screenHeight,
        });

        safeSendJson(room.hostWs, {
          type: 'helper_joined',
          helperName,
        });

        broadcastLanHosts();
        console.log(`[SESSION] ${helperName} terhubung ke ${room.deviceName} (kode ${cleanCode})`);
        break;
      }

      case 'mouse':
      case 'key':
      case 'combo':
      case 'pointer':
      case 'quality':
      case 'fs_list':
      case 'fs_pull': {
        if (ws.role !== 'controller' || !ws.roomCode) return;
        const room = rooms.get(ws.roomCode);
        if (!room || !room.hostWs) return;
        safeSendJson(room.hostWs, msg);
        break;
      }

      case 'fs_list_result': {
        if (ws.role !== 'host' || !ws.roomCode) return;
        const room = rooms.get(ws.roomCode);
        if (!room || !room.controllerWs) return;
        safeSendJson(room.controllerWs, msg);
        break;
      }

      case 'file_start':
      case 'file_chunk':
      case 'file_end':
      case 'file_ack': {
        if (!ws.roomCode) return;
        const room = rooms.get(ws.roomCode);
        if (!room) return;
        const target = ws.role === 'controller' ? room.hostWs : room.controllerWs;
        if (target) safeSendJson(target, msg);
        break;
      }

      case 'screen_info': {
        if (ws.role !== 'host' || !ws.roomCode) return;
        const room = rooms.get(ws.roomCode);
        if (!room) return;
        if (Number(msg.screenWidth) > 0) room.screenWidth = Number(msg.screenWidth);
        if (Number(msg.screenHeight) > 0) room.screenHeight = Number(msg.screenHeight);
        if (room.controllerWs) {
          safeSendJson(room.controllerWs, {
            type: 'screen_info',
            screenWidth: room.screenWidth,
            screenHeight: room.screenHeight,
          });
        }
        break;
      }

      case 'ping': {
        // If controller pings during active session, route through host for true end-to-end RTT
        if (ws.role === 'controller' && ws.roomCode) {
          const room = rooms.get(ws.roomCode);
          if (room && room.hostWs && room.hostWs.readyState === WebSocket.OPEN) {
            safeSendJson(room.hostWs, { type: 'ping', t: msg.t });
            return;
          }
        }
        safeSendJson(ws, { type: 'pong', t: msg.t });
        break;
      }

      case 'pong': {
        if (ws.role === 'host' && ws.roomCode) {
          const room = rooms.get(ws.roomCode);
          if (room && room.controllerWs) {
            safeSendJson(room.controllerWs, { type: 'pong', t: msg.t });
          }
        }
        break;
      }

      case 'end_session': {
        if (!ws.roomCode || !rooms.has(ws.roomCode)) return;
        const room = rooms.get(ws.roomCode);
        if (ws.role === 'controller' && room.controllerWs === ws) {
          room.controllerWs = null;
          room.helperName = null;
          ws.roomCode = null;
          ws.role = 'lobby';
          lobbySockets.add(ws);
          safeSendJson(room.hostWs, { type: 'helper_left' });
          safeSendJson(ws, { type: 'session_ended', reason: 'Anda mengakhiri sesi bantuan.' });
          broadcastLanHosts();
        } else if (ws.role === 'host' && room.hostWs === ws) {
          if (room.controllerWs) {
            safeSendJson(room.controllerWs, {
              type: 'session_ended',
              reason: `${room.deviceName} menghentikan berbagi layar.`,
            });
            room.controllerWs.roomCode = null;
            room.controllerWs.role = 'lobby';
            lobbySockets.add(room.controllerWs);
          }
          rooms.delete(ws.roomCode);
          ws.roomCode = null;
          broadcastLanHosts();
        }
        break;
      }

      default:
        break;
    }
  });

  ws.on('close', () => {
    lobbySockets.delete(ws);
    if (!ws.roomCode || !rooms.has(ws.roomCode)) return;
    const room = rooms.get(ws.roomCode);

    if (ws.role === 'host' && room.hostWs === ws) {
      if (room.controllerWs) {
        safeSendJson(room.controllerWs, {
          type: 'session_ended',
          reason: `Koneksi ke ${room.deviceName} terputus.`,
        });
        room.controllerWs.roomCode = null;
        room.controllerWs.role = 'lobby';
        lobbySockets.add(room.controllerWs);
      }
      rooms.delete(ws.roomCode);
      broadcastLanHosts();
      console.log(`[HOST] ${room.deviceName} (kode ${ws.roomCode}) keluar.`);
    } else if (ws.role === 'controller' && room.controllerWs === ws) {
      room.controllerWs = null;
      room.helperName = null;
      safeSendJson(room.hostWs, { type: 'helper_left' });
      broadcastLanHosts();
      console.log(`[SESSION] Pembantu keluar dari kode ${ws.roomCode}.`);
    }
  });
});

// Heartbeat interval to drop dead sockets
const heartbeatTimer = setInterval(() => {
  for (const ws of wss.clients) {
    if (ws.isAlive === false) {
      ws.terminate();
      continue;
    }
    ws.isAlive = false;
    ws.ping();
  }
}, 20000);

wss.on('close', () => clearInterval(heartbeatTimer));

// UDP LAN Auto-Discovery Beacon (same Wi-Fi zero-config)
let udpServer = null;
if (!PUBLIC_RELAY) {
  udpServer = dgram.createSocket('udp4');
  udpServer.on('error', (err) => {
    console.warn(`[UDP] Auto-discovery tidak aktif (${err.message}). Koneksi IP/Internet tetap berjalan normal.`);
  });
  udpServer.on('message', (msg, rinfo) => {
    const text = msg.toString('utf8').trim();
    if (text === 'MALASBANGUN_DISCOVER') {
      const reply = Buffer.from(`MALASBANGUN_HERE:${PORT}`);
      udpServer.send(reply, rinfo.port, rinfo.address);
    }
  });
  udpServer.bind(UDP_DISCOVERY_PORT, () => {
    try {
      udpServer.setBroadcast(true);
    } catch (_) {}
    console.log(`[UDP] Auto-discovery Wi-Fi lokal aktif di port ${UDP_DISCOVERY_PORT}`);
  });
}

server.listen(PORT, '0.0.0.0', () => {
  console.log('');
  console.log('=====================================================');
  console.log(`  MalasBangun Server aktif di port ${PORT}`);
  console.log(`  Mode: ${PUBLIC_RELAY ? 'PUBLIC INTERNET RELAY' : 'HYBRID (LAN Wi-Fi + Internet)'}`);
  console.log(`  Buka di laptop ini: http://localhost:${PORT}`);
  const lans = getLanIPv4Addresses();
  if (!PUBLIC_RELAY && lans.length > 0) {
    for (const item of lans) {
      console.log(`  Alamat Wi-Fi lokal: http://${item.address}:${PORT} (${item.interface})`);
    }
  }
  console.log('=====================================================');
  console.log('');
});
