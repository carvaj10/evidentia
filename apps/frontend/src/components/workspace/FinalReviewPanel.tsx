import { CheckCircle2, ChevronRight, Circle, FileText, RefreshCw } from 'lucide-react';
import type { CaseTabKey, Contradiction, Fact, MissingEvidenceItem } from '../../types/api';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';

interface FinalReviewPanelProps {
  facts: Fact[];
  contradictions: Contradiction[];
  missingEvidences: MissingEvidenceItem[];
  isStale: boolean;
  runningAnalysis?: boolean;
  onRunAnalysis?: () => Promise<void>;
  onJumpToTab: (tab: CaseTabKey) => void;
  onOpenReport: () => void;
}

export function FinalReviewPanel({
  facts,
  contradictions,
  missingEvidences,
  isStale,
  runningAnalysis = false,
  onRunAnalysis,
  onJumpToTab,
  onOpenReport,
}: FinalReviewPanelProps) {
  const approvedFacts = facts.filter((f) => f.status === 'approved').length;
  const proposedFacts = facts.filter((f) => f.status === 'proposed').length;
  const openContradictions = contradictions.filter((c) => c.status !== 'resolved').length;
  const pendingMissing = missingEvidences.filter((m) => !m.resolved).length;

  const canOpenReport = approvedFacts > 0;

  const checks: Array<{
    key: string;
    ok: boolean;
    title: string;
    detail: string;
    actionLabel: string;
    target: CaseTabKey;
    onAction?: () => void;
    actionDisabled?: boolean;
  }> = [
    {
      key: 'analysis',
      ok: !isStale,
      title: 'Análisis actualizado',
      detail: isStale
        ? 'Se incorporaron o modificaron evidencias después del último análisis.'
        : 'El análisis refleja el estado vigente de todos los folios.',
      actionLabel: isStale
        ? runningAnalysis
          ? 'Actualizando…'
          : 'Actualizar análisis'
        : 'Agentes',
      target: 'agents',
      onAction: isStale && onRunAnalysis ? () => void onRunAnalysis() : undefined,
      actionDisabled: isStale && runningAnalysis,
    },
    {
      key: 'facts',
      ok: approvedFacts > 0 && proposedFacts === 0,
      title: 'Hechos aprobados',
      detail:
        approvedFacts === 0
          ? 'Ningún hecho aprobado todavía.'
          : proposedFacts > 0
            ? `${approvedFacts} aprobados · ${proposedFacts} pendientes de validación.`
            : `${approvedFacts} ${approvedFacts === 1 ? 'hecho aprobado' : 'hechos aprobados'} y listos para el informe.`,
      actionLabel: 'Hechos',
      target: 'facts',
    },
    {
      key: 'contradictions',
      ok: openContradictions === 0,
      title: 'Contradicciones',
      detail:
        openContradictions === 0
          ? contradictions.length === 0
            ? 'Sin discrepancias detectadas entre folios.'
            : `${contradictions.length} ${contradictions.length === 1 ? 'contradicción resuelta' : 'contradicciones resueltas'}.`
          : `${openContradictions} ${openContradictions === 1 ? 'contradicción sin resolver' : 'contradicciones sin resolver'}.`,
      actionLabel: 'Contradicciones',
      target: 'contradictions',
    },
    {
      key: 'missing',
      ok: pendingMissing === 0,
      title: 'Evidencia faltante',
      detail:
        pendingMissing === 0
          ? 'Documentación de soporte completa.'
          : `${pendingMissing} ${pendingMissing === 1 ? 'soporte pendiente' : 'soportes pendientes'} por incorporar.`,
      actionLabel: 'Faltantes',
      target: 'missing',
    },
  ];

  const readyCount = checks.filter((c) => c.ok).length;
  const readyRatio = Math.round((readyCount / checks.length) * 100);

  return (
    <div className="space-y-5">
      {/* Readiness telemetry header */}
      <div className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-3.5 sm:flex-row sm:items-center sm:justify-between sm:px-5">
        <div className="min-w-0">
          <h2 className="label-micro">Revisión final · verificación previa a radicación</h2>
          <p className="mt-1 text-xs text-ink-secondary tabular-nums">
            {readyCount} de {checks.length} criterios verificados antes de emitir el informe
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-4 text-xs tabular-nums">
          <div className="flex items-center gap-2 whitespace-nowrap">
            <span className="font-code font-medium text-ink">
              {readyCount}/{checks.length}
            </span>
            <span
              aria-hidden="true"
              className="hidden h-1.5 w-12 overflow-hidden rounded-full bg-surface-raised sm:inline-block"
            >
              <span
                className="block h-full rounded-full bg-ink transition-[width] duration-[var(--duration-normal)]"
                style={{ width: `${readyRatio}%` }}
              />
            </span>
          </div>

          <Button variant="primary" size="sm" disabled={!canOpenReport} onClick={onOpenReport}>
            <FileText className="h-3.5 w-3.5" aria-hidden="true" />
            Abrir informe de reclamación
          </Button>
        </div>
      </div>

      {/* Structured verification cards */}
      <ul className="space-y-3.5">
        {checks.map((item, idx) => (
          <li
            key={item.key}
            className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-4 transition-colors duration-[var(--duration-fast)] hover:border-border-strong sm:flex-row sm:items-center sm:justify-between sm:px-5"
          >
            <div className="flex min-w-0 items-start gap-3.5">
              <span
                aria-hidden="true"
                className={`mt-0.5 flex h-7 w-7 shrink-0 items-center justify-center rounded-full border ${
                  item.ok
                    ? 'border-border-strong bg-surface-raised text-ink'
                    : 'border-border bg-canvas/60 text-ink-muted'
                }`}
              >
                {item.ok ? (
                  <CheckCircle2 className="h-4 w-4" aria-hidden="true" />
                ) : (
                  <Circle className="h-3.5 w-3.5" aria-hidden="true" />
                )}
              </span>

              <div className="min-w-0 space-y-1">
                <div className="flex flex-wrap items-center gap-2.5">
                  <span className="font-code text-[11px] text-ink-muted tabular-nums">
                    0{idx + 1}
                  </span>
                  <p className="font-display text-[15px] font-semibold text-ink">{item.title}</p>
                  <Badge tone={item.ok ? 'verified' : 'neutral'}>
                    {item.ok ? 'Listo' : 'Pendiente'}
                  </Badge>
                </div>
                <p className="text-sm text-ink-secondary tabular-nums">{item.detail}</p>
              </div>
            </div>

            <button
              type="button"
              disabled={item.actionDisabled}
              onClick={() => (item.onAction ? item.onAction() : onJumpToTab(item.target))}
              className="control-obsidian inline-flex min-h-9 shrink-0 items-center gap-1.5 self-start rounded-[var(--radius-sm)] px-3 py-1.5 text-xs font-medium text-ink-secondary transition-colors duration-[var(--duration-fast)] hover:border-border-strong hover:text-ink disabled:cursor-not-allowed disabled:opacity-50 sm:min-h-0 sm:self-center"
            >
              {item.onAction ? (
                <RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />
              ) : null}
              {item.actionLabel}
              {!item.onAction ? (
                <ChevronRight className="h-3.5 w-3.5" aria-hidden="true" />
              ) : null}
            </button>
          </li>
        ))}
      </ul>
    </div>
  );
}
