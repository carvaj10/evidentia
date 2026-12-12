import { useMemo, useState } from 'react';
import {
  Calendar,
  Check,
  CheckCircle2,
  FileText,
  GitCompareArrows,
  RotateCcw,
  Search,
  X,
} from 'lucide-react';
import type { Fact, FactStatus, FolioCitation } from '../../types/api';
import { FACT_STATUS_LABELS, formatDate, normalizeSearch } from '../../utils/format';
import { Badge, type BadgeTone } from '../ui/Badge';
import { Button } from '../ui/Button';

interface FactsPanelProps {
  facts: Fact[];
  activeFolioId?: string | null;
  busyFactIds?: ReadonlySet<string>;
  onSetStatus: (factId: string, status: FactStatus) => Promise<void>;
  onOpenCitation: (citation: FolioCitation) => void;
}

const STATUS_TONE: Record<FactStatus, BadgeTone> = {
  proposed: 'neutral',
  approved: 'verified',
  rejected: 'dispute',
};

type FactFilter = 'all' | FactStatus;

export function FactsPanel({
  facts,
  activeFolioId = null,
  busyFactIds,
  onSetStatus,
  onOpenCitation,
}: FactsPanelProps) {
  const [filter, setFilter] = useState<FactFilter>('all');
  const [query, setQuery] = useState('');

  const counts = useMemo(() => {
    let proposed = 0;
    let approved = 0;
    let rejected = 0;
    let supported = 0;
    let contested = 0;
    for (const f of facts) {
      if (f.status === 'proposed') proposed += 1;
      else if (f.status === 'approved') approved += 1;
      else rejected += 1;

      if (!f.confidence.unsourced && f.confidence.supporting_count > 0) {
        supported += 1;
      }
      if (f.confidence.contradicting_count > 0) {
        contested += 1;
      }
    }
    return { all: facts.length, proposed, approved, rejected, supported, contested };
  }, [facts]);

  const visibleFacts = useMemo(() => {
    const q = normalizeSearch(query);
    return facts.filter((f) => {
      if (filter !== 'all' && f.status !== filter) return false;
      if (!q) return true;
      const codes = f.citations.map((c) => c.folio_code).join(' ');
      return normalizeSearch(`${f.statement} ${codes}`).includes(q);
    });
  }, [facts, filter, query]);

  if (facts.length === 0) {
    return (
      <div className="glass-panel rounded-[var(--radius-lg)] px-6 py-10 text-center">
        <p className="label-micro">Cronología del expediente</p>
        <h2 className="mt-2 font-display text-base font-semibold text-ink">
          Sin hechos registrados
        </h2>
        <p className="mx-auto mt-1.5 max-w-md text-sm text-ink-muted">
          Sube folios y ejecuta el análisis para extraer y validar la línea cronológica de hechos.
        </p>
      </div>
    );
  }

  const approvedRatio = counts.all > 0 ? Math.round((counts.approved / counts.all) * 100) : 0;

  return (
    <div className="space-y-5">
      {/* Compact forensic telemetry bar */}
      <div className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-3 sm:flex-row sm:items-center sm:justify-between sm:px-5">
        <div className="min-w-0 shrink-0">
          <p className="label-micro">Cronología probatoria</p>
          <p className="mt-1 text-xs text-ink-secondary whitespace-nowrap tabular-nums">
            {counts.all} {counts.all === 1 ? 'hecho' : 'hechos'} · orden cronológico
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs tabular-nums sm:flex-nowrap">
          <div className="flex items-center gap-2 whitespace-nowrap">
            <span className="text-ink-muted">Aprobados</span>
            <span className="font-code font-medium text-ink">
              {counts.approved}/{counts.all}
            </span>
            <span
              aria-hidden="true"
              className="hidden h-1.5 w-10 overflow-hidden rounded-full bg-surface-raised xl:inline-block"
            >
              <span
                className="block h-full rounded-full bg-ink transition-[width] duration-[var(--duration-normal)]"
                style={{ width: `${approvedRatio}%` }}
              />
            </span>
          </div>

          <span aria-hidden="true" className="hidden h-3 w-px bg-border-strong sm:inline-block" />

          <div className="flex items-center gap-1.5 whitespace-nowrap">
            <span className="text-ink-muted">Respaldados</span>
            <span className="font-code font-medium text-ink">{counts.supported}</span>
          </div>

          <span aria-hidden="true" className="hidden h-3 w-px bg-border-strong sm:inline-block" />

          <div className="flex items-center gap-1.5 whitespace-nowrap">
            <span className="text-ink-muted">En disputa</span>
            <span
              className={`font-code font-medium ${
                counts.contested > 0 ? 'text-ink' : 'text-ink-secondary'
              }`}
            >
              {counts.contested}
            </span>
          </div>
        </div>
      </div>

      {/* Filter & search toolbar */}
      <div className="flex flex-col gap-2.5 sm:flex-row sm:items-center sm:justify-between">
        <div
          role="group"
          aria-label="Filtrar hechos por estado"
          className="control-obsidian no-scrollbar -mx-1 inline-flex max-w-full flex-nowrap items-center gap-0.5 overflow-x-auto rounded-[var(--radius-md)] p-1 sm:mx-0"
        >
          {(
            [
              ['all', 'Todos', counts.all],
              ['proposed', 'Propuestos', counts.proposed],
              ['approved', 'Aprobados', counts.approved],
              ['rejected', 'Descartados', counts.rejected],
            ] as Array<[FactFilter, string, number]>
          ).map(([key, label, count]) => {
            const active = filter === key;
            return (
              <button
                key={key}
                type="button"
                aria-pressed={active}
                onClick={() => setFilter(key)}
                className={`h-7 shrink-0 rounded-[var(--radius-sm)] px-2.5 text-xs whitespace-nowrap transition-colors duration-[var(--duration-fast)] tabular-nums ${
                  active
                    ? 'bg-surface-raised font-medium text-ink ring-1 ring-border-strong'
                    : 'text-ink-muted hover:bg-surface-subtle hover:text-ink'
                }`}
              >
                {label}{' '}
                <span className={`ml-1 font-code text-[11px] ${active ? 'text-ink-secondary' : 'text-ink-muted'}`}>
                  {count}
                </span>
              </button>
            );
          })}
        </div>

        <label className="relative block sm:w-56">
          <Search
            className="pointer-events-none absolute top-1/2 left-3 h-3.5 w-3.5 -translate-y-1/2 text-ink-muted"
            aria-hidden="true"
          />
          <input
            type="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Filtrar por hecho o folio…"
            aria-label="Filtrar hechos"
            className="control-obsidian h-9 w-full rounded-[var(--radius-md)] pr-3 pl-8.5 text-xs text-ink placeholder:text-ink-muted focus:border-focus focus:outline-2 focus:outline-offset-0 focus:outline-focus"
          />
        </label>
      </div>

      {visibleFacts.length === 0 ? (
        <div className="glass-panel rounded-[var(--radius-lg)] px-5 py-8 text-center">
          <p className="text-sm text-ink-muted">Sin resultados para este filtro.</p>
        </div>
      ) : (
        <ol className="relative space-y-4 sm:pl-11">
          {/* Architectural vertical timeline spine */}
          <span
            aria-hidden="true"
            className="pointer-events-none absolute top-5 bottom-5 left-[15px] hidden w-px bg-border-strong/75 sm:block"
          />

          {visibleFacts.map((fact, idx) => {
            const isBusy = busyFactIds?.has(fact.id) ?? false;
            const linkedToInspector =
              Boolean(activeFolioId) && fact.citations.some((c) => c.folio_id === activeFolioId);
            const seqLabel = String(idx + 1).padStart(2, '0');

            return (
              <li key={fact.id} className="relative">
                {/* Timeline node marker */}
                <span
                  aria-hidden="true"
                  className={`font-code absolute top-4 -left-11 hidden h-[30px] w-[30px] items-center justify-center rounded-full text-[11px] font-medium transition-colors duration-[var(--duration-fast)] ring-4 ring-canvas sm:flex ${
                    linkedToInspector
                      ? 'bg-primary text-on-primary'
                      : 'border border-border-strong bg-surface-raised text-ink-secondary'
                  }`}
                >
                  {seqLabel}
                </span>

                <article
                  className={`glass-panel overflow-hidden rounded-[var(--radius-lg)] transition-colors duration-[var(--duration-fast)] ${
                    linkedToInspector
                      ? 'border-border-strong ring-1 ring-accent/20'
                      : 'hover:border-border-strong'
                  }`}
                >
                  {/* Band 1: Card metadata header */}
                  <div className="flex flex-wrap items-center justify-between gap-2 border-b border-border/70 px-4 py-3 sm:px-5">
                    <div className="flex flex-wrap items-center gap-2.5 text-xs tabular-nums">
                      <span className="font-code text-[11px] text-ink-muted sm:hidden">
                        {seqLabel}
                      </span>
                      <span className="inline-flex items-center gap-1.5 font-medium text-ink-secondary">
                        <Calendar className="h-3.5 w-3.5 text-ink-muted" aria-hidden="true" />
                        {formatDate(fact.event_date)}
                      </span>
                      <span aria-hidden="true" className="h-3 w-px bg-border-strong" />
                      <Badge tone={STATUS_TONE[fact.status]}>
                        {FACT_STATUS_LABELS[fact.status]}
                      </Badge>
                    </div>

                    {linkedToInspector ? (
                      <span className="inline-flex items-center gap-1.5 rounded-full border border-border-strong bg-surface-subtle px-2.5 py-0.5 text-[11px] font-medium text-ink">
                        <span
                          aria-hidden="true"
                          className="h-1.5 w-1.5 rounded-full bg-ink"
                        />
                        En visor
                      </span>
                    ) : null}
                  </div>

                  {/* Band 2: Full-width editorial fact statement */}
                  <div className="px-4 py-4 sm:px-5">
                    <p className="text-[14.5px] leading-[1.65] font-normal text-pretty text-ink sm:text-[15px]">
                      {fact.statement}
                    </p>
                  </div>

                  {/* Band 3: Machined evidence & actions footer */}
                  <div className="flex flex-col gap-3 border-t border-border/70 bg-canvas/45 px-4 py-2.5 sm:flex-row sm:items-center sm:justify-between sm:px-5">
                    <div className="flex flex-wrap items-center gap-2 text-xs tabular-nums">
                      {fact.citations.map((citation, cIdx) => {
                        const isInspected = activeFolioId === citation.folio_id;
                        return (
                          <button
                            key={`${fact.id}-${citation.folio_id}-${cIdx}`}
                            type="button"
                            onClick={() => onOpenCitation(citation)}
                            className={`chip-folio inline-flex items-center gap-1.5 rounded-[var(--radius-sm)] px-2 py-1 text-[11px] font-medium transition-colors duration-[var(--duration-fast)] ${
                              isInspected
                                ? 'chip-folio-active'
                                : 'hover:border-accent hover:text-accent'
                            }`}
                            title={`Abrir ${citation.folio_code}`}
                          >
                            <FileText className="h-3 w-3 shrink-0 opacity-75" aria-hidden="true" />
                            {citation.folio_code}
                          </button>
                        );
                      })}

                      {fact.confidence.unsourced || fact.citations.length === 0 ? (
                        <span className="inline-flex items-center rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-2 py-0.5 text-[11px] font-medium text-ink">
                          Sin fuente
                        </span>
                      ) : (
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="inline-flex items-center gap-1 text-xs text-ink-secondary">
                            <CheckCircle2
                              className="h-3.5 w-3.5 text-ink-muted"
                              aria-hidden="true"
                            />
                            {fact.confidence.supporting_count}{' '}
                            {fact.confidence.supporting_count === 1 ? 'respalda' : 'respaldan'}
                          </span>

                          {fact.confidence.contradicting_count > 0 ? (
                            <span className="inline-flex items-center gap-1 rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-2 py-0.5 text-[11px] font-medium text-ink">
                              <GitCompareArrows className="h-3 w-3" aria-hidden="true" />
                              {fact.confidence.contradicting_count}{' '}
                              {fact.confidence.contradicting_count === 1
                                ? 'contradice'
                                : 'contradicen'}
                            </span>
                          ) : (
                            <span className="text-xs text-ink-muted">
                              · 0 contradicen
                            </span>
                          )}
                        </div>
                      )}
                    </div>

                    <div className="flex shrink-0 flex-wrap items-center gap-1.5 sm:justify-end">
                      {fact.status !== 'approved' ? (
                        <Button
                          size="sm"
                          variant="primary"
                          disabled={isBusy}
                          onClick={() => void onSetStatus(fact.id, 'approved')}
                        >
                          <Check className="h-3.5 w-3.5" aria-hidden="true" />
                          Aprobar
                        </Button>
                      ) : null}

                      {fact.status !== 'rejected' ? (
                        <Button
                          size="sm"
                          variant="ghost"
                          disabled={isBusy}
                          onClick={() => void onSetStatus(fact.id, 'rejected')}
                        >
                          <X className="h-3.5 w-3.5" aria-hidden="true" />
                          Descartar
                        </Button>
                      ) : null}

                      {fact.status !== 'proposed' ? (
                        <Button
                          size="sm"
                          variant="ghost"
                          disabled={isBusy}
                          onClick={() => void onSetStatus(fact.id, 'proposed')}
                          title="Devolver a Propuesto"
                        >
                          <RotateCcw className="h-3.5 w-3.5" aria-hidden="true" />
                          Propuesto
                        </Button>
                      ) : null}
                    </div>
                  </div>
                </article>
              </li>
            );
          })}
        </ol>
      )}
    </div>
  );
}
