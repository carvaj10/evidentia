import { useState } from 'react';
import { ArrowRight, FileText } from 'lucide-react';
import type { CaseOverview, CaseTabKey } from '../../types/api';
import { Button } from '../ui/Button';

interface CaseOverviewCardProps {
  overview: CaseOverview;
  factsCount: number;
  contradictionsCount: number;
  missingCount: number;
  onTabChange: (tab: CaseTabKey) => void;
  onOpenReport: () => void;
}

const firstSentences = (text: string, n: number) => {
  const parts = text.replace(/\s+/g, ' ').trim().match(/[^.!?]+[.!?]+/g) ?? [text];
  return parts.slice(0, n).join(' ').trim();
};

const verdictFor = (confidence: number | null) => {
  if (confidence === null) return 'Este es el resultado del análisis de tus pruebas';
  if (confidence >= 0.75) return 'Tus pruebas respaldan bien el caso';
  if (confidence >= 0.5) return 'Tus pruebas respaldan el caso, con puntos por reforzar';
  return 'Tus pruebas todavía no alcanzan para sostener el caso';
};

/** First thing a person sees once the agents finish: the verdict in plain words and what to do next. */
export function CaseOverviewCard({
  overview,
  factsCount,
  contradictionsCount,
  missingCount,
  onTabChange,
  onOpenReport,
}: CaseOverviewCardProps) {
  const [expanded, setExpanded] = useState(false);
  const pct = overview.confidence === null ? null : Math.round(overview.confidence * 100);
  const short = firstSentences(overview.summary, 2);
  const canExpand = short.length < overview.summary.trim().length;

  const stats: Array<{ tab: CaseTabKey; value: number; label: string; tone: string }> = [
    { tab: 'contradictions', value: contradictionsCount, label: 'cosas no cuadran', tone: 'text-state-dispute' },
    { tab: 'facts', value: factsCount, label: 'hechos con prueba', tone: 'text-platinum' },
    { tab: 'missing', value: missingCount, label: 'pruebas te faltan', tone: 'text-state-warning' },
  ];

  return (
    <section
      aria-labelledby="overview-title"
      className="mb-6 rounded-[var(--radius-md,12px)] border border-border-strong bg-surface/80 p-5 sm:p-6"
    >
      <div className="flex flex-col gap-5 sm:flex-row sm:items-start">
        {pct !== null ? (
          <div
            className="relative grid size-24 shrink-0 place-items-center rounded-full"
            style={{
              background: `conic-gradient(var(--color-state-verified, #4ade80) ${pct * 3.6}deg, rgba(255,255,255,0.08) 0deg)`,
            }}
            role="img"
            aria-label={`Confianza del análisis: ${pct}%`}
          >
            <div className="grid size-[80px] place-items-center rounded-full bg-canvas">
              <span className="font-display text-[26px] font-semibold text-platinum tabular-nums">{pct}%</span>
            </div>
          </div>
        ) : null}

        <div className="min-w-0 flex-1">
          <p className="text-xs text-ink-muted">Resultado del análisis</p>
          <h2 id="overview-title" className="mt-1 font-display text-[20px] font-semibold leading-snug text-platinum text-balance">
            {verdictFor(overview.confidence)}
          </h2>
          <p className="mt-2 text-[15px] leading-relaxed text-ink-secondary">
            {expanded ? overview.summary : short}
          </p>
          {canExpand ? (
            <button
              type="button"
              onClick={() => setExpanded((v) => !v)}
              className="mt-1 text-sm text-ink-muted underline underline-offset-4 hover:text-platinum"
            >
              {expanded ? 'Ver menos' : 'Leer el resumen completo'}
            </button>
          ) : null}
        </div>
      </div>

      <div className="mt-5 grid grid-cols-3 gap-2">
        {stats.map((s) => (
          <button
            key={s.tab}
            type="button"
            onClick={() => onTabChange(s.tab)}
            className="rounded-[var(--radius-sm)] border border-border bg-canvas/60 px-3 py-3 text-left transition-colors hover:border-border-strong"
          >
            <span className={`block font-display text-[26px] font-semibold tabular-nums ${s.tone}`}>{s.value}</span>
            <span className="block text-xs text-ink-secondary">{s.label}</span>
          </button>
        ))}
      </div>

      {overview.next_step ? (
        <div className="mt-4 rounded-[var(--radius-sm)] border border-border bg-canvas/60 p-4">
          <p className="text-xs text-ink-muted">Qué te recomendamos hacer ahora</p>
          <p className="mt-1 text-[15px] leading-relaxed text-platinum">{firstSentences(overview.next_step, 2)}</p>
          <div className="mt-3 flex flex-wrap gap-2">
            <Button size="sm" variant="primary" onClick={onOpenReport}>
              <FileText className="h-3.5 w-3.5" aria-hidden="true" />
              Ver el informe listo para enviar
            </Button>
            <Button size="sm" variant="ghost" onClick={() => onTabChange('contradictions')}>
              Ver lo que no cuadra
              <ArrowRight className="h-3.5 w-3.5" aria-hidden="true" />
            </Button>
          </div>
        </div>
      ) : null}
    </section>
  );
}
