import { useState } from 'react';
import type { ConnectionState, LanHost, ServerInfo } from '../types';

interface LobbyViewProps {
  connectionState: ConnectionState;
  lanHosts: LanHost[];
  publicRelay: boolean;
  serverInfo: ServerInfo | null;
  serverInfoLoading: boolean;
  helperName: string;
  onHelperNameChange: (name: string) => void;
  onJoinRoom: (code: string) => void;
  onRetryConnection: () => void;
  joining: boolean;
  errorMessage: string;
  noticeMessage: string;
  onClearBanner: () => void;
}

function formatCodeInput(raw: string): string {
  const digits = raw.replace(/\D/g, '').slice(0, 6);
  if (digits.length > 3) {
    return `${digits.slice(0, 3)} ${digits.slice(3)}`;
  }
  return digits;
}

function formatBytes(bytes: number): string {
  if (bytes <= 0) return '';
  if (bytes < 1024) return `${bytes} B`;
  const kb = bytes / 1024;
  if (kb < 1024) return `${kb.toFixed(1)} KB`;
  return `${(kb / 1024).toFixed(2)} MB`;
}

export function LobbyView({
  connectionState,
  lanHosts,
  publicRelay,
  serverInfo,
  serverInfoLoading,
  helperName,
  onHelperNameChange,
  onJoinRoom,
  onRetryConnection,
  joining,
  errorMessage,
  noticeMessage,
  onClearBanner,
}: LobbyViewProps) {
  const [codeInput, setCodeInput] = useState('');
  const [formError, setFormError] = useState('');
  const [copiedAddr, setCopiedAddr] = useState('');

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const cleanDigits = codeInput.replace(/\D/g, '');
    if (cleanDigits.length !== 6) {
      setFormError('Masukkan 6 angka kode bantuan yang tampil di laptop tujuan.');
      return;
    }
    setFormError('');
    onClearBanner();
    onJoinRoom(cleanDigits);
  };

  const handleCopy = async (text: string) => {
    try {
      await navigator.clipboard.writeText(text);
      setCopiedAddr(text);
      setTimeout(() => setCopiedAddr(''), 2500);
    } catch {
      setCopiedAddr('');
    }
  };

  return (
    <main className="main-content">
      <section className="lobby-intro">
        <h1>Bantu Laptop Lain Tanpa Perlu Bangun</h1>
        <p>
          Masukkan 6 angka kode bantuan dari laptop mana saja, atau pilih laptop yang berada di Wi-Fi rumah yang sama. Dirancang ringan untuk laptop lama dan mudah dibaca oleh orang tua.
        </p>
      </section>

      {noticeMessage && (
        <div className="alert alert--info" role="status">
          <span className="alert-title">Informasi Sesi</span>
          <span>{noticeMessage}</span>
        </div>
      )}

      {errorMessage && (
        <div className="alert alert--error" role="alert">
          <span className="alert-title">Tidak Dapat Terhubung</span>
          <span>{errorMessage}</span>
        </div>
      )}

      <div className="lobby-primary-grid">
        {/* Primary Focal Panel: Connect via 6-digit Room Code */}
        <section className="panel panel--focal" aria-labelledby="connect-code-heading">
          <h2 id="connect-code-heading" className="panel-heading">
            Sambungkan dengan Kode 6 Angka
          </h2>
          <p className="panel-desc">
            Berlaku untuk siapa saja, baik di satu Wi-Fi rumah maupun beda tempat lewat Internet.
          </p>

          <form onSubmit={handleSubmit} noValidate>
            <div className="field-group">
              <label htmlFor="helper-name-input" className="field-label">
                Nama Anda (tampil di layar yang dibantu)
              </label>
              <input
                id="helper-name-input"
                type="text"
                className="text-input"
                value={helperName}
                onChange={(e) => onHelperNameChange(e.target.value)}
                placeholder="Tulis nama Anda"
                maxLength={40}
              />
            </div>

            <div className="field-group">
              <label htmlFor="room-code-input" className="field-label">
                Kode Bantuan 6 Angka
              </label>
              <input
                id="room-code-input"
                type="text"
                inputMode="numeric"
                autoComplete="off"
                className="text-input code-input"
                value={codeInput}
                onChange={(e) => {
                  setCodeInput(formatCodeInput(e.target.value));
                  setFormError('');
                }}
                placeholder="000 000"
                aria-describedby="room-code-hint"
              />
              <span id="room-code-hint" className="field-hint">
                Minta pemilik laptop menekan tombol hijau Minta Bantuan, lalu ketik 6 angka besar yang muncul.
              </span>
            </div>

            {formError && (
              <div className="alert alert--error" role="alert">
                {formError}
              </div>
            )}

            <button
              type="submit"
              className="btn btn--primary btn--large btn--full"
              disabled={joining || connectionState !== 'connected'}
            >
              {joining ? 'Menyambungkan ke Layar...' : 'Mulai Membantu Layar'}
            </button>
          </form>
        </section>

        {/* Secondary Panel: Nearby LAN Devices */}
        <section className="panel" aria-labelledby="lan-devices-heading">
          <h2 id="lan-devices-heading" className="panel-heading">
            Perangkat di Wi-Fi yang Sama
          </h2>
          <p className="panel-desc">
            Laptop di jaringan rumah yang menekan Minta Bantuan muncul otomatis di sini tanpa perlu membaca kode.
          </p>

          {connectionState === 'connecting' && (
            <div className="state-box" role="status">
              <p className="state-box-title">Memeriksa koneksi ke server...</p>
              <p>Sedang menunggu respons dari server MalasBangun.</p>
            </div>
          )}

          {(connectionState === 'disconnected' || connectionState === 'error') && (
            <div className="state-box" role="alert">
              <p className="state-box-title">Server MalasBangun belum terhubung</p>
              <p>
                Pastikan server berjalan di laptop Anda (atau periksa alamat Relay Internet di Pengaturan Server).
              </p>
              <button type="button" className="btn btn--secondary" onClick={onRetryConnection}>
                Coba Sambungkan Ulang
              </button>
            </div>
          )}

          {connectionState === 'connected' && publicRelay && (
            <div className="state-box">
              <p className="state-box-title">Mode Relay Internet Privat Aktif</p>
              <p>
                Demi privasi antar pengguna di Internet, daftar perangkat sekitar disembunyikan. Gunakan kode 6 angka di sebelah kiri untuk terhubung.
              </p>
            </div>
          )}

          {connectionState === 'connected' && !publicRelay && lanHosts.length === 0 && (
            <div className="state-box">
              <p className="state-box-title">Belum ada laptop yang meminta bantuan</p>
              <p>
                Buka file MalasBangun.exe di laptop tujuan, pilih Minta Tolong, lalu tekan tombol hijau besar Minta Tolong Sekarang. Laptop tersebut akan langsung muncul di sini.
              </p>
            </div>
          )}

          {connectionState === 'connected' && !publicRelay && lanHosts.length > 0 && (
            <ul className="host-list">
              {lanHosts.map((host) => {
                const formattedCode = `${host.code.slice(0, 3)} ${host.code.slice(3)}`;
                return (
                  <li key={host.code} className="host-item">
                    <div className="host-meta">
                      <p className="host-name">{host.deviceName}</p>
                      <p className="host-details">
                        Kode: {formattedCode} | Layar: {host.screenWidth}x{host.screenHeight} |{' '}
                        {host.busy ? `Sedang dibantu (${host.helperName || 'Pembantu'})` : 'Menunggu bantuan'}
                      </p>
                    </div>
                    <button
                      type="button"
                      className="btn btn--primary"
                      disabled={host.busy || joining}
                      onClick={() => onJoinRoom(host.code)}
                    >
                      {host.busy ? 'Sedang Dibantu' : 'Bantu Laptop Ini'}
                    </button>
                  </li>
                );
              })}
            </ul>
          )}
        </section>
      </div>

      {/* Supporting Setup & Hybrid Distribution Section */}
      <section className="setup-strip" aria-labelledby="setup-guide-heading">
        <div className="setup-strip-header">
          <div>
            <h2 id="setup-guide-heading">Siapkan Aplikasi untuk Laptop yang Butuh Bantuan</h2>
            <p>
              Satu file ringan tanpa perlu instalasi. Cocok untuk Windows 7, 8, 10, dan 11 termasuk laptop lama RAM 2 GB.
            </p>
          </div>

          {serverInfoLoading ? (
            <span className="status-tag">Memeriksa file aplikasi...</span>
          ) : serverInfo?.clientAvailable ? (
            <a
              href="/download/MalasBangun.exe"
              download="MalasBangun.exe"
              className="btn btn--secondary"
            >
              <span>Unduh MalasBangun.exe ({formatBytes(serverInfo.clientSizeBytes)})</span>
            </a>
          ) : (
            <span className="status-tag status-tag--warn">
              File Client .exe belum dibuild (jalankan npm run build:client)
            </span>
          )}
        </div>

        <div className="setup-columns">
          <div className="panel">
            <h3 className="panel-heading">Cara Pakai di Satu Wi-Fi (Rumah)</h3>
            <ol className="step-list">
              <li className="step-row">
                <span className="step-num" aria-hidden="true">1</span>
                <div className="step-text">
                  <strong>Kirim file MalasBangun.exe</strong>
                  <span>Satu aplikasi untuk semua (punya menu Minta Tolong dan Bantu, tanpa npm start). Kirim lewat WhatsApp, flashdisk, atau unduh dari alamat Wi-Fi lokal di bawah.</span>
                </div>
              </li>
              <li className="step-row">
                <span className="step-num" aria-hidden="true">2</span>
                <div className="step-text">
                  <strong>Klik dua kali, lalu tekan tombol hijau</strong>
                  <span>Aplikasi otomatis menemukan laptop Anda di Wi-Fi rumah tanpa perlu mengetik alamat IP.</span>
                </div>
              </li>
            </ol>

            {serverInfo && serverInfo.lanAddresses.length > 0 && (
              <div className="address-list" aria-label="Alamat Wi-Fi lokal server ini">
                {serverInfo.lanAddresses.map((lan) => {
                  const fullUrl = `http://${lan.address}:${serverInfo.port}`;
                  return (
                    <div key={lan.address} className="address-row">
                      <div>
                        <span className="field-hint" style={{ marginTop: 0 }}>
                          Jaringan {lan.interface}
                        </span>
                        <div className="address-value">{fullUrl}</div>
                      </div>
                      <button
                        type="button"
                        className="btn btn--quiet btn--compact"
                        onClick={() => handleCopy(fullUrl)}
                      >
                        {copiedAddr === fullUrl ? 'Alamat Disalin' : 'Salin Alamat'}
                      </button>
                    </div>
                  );
                })}
              </div>
            )}
          </div>

          <div className="panel">
            <h3 className="panel-heading">Cara Pakai Beda Tempat (Lewat Internet)</h3>
            <ol className="step-list">
              <li className="step-row">
                <span className="step-num" aria-hidden="true">1</span>
                <div className="step-text">
                  <strong>Jalankan Tunnel atau Relay Publik</strong>
                  <span>
                    Cara tercepat tanpa sewa server: jalankan Cloudflare Quick Tunnel ke port {serverInfo?.port || 3847}, atau unggah folder server ke layanan gratis seperti Render atau Railway.
                  </span>
                </div>
              </li>
              <li className="step-row">
                <span className="step-num" aria-hidden="true">2</span>
                <div className="step-text">
                  <strong>Masukkan alamat yang sama di kedua sisi</strong>
                  <span>
                    Buka Pengaturan Server di pojok kanan atas dan di aplikasi MalasBangun-Client.exe, lalu sambungkan memakai kode 6 angka.
                  </span>
                </div>
              </li>
            </ol>
          </div>
        </div>
      </section>
    </main>
  );
}
