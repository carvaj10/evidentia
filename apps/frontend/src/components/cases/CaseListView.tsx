import bg3dPedestal from '../../assets/bg-3d-pedestal.webp';
import emblem3dSeal from '../../assets/emblem-3d-seal.webp';
import { useMemo, useState } from 'react';
import { ChevronRight, Plus, Search } from 'lucide-react';
import type { CaseStatus, CaseSummary } from '../../types/api';
import { CASE_STATUS_LABELS, formatDate, normalizeSearch } from '../../utils/format';
import { Badge, type BadgeTone } from '../ui/Badge';
import { Button } from '../ui/Button';

interface CaseListViewProps {
  cases: CaseSummary[];
  loading: boolean;
  error: string | null;
  onRetry: () => void;
  onCreateCase: () => void;
  onOpenCase: (caseId: string) => void;
}

const STATUS_TONE: Record<CaseStatus, BadgeTone> = {
  open: 'neutral',
  in_review: 'review',
  ready_to_file: 'verified',
  filed: 'verified',
};

type CaseStatusFilter = 'all' | CaseStatus;

export function CaseListView({
  cases,
  loading,
  error,
  onRetry,
  onCreateCase,
  onOpenCase,
}: CaseListViewProps) {
  const [query, setQuery] = useState('');
  const [statusFilter, setStatusFilter] = useState<CaseStatusFilter>('all');

  const counts = useMemo(() => {
    let open = 0;
    let in_review = 0;
    let ready_to_file = 0;
    let filed = 0;
    for (const c of cases) {
      if (c.status === 'open') open += 1;
      else if (c.status === 'in_review') in_review += 1;
      else if (c.status === 'ready_to_file') ready_to_file += 1;
      else filed += 1;
    }
    return { all: cases.length, open, in_review, ready_to_file, filed };
  }, [cases]);

  const filtered = useMemo(() => {
    const q = normalizeSearch(query);
    return cases.filter((c) => {
      if (statusFilter !== 'all' && c.status !== statusFilter) return false;
      if (!q) return true;
      const text = normalizeSearch(
        `${c.title} ${c.counterparty ?? ''} ${c.reference_number ?? ''}`,
      );
      return text.includes(q);
    });
  }, [cases, query, statusFilter]);

  if (loading) {
    return (
      <div className="space-y-4" aria-busy="true" aria-label="Cargando casos">
        <div className="h-8 w-40 rounded-[var(--radius-sm)] bg-surface-raised" />
        <div className="h-14 border-t border-b border-border bg-surface" />
        <div className="h-14 border-b border-border bg-surface" />
      </div>
    );
  }

  if (error) {
    return (
      <section
        role="alert"
        className="max-w-lg rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-4 py-4"
      >
        <h1 className="text-base font-semibold text-ink">No fue posible cargar tus casos</h1>
        <p className="mt-1 text-sm text-ink-secondary">{error}</p>
        <div className="mt-4">
          <Button variant="secondary" size="sm" onClick={onRetry}>
            Reintentar
          </Button>
        </div>
      </section>
    );
  }

  if (cases.length === 0) {
    return (
      <section className="glass-panel-elevated relative mx-auto mt-10 flex max-w-[420px] flex-col items-center overflow-hidden rounded-2xl px-8 py-11 text-center">
        <div
          aria-hidden="true"
          className="pointer-events-none absolute inset-x-0 bottom-0 z-0 h-44 select-none opacity-45 [mask-image:radial-gradient(ellipse_at_bottom,black_0%,transparent_72%)] [-webkit-mask-image:radial-gradient(ellipse_at_bottom,black_0%,transparent_72%)]"
        >
          <img src={bg3dPedestal} alt="" className="h-full w-full object-cover object-bottom" />
        </div>
        <div className="relative z-10 mb-5 overflow-hidden rounded-xl border border-border-strong/80 bg-canvas shadow-[0_14px_36px_rgba(0,0,0,0.7)]">
          <img
            src={emblem3dSeal}
            alt=""
            aria-hidden="true"
            className="block h-16 w-16 scale-[1.28] object-cover"
          />
        </div>
        <p className="label-micro relative z-10 mb-2">Expedientes · Evidentia</p>
        <h1 className="font-display text-platinum relative z-10 text-[24px] font-semibold leading-[1.2]">
          Aún no tienes casos
        </h1>
        <p className="relative z-10 mt-2.5 max-w-[34ch] text-sm leading-relaxed text-ink-secondary">
          Crea tu primer expediente para incorporar folios, contrastar pruebas y emitir informes.
        </p>
        <div className="relative z-10 mt-6">
          <Button variant="primary" onClick={onCreateCase}>
            <Plus className="h-4 w-4" aria-hidden="true" />
            Nuevo caso
          </Button>
        </div>
        <div className="relative z-10 mt-7 flex flex-wrap items-center justify-center gap-x-3 gap-y-1 border-t border-border/70 pt-4 text-[11px] text-ink-muted tabular-nums">
          <span><span className="font-code text-ink-secondary">01</span> Folios</span>
          <span aria-hidden="true">·</span>
          <span><span className="font-code text-ink-secondary">02</span> Hechos</span>
          <span aria-hidden="true">·</span>
          <span><span className="font-code text-ink-secondary">03</span> Informe PDF</span>
        </div>
      </section>
    );
  }

  return (
    <section aria-labelledby="cases-heading" className="space-y-6">
      <div className="flex flex-col gap-3 border-b border-border pb-5 sm:flex-row sm:items-center sm:justify-between">
        <h1
          id="cases-heading"
          className="font-display text-platinum text-[24px] font-semibold"
        >
          Expedientes
        </h1>

        <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
          <label className="relative block sm:w-60">
            <Search
              className="pointer-events-none absolute top-1/2 left-2.5 h-3.5 w-3.5 -translate-y-1/2 text-ink-muted"
              aria-hidden="true"
            />
            <input
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Buscar…"
              aria-label="Filtrar casos"
              className="control-obsidian h-9 w-full rounded-[var(--radius-md)] pr-3 pl-8 text-xs text-ink placeholder:text-ink-muted focus:border-focus focus:outline-2 focus:outline-offset-0 focus:outline-focus"
            />
          </label>
          <Button variant="primary" onClick={onCreateCase}>
            <Plus className="h-3.5 w-3.5" aria-hidden="true" />
            Nuevo caso
          </Button>
        </div>
      </div>

      <div
        role="group"
        aria-label="Filtrar casos por estado"
        className="control-obsidian inline-flex flex-wrap items-center gap-0.5 rounded-[var(--radius-md)] p-1"
      >
        {(
          [
            ['all', 'Todos', counts.all],
            ['open', 'Abiertos', counts.open],
            ['in_review', 'En revisión', counts.in_review],
            ['ready_to_file', 'Listos', counts.ready_to_file],
          ] as Array<[CaseStatusFilter, string, number]>
        ).map(([key, label, count]) => {
          const active = statusFilter === key;
          return (
            <button
              key={key}
              type="button"
              aria-pressed={active}
              onClick={() => setStatusFilter(key)}
              className={`rounded-[var(--radius-sm)] px-2.5 py-1 text-xs whitespace-nowrap transition-colors duration-[var(--duration-fast)] tabular-nums ${
                active
                  ? 'bg-surface-raised font-medium text-ink'
                  : 'text-ink-muted hover:bg-surface-subtle hover:text-ink'
              }`}
            >
              {label} <span className={`ml-1 ${active ? 'text-ink-secondary' : 'text-ink-muted'}`}>{count}</span>
            </button>
          );
        })}
      </div>

      {filtered.length === 0 ? (
        <p className="border-t border-border py-8 text-sm text-ink-muted">
          Sin coincidencias para estos filtros.
        </p>
      ) : (
        <div className="glass-panel overflow-hidden rounded-[var(--radius-lg)]">
          <div className="hidden md:block">
            <table className="w-full border-collapse text-left text-sm">
              <thead>
                <tr className="border-b border-border bg-surface-subtle/60 text-xs text-ink-muted">
                  <th className="py-3 pr-4 pl-5 font-medium">Expediente</th>
                  <th className="py-3 pr-4 font-medium">Referencia</th>
                  <th className="py-3 pr-4 font-medium">Estado</th>
                  <th className="py-3 pr-4 font-medium">Avance</th>
                  <th className="py-3 pr-5 text-right font-medium">Actualizado</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {filtered.map((item) => (
                  <tr
                    key={item.id}
                    onClick={() => onOpenCase(item.id)}
                    className="group cursor-pointer transition-colors duration-[var(--duration-fast)] hover:bg-surface"
                  >
                    <td className="py-3.5 pr-4 pl-5">
                      <button
                        type="button"
                        onClick={(e) => {
                          e.stopPropagation();
                          onOpenCase(item.id);
                        }}
                        className="block max-w-[46ch] truncate text-left text-sm leading-[1.4] font-medium text-ink transition-colors duration-[var(--duration-fast)] group-hover:text-accent"
                      >
                        {item.title}
                      </button>
                      {item.counterparty ? (
                        <p className="mt-0.5 text-xs text-ink-muted">{item.counterparty}</p>
                      ) : null}
                    </td>
                    <td className="font-code py-3.5 pr-4 text-xs text-ink-secondary tabular-nums">
                      {item.reference_number ?? '—'}
                    </td>
                    <td className="py-3.5 pr-4">
                      <Badge tone={STATUS_TONE[item.status]}>
                        {CASE_STATUS_LABELS[item.status]}
                      </Badge>
                    </td>
                    <td className="py-3.5 pr-4 text-xs text-ink-secondary tabular-nums">
                      {item.folio_count} folios · {item.approved_facts_count}/{item.total_facts_count}{' '}
                      hechos
                    </td>
                    <td className="py-3.5 pr-5 text-right text-xs text-ink-muted tabular-nums">
                      <span className="inline-flex items-center justify-end gap-1.5">
                        <span>{formatDate(item.updated_at)}</span>
                        <ChevronRight
                          className="h-3.5 w-3.5 text-ink-muted transition-transform duration-[var(--duration-fast)] group-hover:translate-x-0.5 group-hover:text-accent"
                          aria-hidden="true"
                        />
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <ul className="divide-y divide-border md:hidden">
            {filtered.map((item) => (
              <li key={item.id}>
                <button
                  type="button"
                  onClick={() => onOpenCase(item.id)}
                  className="flex w-full items-start justify-between gap-4 py-3.5 text-left transition-colors duration-[var(--duration-fast)] hover:bg-surface"
                >
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-x-2.5 gap-y-1">
                      <span className="truncate text-sm font-medium text-ink">{item.title}</span>
                      <Badge tone={STATUS_TONE[item.status]}>
                        {CASE_STATUS_LABELS[item.status]}
                      </Badge>
                    </div>
                    <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-0.5 text-xs text-ink-muted tabular-nums">
                      {item.counterparty ? (
                        <span className="text-ink-secondary">{item.counterparty}</span>
                      ) : null}
                      <span>{item.folio_count} folios</span>
                      <span>
                        {item.approved_facts_count}/{item.total_facts_count} hechos
                      </span>
                    </div>
                  </div>
                  <ChevronRight className="mt-1 h-4 w-4 shrink-0 text-ink-muted" aria-hidden="true" />
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
}
