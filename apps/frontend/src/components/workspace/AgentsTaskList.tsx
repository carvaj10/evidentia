import { useMemo } from 'react';
import {
  AlertCircle,
  CheckCircle2,
  ChevronRight,
  Circle,
  Loader2,
  Play,
} from 'lucide-react';
import type { AgentStatus, AgentTask, CaseTabKey } from '../../types/api';
import { AGENT_LABELS, AGENT_STATUS_LABELS, formatDateTime } from '../../utils/format';
import { Badge, type BadgeTone } from '../ui/Badge';
import { Button } from '../ui/Button';

interface AgentsTaskListProps {
  agents: AgentTask[];
  lastRunAt: string | null;
  running: boolean;
  onRunAnalysis: () => Promise<void>;
  onNavigateTarget: (target: CaseTabKey | 'report') => void;
}

const STATUS_TONE: Record<AgentStatus, BadgeTone> = {
  idle: 'neutral',
  queued: 'neutral',
  running: 'review',
  completed: 'verified',
  failed: 'dispute',
};

const TARGET_LABEL: Record<CaseTabKey | 'report', string> = {
  folios: 'Documentos',
  facts: 'Qué pasó',
  contradictions: 'No cuadra',
  missing: 'Te falta',
  agents: 'Análisis con IA',
  review: 'Revisión',
  report: 'Informe',
};

function AgentStatusIcon({ status }: { status: AgentStatus }) {
  switch (status) {
    case 'completed':
      return <CheckCircle2 className="h-4 w-4 shrink-0 text-state-verified" aria-hidden="true" />;
    case 'running':
      return (
        <Loader2 className="h-4 w-4 shrink-0 animate-spin text-state-review" aria-hidden="true" />
      );
    case 'failed':
      return <AlertCircle className="h-4 w-4 shrink-0 text-state-dispute" aria-hidden="true" />;
    default:
      return <Circle className="h-4 w-4 shrink-0 text-ink-muted" aria-hidden="true" />;
  }
}

export function AgentsTaskList({
  agents,
  lastRunAt,
  running,
  onRunAnalysis,
  onNavigateTarget,
}: AgentsTaskListProps) {
  const completedCount = useMemo(
    () => agents.filter((a) => a.status === 'completed').length,
    [agents],
  );
  const progressRatio =
    agents.length > 0 ? Math.round((completedCount / agents.length) * 100) : 0;

  return (
    <div className="space-y-5">
      {/* Pipeline telemetry & execution bar */}
      <div className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-3.5 sm:flex-row sm:items-center sm:justify-between sm:px-5">
        <div className="min-w-0">
          <h2 className="label-micro">Agentes · cadena de análisis</h2>
          <p className="mt-1 text-xs text-ink-secondary tabular-nums">
            {lastRunAt ? `Última ejecución · ${formatDateTime(lastRunAt)}` : 'Sin ejecución registrada'}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-4 text-xs tabular-nums">
          <div className="flex items-center gap-2 whitespace-nowrap">
            <span className="text-ink-muted">Etapas</span>
            <span className="font-code font-medium text-ink">
              {completedCount}/{agents.length}
            </span>
            <span
              aria-hidden="true"
              className="hidden h-1.5 w-12 overflow-hidden rounded-full bg-surface-raised sm:inline-block"
            >
              <span
                className="block h-full rounded-full bg-ink transition-[width] duration-[var(--duration-normal)]"
                style={{ width: `${progressRatio}%` }}
              />
            </span>
          </div>

          <Button
            variant="primary"
            size="sm"
            disabled={running}
            onClick={() => void onRunAnalysis()}
          >
            <Play className="h-3.5 w-3.5" aria-hidden="true" />
            {running ? 'Ejecutando…' : 'Analizar mis pruebas con IA'}
          </Button>
        </div>
      </div>

      {/* Connected pipeline timeline */}
      <ol className="relative space-y-3.5 sm:pl-11">
        <span
          aria-hidden="true"
          className="pointer-events-none absolute top-5 bottom-5 left-[15px] hidden w-px bg-border-strong/75 sm:block"
        />

        {agents.map((task, idx) => {
          const meta = AGENT_LABELS[task.agent] ?? { title: task.agent, role: '' };
          const statusLabel = AGENT_STATUS_LABELS[task.status] ?? task.status;
          const tone = STATUS_TONE[task.status] ?? 'neutral';
          const targetLabel = TARGET_LABEL[task.output_target] ?? 'Abrir';
          const seqLabel = String(idx + 1).padStart(2, '0');
          const taskRatio =
            task.items_total > 0
              ? Math.min(100, Math.round((task.items_processed / task.items_total) * 100))
              : 0;

          return (
            <li key={task.agent} className="relative">
              <span
                aria-hidden="true"
                className={`font-code absolute top-4 -left-11 hidden h-[30px] w-[30px] items-center justify-center rounded-full text-[11px] font-medium ring-4 ring-canvas sm:flex ${
                  task.status === 'running'
                    ? 'bg-primary text-on-primary'
                    : 'border border-border-strong bg-surface-raised text-ink-secondary'
                }`}
              >
                {seqLabel}
              </span>

              <div className="glass-panel flex flex-col gap-3 rounded-[var(--radius-lg)] px-4 py-4 transition-colors duration-[var(--duration-fast)] hover:border-border-strong sm:flex-row sm:items-center sm:justify-between sm:px-5">
                <div className="min-w-0 flex-1 space-y-1.5">
                  <div className="flex flex-wrap items-center gap-2.5">
                    <span className="font-code text-[11px] text-ink-muted sm:hidden">
                      {seqLabel}
                    </span>
                    <AgentStatusIcon status={task.status} />
                    <span className="font-display text-[15px] font-semibold text-ink">
                      {meta.title}
                    </span>
                    <Badge tone={tone}>{statusLabel}</Badge>

                    {task.items_total > 0 ? (
                      <div className="flex items-center gap-2 text-xs tabular-nums">
                        <span className="font-code text-ink-muted">
                          {task.items_processed}/{task.items_total}
                        </span>
                        <span
                          aria-hidden="true"
                          className="hidden h-1 w-10 overflow-hidden rounded-full bg-surface-raised sm:inline-block"
                        >
                          <span
                            className="block h-full rounded-full bg-ink-secondary"
                            style={{ width: `${taskRatio}%` }}
                          />
                        </span>
                      </div>
                    ) : null}
                  </div>

                  {task.detail ? (
                    <p className="text-sm leading-[1.55] text-pretty text-ink-secondary">
                      {task.detail}
                    </p>
                  ) : null}
                </div>

                <div className="flex shrink-0 items-center justify-end">
                  <button
                    type="button"
                    onClick={() => onNavigateTarget(task.output_target)}
                    className="control-obsidian inline-flex min-h-9 items-center gap-1.5 rounded-[var(--radius-sm)] px-3 py-1.5 text-xs font-medium text-ink-secondary transition-colors duration-[var(--duration-fast)] hover:border-border-strong hover:text-ink sm:min-h-0"
                  >
                    <span className="tabular-nums">
                      {targetLabel}
                      {task.output_count > 0 ? ` (${task.output_count})` : ''}
                    </span>
                    <ChevronRight className="h-3.5 w-3.5" aria-hidden="true" />
                  </button>
                </div>
              </div>
            </li>
          );
        })}
      </ol>
    </div>
  );
}
