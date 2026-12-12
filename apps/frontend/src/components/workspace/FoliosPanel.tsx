import { useEffect, useId, useMemo, useRef, useState } from 'react';
import { Check, ChevronDown, Download, RotateCcw, Search, Trash2, Upload } from 'lucide-react';
import { ApiError } from '../../api/client';
import { evidencesApi } from '../../api/endpoints';
import type { EvidenceKind, EvidenceStatus, Folio } from '../../types/api';
import {
  EVIDENCE_KIND_LABELS,
  EVIDENCE_STATUS_LABELS,
  formatDate,
  formatFileSize,
  normalizeSearch,
} from '../../utils/format';
import { Badge, type BadgeTone } from '../ui/Badge';
import { Button } from '../ui/Button';

interface FoliosPanelProps {
  folios: Folio[];
  activeFolioId?: string | null;
  uploading: boolean;
  onUpload: (files: File[]) => Promise<Folio[]>;
  onTriggerUpload: () => void;
  onInspect: (folioId: string) => void;
  onRetry: (evidenceId: string) => Promise<void>;
  onDelete: (evidenceId: string) => Promise<boolean>;
  onNotify: (tone: 'neutral' | 'verified' | 'dispute', message: string) => void;
}

const STATUS_TONE: Record<EvidenceStatus, BadgeTone> = {
  pending: 'neutral',
  processing: 'review',
  ready: 'verified',
  failed: 'dispute',
};

interface FilterDropdownProps<T extends string> {
  label: string;
  value: T;
  options: Array<{ value: T; label: string }>;
  align?: 'left' | 'right';
  onChange: (value: T) => void;
}

function FilterDropdown<T extends string>({
  label,
  value,
  options,
  align = 'left',
  onChange,
}: FilterDropdownProps<T>) {
  const [open, setOpen] = useState(false);
  const [activeIndex, setActiveIndex] = useState(0);
  const containerRef = useRef<HTMLDivElement>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);
  const listRef = useRef<HTMLUListElement>(null);
  const listboxId = useId();

  const selectedIndex = Math.max(
    0,
    options.findIndex((opt) => opt.value === value),
  );

  useEffect(() => {
    if (!open) return;
    setActiveIndex(selectedIndex);
    window.requestAnimationFrame(() => listRef.current?.focus());

    const onOutsideClick = (e: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(e.target as Node)) {
        setOpen(false);
      }
    };
    document.addEventListener('mousedown', onOutsideClick);
    return () => {
      document.removeEventListener('mousedown', onOutsideClick);
    };
  }, [open, selectedIndex]);

  const closeAndReturnFocus = () => {
    setOpen(false);
    window.requestAnimationFrame(() => triggerRef.current?.focus());
  };

  const handleListKeyDown = (e: React.KeyboardEvent<HTMLUListElement>) => {
    if (e.key === 'Escape') {
      e.preventDefault();
      closeAndReturnFocus();
    } else if (e.key === 'ArrowDown') {
      e.preventDefault();
      setActiveIndex((prev) => (prev + 1) % options.length);
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setActiveIndex((prev) => (prev - 1 + options.length) % options.length);
    } else if (e.key === 'Home') {
      e.preventDefault();
      setActiveIndex(0);
    } else if (e.key === 'End') {
      e.preventDefault();
      setActiveIndex(options.length - 1);
    } else if (e.key === 'Enter' || e.key === ' ') {
      e.preventDefault();
      const target = options[activeIndex];
      if (target) {
        onChange(target.value);
        closeAndReturnFocus();
      }
    } else if (e.key === 'Tab') {
      setOpen(false);
    }
  };

  const currentLabel = options[selectedIndex]?.label ?? '';
  const activeOptionId = `${listboxId}-opt-${activeIndex}`;

  return (
    <div ref={containerRef} className="relative">
      <button
        ref={triggerRef}
        type="button"
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? listboxId : undefined}
        aria-label={label}
        onClick={() => setOpen((prev) => !prev)}
        onKeyDown={(e) => {
          if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
            e.preventDefault();
            setOpen(true);
          }
        }}
        className="flex h-10 w-full items-center justify-between gap-2 rounded-[var(--radius-sm)] control-obsidian px-2.5 text-xs font-medium text-ink-secondary transition-colors duration-[var(--duration-fast)] hover:border-border-strong hover:text-ink sm:h-8 sm:w-auto"
      >
        <span className="truncate">{currentLabel}</span>
        <ChevronDown
          className={`h-3.5 w-3.5 shrink-0 text-ink-muted transition-transform duration-[var(--duration-fast)] ${
            open ? 'rotate-180' : ''
          }`}
          aria-hidden="true"
        />
      </button>

      {open ? (
        <ul
          ref={listRef}
          id={listboxId}
          role="listbox"
          tabIndex={0}
          aria-label={label}
          aria-activedescendant={activeOptionId}
          onKeyDown={handleListKeyDown}
          className={`absolute ${
            align === 'right' ? 'right-0 sm:right-auto sm:left-0' : 'left-0'
          } z-40 mt-1 min-w-[168px] rounded-[var(--radius-sm)] border border-border-strong bg-surface-raised py-1 shadow-xl focus:outline-none`}
        >
          {options.map((opt, idx) => {
            const selected = opt.value === value;
            const highlighted = idx === activeIndex;
            return (
              <li
                key={opt.value}
                id={`${listboxId}-opt-${idx}`}
                role="option"
                aria-selected={selected}
                onMouseEnter={() => setActiveIndex(idx)}
                onClick={() => {
                  onChange(opt.value);
                  closeAndReturnFocus();
                }}
                className={`flex cursor-pointer items-center justify-between gap-2 px-3 py-2 text-left text-xs transition-colors duration-[var(--duration-fast)] sm:py-1.5 ${
                  selected
                    ? 'bg-accent-subtle font-medium text-accent'
                    : highlighted
                      ? 'bg-surface-subtle text-ink'
                      : 'text-ink-secondary hover:bg-surface-subtle hover:text-ink'
                }`}
              >
                <span>{opt.label}</span>
                {selected ? <Check className="h-3.5 w-3.5 shrink-0" aria-hidden="true" /> : null}
              </li>
            );
          })}
        </ul>
      ) : null}
    </div>
  );
}

