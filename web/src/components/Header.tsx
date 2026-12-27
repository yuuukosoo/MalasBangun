import type { ConnectionState } from '../types';

interface HeaderProps {
  connectionState: ConnectionState;
  serverLabel: string;
  theme: 'light' | 'dark';
  onToggleTheme: () => void;
  onOpenSettings: () => void;
  settingsTriggerRef: React.RefObject<HTMLButtonElement | null>;
}

export function Header({
  connectionState,
  serverLabel,
  theme,
  onToggleTheme,
  onOpenSettings,
  settingsTriggerRef,
}: HeaderProps) {
  const statusConfig = {
    connected: { text: `Terhubung (${serverLabel})`, cls: 'status-tag status-tag--ok' },
    connecting: { text: 'Menyambungkan ke server...', cls: 'status-tag status-tag--warn' },
    disconnected: { text: 'Terputus dari server', cls: 'status-tag status-tag--err' },
    error: { text: 'Gagal menyambung ke server', cls: 'status-tag status-tag--err' },
  }[connectionState];

  return (
    <header className="site-header">
      <div className="header-inner">
        <div className="brand-group">
          <p className="wordmark">MalasBangun</p>
          <span className={statusConfig.cls} role="status" aria-live="polite">
            <span className="status-dot" aria-hidden="true" />
            <span>{statusConfig.text}</span>
          </span>
        </div>

        <nav className="header-actions" aria-label="Pengaturan tampilan dan server">
          <button
            ref={settingsTriggerRef}
            type="button"
            className="btn btn--secondary"
            onClick={onOpenSettings}
          >
            <svg width="18" height="18" viewBox="0 0 20 20" fill="none" aria-hidden="true">
              <circle cx="10" cy="10" r="3" stroke="currentColor" strokeWidth="2" />
              <path
                d="M10 2.5v2M10 15.5v2M2.5 10h2M15.5 10h2M4.7 4.7l1.4 1.4M13.9 13.9l1.4 1.4M15.3 4.7l-1.4 1.4M6.1 13.9l-1.4 1.4"
                stroke="currentColor"
                strokeWidth="2"
                strokeLinecap="square"
              />
            </svg>
            <span>Pengaturan Server</span>
          </button>

          <button
            type="button"
            className="btn btn--quiet"
            onClick={onToggleTheme}
            aria-pressed={theme === 'dark'}
          >
            <svg width="18" height="18" viewBox="0 0 20 20" fill="none" aria-hidden="true">
              {theme === 'dark' ? (
                <circle cx="10" cy="10" r="4.5" stroke="currentColor" strokeWidth="2" />
              ) : (
                <path
                  d="M15.5 12.2A6 6 0 0 1 7.8 4.5a6.2 6.2 0 1 0 7.7 7.7Z"
                  stroke="currentColor"
                  strokeWidth="2"
                  strokeLinejoin="round"
                />
              )}
            </svg>
            <span>{theme === 'dark' ? 'Mode Terang' : 'Mode Gelap'}</span>
          </button>
        </nav>
      </div>
    </header>
  );
}
