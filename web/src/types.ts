export interface LanHost {
  code: string;
  deviceName: string;
  osVersion: string;
  screenWidth: number;
  screenHeight: number;
  connectedAt: number;
  busy: boolean;
  helperName: string | null;
}

export interface ServerInfo {
  appName: string;
  port: number;
  udpDiscoveryPort: number;
  publicRelay: boolean;
  lanAddresses: Array<{ interface: string; address: string }>;
  clientAvailable: boolean;
  clientSizeBytes: number;
  activeRooms: number;
}

export interface ActiveSession {
  code: string;
  deviceName: string;
  osVersion: string;
  screenWidth: number;
  screenHeight: number;
}

export type ConnectionState = 'connecting' | 'connected' | 'disconnected' | 'error';

export type InteractionMode = 'control' | 'pointer';

export type QualityPresetId = 'jadul' | 'seimbang' | 'jernih';

export interface QualityPreset {
  id: QualityPresetId;
  label: string;
  description: string;
  maxWidth: number;
  fps: number;
  jpegQuality: number;
}

export const QUALITY_PRESETS: QualityPreset[] = [
  {
    id: 'jadul',
    label: 'Laptop Jadul (Hemat CPU)',
    description: '768px, 7 FPS, sangat ringan untuk laptop lama seperti Celeron 2 GB',
    maxWidth: 768,
    fps: 7,
    jpegQuality: 45,
  },
  {
    id: 'seimbang',
    label: 'Seimbang',
    description: '1024px, 12 FPS, nyaman untuk bantuan harian',
    maxWidth: 1024,
    fps: 12,
    jpegQuality: 60,
  },
  {
    id: 'jernih',
    label: 'Jernih',
    description: '1366px, 15 FPS, tulisan kecil lebih tajam',
    maxWidth: 1366,
    fps: 15,
    jpegQuality: 78,
  },
];