const STATUS_OPTIONS: Array<{ value: 'all' | EvidenceStatus; label: string }> = [
  { value: 'all', label: 'Estado' },
  { value: 'ready', label: 'Listo' },
  { value: 'processing', label: 'Procesando' },
  { value: 'pending', label: 'En cola' },
  { value: 'failed', label: 'Con error' },
];

const KIND_OPTIONS: Array<{ value: 'all' | EvidenceKind; label: string }> = [
  { value: 'all', label: 'Tipo' },
  { value: 'document', label: 'Documento' },
  { value: 'chat', label: 'Conversación' },
  { value: 'receipt', label: 'Recibo' },
  { value: 'photo', label: 'Fotografía' },
  { value: 'other', label: 'Archivo' },
];

export function FoliosPanel({
  folios,
  activeFolioId = null,
  uploading,
  onUpload,
  onTriggerUpload,
  onInspect,
  onRetry,
  onDelete,
  onNotify,
}: FoliosPanelProps) {
  const [query, setQuery] = useState('');
  const [statusFilter, setStatusFilter] = useState<'all' | EvidenceStatus>('all');
  const [kindFilter, setKindFilter] = useState<'all' | EvidenceKind>('all');
  const [isDragging, setIsDragging] = useState(false);
  const [confirmDeleteId, setConfirmDeleteId] = useState<string | null>(null);
  const [downloadingIds, setDownloadingIds] = useState<Set<string>>(() => new Set());
  const [busyIds, setBusyIds] = useState<Set<string>>(() => new Set());

  const filtered = useMemo(() => {
    const q = normalizeSearch(query);
    return folios
      .filter((f) => {
        if (statusFilter !== 'all' && f.status !== statusFilter) return false;
        if (kindFilter !== 'all' && f.kind !== kindFilter) return false;
        if (!q) return true;
        const hay = normalizeSearch(`${f.folio_code} ${f.file_name} ${f.transcription ?? ''}`);
        return hay.includes(q);
      })
      .sort((a, b) => a.folio_code.localeCompare(b.folio_code, undefined, { numeric: true }));
  }, [folios, kindFilter, query, statusFilter]);

  const setRowBusy = (id: string, busy: boolean) => {
    setBusyIds((prev) => {
      const next = new Set(prev);
      if (busy) next.add(id);
      else next.delete(id);
      return next;
    });
  };

  const handleDownload = async (folio: Folio) => {
    setDownloadingIds((prev) => new Set(prev).add(folio.id));
    try {
      await evidencesApi.download(folio);
    } catch (err) {
      onNotify(
        'dispute',
        err instanceof ApiError ? err.message : `No fue posible descargar ${folio.folio_code}.`,
      );
    } finally {
      setDownloadingIds((prev) => {
        const next = new Set(prev);
        next.delete(folio.id);
        return next;
      });
    }
  };

  const handleRetry = async (folioId: string) => {
    setRowBusy(folioId, true);
    try {
      await onRetry(folioId);
    } finally {
      setRowBusy(folioId, false);
    }
  };

  const handleDelete = async (folioId: string) => {
    setRowBusy(folioId, true);
    try {
      const ok = await onDelete(folioId);
      if (ok) setConfirmDeleteId(null);
    } finally {
      setRowBusy(folioId, false);
    }
  };

  const handleDropFiles = async (fileList: FileList | null) => {
    if (uploading || !fileList || fileList.length === 0) return;
    try {
      await onUpload(Array.from(fileList));
    } catch {
      // Errors are surfaced via workspace toast notification.
    }
  };

  return (
    <div
      className={`space-y-4 transition-colors duration-[var(--duration-fast)] ${
        isDragging ? 'bg-accent-subtle/40 ring-1 ring-accent ring-offset-4 ring-offset-canvas' : ''
      }`}
      onDragOver={(e) => {
        e.preventDefault();
        if (!uploading) setIsDragging(true);
      }}
      onDragLeave={(e) => {
        if (!e.currentTarget.contains(e.relatedTarget as Node)) {
          setIsDragging(false);
        }
      }}
      onDrop={(e) => {
        e.preventDefault();
        setIsDragging(false);
        void handleDropFiles(e.dataTransfer.files);
      }}
    >
      {folios.length > 0 ? (() => {
        const readyCount = folios.filter((f) => f.status === 'ready').length;
        const processingCount = folios.filter((f) => f.status === 'processing' || f.status === 'pending').length;
        const failedCount = folios.filter((f) => f.status === 'failed').length;
        const readyRatio = Math.round((readyCount / folios.length) * 100);
        const totalBytes = folios.reduce((acc, f) => acc + (f.size_bytes ?? 0), 0);
        return (
          <div className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-3 sm:flex-row sm:items-center sm:justify-between sm:px-5">
            <div className="min-w-0 shrink-0">
              <p className="label-micro">Archivo probatorio</p>
              <p className="mt-1 text-xs text-ink-secondary whitespace-nowrap tabular-nums">
                {folios.length} {folios.length === 1 ? 'folio incorporado' : 'folios incorporados'} · {formatFileSize(totalBytes)}
              </p>
            </div>
            <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs tabular-nums sm:flex-nowrap">
              <div className="flex items-center gap-2 whitespace-nowrap">
                <span className="text-ink-muted">Listos</span>
                <span className="font-code font-medium text-ink">
                  {readyCount}/{folios.length}
                </span>
                <span
                  aria-hidden="true"
                  className="hidden h-1.5 w-10 overflow-hidden rounded-full bg-surface-raised xl:inline-block"
                >
                  <span
                    className="block h-full rounded-full bg-ink transition-[width] duration-[var(--duration-normal)]"
                    style={{ width: `${readyRatio}%` }}
                  />
                </span>
              </div>
              {processingCount > 0 ? (
                <>
                  <span aria-hidden="true" className="hidden h-3 w-px bg-border-strong sm:inline-block" />
                  <div className="flex items-center gap-1.5 whitespace-nowrap">
                    <span className="text-ink-muted">Procesando</span>
                    <span className="font-code font-medium text-ink-secondary">{processingCount}</span>
                  </div>
                </>
              ) : null}
              {failedCount > 0 ? (
                <>
                  <span aria-hidden="true" className="hidden h-3 w-px bg-border-strong sm:inline-block" />
                  <div className="flex items-center gap-1.5 whitespace-nowrap">
                    <span className="text-ink-muted">Con error</span>
                    <span className="font-code font-medium text-ink">{failedCount}</span>
                  </div>
                </>
              ) : null}
            </div>
          </div>
        );
      })() : null}

      <div className="flex flex-col gap-2.5 sm:flex-row sm:items-center sm:justify-between">
        <div className="flex flex-1 flex-col gap-2 sm:flex-row sm:items-center">
          <label className="relative block flex-1 sm:max-w-xs">
            <Search
              className="pointer-events-none absolute top-1/2 left-2.5 h-3.5 w-3.5 -translate-y-1/2 text-ink-muted"
              aria-hidden="true"
            />
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Buscar folio…"
              aria-label="Buscar folios"
              className="control-obsidian h-10 w-full rounded-[var(--radius-md)] pr-3 pl-8 text-base text-ink placeholder:text-ink-muted focus:border-focus focus:outline-2 focus:outline-offset-0 focus:outline-focus sm:h-8 sm:text-xs"
            />
          </label>

          <div className="grid grid-cols-2 gap-2 sm:flex">
            <FilterDropdown
              label="Filtrar por estado"
              value={statusFilter}
              options={STATUS_OPTIONS}
              onChange={setStatusFilter}
            />
            <FilterDropdown
              label="Filtrar por tipo de evidencia"
              value={kindFilter}
              options={KIND_OPTIONS}
              align="right"
              onChange={setKindFilter}
            />
          </div>
        </div>

        <Button variant="primary" disabled={uploading} onClick={onTriggerUpload}>
          <Upload className="h-3.5 w-3.5" aria-hidden="true" />
          {uploading ? 'Subiendo…' : 'Subir evidencia'}
        </Button>
      </div>

      {folios.length === 0 ? (
        <div className="border-t border-border py-10">
          <h2 className="text-sm font-medium text-ink">Sube tus pruebas</h2>
          <p className="mt-1 text-sm text-ink-muted">
            Arrastra aquí el contrato, capturas o chats de WhatsApp, recibos, fotos o cartas. Leemos PDF, imágenes, Word y el .txt que exporta WhatsApp.
          </p>
        </div>
      ) : filtered.length === 0 ? (
        <p className="border-t border-border py-8 text-sm text-ink-muted">
          Sin coincidencias para estos filtros.
        </p>
      ) : (
        <div className="glass-panel overflow-hidden rounded-[var(--radius-lg)]">
          <div className="hidden md:block">
            <table className="w-full border-collapse text-left text-sm">
              <thead>
                <tr className="border-b border-border bg-surface-subtle/60 text-xs text-ink-muted">
                  <th className="w-[88px] py-3 pr-3 pl-4 font-medium">Folio</th>
                  <th className="py-3 pr-4 font-medium">Archivo</th>
                  <th className="w-[152px] py-3 pr-4 font-medium">Fecha</th>
                  <th className="w-[128px] py-3 pr-4 font-medium">Estado</th>
                  <th className="w-[96px] py-3 pr-4 text-right font-medium">
                    <span className="sr-only">Acciones</span>
                  </th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {filtered.map((folio) => {
                  const isBusy = busyIds.has(folio.id);
                  const isDownloading = downloadingIds.has(folio.id);
                  const isSelected = activeFolioId === folio.id;
                  return (
                    <tr
                      key={folio.id}
                      onClick={() => onInspect(folio.id)}
                      className={`cursor-pointer transition-colors duration-[var(--duration-fast)] ${
                        isSelected ? 'bg-surface' : 'hover:bg-surface/45'
                      }`}
                    >
                      <td className="py-3 pr-3 pl-4 tabular-nums">
                        <button
                          type="button"
                          onClick={(e) => {
                            e.stopPropagation();
                            onInspect(folio.id);
                          }}
                          className={`font-code rounded-[var(--radius-sm)] border px-1.5 py-0.5 text-[11px] font-medium transition-colors duration-[var(--duration-fast)] ${
                            isSelected
                              ? 'border-accent bg-accent-subtle text-accent'
                              : 'border-border-strong bg-surface-subtle text-ink hover:border-accent hover:text-accent'
                          }`}
                        >
                          {folio.folio_code}
                        </button>
                      </td>
                      <td className="max-w-[280px] py-3 pr-4">
                        <button
                          type="button"
                          onClick={(e) => {
                            e.stopPropagation();
                            onInspect(folio.id);
                          }}
                          className="block max-w-full truncate text-left text-[13.5px] leading-[1.4] font-medium text-ink transition-colors duration-[var(--duration-fast)] hover:text-accent"
                        >
                          {folio.file_name}
                        </button>
                        <span className="mt-0.5 block text-[11px] leading-4 text-ink-muted tabular-nums">
                          {EVIDENCE_KIND_LABELS[folio.kind]} · {formatFileSize(folio.size_bytes)}
                        </span>
                      </td>
                      <td className="py-3 pr-4 text-xs text-ink-secondary tabular-nums">
                        {formatDate(folio.extracted_date)}
                      </td>
                      <td className="py-3 pr-4">
                        <Badge tone={STATUS_TONE[folio.status]}>
                          {EVIDENCE_STATUS_LABELS[folio.status]}
                        </Badge>
                      </td>
                      <td
                        className="py-3 pr-4"
                        onClick={(e) => {
                          e.stopPropagation();
                        }}
                      >
                        <div className="flex items-center justify-end gap-1">
                          <Button
                            size="sm"
                            variant="ghost"
                            disabled={isDownloading}
                            onClick={() => void handleDownload(folio)}
                            aria-label={`Descargar ${folio.folio_code}`}
                            className="sm:w-7 sm:px-0"
                          >
                            <Download className="h-3.5 w-3.5" aria-hidden="true" />
                          </Button>
                          {folio.status === 'failed' ? (
                            <Button
                              size="sm"
                              variant="secondary"
                              disabled={isBusy}
                              onClick={() => void handleRetry(folio.id)}
                              aria-label={`Reintentar ${folio.folio_code}`}
                              className="sm:w-7 sm:px-0"
                            >
                              <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
                            </Button>
                          ) : null}
                          {confirmDeleteId === folio.id ? (
                            <>
                              <Button
                                size="sm"
                                variant="ghost"
                                disabled={isBusy}
                                onClick={() => setConfirmDeleteId(null)}
                              >
                                Cancelar
                              </Button>
                              <Button
                                size="sm"
                                variant="dispute"
                                disabled={isBusy}
                                onClick={() => void handleDelete(folio.id)}
                              >
                                Confirmar
                              </Button>
                            </>
                          ) : (
                            <Button
                              size="sm"
                              variant="ghost"
                              disabled={isBusy}
                              onClick={() => setConfirmDeleteId(folio.id)}
                              aria-label={`Eliminar ${folio.folio_code}`}
                              className="sm:w-7 sm:px-0"
                            >
                              <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                            </Button>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>

          <ul className="divide-y divide-border px-4 md:hidden">
            {filtered.map((folio) => {
              const isBusy = busyIds.has(folio.id);
              const isDownloading = downloadingIds.has(folio.id);
              return (
                <li key={folio.id} className="space-y-2 py-3.5">
                  <button
                    type="button"
                    onClick={() => onInspect(folio.id)}
                    className="block w-full text-left"
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-code rounded-[var(--radius-sm)] border border-border-strong bg-surface-subtle px-2 py-0.5 text-xs font-medium text-ink tabular-nums">
                        {folio.folio_code}
                      </span>
                      <Badge tone={STATUS_TONE[folio.status]}>
                        {EVIDENCE_STATUS_LABELS[folio.status]}
                      </Badge>
                    </div>
                    <p className="mt-1.5 truncate text-sm font-medium text-ink">
                      {folio.file_name}
                    </p>
                    <p className="mt-0.5 text-xs text-ink-muted tabular-nums">
                      {EVIDENCE_KIND_LABELS[folio.kind]} · {formatDate(folio.extracted_date)} ·{' '}
                      {formatFileSize(folio.size_bytes)}
                    </p>
                  </button>

                  <div className="flex flex-wrap items-center gap-1.5">
                    <Button
                      size="sm"
                      variant="ghost"
                      disabled={isDownloading}
                      onClick={() => void handleDownload(folio)}
                    >
                      <Download className="h-3.5 w-3.5" aria-hidden="true" />
                      {isDownloading ? 'Descargando…' : 'Descargar'}
                    </Button>
                    {folio.status === 'failed' ? (
                      <Button
                        size="sm"
                        variant="secondary"
                        disabled={isBusy}
                        onClick={() => void handleRetry(folio.id)}
                      >
                        <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
                        Reintentar
                      </Button>
                    ) : null}
                    {confirmDeleteId === folio.id ? (
                      <>
                        <Button
                          size="sm"
                          variant="ghost"
                          disabled={isBusy}
                          onClick={() => setConfirmDeleteId(null)}
                        >
                          Cancelar
                        </Button>
                        <Button
                          size="sm"
                          variant="dispute"
                          disabled={isBusy}
                          onClick={() => void handleDelete(folio.id)}
                        >
                          Confirmar borrado
                        </Button>
                      </>
                    ) : (
                      <Button
                        size="sm"
                        variant="ghost"
                        disabled={isBusy}
                        onClick={() => setConfirmDeleteId(folio.id)}
                      >
                        <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
                        Borrar
                      </Button>
                    )}
                  </div>
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </div>
  );
}
