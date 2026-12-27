// Maps browser KeyboardEvent.code / key to Windows Virtual-Key (VK_*) codes
const CODE_TO_VK: Record<string, number> = {
  Backspace: 0x08,
  Tab: 0x09,
  Enter: 0x0d,
  NumpadEnter: 0x0d,
  ShiftLeft: 0x10,
  ShiftRight: 0x10,
  ControlLeft: 0x11,
  ControlRight: 0x11,
  AltLeft: 0x12,
  AltRight: 0x12,
  Pause: 0x13,
  CapsLock: 0x14,
  Escape: 0x1b,
  Space: 0x20,
  PageUp: 0x21,
  PageDown: 0x22,
  End: 0x23,
  Home: 0x24,
  ArrowLeft: 0x25,
  ArrowUp: 0x26,
  ArrowRight: 0x27,
  ArrowDown: 0x28,
  PrintScreen: 0x2c,
  Insert: 0x2d,
  Delete: 0x2e,
  MetaLeft: 0x5b,
  MetaRight: 0x5c,
  Semicolon: 0xba,
  Equal: 0xbb,
  Comma: 0xbc,
  Minus: 0xbd,
  Period: 0xbe,
  Slash: 0xbf,
  Backquote: 0xc0,
  BracketLeft: 0xdb,
  Backslash: 0xdc,
  BracketRight: 0xdd,
  Quote: 0xde,
};

export function keyboardEventToVk(e: KeyboardEvent): number | null {
  if (CODE_TO_VK[e.code] !== undefined) {
    return CODE_TO_VK[e.code];
  }
  if (/^Key[A-Z]$/.test(e.code)) {
    return e.code.charCodeAt(3);
  }
  if (/^Digit[0-9]$/.test(e.code)) {
    return e.code.charCodeAt(5);
  }
  if (/^F([1-9]|1[0-2])$/.test(e.code)) {
    const num = parseInt(e.code.slice(1), 10);
    return 0x6f + num; // VK_F1 = 0x70
  }
  if (/^Numpad[0-9]$/.test(e.code)) {
    return 0x60 + parseInt(e.code.slice(6), 10);
  }
  return null;
}

export interface QuickKeyCombo {
  id: string;
  label: string;
  keys: number[];
}

export const QUICK_COMBOS: QuickKeyCombo[] = [
  { id: 'win', label: 'Menu Start (Win)', keys: [0x5b] },
  { id: 'copy', label: 'Salin (Ctrl+C)', keys: [0x11, 0x43] },
  { id: 'paste', label: 'Tempel (Ctrl+V)', keys: [0x11, 0x56] },
  { id: 'undo', label: 'Urungkan (Ctrl+Z)', keys: [0x11, 0x5a] },
  { id: 'alt-tab', label: 'Ganti Jendela (Alt+Tab)', keys: [0x12, 0x09] },
  { id: 'desktop', label: 'Lihat Desktop (Win+D)', keys: [0x5b, 0x44] },
];
