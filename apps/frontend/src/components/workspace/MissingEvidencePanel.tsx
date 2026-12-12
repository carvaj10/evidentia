import { useMemo } from 'react';
import {
  CheckCircle2,
  FileQuestion,
  FileText,
  Image as ImageIcon,
  MessageSquare,
  Receipt,
  Upload,
} from 'lucide-react';
import emblem3dSeal from '../../assets/emblem-3d-seal.webp';
import type { EvidenceKind, MissingEvidenceItem } from '../../types/api';
import { EVIDENCE_KIND_LABELS } from '../../utils/format';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';

interface MissingEvidencePanelProps {
  items: MissingEvidenceItem[];
  onUploadEvidence: () => void;
}

function KindIcon({ kind }: { kind: EvidenceKind }) {
  switch (kind) {
    case 'receipt':
      return <Receipt className="h-4 w-4" strokeWidth={1.65} aria-hidden="true" />;
    case 'chat':
      return <MessageSquare className="h-4 w-4" strokeWidth={1.65} aria-hidden="true" />;
    case 'photo':
      return <ImageIcon className="h-4 w-4" strokeWidth={1.65} aria-hidden="true" />;
    case 'document':
      return <FileText className="h-4 w-4" strokeWidth={1.65} aria-hidden="true" />;
    default:
      return <FileQuestion className="h-4 w-4" strokeWidth={1.65} aria-hidden="true" />;
  }
}

export function MissingEvidencePanel({ items, onUploadEvidence }: MissingEvidencePanelProps) {
  const stats = useMemo(() => {
    let resolved = 0;
    let pending = 0;
    for (const item of items) {
      if (item.resolved) resolved += 1;
      else pending += 1;
    }
    return { total: items.length, resolved, pending };
  }, [items]);

  if (items.length === 0) {
    return (
      <div className="glass-panel flex items-start gap-4 rounded-[var(--radius-lg)] p-6">
        <div className="shrink-0 overflow-hidden rounded-lg border border-border-strong/70 bg-canvas">
          <img
            src={emblem3dSeal}
            alt=""
            aria-hidden="true"
            className="block h-10 w-10 scale-[1.08] object-cover"
          />
        </div>
        <div>
          <p className="label-micro">Brechas probatorias</p>
          <h2 className="mt-1 font-display text-sm font-semibold text-ink">
            Sin vacíos probatorios reportados
          </h2>
          <p className="mt-1 max-w-xl text-sm text-ink-secondary">
            No hay solicitudes pendientes de evidencia adicional para los hechos analizados.
          </p>
        </div>
      </div>
    );
  }

  const coverageRatio = stats.total > 0 ? Math.round((stats.resolved / stats.total) * 100) : 0;

  return (
    <div className="space-y-5">
      {/* Forensic telemetry bar */}
      <div className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-3 sm:flex-row sm:items-center sm:justify-between sm:px-5">
        <div className="min-w-0 shrink-0">
          <p className="label-micro">Brechas probatorias</p>
          <p className="mt-1 text-xs text-ink-secondary whitespace-nowrap tabular-nums">
            {stats.total}{' '}
            {stats.total === 1 ? 'soporte sugerido' : 'soportes sugeridos'} para fortalecer el
            expediente
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs tabular-nums sm:flex-nowrap">
          <div className="flex items-center gap-2 whitespace-nowrap">
            <span className="text-ink-muted">Cubiertas</span>
            <span className="font-code font-medium text-ink">
              {stats.resolved}/{stats.total}
            </span>
            <span
              aria-hidden="true"
              className="hidden h-1.5 w-10 overflow-hidden rounded-full bg-surface-raised xl:inline-block"
            >
              <span
                className="block h-full rounded-full bg-ink transition-[width] duration-[var(--duration-normal)]"
                style={{ width: `${coverageRatio}%` }}
              />
            </span>
          </div>

          <span aria-hidden="true" className="hidden h-3 w-px bg-border-strong sm:inline-block" />

          <div className="flex items-center gap-1.5 whitespace-nowrap">
            <span className="text-ink-muted">Pendientes</span>
            <span className="font-code font-medium text-ink">{stats.pending}</span>
          </div>
        </div>
      </div>

      {/* Structured 2-band missing evidence cards */}
      <ul className="space-y-4">
        {items.map((item, idx) => {
          const codeLabel = `M-${String(idx + 1).padStart(2, '0')}`;
          const kindLabel = EVIDENCE_KIND_LABELS[item.suggested_kind];

          return (
            <li
              key={item.id}
              className="glass-panel overflow-hidden rounded-[var(--radius-lg)] transition-colors duration-[var(--duration-fast)] hover:border-border-strong"
            >
              {/* Header band */}
              <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border/70 px-4 py-3 sm:px-5">
                <div className="flex flex-wrap items-center gap-2.5 text-xs tabular-nums">
                  <span className="font-code font-medium text-ink-secondary">{codeLabel}</span>
                  <span aria-hidden="true" className="h-3 w-px bg-border-strong" />
                  <Badge tone={item.resolved ? 'verified' : 'review'}>
                    {item.resolved ? 'Aportada' : 'Pendiente'}
                  </Badge>
                </div>

                <span className="inline-flex items-center gap-1.5 rounded-[var(--radius-sm)] border border-border-strong bg-surface-subtle px-2 py-0.5 text-[11px] font-medium text-ink-secondary">
                  <KindIcon kind={item.suggested_kind} />
                  {kindLabel}
                </span>
              </div>

              {/* Body band */}
              <div className="px-4 py-4 sm:px-5">
                <h3 className="font-display text-[15.5px] font-semibold leading-[1.35] text-ink">
                  {item.title}
                </h3>
                <p className="mt-1.5 max-w-[70ch] text-sm leading-[1.6] text-pretty text-ink-secondary">
                  {item.reason}
                </p>
              </div>

              {/* Action footer band */}
              <div className="flex flex-wrap items-center justify-between gap-3 border-t border-border/70 bg-canvas/45 px-4 py-2.5 sm:px-5">
                <span className="text-xs text-ink-muted tabular-nums">
                  {item.related_fact_ids.length > 0
                    ? `Vinculado a ${item.related_fact_ids.length} ${
                        item.related_fact_ids.length === 1 ? 'hecho' : 'hechos'
                      }`
                    : `Formato sugerido: ${kindLabel}`}
                </span>

                {item.resolved ? (
                  <span className="inline-flex items-center gap-1.5 text-xs font-medium text-state-verified">
                    <CheckCircle2 className="h-4 w-4" aria-hidden="true" />
                    Aportada
                  </span>
                ) : (
                  <Button size="sm" variant="primary" onClick={onUploadEvidence}>
                    <Upload className="h-3.5 w-3.5" aria-hidden="true" />
                    Subir folio
                  </Button>
                )}
              </div>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
