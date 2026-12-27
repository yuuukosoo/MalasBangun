import { useEffect, useRef, useState } from 'react';

interface SettingsModalProps {
  open: boolean;
  currentServerUrl: string;
  onSave: (newUrl: string) => void;
  onClose: () => void;
}

export function SettingsModal({ open, currentServerUrl, onSave, onClose }: SettingsModalProps) {
  const [urlValue, setUrlValue] = useState(currentServerUrl);
  const [validationError, setValidationError] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (open) {
      setUrlValue(currentServerUrl);
      setValidationError('');
      setTimeout(() => inputRef.current?.focus(), 0);
    }
  }, [open, currentServerUrl]);

  useEffect(() => {
    if (!open) return;
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        onClose();
      }
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [open, onClose]);

  if (!open) return null;

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = urlValue.trim();
    if (trimmed !== '' && !/^(wss?:\/\/|https?:\/\/)/i.test(trimmed)) {
      setValidationError('Alamat server harus diawali dengan https://, http://, wss://, atau ws:// (atau kosongkan untuk mode lokal otomatis).');
      return;
    }
    onSave(trimmed);
    onClose();
  };

  return (
    <div
      className="modal-backdrop"
      role="presentation"
      onClick={(e) => {
        if (e.target === e.currentTarget) onClose();
      }}
    >
      <div
        className="modal-card"
        role="dialog"
        aria-modal="true"
        aria-labelledby="settings-modal-title"
      >
        <div className="modal-header">
          <h2 id="settings-modal-title">Pengaturan Server Hybrid</h2>
          <button type="button" className="btn btn--quiet btn--compact" onClick={onClose}>
            Tutup (Esc)
          </button>
        </div>

        <p className="panel-desc">
          Kosongkan kolom ini jika Anda memakai server di laptop sendiri (satu Wi-Fi rumah). Isi alamat Relay Internet jika ingin membantu dari beda kota atau beda Wi-Fi.
        </p>

        <form onSubmit={handleSubmit} noValidate>
          <div className="field-group">
            <label htmlFor="relay-url-input" className="field-label">
              Alamat Server Relay (Opsional)
            </label>
            <input
              ref={inputRef}
              id="relay-url-input"
              type="url"
              className="text-input"
              value={urlValue}
              onChange={(e) => {
                setUrlValue(e.target.value);
                setValidationError('');
              }}
              placeholder="Kosongkan untuk Lokal, atau https://server-anda.com"
            />
            <span className="field-hint">
              Pastikan aplikasi MalasBangun-Client.exe di laptop yang dibantu juga menggunakan alamat server yang sama saat beda jaringan.
            </span>
          </div>

          {validationError && (
            <div className="alert alert--error" role="alert">
              {validationError}
            </div>
          )}

          <div className="modal-actions">
            <button
              type="button"
              className="btn btn--secondary"
              onClick={() => {
                setUrlValue('');
                setValidationError('');
              }}
            >
              Gunakan Server Lokal
            </button>
            <button type="submit" className="btn btn--primary">
              Simpan dan Sambungkan
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
