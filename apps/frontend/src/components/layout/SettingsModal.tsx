import { useState } from 'react';
import { FileText, Keyboard, LogOut, RotateCcw, SlidersHorizontal } from 'lucide-react';
import type { UserSettings } from '../../hooks/useUserSettings';
import type { UserProfile } from '../../types/api';
import { Button } from '../ui/Button';
import { Modal } from '../ui/Modal';

type SettingsTab = 'general' | 'pdf' | 'shortcuts';

interface SettingsModalProps {
  open: boolean;
  user: UserProfile;
  settings: UserSettings;
  onUpdate: (patch: Partial<UserSettings>) => void;
  onReset: () => void;
  onLogout: () => void;
  onClose: () => void;
}

interface ToggleRowProps {
  label: string;
  description: string;
  checked: boolean;
  onChange: (next: boolean) => void;
}

function ToggleRow({ label, description, checked, onChange }: ToggleRowProps) {
  return (
    <div className="flex items-start justify-between gap-4 py-3">
      <div className="min-w-0">
        <p className="text-[13px] font-medium text-ink">{label}</p>
        <p className="mt-0.5 text-xs text-ink-muted">{description}</p>
      </div>
      <button
        type="button"
        role="switch"
        aria-checked={checked}
        aria-label={label}
        onClick={() => onChange(!checked)}
        className={`relative mt-0.5 inline-flex h-5 w-9 shrink-0 items-center rounded-full border transition-colors duration-[var(--duration-fast)] ${
          checked
            ? 'border-primary bg-primary'
            : 'border-border-strong bg-surface-subtle'
        }`}
      >
        <span
          className={`inline-block h-3.5 w-3.5 rounded-full transition-transform duration-[var(--duration-fast)] ${
            checked
              ? 'translate-x-[18px] bg-on-primary'
              : 'translate-x-[2px] bg-ink-muted'
          }`}
        />
      </button>
    </div>
  );
}

interface SegmentedRowProps<T extends string> {
  label: string;
  description: string;
  value: T;
  options: Array<{ value: T; label: string }>;
  onChange: (next: T) => void;
}

function SegmentedRow<T extends string>({
  label,
  description,
  value,
  options,
  onChange,
}: SegmentedRowProps<T>) {
  return (
    <div className="flex flex-col gap-2.5 py-3 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0">
        <p className="text-[13px] font-medium text-ink">{label}</p>
        <p className="mt-0.5 text-xs text-ink-muted">{description}</p>
      </div>
      <div
        role="radiogroup"
        aria-label={label}
        className="inline-flex shrink-0 items-center rounded-[var(--radius-sm)] border border-border bg-surface-subtle p-0.5"
      >
        {options.map((opt) => {
          const active = opt.value === value;
          return (
            <button
              key={opt.value}
              type="button"
              role="radio"
              aria-checked={active}
              onClick={() => onChange(opt.value)}
              className={`rounded-[4px] px-2.5 py-1 text-xs font-medium transition-colors duration-[var(--duration-fast)] ${
                active
                  ? 'bg-primary text-on-primary'
                  : 'text-ink-muted hover:text-ink'
              }`}
            >
              {opt.label}
            </button>
          );
        })}
      </div>
    </div>
  );
}

const SHORTCUTS: Array<{ keys: string; label: string }> = [
  { keys: '⌘K', label: 'Abrir buscador rápido' },
  { keys: '1', label: 'Ir a Hechos' },
  { keys: '2', label: 'Ir a Folios' },
  { keys: '3', label: 'Ir a Contradicciones' },
  { keys: '4', label: 'Ir a Faltantes' },
  { keys: '5', label: 'Ir a Agentes' },
  { keys: '6', label: 'Ir a Revisión final' },
  { keys: '7', label: 'Abrir Informe de reclamación' },
  { keys: 'Esc', label: 'Cerrar panel o diálogo activo' },
];

