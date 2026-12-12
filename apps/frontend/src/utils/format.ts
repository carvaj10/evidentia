import type {
  AgentName,
  AgentStatus,
  CaseStatus,
  ContradictionStatus,
  EvidenceKind,
  EvidenceStatus,
  FactStatus,
} from '../types/api';

const DATE_ONLY_RE = /^(\d{4})-(\d{2})-(\d{2})$/;

const dateFormatter = new Intl.DateTimeFormat('es-CO', {
  day: '2-digit',
  month: 'short',
  year: 'numeric',
});

const dateTimeFormatter = new Intl.DateTimeFormat('es-CO', {
  day: '2-digit',
  month: 'short',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
});

/**
 * Formats ISO dates without shifting YYYY-MM-DD backwards in negative UTC offsets (e.g. UTC-5).
 */
export function formatDate(iso: string | null | undefined): string {
  if (!iso) return 'Sin fecha';
  const trimmed = iso.trim();
  const match = DATE_ONLY_RE.exec(trimmed);
  const parsed = match
    ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]))
    : new Date(trimmed);
  if (Number.isNaN(parsed.getTime())) return iso;
  return dateFormatter.format(parsed);
}

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  const parsed = new Date(iso);
  if (Number.isNaN(parsed.getTime())) return iso;
  return dateTimeFormatter.format(parsed);
}

export function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function normalizeSearch(value: string): string {
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim();
}

export const CASE_STATUS_LABELS: Record<CaseStatus, string> = {
  open: 'Abierto',
  in_review: 'En revisión',
  ready_to_file: 'Listo para radicar',
  filed: 'Radicado',
};

export const EVIDENCE_STATUS_LABELS: Record<EvidenceStatus, string> = {
  pending: 'En cola',
  processing: 'Procesando',
  ready: 'Listo',
  failed: 'Con error',
};

export const EVIDENCE_KIND_LABELS: Record<EvidenceKind, string> = {
  photo: 'Fotografía',
  chat: 'Conversación',
  receipt: 'Recibo',
  document: 'Documento',
  other: 'Archivo',
};

export const FACT_STATUS_LABELS: Record<FactStatus, string> = {
  proposed: 'Propuesto',
  approved: 'Aprobado',
  rejected: 'Descartado',
};

export const CONTRADICTION_STATUS_LABELS: Record<ContradictionStatus, string> = {
  detected: 'Detectada',
  in_review: 'En revisión',
  resolved: 'Resuelta',
};

export const AGENT_LABELS: Record<AgentName, { title: string; role: string }> = {
  extractor: {
    title: 'Extractor',
    role: 'Transcribe y fecha cada folio',
  },
  cronista: {
    title: 'Cronista',
    role: 'Ordena los hechos citando su folio',
  },
  contradictor: {
    title: 'Contradictor',
    role: 'Compara folios y señala discrepancias',
  },
  redactor: {
    title: 'Redactor',
    role: 'Estructura el informe con los hechos aprobados',
  },
};

export const AGENT_STATUS_LABELS: Record<AgentStatus, string> = {
  idle: 'En espera',
  queued: 'En cola',
  running: 'En curso',
  completed: 'Completado',
  failed: 'Detenido por error',
};
