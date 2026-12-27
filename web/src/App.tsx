import { useCallback, useEffect, useRef, useState } from 'react';
import { Header } from './components/Header';
import { LobbyView } from './components/LobbyView';
import { SessionView } from './components/SessionView';
import { SettingsModal } from './components/SettingsModal';
import type { ActiveSession, ConnectionState, LanHost, ServerInfo } from './types';

const STORAGE_THEME_KEY = 'malasbangun_theme';
const STORAGE_SERVER_KEY = 'malasbangun_server_url';
const STORAGE_HELPER_NAME_KEY = 'malasbangun_helper_name';

function buildWsEndpoint(customUrl: string): string {
  const trimmed = customUrl.trim();
  if (!trimmed) {
    const proto = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    return `${proto}//${window.location.host}/ws`;
  }
  let u = trimmed;
  if (/^https:\/\//i.test(u)) u = `wss://${u.slice(8)}`;
  else if (/^http:\/\//i.test(u)) u = `ws://${u.slice(7)}`;
  if (u.endsWith('/')) u = u.slice(0, -1);
  if (!u.endsWith('/ws')) u = `${u}/ws`;
  return u;
}

function buildApiBase(customUrl: string): string {
  const trimmed = customUrl.trim();
  if (!trimmed) return '';
  let u = trimmed;
  if (/^wss:\/\//i.test(u)) u = `https://${u.slice(6)}`;
  else if (/^ws:\/\//i.test(u)) u = `http://${u.slice(5)}`;
  if (u.endsWith('/ws')) u = u.slice(0, -3);
  if (u.endsWith('/')) u = u.slice(0, -1);
  return u;
}

export default function App() {
  const [theme, setTheme] = useState<'light' | 'dark'>(() => {
    const saved = localStorage.getItem(STORAGE_THEME_KEY);
    return saved === 'dark' ? 'dark' : 'light';
  });

  const [customServerUrl, setCustomServerUrl] = useState<string>(
    () => localStorage.getItem(STORAGE_SERVER_KEY) || ''
  );
  const [helperName, setHelperName] = useState<string>(
    () => localStorage.getItem(STORAGE_HELPER_NAME_KEY) || ''
  );

  const [settingsOpen, setSettingsOpen] = useState(false);
  const [connectionState, setConnectionState] = useState<ConnectionState>('connecting');
  const [publicRelay, setPublicRelay] = useState(false);
  const [lanHosts, setLanHosts] = useState<LanHost[]>([]);
  const [serverInfo, setServerInfo] = useState<ServerInfo | null>(null);
  const [serverInfoLoading, setServerInfoLoading] = useState(true);

  const [activeSession, setActiveSession] = useState<ActiveSession | null>(null);
  const [joining, setJoining] = useState(false);
  const [errorMessage, setErrorMessage] = useState('');
  const [noticeMessage, setNoticeMessage] = useState('');
  const [latencyMs, setLatencyMs] = useState<number | null>(null);
  const [reconnectTick, setReconnectTick] = useState(0);

  const wsRef = useRef<WebSocket | null>(null);
  const frameHandlerRef = useRef<((blob: Blob) => void) | null>(null);
  const settingsTriggerRef = useRef<HTMLButtonElement | null>(null);

  const registerFrameHandler = useCallback((fn: ((blob: Blob) => void) | null) => {
    frameHandlerRef.current = fn;
  }, []);

  // Apply light/dark theme token attribute
  useEffect(() => {
    document.documentElement.setAttribute('data-theme', theme);
    localStorage.setItem(STORAGE_THEME_KEY, theme);
  }, [theme]);

  // Fetch real server info (/api/info)
  useEffect(() => {
    let cancelled = false;
    setServerInfoLoading(true);
    const apiBase = buildApiBase(customServerUrl);
    fetch(`${apiBase}/api/info`)
      .then((res) => (res.ok ? res.json() : null))
      .then((data: ServerInfo | null) => {
        if (!cancelled) {
          setServerInfo(data);
          setServerInfoLoading(false);
        }
      })
      .catch(() => {
        if (!cancelled) {
          setServerInfo(null);
          setServerInfoLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [customServerUrl, reconnectTick]);

  // Manage WebSocket connection to Hybrid Server
  useEffect(() => {
    const endpoint = buildWsEndpoint(customServerUrl);
    setConnectionState('connecting');
    const ws = new WebSocket(endpoint);
    ws.binaryType = 'blob';
    wsRef.current = ws;

    ws.onopen = () => {
      setConnectionState('connected');
      setErrorMessage('');
      ws.send(JSON.stringify({ type: 'subscribe_lobby' }));
    };

    ws.onmessage = (event) => {
      if (event.data instanceof Blob) {
        if (frameHandlerRef.current) {
          frameHandlerRef.current(event.data);
        }
        return;
      }

      let msg: Record<string, unknown>;
      try {
        msg = JSON.parse(String(event.data));
      } catch {
        return;
      }

      switch (msg.type) {
        case 'lobby_ready':
          setPublicRelay(Boolean(msg.publicRelay));
          setLanHosts(Array.isArray(msg.hosts) ? (msg.hosts as LanHost[]) : []);
          break;

        case 'lan_hosts':
          setLanHosts(Array.isArray(msg.hosts) ? (msg.hosts as LanHost[]) : []);
          break;

        case 'session_started':
          setJoining(false);
          setErrorMessage('');
          setNoticeMessage('');
          setLatencyMs(null);
          setActiveSession({
            code: String(msg.code || ''),
            deviceName: String(msg.deviceName || 'Laptop Tujuan'),
            osVersion: String(msg.osVersion || 'Windows'),
            screenWidth: Number(msg.screenWidth) || 1366,
            screenHeight: Number(msg.screenHeight) || 768,
          });
          break;

        case 'screen_info':
          setActiveSession((prev) =>
            prev
              ? {
                  ...prev,
                  screenWidth: Number(msg.screenWidth) || prev.screenWidth,
                  screenHeight: Number(msg.screenHeight) || prev.screenHeight,
                }
              : prev
          );
          break;

        case 'session_ended':
          setJoining(false);
          setActiveSession(null);
          setLatencyMs(null);
          setNoticeMessage(String(msg.reason || 'Sesi bantuan telah berakhir.'));
          break;

        case 'pong': {
          const sentAt = Number(msg.t);
          if (sentAt > 0) {
            setLatencyMs(Math.max(1, Math.round(Date.now() - sentAt)));
          }
          break;
        }

        case 'error':
          setJoining(false);
          setErrorMessage(String(msg.message || 'Terjadi kesalahan saat menyambungkan.'));
          break;

        default:
          break;
      }
    };

    ws.onerror = () => {
      setConnectionState('error');
      setJoining(false);
    };

    ws.onclose = () => {
      setConnectionState((prev) => (prev === 'error' ? 'error' : 'disconnected'));
      setJoining(false);
      setActiveSession(null);
    };

    return () => {
      ws.close();
      if (wsRef.current === ws) {
        wsRef.current = null;
      }
    };
  }, [customServerUrl, reconnectTick]);

  // Periodic end-to-end RTT ping while in an active session
  useEffect(() => {
    if (!activeSession) return;
    const pingTimer = window.setInterval(() => {
      const ws = wsRef.current;
      if (ws && ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify({ type: 'ping', t: Date.now() }));
      }
    }, 3000);
    return () => window.clearInterval(pingTimer);
  }, [activeSession]);

  const handleHelperNameChange = (name: string) => {
    setHelperName(name);
    localStorage.setItem(STORAGE_HELPER_NAME_KEY, name);
  };

  const handleJoinRoom = (code: string) => {
    const ws = wsRef.current;
    if (!ws || ws.readyState !== WebSocket.OPEN) {
      setErrorMessage('Belum terhubung ke server MalasBangun. Tekan Coba Sambungkan Ulang terlebih dahulu.');
      return;
    }
    setJoining(true);
    setErrorMessage('');
    ws.send(
      JSON.stringify({
        type: 'join_room',
        code,
        helperName: helperName.trim() || 'Pembantu',
      })
    );
  };

  const handleEndSession = () => {
    const ws = wsRef.current;
    if (ws && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify({ type: 'end_session' }));
    }
    setActiveSession(null);
    setLatencyMs(null);
  };

  const handleSaveServerUrl = (newUrl: string) => {
    setCustomServerUrl(newUrl);
    localStorage.setItem(STORAGE_SERVER_KEY, newUrl);
    setNoticeMessage('');
    setErrorMessage('');
  };

  const serverLabel = customServerUrl.trim() ? 'Mode Internet / Kustom' : 'Wi-Fi Lokal';

  return (
    <div className="app-shell">
      <Header
        connectionState={connectionState}
        serverLabel={serverLabel}
        theme={theme}
        onToggleTheme={() => setTheme((t) => (t === 'light' ? 'dark' : 'light'))}
        onOpenSettings={() => setSettingsOpen(true)}
        settingsTriggerRef={settingsTriggerRef}
      />

      {activeSession ? (
        <SessionView
          session={activeSession}
          wsRef={wsRef}
          registerFrameHandler={registerFrameHandler}
          latencyMs={latencyMs}
          onEndSession={handleEndSession}
        />
      ) : (
        <LobbyView
          connectionState={connectionState}
          lanHosts={lanHosts}
          publicRelay={publicRelay}
          serverInfo={serverInfo}
          serverInfoLoading={serverInfoLoading}
          helperName={helperName}
          onHelperNameChange={handleHelperNameChange}
          onJoinRoom={handleJoinRoom}
          onRetryConnection={() => setReconnectTick((n) => n + 1)}
          joining={joining}
          errorMessage={errorMessage}
          noticeMessage={noticeMessage}
          onClearBanner={() => {
            setErrorMessage('');
            setNoticeMessage('');
          }}
        />
      )}

      <footer className="site-footer">
        <div className="footer-inner">
          <span>MalasBangun: Bantuan layar jarak jauh yang ringan untuk laptop lama dan ramah orang tua.</span>
          <span>Privasi: Layar hanya dibagikan saat pemilik menekan tombol Minta Bantuan.</span>
        </div>
      </footer>

      <SettingsModal
        open={settingsOpen}
        currentServerUrl={customServerUrl}
        onSave={handleSaveServerUrl}
        onClose={() => {
          setSettingsOpen(false);
          settingsTriggerRef.current?.focus();
        }}
      />
    </div>
  );
}
