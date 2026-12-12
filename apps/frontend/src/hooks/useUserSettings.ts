import { useCallback, useEffect, useState } from 'react';

export type UiDensity = 'comfortable' | 'compact';
export type DocTextScale = 'normal' | 'large';
export type PdfPaperSize = 'letter' | 'a4';

export interface UserSettings {
  density: UiDensity;
  docScale: DocTextScale;
  autoOpenInspector: boolean;
  enableShortcuts: boolean;
  pdfPaperSize: PdfPaperSize;
  pdfIncludeFolios: boolean;
  pdfIncludeFooter: boolean;
}

export const DEFAULT_USER_SETTINGS: UserSettings = {
  density: 'comfortable',
  docScale: 'normal',
  autoOpenInspector: true,
  enableShortcuts: true,
  pdfPaperSize: 'letter',
  pdfIncludeFolios: true,
  pdfIncludeFooter: true,
};

const STORAGE_KEY = 'evidentia.settings.v1';

function readStoredSettings(): UserSettings {
  if (typeof window === 'undefined') return DEFAULT_USER_SETTINGS;
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return DEFAULT_USER_SETTINGS;
    const parsed = JSON.parse(raw) as Partial<UserSettings>;
    return {
      density: parsed.density === 'compact' ? 'compact' : 'comfortable',
      docScale: parsed.docScale === 'large' ? 'large' : 'normal',
      autoOpenInspector:
        typeof parsed.autoOpenInspector === 'boolean'
          ? parsed.autoOpenInspector
          : DEFAULT_USER_SETTINGS.autoOpenInspector,
      enableShortcuts:
        typeof parsed.enableShortcuts === 'boolean'
          ? parsed.enableShortcuts
          : DEFAULT_USER_SETTINGS.enableShortcuts,
      pdfPaperSize: parsed.pdfPaperSize === 'a4' ? 'a4' : 'letter',
      pdfIncludeFolios:
        typeof parsed.pdfIncludeFolios === 'boolean'
          ? parsed.pdfIncludeFolios
          : DEFAULT_USER_SETTINGS.pdfIncludeFolios,
      pdfIncludeFooter:
        typeof parsed.pdfIncludeFooter === 'boolean'
          ? parsed.pdfIncludeFooter
          : DEFAULT_USER_SETTINGS.pdfIncludeFooter,
    };
  } catch {
    return DEFAULT_USER_SETTINGS;
  }
}

export function useUserSettings() {
  const [settings, setSettings] = useState<UserSettings>(readStoredSettings);

  useEffect(() => {
    if (typeof document === 'undefined') return;
    const root = document.documentElement;
    root.dataset.density = settings.density;
    root.dataset.docScale = settings.docScale;
    root.dataset.pdfPaper = settings.pdfPaperSize;

    let styleEl = document.getElementById('evidentia-page-size-style') as HTMLStyleElement | null;
    if (!styleEl) {
      styleEl = document.createElement('style');
      styleEl.id = 'evidentia-page-size-style';
      document.head.appendChild(styleEl);
    }
    styleEl.textContent = `@media print { @page { size: ${settings.pdfPaperSize === 'a4' ? 'A4' : 'letter'}; margin: 18mm; } }`;

    try {
      window.localStorage.setItem(STORAGE_KEY, JSON.stringify(settings));
    } catch {
      // Ignore storage quota or private-mode errors
    }
  }, [settings]);

  const updateSettings = useCallback((patch: Partial<UserSettings>) => {
    setSettings((prev) => ({ ...prev, ...patch }));
  }, []);

  const resetSettings = useCallback(() => {
    setSettings(DEFAULT_USER_SETTINGS);
  }, []);

  return { settings, updateSettings, resetSettings };
}
