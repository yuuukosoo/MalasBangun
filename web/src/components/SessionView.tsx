import { useEffect, useRef, useState } from 'react';
import {
  QUALITY_PRESETS,
  type ActiveSession,
  type InteractionMode,
  type QualityPresetId,
} from '../types';
import { QUICK_COMBOS, keyboardEventToVk } from '../utils/keyMap';

interface SessionViewProps {
  session: ActiveSession;
  wsRef: React.MutableRefObject<WebSocket | null>;
  registerFrameHandler: (fn: ((blob: Blob) => void) | null) => void;
  latencyMs: number | null;
  onEndSession: () => void;
}

export function SessionView({
  session,
  wsRef,
  registerFrameHandler,
  latencyMs,
  onEndSession,
}: SessionViewProps) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const stageRef = useRef<HTMLDivElement>(null);
  const [mode, setMode] = useState<InteractionMode>('control');
  const [qualityId, setQualityId] = useState<QualityPresetId>('jadul');
  const [pointerLabel, setPointerLabel] = useState('Klik di sini');
  const [hasFirstFrame, setHasFirstFrame] = useState(false);
  const [fps, setFps] = useState<number>(0);
  const [kbps, setKbps] = useState<number>(0);
  const [pointerEcho, setPointerEcho] = useState<{ xPct: number; yPct: number } | null>(null);
  const [actionFeedback, setActionFeedback] = useState('');

  const frameCountRef = useRef(0);
  const byteCountRef = useRef(0);
  const lastMoveSentRef = useRef(0);
  const renderingRef = useRef(false);

  const sendJson = (payload: Record<string, unknown>) => {
    const ws = wsRef.current;
    if (ws && ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify(payload));
    }
  };

  // Apply default "Laptop Jadul" quality preset on join to protect old hardware immediately
  useEffect(() => {
    const preset = QUALITY_PRESETS.find((p) => p.id === qualityId) || QUALITY_PRESETS[0];
    sendJson({
      type: 'quality',
      maxWidth: preset.maxWidth,
      fps: preset.fps,
      jpegQuality: preset.jpegQuality,
    });
  }, [qualityId, session.code]);

  // Real measured FPS & KB/s telemetry (100% real data per R-17)
  useEffect(() => {
    const timer = window.setInterval(() => {
      setFps(frameCountRef.current);
      setKbps(Math.round(byteCountRef.current / 1024));
      frameCountRef.current = 0;
      byteCountRef.current = 0;
    }, 1000);
    return () => window.clearInterval(timer);
  }, []);

  // Register binary JPEG frame renderer
  useEffect(() => {
    const handleFrame = async (blob: Blob) => {
      frameCountRef.current += 1;
      byteCountRef.current += blob.size;
      if (renderingRef.current) return;
      renderingRef.current = true;

      try {
        const bitmap = await createImageBitmap(blob);
        const canvas = canvasRef.current;
        if (canvas) {
          if (canvas.width !== bitmap.width || canvas.height !== bitmap.height) {
            canvas.width = bitmap.width;
            canvas.height = bitmap.height;
          }
          const ctx = canvas.getContext('2d');
          if (ctx) {
            ctx.drawImage(bitmap, 0, 0);
          }
          setHasFirstFrame(true);
        }
        bitmap.close();
      } catch {
        // Fallback for browsers without createImageBitmap(Blob)
        const url = URL.createObjectURL(blob);
        const img = new Image();
        img.onload = () => {
          const canvas = canvasRef.current;
          if (canvas) {
            if (canvas.width !== img.naturalWidth || canvas.height !== img.naturalHeight) {
              canvas.width = img.naturalWidth;
              canvas.height = img.naturalHeight;
            }
            const ctx = canvas.getContext('2d');
            if (ctx) ctx.drawImage(img, 0, 0);
            setHasFirstFrame(true);
          }
          URL.revokeObjectURL(url);
        };
        img.onerror = () => URL.revokeObjectURL(url);
        img.src = url;
      } finally {
        renderingRef.current = false;
      }
    };

    registerFrameHandler(handleFrame);
    return () => registerFrameHandler(null);
  }, [registerFrameHandler]);

  // Compute normalized 0..1 coordinates accurately within canvas bounding box
  const getNormalizedCoords = (clientX: number, clientY: number): { x: number; y: number } | null => {
    const canvas = canvasRef.current;
    if (!canvas) return null;
    const rect = canvas.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) return null;
    const x = Math.max(0, Math.min(1, (clientX - rect.left) / rect.width));
    const y = Math.max(0, Math.min(1, (clientY - rect.top) / rect.height));
    return { x, y };
  };

  const buttonName = (btn: number): 'left' | 'middle' | 'right' => {
    if (btn === 2) return 'right';
    if (btn === 1) return 'middle';
    return 'left';
  };

  const handleMouseMove = (e: React.MouseEvent<HTMLCanvasElement>) => {
    if (mode !== 'control') return;
    const now = performance.now();
    if (now - lastMoveSentRef.current < 32) return;
    lastMoveSentRef.current = now;
    const coords = getNormalizedCoords(e.clientX, e.clientY);
    if (!coords) return;
    sendJson({ type: 'mouse', action: 'move', x: coords.x, y: coords.y });
  };

  const handleMouseDown = (e: React.MouseEvent<HTMLCanvasElement>) => {
    e.preventDefault();
    canvasRef.current?.focus();
    const coords = getNormalizedCoords(e.clientX, e.clientY);
    if (!coords) return;

    if (mode === 'pointer') {
      const label = pointerLabel.trim() || 'Klik di sini';
      sendJson({ type: 'pointer', x: coords.x, y: coords.y, label });
      setPointerEcho({ xPct: coords.x * 100, yPct: coords.y * 100 });
      setActionFeedback(`Lingkaran panduan "${label}" ditampilkan di layar ${session.deviceName}.`);
      window.setTimeout(() => setPointerEcho(null), 1600);
      return;
    }

    sendJson({
      type: 'mouse',
      action: 'down',
      x: coords.x,
      y: coords.y,
      button: buttonName(e.button),
    });
  };

  const handleMouseUp = (e: React.MouseEvent<HTMLCanvasElement>) => {
    if (mode !== 'control') return;
    e.preventDefault();
    const coords = getNormalizedCoords(e.clientX, e.clientY);
    if (!coords) return;
    sendJson({
      type: 'mouse',
      action: 'up',
      x: coords.x,
      y: coords.y,
      button: buttonName(e.button),
    });
  };

  const handleWheel = (e: React.WheelEvent<HTMLCanvasElement>) => {
    if (mode !== 'control') return;
    const coords = getNormalizedCoords(e.clientX, e.clientY);
    if (!coords) return;
    const delta = e.deltaY < 0 ? 120 : -120;
    sendJson({ type: 'mouse', action: 'wheel', x: coords.x, y: coords.y, delta });
  };

  const handleCanvasKeyDown = (e: React.KeyboardEvent<HTMLCanvasElement>) => {
    if (mode !== 'control') return;
    const vk = keyboardEventToVk(e.nativeEvent);
    if (vk === null) return;
    e.preventDefault();
    sendJson({ type: 'key', action: 'down', vk });
  };

  const handleCanvasKeyUp = (e: React.KeyboardEvent<HTMLCanvasElement>) => {
    if (mode !== 'control') return;
    const vk = keyboardEventToVk(e.nativeEvent);
    if (vk === null) return;
    e.preventDefault();
    sendJson({ type: 'key', action: 'up', vk });
  };

  const handleCombo = (label: string, keys: number[]) => {
    sendJson({ type: 'combo', keys });
    setActionFeedback(`Perintah ${label} dikirim ke ${session.deviceName}.`);
  };

  const formattedCode = `${session.code.slice(0, 3)} ${session.code.slice(3)}`;

  return (
    <main className="main-content main-content--session">
      {/* Top Session Bar */}
      <section className="session-toolbar" aria-label="Informasi sesi aktif">
        <div className="session-identity">
          <h1 className="session-title">Membantu: {session.deviceName}</h1>
          <div className="telemetry-strip" aria-label="Status koneksi langsung">
            <span className="telemetry-item">Kode {formattedCode}</span>
            <span className="telemetry-item">{fps} FPS</span>
            <span className="telemetry-item">{kbps} KB/dtk</span>
            {latencyMs !== null && <span className="telemetry-item">Latensi {latencyMs} ms</span>}
          </div>
        </div>

        <button type="button" className="btn btn--danger" onClick={onEndSession}>
          Akhiri Sesi Bantuan
        </button>
      </section>

      {/* Mode Switcher & Quality Selector */}
      <section className="session-controls-row" aria-label="Pengaturan kontrol dan kualitas layar">
        <div className="segmented" role="group" aria-label="Pilih mode bantuan">
          <button
            type="button"
            className={`segmented-btn ${mode === 'control' ? 'segmented-btn--active-control' : ''}`}
            aria-pressed={mode === 'control'}
            onClick={() => {
              setMode('control');
              setActionFeedback('Mode Kontrol Penuh aktif: klik dan ketikan langsung mengendalikan laptop tujuan.');
            }}
          >
            Kontrol Penuh (Mouse dan Keyboard)
          </button>
          <button
            type="button"
            className={`segmented-btn ${mode === 'pointer' ? 'segmented-btn--active-pointer' : ''}`}
            aria-pressed={mode === 'pointer'}
            onClick={() => {
              setMode('pointer');
              setActionFeedback('Mode Tunjuk aktif: klik di layar untuk menampilkan lingkaran merah panduan tanpa menggerakkan kursor mereka.');
            }}
          >
            Mode Tunjuk (Lingkaran Panduan)
          </button>
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: '10px', flexWrap: 'wrap' }}>
          <label htmlFor="quality-select" className="field-label" style={{ marginBottom: 0 }}>
            Kualitas Layar:
          </label>
          <select
            id="quality-select"
            className="select-input"
            style={{ width: 'auto', minHeight: '48px' }}
            value={qualityId}
            onChange={(e) => setQualityId(e.target.value as QualityPresetId)}
          >
            {QUALITY_PRESETS.map((preset) => (
              <option key={preset.id} value={preset.id}>
                {preset.label}
              </option>
            ))}
          </select>
        </div>
      </section>

      {mode === 'pointer' && (
        <div className="pointer-bar" role="region" aria-label="Pengaturan teks lingkaran panduan">
          <span>
            <strong>Mode Tunjuk Aktif:</strong> Klik bagian mana saja di layar bawah untuk memunculkan lingkaran merah panduan di laptop tujuan.
          </span>
          <div style={{ display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
            <label htmlFor="pointer-label-input" style={{ fontWeight: 700 }}>
              Teks panduan:
            </label>
            <input
              id="pointer-label-input"
              type="text"
              className="pointer-bar-input"
              value={pointerLabel}
              onChange={(e) => setPointerLabel(e.target.value)}
              maxLength={24}
              placeholder="Klik di sini"
            />
          </div>
        </div>
      )}

      {/* Quick Keyboard Shortcuts */}
      <div className="quick-keys-bar" role="group" aria-label="Tombol pintas cepat">
        <span className="quick-keys-label">Tombol Pintas:</span>
        {QUICK_COMBOS.map((combo) => (
          <button
            key={combo.id}
            type="button"
            className="btn btn--quiet btn--compact"
            onClick={() => handleCombo(combo.label, combo.keys)}
          >
            {combo.label}
          </button>
        ))}
      </div>

      {actionFeedback && (
        <p className="field-hint" style={{ marginTop: 0, marginBottom: '10px' }} role="status" aria-live="polite">
          {actionFeedback}
        </p>
      )}

      {/* Remote Screen Canvas */}
      <div
        ref={stageRef}
        className={`screen-stage ${mode === 'pointer' ? 'screen-stage--pointer' : ''}`}
      >
        <canvas
          ref={canvasRef}
          tabIndex={0}
          width={session.screenWidth || 1366}
          height={session.screenHeight || 768}
          aria-label={`Layar langsung dari ${session.deviceName}. Klik untuk ${
            mode === 'control' ? 'mengendalikan mouse dan keyboard' : 'menampilkan lingkaran panduan'
          }.`}
          className={`screen-canvas ${
            mode === 'pointer' ? 'screen-canvas--pointer' : 'screen-canvas--control'
          }`}
          onMouseMove={handleMouseMove}
          onMouseDown={handleMouseDown}
          onMouseUp={handleMouseUp}
          onWheel={handleWheel}
          onContextMenu={(e) => e.preventDefault()}
          onKeyDown={handleCanvasKeyDown}
          onKeyUp={handleCanvasKeyUp}
        />

        {pointerEcho && (
          <div
            className="pointer-echo"
            style={{ left: `${pointerEcho.xPct}%`, top: `${pointerEcho.yPct}%` }}
            aria-hidden="true"
          />
        )}

        {!hasFirstFrame && (
          <div className="screen-placeholder" role="status">
            <p style={{ fontWeight: 700, fontSize: '1.15rem', marginBottom: '6px' }}>
              Menunggu gambar layar pertama dari {session.deviceName}...
            </p>
            <p style={{ margin: 0, opacity: 0.85 }}>
              Mode hemat CPU (Laptop Jadul) aktif secara otomatis agar laptop tujuan tetap ringan.
            </p>
          </div>
        )}
      </div>
    </main>
  );
}
