import bg3dInspector from '../../assets/bg-3d-inspector.webp';
import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { ChevronLeft, ChevronRight, Download, RotateCcw, Trash2, X } from 'lucide-react';
import { ApiError, isSafeSameOriginUrl, resolveApiUrl } from '../../api/client';
import { useIsWideDesktop } from '../../hooks/useIsWideDesktop';
import { evidencesApi } from '../../api/endpoints';
import type { EvidenceStatus, Folio, FolioCitation } from '../../types/api';
import {
  EVIDENCE_KIND_LABELS,
  EVIDENCE_STATUS_LABELS,
  formatDate,
  formatDateTime,
  formatFileSize,
} from '../../utils/format';
import { Badge, type BadgeTone } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Drawer } from '../ui/Drawer';

interface FolioInspectorProps {
  folio: Folio | null;
  folios?: Folio[];
  highlightCitation: FolioCitation | null;
  onSelectFolio?: (folioId: string) => void;
  onEnsureTranscription?: (evidenceId: string) => Promise<void>;
  onClose: () => void;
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

function renderHighlightedText(
  text: string,
  citation: FolioCitation | null,
): { node: ReactNode; matched: boolean } {
  if (!citation) return { node: text, matched: false };

  let start = citation.char_start;
  let end = citation.char_end;
  const cleanedExcerpt = citation.excerpt?.replace(/\s*\(p\.\s*\d+\)\s*$/i, '').trim() ?? '';
  const excerptLower = cleanedExcerpt.toLowerCase();

  const sliceMatches =
    start !== null &&
    end !== null &&
    start >= 0 &&
    end > start &&
    end <= text.length &&
    (!excerptLower || text.slice(start, end).toLowerCase() === excerptLower);

  if (!sliceMatches) {
    const idx = excerptLower ? text.toLowerCase().indexOf(excerptLower) : -1;
    if (idx !== -1) {
      start = idx;
      end = idx + excerptLower.length;
    } else if (start === null || end === null || start < 0 || end <= start || end > text.length) {
      return { node: text, matched: false };
    }
  }
  if (start === null || end === null) return { node: text, matched: false };

  return {
    matched: true,
    node: (
      <>
        {text.slice(0, start)}
        <mark className="box-decoration-clone rounded-[3px] bg-cite-highlight px-1 py-[1px] text-ink shadow-[inset_0_-1.5px_0_var(--color-cite-highlight-border)]">
          {text.slice(start, end)}
        </mark>
        {text.slice(end)}
      </>
    ),
  };
}

export function FolioInspector({
  folio,
  folios = [],
  highlightCitation,
  onSelectFolio,
  onEnsureTranscription,
  onClose,
  onRetry,
  onDelete,
  onNotify,
}: FolioInspectorProps) {
  const [confirmDelete, setConfirmDelete] = useState(false);
  const [downloadingId, setDownloadingId] = useState<string | null>(null);
  const [retryingId, setRetryingId] = useState<string | null>(null);
  const [deletingId, setDeletingId] = useState<string | null>(null);
  const [imgError, setImgError] = useState(false);
  const isWideDesktop = useIsWideDesktop();
  const activeFolioIdRef = useRef<string | null>(null);
  activeFolioIdRef.current = folio?.id ?? null;

  const sortedFolios = useMemo(
    () =>
      [...folios].sort((a, b) =>
        a.folio_code.localeCompare(b.folio_code, undefined, { numeric: true }),
      ),
    [folios],
  );

  const currentIdx = folio ? sortedFolios.findIndex((f) => f.id === folio.id) : -1;
  const prevFolio = currentIdx > 0 ? sortedFolios[currentIdx - 1] : null;
  const nextFolio =
    currentIdx >= 0 && currentIdx < sortedFolios.length - 1 ? sortedFolios[currentIdx + 1] : null;

  useEffect(() => {
    setConfirmDelete(false);
    setImgError(false);
  }, [folio?.id]);

  useEffect(() => {
    if (!folio || folio.transcription !== null || folio.status !== 'ready') return;
    void onEnsureTranscription?.(folio.id);
  }, [folio?.id, folio?.transcription, folio?.status, onEnsureTranscription]);

  useEffect(() => {
    if (!folio || !isWideDesktop) return;
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.defaultPrevented || document.querySelector('[role="dialog"]')) return;
      if (e.key === 'Escape') {
        e.preventDefault();
        setConfirmDelete(false);
        onClose();
      }
    };
    document.addEventListener('keydown', handleKeyDown);
    return () => document.removeEventListener('keydown', handleKeyDown);
  }, [folio, isWideDesktop, onClose]);

  if (!folio) return null;

  const isImage = folio.mime_type.startsWith('image/');
  const isPdf = folio.mime_type === 'application/pdf';
  const downloading = downloadingId === folio.id;
  const retrying = retryingId === folio.id;
  const deleting = deletingId === folio.id;
  const resolvedPreviewUrl = folio.preview_url ? resolveApiUrl(folio.preview_url) : null;
  const highlighted = folio.transcription
    ? renderHighlightedText(folio.transcription, highlightCitation)
    : null;

  const handleClose = () => {
    setConfirmDelete(false);
    onClose();
  };

  const handleDownload = async () => {
    const targetFolio = folio;
    setDownloadingId(targetFolio.id);
    try {
      await evidencesApi.download(targetFolio);
    } catch (err) {
      onNotify(
        'dispute',
        err instanceof ApiError
          ? err.message
          : `No fue posible descargar ${targetFolio.folio_code}.`,
      );
    } finally {
      setDownloadingId((cur) => (cur === targetFolio.id ? null : cur));
    }
  };

  const handleRetry = async () => {
    const targetId = folio.id;
    setRetryingId(targetId);
    try {
      await onRetry(targetId);
    } finally {
      setRetryingId((cur) => (cur === targetId ? null : cur));
    }
  };

  const handleDelete = async () => {
    const targetId = folio.id;
    setDeletingId(targetId);
    try {
      const ok = await onDelete(targetId);
      if (ok && activeFolioIdRef.current === targetId) {
        handleClose();
      }
    } finally {
      setDeletingId((cur) => (cur === targetId ? null : cur));
    }
  };

  const body = (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border pb-3.5">
        <Badge tone={STATUS_TONE[folio.status]}>{EVIDENCE_STATUS_LABELS[folio.status]}</Badge>
        <div className="flex flex-wrap items-center gap-1.5">
          <Button
            size="sm"
            variant="secondary"
            disabled={downloading}
            onClick={() => void handleDownload()}
          >
            <Download className="h-3.5 w-3.5" aria-hidden="true" />
            {downloading ? 'Descargando…' : 'Descargar'}
          </Button>
          {folio.status === 'failed' ? (
            <Button
              size="sm"
              variant="secondary"
              disabled={retrying}
              onClick={() => void handleRetry()}
            >
              <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
              Reintentar
            </Button>
          ) : null}
          {confirmDelete ? (
            <>
              <Button
                size="sm"
                variant="ghost"
                disabled={deleting}
                onClick={() => setConfirmDelete(false)}
              >
                Cancelar
              </Button>
              <Button
                size="sm"
                variant="dispute"
                disabled={deleting}
                onClick={() => void handleDelete()}
              >
                {deleting ? 'Eliminando…' : 'Confirmar borrado'}
              </Button>
            </>
          ) : (
            <Button
              size="sm"
              variant="ghost"
              disabled={deleting}
              onClick={() => setConfirmDelete(true)}
            >
              <Trash2 className="h-3.5 w-3.5" aria-hidden="true" />
              Borrar
            </Button>
          )}
        </div>
      </div>

      <dl className="grid grid-cols-1 divide-y divide-border/70 overflow-hidden rounded-[var(--radius-md)] border border-border/80 bg-surface/60 text-xs sm:grid-cols-[auto_1fr] sm:divide-x sm:divide-y-0">
        <div className="px-3.5 py-2.5">
          <dt className="label-micro">Fecha</dt>
          <dd className="mt-1 text-[13px] font-medium whitespace-nowrap text-ink tabular-nums">
            {formatDate(folio.extracted_date)}
          </dd>
        </div>
        <div className="px-3.5 py-2.5">
          <dt className="label-micro">Incorporado</dt>
          <dd className="mt-1 text-[13px] font-medium whitespace-nowrap text-ink tabular-nums">
            {formatDateTime(folio.uploaded_at)}
          </dd>
        </div>
      </dl>

      {folio.status === 'failed' && folio.error_message ? (
        <div
          role="alert"
          className="rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-3 py-2 text-xs text-state-dispute"
        >
          {folio.error_message}
        </div>
      ) : null}

      {resolvedPreviewUrl && isSafeSameOriginUrl(resolvedPreviewUrl) && (isImage || isPdf) ? (
        <section className="space-y-2">
          <h3 className="text-xs font-medium text-ink-muted">Documento</h3>
          <div className="overflow-hidden rounded-[var(--radius-sm)] border border-border bg-canvas">
            {isImage ? (
              imgError ? (
                <p className="px-4 py-6 text-center text-xs text-ink-muted">
                  Usa Descargar para abrir el archivo original.
                </p>
              ) : (
                <img
                  src={resolvedPreviewUrl}
                  alt={`Documento ${folio.folio_code}`}
                  onError={() => setImgError(true)}
                  className="max-h-72 w-full object-contain"
                />
              )
            ) : (
              <iframe
                src={resolvedPreviewUrl}
                title={`Documento ${folio.folio_code}`}
                sandbox="allow-same-origin"
                referrerPolicy="no-referrer"
                className="h-72 w-full bg-paper"
              />
            )}
          </div>
        </section>
      ) : null}

      <section className="overflow-hidden rounded-[var(--radius-lg)] border border-border-strong/70 bg-canvas/80">
        <div className="flex items-center justify-between gap-2 border-b border-border/70 bg-surface/60 px-4 py-2.5">
          <h3 className="label-micro">Transcripción literal</h3>
          {highlighted?.matched ? (
            <span className="inline-flex items-center gap-1.5 rounded-full border border-border-strong bg-surface-subtle px-2 py-0.5 text-[10.5px] font-medium text-ink">
              <span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-ink" />
              Cita resaltada
            </span>
          ) : null}
        </div>
        <div className="p-4">
          {highlighted ? (
            <p className="font-doc max-w-[46ch] text-[14.5px] leading-[1.74] tracking-[0.005em] whitespace-pre-wrap text-pretty text-ink/95">
              {highlighted.node}
            </p>
          ) : (
            <p className="text-xs text-ink-muted">
              {folio.status === 'processing' || folio.status === 'pending'
                ? 'Procesando transcripción…'
                : 'Sin texto extraído.'}
            </p>
          )}
        </div>
      </section>
    </div>
  );

  if (isWideDesktop) {
    return (
      <aside
        aria-label={`Inspector de ${folio.folio_code}`}
        className="no-print sticky top-12 flex h-[calc(100dvh-3rem)] w-[420px] shrink-0 flex-col overflow-hidden border-l border-border bg-rail/92 backdrop-blur-md"
      >
        <div aria-hidden="true" className="pointer-events-none absolute inset-0 z-0 select-none overflow-hidden [mask-image:linear-gradient(to_top,black_0%,black_42%,transparent_84%)] [-webkit-mask-image:linear-gradient(to_top,black_0%,black_42%,transparent_84%)]">
          <img
            src={bg3dInspector}
            alt=""
            className="h-full w-full object-cover object-bottom opacity-40"
          />
        </div>
        <header className="relative z-10 flex min-h-[97px] items-start justify-between gap-3 border-b border-border px-5 py-5">
          <div className="min-w-0">
            <h2 className="flex min-w-0 items-center gap-2 text-sm font-medium text-ink tabular-nums">
              <span className="chip-folio chip-folio-active shrink-0 rounded-[var(--radius-sm)] px-2 py-0.5 text-[11px] leading-none font-medium">
                {folio.folio_code}
              </span>
              <span className="truncate">{folio.file_name}</span>
            </h2>
            <p className="mt-1 truncate text-xs text-ink-muted tabular-nums">
              {EVIDENCE_KIND_LABELS[folio.kind]} · {formatFileSize(folio.size_bytes)}
              {sortedFolios.length > 1 && currentIdx >= 0
                ? ` · ${currentIdx + 1}/${sortedFolios.length}`
                : ''}
            </p>
          </div>
          <div className="flex shrink-0 items-center gap-0.5">
            {onSelectFolio && sortedFolios.length > 1 ? (
              <>
                <button
                  type="button"
                  disabled={!prevFolio}
                  onClick={() => prevFolio && onSelectFolio(prevFolio.id)}
                  title={prevFolio ? `Anterior (${prevFolio.folio_code})` : 'Primer folio'}
                  aria-label="Folio anterior"
                  className="rounded-[var(--radius-sm)] p-1.5 text-ink-muted transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle hover:text-ink disabled:cursor-not-allowed disabled:opacity-30"
                >
                  <ChevronLeft className="h-4 w-4" aria-hidden="true" />
                </button>
                <button
                  type="button"
                  disabled={!nextFolio}
                  onClick={() => nextFolio && onSelectFolio(nextFolio.id)}
                  title={nextFolio ? `Siguiente (${nextFolio.folio_code})` : 'Último folio'}
                  aria-label="Folio siguiente"
                  className="rounded-[var(--radius-sm)] p-1.5 text-ink-muted transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle hover:text-ink disabled:cursor-not-allowed disabled:opacity-30"
                >
                  <ChevronRight className="h-4 w-4" aria-hidden="true" />
                </button>
              </>
            ) : null}
            <button
              type="button"
              onClick={handleClose}
              aria-label="Cerrar inspector"
              className="rounded-[var(--radius-sm)] p-1.5 text-ink-muted transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle hover:text-ink"
            >
              <X className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>
        </header>
        <div className="thin-scrollbar relative z-10 flex-1 overflow-y-auto px-5 py-4">{body}</div>
      </aside>
    );
  }

  return (
    <Drawer
      open={Boolean(folio)}
      title={`${folio.folio_code} · ${folio.file_name}`}
      subtitle={`${EVIDENCE_KIND_LABELS[folio.kind]} · ${formatFileSize(folio.size_bytes)}`}
      onClose={handleClose}
    >
      {body}
    </Drawer>
  );
}