export function SettingsModal({
  open,
  user,
  settings,
  onUpdate,
  onReset,
  onLogout,
  onClose,
}: SettingsModalProps) {
  const [tab, setTab] = useState<SettingsTab>('general');

  const safeName = (user.full_name ?? '').trim();
  const initials = safeName
    ? safeName
        .split(/\s+/)
        .slice(0, 2)
        .map((part) => part[0]?.toUpperCase() ?? '')
        .join('')
    : 'U';

  const tabs: Array<{ key: SettingsTab; label: string; icon: typeof SlidersHorizontal }> = [
    { key: 'general', label: 'General', icon: SlidersHorizontal },
    { key: 'pdf', label: 'PDF e informe', icon: FileText },
    { key: 'shortcuts', label: 'Atajos', icon: Keyboard },
  ];

  return (
    <Modal open={open} title="Ajustes" onClose={onClose} maxWidthClass="max-w-xl">
      <div className="space-y-5">
        {/* Account summary row */}
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-[var(--radius-sm)] border border-border bg-surface-subtle/60 px-3.5 py-3">
          <div className="flex min-w-0 items-center gap-3">
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-surface-raised text-xs font-semibold text-ink">
              {initials}
            </span>
            <div className="min-w-0">
              <p className="truncate text-[13px] font-semibold text-ink">
                {safeName || 'Usuario'}
              </p>
              <p className="truncate text-xs text-ink-muted">{user.email}</p>
            </div>
          </div>
          <Button
            size="sm"
            variant="secondary"
            onClick={() => {
              onClose();
              onLogout();
            }}
          >
            <LogOut className="h-3.5 w-3.5" aria-hidden="true" />
            Cerrar sesión
          </Button>
        </div>

        {/* Settings section tabs */}
        <div role="tablist" aria-label="Categorías de ajustes" className="flex items-center gap-1 border-b border-border pb-2">
          {tabs.map((item) => {
            const Icon = item.icon;
            const active = tab === item.key;
            return (
              <button
                key={item.key}
                type="button"
                role="tab"
                aria-selected={active}
                onClick={() => setTab(item.key)}
                className={`inline-flex items-center gap-1.5 rounded-[var(--radius-sm)] px-2.5 py-1.5 text-xs font-medium transition-colors duration-[var(--duration-fast)] ${
                  active
                    ? 'bg-surface-subtle text-ink'
                    : 'text-ink-muted hover:bg-surface-subtle/50 hover:text-ink'
                }`}
              >
                <Icon className="h-3.5 w-3.5" aria-hidden="true" />
                <span>{item.label}</span>
              </button>
            );
          })}
        </div>

        {/* Tab content */}
        {tab === 'general' ? (
          <div className="divide-y divide-border">
            <SegmentedRow
              label="Densidad de lectura"
              description="Ajusta el espaciado vertical en tablas, hechos y listas."
              value={settings.density}
              options={[
                { value: 'comfortable', label: 'Cómoda' },
                { value: 'compact', label: 'Compacta' },
              ]}
              onChange={(density) => onUpdate({ density })}
            />
            <SegmentedRow
              label="Tamaño de transcripción"
              description="Escala la tipografía documental dentro del inspector y las citas."
              value={settings.docScale}
              options={[
                { value: 'normal', label: 'Normal' },
                { value: 'large', label: 'Amplia' },
              ]}
              onChange={(docScale) => onUpdate({ docScale })}
            />
            <ToggleRow
              label="Inspector de folios automático"
              description="Abre el panel lateral derecho automáticamente en pantallas amplias."
              checked={settings.autoOpenInspector}
              onChange={(autoOpenInspector) => onUpdate({ autoOpenInspector })}
            />
            <ToggleRow
              label="Atajos de navegación (1–7)"
              description="Cambia entre secciones del expediente con el teclado numérico."
              checked={settings.enableShortcuts}
              onChange={(enableShortcuts) => onUpdate({ enableShortcuts })}
            />
          </div>
        ) : null}

        {tab === 'pdf' ? (
          <div className="divide-y divide-border">
            <SegmentedRow
              label="Formato de página"
              description="Se aplica al descargar el PDF y al imprimir el informe de reclamación."
              value={settings.pdfPaperSize}
              options={[
                { value: 'letter', label: 'Carta' },
                { value: 'a4', label: 'A4' },
              ]}
              onChange={(pdfPaperSize) => onUpdate({ pdfPaperSize })}
            />
            <ToggleRow
              label="Anexo de folios citados"
              description="Incluye la tabla final de evidencias referenciadas en el informe."
              checked={settings.pdfIncludeFolios}
              onChange={(pdfIncludeFolios) => onUpdate({ pdfIncludeFolios })}
            />
            <ToggleRow
              label="Encabezado y pie documental"
              description="Muestra radicado, alcance del expediente y pie archivístico en la hoja."
              checked={settings.pdfIncludeFooter}
              onChange={(pdfIncludeFooter) => onUpdate({ pdfIncludeFooter })}
            />
          </div>
        ) : null}

        {tab === 'shortcuts' ? (
          <ul className="divide-y divide-border text-xs">
            {SHORTCUTS.map((item) => (
              <li key={item.keys} className="flex items-center justify-between gap-4 py-2">
                <span className="text-ink-secondary">{item.label}</span>
                <kbd className="font-code rounded-[4px] border border-border-strong bg-surface-subtle px-1.5 py-0.5 text-[11px] leading-none text-ink">
                  {item.keys}
                </kbd>
              </li>
            ))}
          </ul>
        ) : null}

        {/* Footer actions */}
        <div className="flex items-center justify-between gap-3 border-t border-border pt-3">
          <Button size="sm" variant="ghost" onClick={onReset}>
            <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
            Restablecer
          </Button>
          <Button size="sm" variant="primary" onClick={onClose}>
            Listo
          </Button>
        </div>
      </div>
    </Modal>
  );
}
