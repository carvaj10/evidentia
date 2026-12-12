import { useMemo, useState } from 'react';
import { Check, FileText, GitCompareArrows, RotateCcw, Scale } from 'lucide-react';
import type { Contradiction, ContradictionStatus, FolioCitation } from '../../types/api';
import { CONTRADICTION_STATUS_LABELS } from '../../utils/format';
import { Badge, type BadgeTone } from '../ui/Badge';
import { Button } from '../ui/Button';

interface ContradictionsPanelProps {
  contradictions: Contradiction[];
  onUpdateStatus: (
    contradictionId: string,
    status: ContradictionStatus,
    note?: string,
  ) => Promise<boolean>;
  onOpenCitation: (citation: FolioCitation) => void;
}

const STATUS_TONE: Record<ContradictionStatus, BadgeTone> = {
  detected: 'dispute',
  in_review: 'review',
  resolved: 'verified',
};

export function ContradictionsPanel({
  contradictions,
  onUpdateStatus,
  onOpenCitation,
}: ContradictionsPanelProps) {
  const [notesById, setNotesById] = useState<Record<string, string>>({});
  const [busyIds, setBusyIds] = useState<Set<string>>(() => new Set());

  const stats = useMemo(() => {
    let detected = 0;
    let inReview = 0;
    let resolved = 0;
    for (const c of contradictions) {
      if (c.status === 'detected') detected += 1;
      else if (c.status === 'in_review') inReview += 1;
      else resolved += 1;
    }
    return { total: contradictions.length, detected, inReview, resolved };
  }, [contradictions]);

  if (contradictions.length === 0) {
    return (
      <div className="glass-panel rounded-[var(--radius-lg)] px-6 py-10 text-center">
        <p className="label-micro">Contraste probatorio</p>
        <h2 className="mt-2 font-display text-base font-semibold text-ink">Sin contradicciones</h2>
        <p className="mx-auto mt-1.5 max-w-md text-sm text-ink-muted">
          Las discrepancias entre folios aparecerán aquí para compararlas lado a lado.
        </p>
      </div>
    );
  }

  const handleTransition = async (item: Contradiction, nextStatus: ContradictionStatus) => {
    setBusyIds((prev) => new Set(prev).add(item.id));
    try {
      const note = notesById[item.id] ?? item.resolution_note ?? undefined;
      const ok = await onUpdateStatus(item.id, nextStatus, note);
      if (ok) {
        setNotesById((prev) => {
          if (!(item.id in prev)) return prev;
          const next = { ...prev };
          delete next[item.id];
          return next;
        });
      }
    } finally {
      setBusyIds((prev) => {
        const next = new Set(prev);
        next.delete(item.id);
        return next;
      });
    }
  };

  const resolvedRatio = stats.total > 0 ? Math.round((stats.resolved / stats.total) * 100) : 0;

  return (
    <div className="space-y-5">
      {/* Forensic telemetry bar */}
      <div className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-3 sm:flex-row sm:items-center sm:justify-between sm:px-5">
        <div className="min-w-0 shrink-0">
          <p className="label-micro">Contraste probatorio</p>
          <p className="mt-1 text-xs text-ink-secondary whitespace-nowrap tabular-nums">
            {stats.total}{' '}
            {stats.total === 1 ? 'discrepancia detectada' : 'discrepancias detectadas'} · cotejo A
            vs B
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs tabular-nums sm:flex-nowrap">
          <div className="flex items-center gap-2 whitespace-nowrap">
            <span className="text-ink-muted">Resueltas</span>
            <span className="font-code font-medium text-ink">
              {stats.resolved}/{stats.total}
            </span>
            <span
              aria-hidden="true"
              className="hidden h-1.5 w-10 overflow-hidden rounded-full bg-surface-raised xl:inline-block"
            >
              <span
                className="block h-full rounded-full bg-ink transition-[width] duration-[var(--duration-normal)]"
                style={{ width: `${resolvedRatio}%` }}
              />
            </span>
          </div>

          <span aria-hidden="true" className="hidden h-3 w-px bg-border-strong sm:inline-block" />

          <div className="flex items-center gap-1.5 whitespace-nowrap">
            <span className="text-ink-muted">Abiertas</span>
            <span className="font-code font-medium text-ink">{stats.detected}</span>
          </div>

          <span aria-hidden="true" className="hidden h-3 w-px bg-border-strong sm:inline-block" />

          <div className="flex items-center gap-1.5 whitespace-nowrap">
            <span className="text-ink-muted">En revisión</span>
            <span className="font-code font-medium text-ink-secondary">{stats.inReview}</span>
          </div>
        </div>
      </div>

      {/* Structured 3-band dispute cards */}
      <div className="space-y-4">
        {contradictions.map((item, idx) => {
          const hasDraftNote = item.id in notesById;
          const noteValue = hasDraftNote ? notesById[item.id] : (item.resolution_note ?? '');
          const noteModified = hasDraftNote && noteValue !== (item.resolution_note ?? '');
          const isBusy = busyIds.has(item.id);
          const codeLabel = `C-${String(idx + 1).padStart(2, '0')}`;

          return (
            <article
              key={item.id}
              className="glass-panel overflow-hidden rounded-[var(--radius-lg)] transition-colors duration-[var(--duration-fast)] hover:border-border-strong"
            >
              {/* Band 1: Dispute Header */}
              <header className="flex flex-wrap items-center justify-between gap-2.5 border-b border-border/70 px-4 py-3 sm:px-5">
                <div className="flex flex-wrap items-center gap-2.5 text-xs tabular-nums">
                  <span className="font-code inline-flex items-center gap-1.5 font-medium text-ink-secondary">
                    <GitCompareArrows className="h-3.5 w-3.5 text-ink-muted" aria-hidden="true" />
                    {codeLabel}
                  </span>
                  <span aria-hidden="true" className="h-3 w-px bg-border-strong" />
                  <Badge tone={STATUS_TONE[item.status]}>
                    {CONTRADICTION_STATUS_LABELS[item.status]}
                  </Badge>
                </div>

                <div className="flex items-center gap-1.5 text-[11px] tabular-nums">
                  <span className="font-code rounded-[var(--radius-sm)] border border-border-strong bg-surface-subtle px-1.5 py-0.5 text-ink">
                    {item.side_a.folio_code}
                  </span>
                  <span className="label-micro px-0.5">vs</span>
                  <span className="font-code rounded-[var(--radius-sm)] border border-border-strong bg-surface-subtle px-1.5 py-0.5 text-ink">
                    {item.side_b.folio_code}
                  </span>
                </div>
              </header>

              {/* Band 2: Summary + Side-by-side comparison */}
              <div className="space-y-4 px-4 py-4 sm:px-5">
                <div className="space-y-1.5">
                  <h3 className="font-display text-[17px] font-semibold tracking-[-0.02em] leading-[1.3] text-balance text-ink">
                    {item.summary}
                  </h3>
                  <p className="max-w-[72ch] text-sm leading-[1.6] text-pretty text-ink-secondary">
                    {item.difference}
                  </p>
                </div>

                <div className="relative grid grid-cols-1 gap-3 md:grid-cols-2">
                  {(
                    [
                      ['A', item.side_a],
                      ['B', item.side_b],
                    ] as const
                  ).map(([label, side]) => (
                    <div
                      key={label}
                      className="flex flex-col rounded-[var(--radius-md)] border border-border-strong/65 bg-canvas/55 p-4"
                    >
                      <div className="flex items-center justify-between gap-2 border-b border-border/60 pb-2.5">
                        <span className="inline-flex items-center gap-1.5 label-micro">
                          <Scale className="h-3 w-3 text-ink-muted" aria-hidden="true" />
                          Versión {label}
                        </span>
                        <button
                          type="button"
                          onClick={() =>
                            onOpenCitation({
                              folio_id: side.folio_id,
                              folio_code: side.folio_code,
                              excerpt: side.excerpt,
                              char_start: side.char_start,
                              char_end: side.char_end,
                            })
                          }
                          aria-label={`Abrir folio ${side.folio_code}`}
                          className="chip-folio inline-flex items-center gap-1.5 rounded-[var(--radius-sm)] px-2 py-0.5 text-[11px] font-medium transition-colors duration-[var(--duration-fast)] hover:border-accent hover:text-accent"
                        >
                          <FileText className="h-3 w-3 opacity-75" aria-hidden="true" />
                          {side.folio_code}
                        </button>
                      </div>

                      <p className="mt-3 mb-3 text-sm leading-[1.6] text-pretty text-ink tabular-nums">
                        {side.claim}
                      </p>

                      {side.excerpt ? (
                        <blockquote className="font-doc mt-auto border-l-2 border-border-strong pl-3 text-[13.5px] leading-[1.6] text-pretty text-ink-secondary tabular-nums">
                          «{side.excerpt}»
                        </blockquote>
                      ) : null}
                    </div>
                  ))}
                </div>
              </div>

              {/* Band 3: Resolution note & actions footer */}
              <div className="space-y-3 border-t border-border/70 bg-canvas/45 px-4 py-3.5 sm:px-5">
                <div className="space-y-1.5">
                  <label
                    htmlFor={`note-${item.id}`}
                    className="label-micro block"
                  >
                    Nota de resolución
                  </label>
                  <textarea
                    id={`note-${item.id}`}
                    rows={2}
                    value={noteValue}
                    aria-label={`Nota de resolución: ${item.summary}`}
                    onChange={(e) =>
                      setNotesById((prev) => ({ ...prev, [item.id]: e.target.value }))
                    }
                    placeholder="Nota de resolución…"
                    className="control-obsidian w-full resize-none rounded-[var(--radius-md)] px-3 py-2 text-sm text-ink placeholder:text-ink-muted focus:border-focus focus:outline-2 focus:outline-offset-0 focus:outline-focus"
                  />
                </div>

                <div className="flex flex-wrap items-center justify-end gap-2">
                  {item.status === 'detected' ? (
                    <Button
                      size="sm"
                      variant="secondary"
                      disabled={isBusy}
                      onClick={() => void handleTransition(item, 'in_review')}
                    >
                      Pasar a revisión
                    </Button>
                  ) : null}

                  {item.status !== 'resolved' ? (
                    <Button
                      size="sm"
                      variant="primary"
                      disabled={isBusy}
                      onClick={() => void handleTransition(item, 'resolved')}
                    >
                      <Check className="h-3.5 w-3.5" aria-hidden="true" />
                      Marcar como resuelta
                    </Button>
                  ) : (
                    <>
                      {noteModified ? (
                        <Button
                          size="sm"
                          variant="secondary"
                          disabled={isBusy}
                          onClick={() => void handleTransition(item, 'resolved')}
                        >
                          Guardar nota
                        </Button>
                      ) : null}
                      <Button
                        size="sm"
                        variant="ghost"
                        disabled={isBusy}
                        onClick={() => void handleTransition(item, 'in_review')}
                      >
                        <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
                        Reabrir
                      </Button>
                    </>
                  )}
                </div>
              </div>
            </article>
          );
        })}
      </div>
    </div>
  );
}
