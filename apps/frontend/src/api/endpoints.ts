import type {
  AgentStatus,
  AgentTask,
  AnalysisResponse,
  CaseDetail,
  CaseMember,
  CaseStatus,
  CaseSummary,
  ClaimReport,
  ClaimReportSection,
  Contradiction,
  ContradictionStatus,
  CreateCasePayload,
  EvidenceKind,
  EvidenceStatus,
  Fact,
  FactStatus,
  Folio,
  FolioCitation,
  InviteMemberPayload,
  MissingEvidenceItem,
  UpdateCasePayload,
  UserProfile,
} from '../types/api';
import { ApiError, apiRequest, downloadBinaryFile } from './client';
import { resolveErrorMessage } from './errorCatalog';

type RawRecord = Record<string, unknown>;

interface BackendCitation {
  source?: 'evidence' | 'description' | string;
  evidence_id?: string | null;
  folio_id?: string | null;
  folio_code?: string;
  page?: number | null;
  quote?: string;
  excerpt?: string;
  char_start?: number | null;
  char_end?: number | null;
}

interface BackendFinding {
  id?: string;
  title?: string;
  detail?: string;
  description?: string;
  statement?: string;
  severity?: string;
  status?: FactStatus;
  citations?: BackendCitation[];
}

interface BackendContradiction {
  id?: string;
  summary?: string;
  title?: string;
  explanation?: string;
  difference?: string;
  description?: string;
  statement_a?: string | { text?: string; claim?: string; quote?: string; evidence_id?: string; page?: number };
  statement_b?: string | { text?: string; claim?: string; quote?: string; evidence_id?: string; page?: number };
  citations?: BackendCitation[];
  status?: ContradictionStatus;
  resolution_note?: string | null;
  updated_at?: string;
}

interface BackendTimelineEvent {
  id?: string;
  timestamp?: string | null;
  date?: string | null;
  event_date?: string | null;
  detail?: string;
  description?: string;
  summary?: string;
  statement?: string;
  title?: string;
  status?: FactStatus;
  citations?: BackendCitation[];
}

interface BackendGap {
  id?: string;
  title?: string;
  detail?: string;
  description?: string;
  reason?: string;
  suggestion?: string;
  suggested_kind?: EvidenceKind;
}

interface BackendAnalysisItem {
  id?: string;
  scope?: 'document' | 'case' | string;
  agent?: string;
  agent_name?: string;
  evidence_id?: string | null;
  stale?: boolean;
  is_stale?: boolean;
  summary?: string | null;
  confidence?: number | null;
  findings?: BackendFinding[];
  contradictions?: BackendContradiction[];
  timeline?: BackendTimelineEvent[];
  gaps?: Array<BackendGap | string>;
  citations?: BackendCitation[];
  updated_at?: string | null;
  created_at?: string | null;
}

interface BackendLatestRun {
  id?: string;
  status?: 'queued' | 'running' | 'completed' | 'failed' | string;
  step?: 'documents' | 'case' | string | null;
  documents_analyzed?: number;
  documents_processed?: number;
  documents_total?: number;
  processed_count?: number;
  total_count?: number;
  failure_code?: string | null;
  stale?: boolean;
  started_at?: string | null;
  completed_at?: string | null;
  updated_at?: string | null;
}

interface BackendAnalysesPayload {
  latest_run?: BackendLatestRun | null;
  items?: BackendAnalysisItem[];
}

interface LocalReviewStore {
  facts: Record<string, { status: FactStatus; reviewed_at: string }>;
  contradictions: Record<
    string,
    { status: ContradictionStatus; resolution_note: string | null; updated_at: string }
  >;
}

const RUN_ACTIVE_WINDOW_MS = 30 * 60 * 1000;

// Cache synthesized reporter/negotiator sections per case for reportApi fallback when backend has no /report yet
const cachedReporterSections = new Map<string, ClaimReportSection[]>();
// Cache folio code lookup per case so citations map evidence_id -> F-01
const cachedFolioCodes = new Map<string, Map<string, string>>();

function readLocalReviewStore(caseId: string): LocalReviewStore {
  try {
    const raw = window.localStorage.getItem(`evidentia:review:${caseId}`);
    if (!raw) return { facts: {}, contradictions: {} };
    const parsed = JSON.parse(raw) as Partial<LocalReviewStore>;
    return {
      facts: parsed.facts && typeof parsed.facts === 'object' ? parsed.facts : {},
      contradictions:
        parsed.contradictions && typeof parsed.contradictions === 'object'
          ? parsed.contradictions
          : {},
    };
  } catch {
    return { facts: {}, contradictions: {} };
  }
}

function writeLocalReviewStore(caseId: string, store: LocalReviewStore): void {
  try {
    window.localStorage.setItem(`evidentia:review:${caseId}`, JSON.stringify(store));
  } catch {
    // Ignore storage quota / private mode errors
  }
}

function asString(value: unknown, fallback = ''): string {
  return typeof value === 'string' ? value : fallback;
}

function asNullableString(value: unknown): string | null {
  return typeof value === 'string' && value.trim().length > 0 ? value : null;
}

function asNumber(value: unknown, fallback = 0): number {
  return typeof value === 'number' && Number.isFinite(value) ? value : fallback;
}

function normalizeUserProfile(raw: RawRecord): UserProfile {
  const email = asString(raw.email);
  const fullName =
    asString(raw.full_name) ||
    asString(raw.name) ||
    asString(raw.display_name) ||
    (email.includes('@') ? email.split('@')[0] ?? 'Usuario' : 'Usuario');
  return {
    id: asString(raw.id, email || 'current-user'),
    email,
    full_name: fullName,
    avatar_url: asNullableString(raw.avatar_url ?? raw.picture_url ?? raw.picture),
  };
}

function normalizeCaseStatus(raw: unknown): CaseStatus {
  const status = asString(raw).toLowerCase();
  if (status === 'in_review' || status === 'ready_to_file' || status === 'filed' || status === 'open') {
    return status;
  }
  return 'open';
}

function normalizeCaseSummary(raw: RawRecord): CaseSummary {
  const now = new Date().toISOString();
  return {
    id: asString(raw.id),
    title: asString(raw.title, 'Caso sin título'),
    counterparty: asNullableString(raw.counterparty),
    reference_number: asNullableString(raw.reference_number),
    description: asNullableString(raw.description),
    status: normalizeCaseStatus(raw.status),
    folio_count: asNumber(raw.folio_count ?? raw.evidences_count ?? raw.evidence_count, 0),
    approved_facts_count: asNumber(raw.approved_facts_count, 0),
    total_facts_count: asNumber(raw.total_facts_count, 0),
    open_contradictions_count: asNumber(raw.open_contradictions_count, 0),
    updated_at: asString(raw.updated_at ?? raw.created_at, now),
    created_at: asString(raw.created_at ?? raw.updated_at, now),
  };
}

function normalizeCaseDetail(raw: RawRecord, extraMembers?: CaseMember[]): CaseDetail {
  const summary = normalizeCaseSummary(raw);
  const rawMembers = Array.isArray(raw.members) ? raw.members : [];
  const members: CaseMember[] =
    rawMembers.length > 0
      ? rawMembers.map((m, idx) => {
          const rec = (m && typeof m === 'object' ? m : {}) as RawRecord;
          return {
            id: asString(rec.id, `member-${idx + 1}`),
            email: asString(rec.email),
            full_name: asNullableString(rec.full_name ?? rec.name),
            role: rec.role === 'owner' ? 'owner' : 'collaborator',
            status: rec.status === 'invited' ? 'invited' : 'active',
          };
        })
      : (extraMembers ?? []);
  return {
    ...summary,
    members,
  };
}

function normalizeEvidenceStatus(raw: unknown): EvidenceStatus {
  const s = asString(raw).toLowerCase();
  if (s === 'ready' || s === 'processed' || s === 'completed') return 'ready';
  if (s === 'processing' || s === 'extracting' || s === 'queued') return 'processing';
  if (s === 'failed' || s === 'error') return 'failed';
  return 'pending';
}

function inferEvidenceKind(
  rawKind: unknown,
  rawType: unknown,
  mimeType: string,
  fileName: string,
): EvidenceKind {
  if (
    rawKind === 'photo' ||
    rawKind === 'chat' ||
    rawKind === 'receipt' ||
    rawKind === 'document' ||
    rawKind === 'other'
  ) {
    return rawKind;
  }
  const backendType = asString(rawType).toLowerCase();
  if (backendType === 'whatsapp' || backendType === 'chat') return 'chat';
  if (backendType === 'image' || backendType === 'photo') return 'photo';
  if (backendType === 'receipt') return 'receipt';
  if (backendType === 'pdf' || backendType === 'document') return 'document';

  const lowerMime = mimeType.toLowerCase();
  const lowerName = fileName.toLowerCase();
  if (lowerName.includes('chat') || lowerName.includes('whatsapp') || lowerName.includes('mensaje')) {
    return 'chat';
  }
  if (
    lowerName.includes('recibo') ||
    lowerName.includes('factura') ||
    lowerName.includes('comprobante') ||
    lowerName.includes('pago') ||
    lowerName.includes('transferencia')
  ) {
    return 'receipt';
  }
  if (lowerMime.startsWith('image/')) return 'photo';
  if (lowerMime.includes('pdf') || lowerMime.includes('word') || lowerMime.includes('text')) {
    return 'document';
  }
  return 'other';
}

function extractTranscriptionFromRaw(raw: RawRecord): string | null {
  const direct = asNullableString(raw.transcription ?? raw.extracted_text ?? raw.text_content);
  if (direct) return direct;
  if (Array.isArray(raw.pages) && raw.pages.length > 0) {
    const joined = raw.pages
      .map((p) => {
        if (typeof p === 'string') return p;
        if (p && typeof p === 'object') {
          const rec = p as RawRecord;
          return asString(rec.text ?? rec.content ?? rec.extracted_text);
        }
        return '';
      })
      .filter(Boolean)
      .join('\n\n');
    if (joined.trim().length > 0) return joined;
  }
  return null;
}

export function normalizeFolio(caseId: string, raw: RawRecord, index: number): Folio {
  const id = asString(raw.id);
  const fileName = asString(
    raw.file_name ?? raw.filename ?? raw.original_file_name ?? raw.name,
    `folio-${index + 1}`,
  );
  const mimeType = asString(raw.mime_type ?? raw.content_type, 'application/octet-stream');
  const folioCode = asString(raw.folio_code, `F-${String(index + 1).padStart(2, '0')}`);
  // Real backend serves binary file content at /evidences/{id}/content (not /evidences/{id}, which is JSON)
  const downloadUrl =
    asString(raw.download_url) ||
    `/api/cases/${encodeURIComponent(caseId)}/evidences/${encodeURIComponent(id)}/content`;
  const rawErrorCode = asNullableString(raw.error_code ?? raw.failure_code);
  const rawErrorMsg = asNullableString(raw.error_message ?? raw.failure_message);

  return {
    id,
    case_id: asString(raw.case_id, caseId),
    folio_code: folioCode,
    file_name: fileName,
    mime_type: mimeType,
    size_bytes: asNumber(raw.size_bytes ?? raw.file_size ?? raw.size, 0),
    kind: inferEvidenceKind(raw.kind, raw.type, mimeType, fileName),
    status: normalizeEvidenceStatus(raw.status),
    extracted_date: asNullableString(raw.extracted_date ?? raw.document_date),
    transcription: extractTranscriptionFromRaw(raw),
    error_code: rawErrorCode,
    error_message:
      rawErrorMsg ?? (rawErrorCode ? resolveErrorMessage(rawErrorCode, undefined) : null),
    preview_url: asNullableString(raw.preview_url),
    download_url: downloadUrl,
    uploaded_at: asString(raw.uploaded_at ?? raw.created_at, new Date().toISOString()),
  };
}

function resolveFolioCode(
  caseId: string,
  evidenceId: string,
  explicitCode?: string,
  source?: string,
): string {
  if (source === 'description') return 'Descripción';
  if (explicitCode) return explicitCode;
  if (!evidenceId) return 'Descripción';
  const map = cachedFolioCodes.get(caseId);
  if (map?.has(evidenceId)) return map.get(evidenceId)!;
  if (map && map.size > 0) return 'Evidencia eliminada';
  return `F-${evidenceId.slice(0, 4).toUpperCase()}`;
}

function normalizeCitations(caseId: string, rawCitations?: BackendCitation[]): FolioCitation[] {
  if (!Array.isArray(rawCitations)) return [];
  return rawCitations
    .filter((c) => c && typeof c === 'object')
    .map((c) => {
      const isDescription = c.source === 'description';
      const folioId = isDescription ? '' : asString(c.folio_id ?? c.evidence_id);
      const code = resolveFolioCode(caseId, folioId, c.folio_code, c.source);
      const baseQuote = asString(c.excerpt ?? c.quote).trim();
      const pageSuffix =
        typeof c.page === 'number' && c.page > 0 && !baseQuote.includes(`p. ${c.page}`)
          ? ` (p. ${c.page})`
          : '';
      return {
        folio_id: folioId,
        folio_code: code,
        excerpt: `${baseQuote}${pageSuffix}`.trim() || 'Cita documental registrada',
        char_start: typeof c.char_start === 'number' ? c.char_start : null,
        char_end: typeof c.char_end === 'number' ? c.char_end : null,
      };
    });
}

function isRunStillActive(latestRun: BackendLatestRun | null): boolean {
  if (!latestRun) return false;
  const status = asString(latestRun.status).toLowerCase();
  if (status !== 'queued' && status !== 'running') return false;
  const ts = latestRun.updated_at ?? latestRun.started_at;
  if (!ts) return true;
  const parsed = Date.parse(ts);
  if (Number.isNaN(parsed)) return true;
  return Date.now() - parsed < RUN_ACTIVE_WINDOW_MS;
}

function normalizeExistingAnalysisResponse(raw: AnalysisResponse): AnalysisResponse {
  return {
    case_id: asString(raw.case_id),
    is_stale: Boolean(raw.is_stale),
    stale_reason: raw.stale_reason ?? null,
    last_run_at: raw.last_run_at ?? null,
    agents: Array.isArray(raw.agents) ? raw.agents : [],
    facts: Array.isArray(raw.facts)
      ? raw.facts.map((f) => ({
          ...f,
          citations: Array.isArray(f.citations) ? f.citations : [],
          confidence: f.confidence ?? {
            supporting_count: Array.isArray(f.citations) ? f.citations.length : 0,
            contradicting_count: 0,
            unsourced: !Array.isArray(f.citations) || f.citations.length === 0,
          },
        }))
      : [],
    contradictions: Array.isArray(raw.contradictions) ? raw.contradictions : [],
    missing_evidences: Array.isArray(raw.missing_evidences) ? raw.missing_evidences : [],
    overview: raw.overview ?? null,
  };
}

function adaptBackendAnalyses(caseId: string, payload: BackendAnalysesPayload): AnalysisResponse {
  const latestRun = payload.latest_run ?? null;
  const items = Array.isArray(payload.items) ? payload.items : [];
  const localReview = readLocalReviewStore(caseId);

  const docItems = items.filter((it) => it.scope === 'document');
  const caseItems = items.filter((it) => it.scope !== 'document');
  // The case-wide run already consolidates every document; mixing in the per-document
  // analyses would repeat the same facts, contradictions and gaps. Fall back to them only
  // while no case analysis exists yet.
  const findingSources = caseItems.length > 0 ? caseItems : docItems;
  const byAgent = new Map<string, BackendAnalysisItem>();
  for (const item of caseItems) {
    const key = asString(item.agent ?? item.agent_name).toLowerCase();
    if (key) byAgent.set(key, item);
  }
  // Several case agents restate the same list (the reporter repeats the investigator's
  // timeline, every agent adds gaps), so each section reads from the agent that owns it.
  const ownedBy = (field: 'timeline' | 'contradictions' | 'gaps', agents: string[]) => {
    for (const agent of agents) {
      const item = byAgent.get(agent);
      const list = item?.[field];
      if (item && Array.isArray(list) && list.length > 0) return [item];
    }
    return findingSources;
  };

  // 1. Timeline -> Facts (merge across all items and sort chronologically by timestamp)
  const rawTimeline: Array<{ item: BackendAnalysisItem; ev: BackendTimelineEvent }> = [];
  for (const item of ownedBy('timeline', ['reporter', 'investigator'])) {
    if (Array.isArray(item.timeline)) {
      for (const ev of item.timeline) {
        if (ev && typeof ev === 'object') rawTimeline.push({ item, ev });
      }
    }
  }
  rawTimeline.sort((a, b) => {
    const da = asString(a.ev.timestamp ?? a.ev.event_date ?? a.ev.date, '9999-99-99');
    const db = asString(b.ev.timestamp ?? b.ev.event_date ?? b.ev.date, '9999-99-99');
    return da.localeCompare(db);
  });

  const facts: Fact[] = rawTimeline.map(({ ev }, idx) => {
    const id = asString(ev.id, `timeline-${idx + 1}`);
    const citations = normalizeCitations(caseId, ev.citations);
    const eventDate = asNullableString(ev.timestamp ?? ev.event_date ?? ev.date);
    const statement =
      asString(ev.statement) ||
      asString(ev.detail) ||
      asString(ev.description) ||
      asString(ev.summary) ||
      asString(ev.title, `Evento cronológico ${idx + 1}`);
    const saved = localReview.facts[id];
    // Facts start approved: people only flag the ones that are wrong instead of approving each one.
    const status: FactStatus = saved?.status ?? ev.status ?? 'approved';
    return {
      id,
      case_id: caseId,
      event_date: eventDate ? eventDate.slice(0, 10) : null,
      statement,
      status,
      citations,
      confidence: {
        supporting_count: citations.length,
        contradicting_count: 0,
        unsourced: citations.length === 0,
      },
      reviewed_at: saved?.reviewed_at ?? null,
    };
  });

  // If no timeline items exist yet, surface findings from investigator/contractual/auditor
  if (facts.length === 0) {
    const fallbackAgents = ['investigator', 'contractual', 'auditor'];
    let idx = 0;
    for (const agentKey of fallbackAgents) {
      const ag = byAgent.get(agentKey);
      if (!ag || !Array.isArray(ag.findings)) continue;
      for (const finding of ag.findings) {
        idx += 1;
        const id = asString(finding.id, `${agentKey}-finding-${idx}`);
        const citations = normalizeCitations(caseId, finding.citations ?? ag.citations);
        const statement =
          asString(finding.statement) ||
          asString(finding.detail) ||
          asString(finding.description) ||
          asString(finding.title);
        if (!statement) continue;
        const saved = localReview.facts[id];
        facts.push({
          id,
          case_id: caseId,
          event_date: null,
          statement,
          status: saved?.status ?? finding.status ?? 'proposed',
          citations,
          confidence: {
            supporting_count: citations.length,
            contradicting_count: 0,
            unsourced: citations.length === 0,
          },
          reviewed_at: saved?.reviewed_at ?? null,
        });
      }
    }
  }

  // 2. Contradictions (statement_a / statement_b + explanation from verifier and other agents)
  const contradictions: Contradiction[] = [];
  for (const item of ownedBy('contradictions', ['verifier'])) {
    if (!Array.isArray(item.contradictions)) continue;
    for (const rawCon of item.contradictions) {
      const idx = contradictions.length + 1;
      const id = asString(rawCon.id, `con-${idx}`);
      const citations = normalizeCitations(caseId, rawCon.citations);
      const parseSide = (
        side: BackendContradiction['statement_a'],
        fallbackCit: FolioCitation | undefined,
      ) => {
        if (typeof side === 'string') {
          return {
            folio_id: fallbackCit?.folio_id ?? '',
            folio_code: fallbackCit?.folio_code ?? 'Descripción',
            claim: side,
            excerpt: fallbackCit?.excerpt ?? side,
            char_start: fallbackCit?.char_start ?? null,
            char_end: fallbackCit?.char_end ?? null,
          };
        }
        const rec = side ?? {};
        const folioId = asString(rec.evidence_id) || fallbackCit?.folio_id || '';
        const folioCode = resolveFolioCode(caseId, folioId, fallbackCit?.folio_code);
        const claim = asString(rec.claim ?? rec.text ?? rec.quote);
        const excerpt = asString(rec.quote ?? rec.text ?? rec.claim) || fallbackCit?.excerpt || claim;
        return {
          folio_id: folioId,
          folio_code: folioCode,
          claim: claim || 'Declaración documental',
          excerpt: excerpt || 'Cita documental',
          char_start: fallbackCit?.char_start ?? null,
          char_end: fallbackCit?.char_end ?? null,
        };
      };

      const sideA = parseSide(rawCon.statement_a, citations[0]);
      const sideB = parseSide(rawCon.statement_b, citations[1] ?? citations[0]);
      const saved = localReview.contradictions[id];
      contradictions.push({
        id,
        case_id: caseId,
        summary: asString(rawCon.summary ?? rawCon.title, `Discrepancia documental #${idx}`),
        difference:
          asString(rawCon.explanation ?? rawCon.difference ?? rawCon.description) ||
          `${sideA.claim} frente a ${sideB.claim}`,
        side_a: sideA,
        side_b: sideB,
        status: saved?.status ?? rawCon.status ?? 'detected',
        resolution_note: saved?.resolution_note ?? rawCon.resolution_note ?? null,
        updated_at: saved?.updated_at ?? asString(rawCon.updated_at ?? item.updated_at, new Date().toISOString()),
      });
    }
  }

  // 3. Gaps -> Missing Evidences
  const missingEvidences: MissingEvidenceItem[] = [];
  for (const item of ownedBy('gaps', ['auditor'])) {
    if (!Array.isArray(item.gaps)) continue;
    for (const rawGap of item.gaps) {
      const idx = missingEvidences.length + 1;
      if (typeof rawGap === 'string') {
        missingEvidences.push({
          id: `gap-${idx}`,
          case_id: caseId,
          title: rawGap,
          reason: 'Evidencia sugerida por el análisis del caso para reforzar el expediente.',
          suggested_kind: 'document',
          related_fact_ids: [],
          resolved: false,
        });
      } else if (rawGap && typeof rawGap === 'object') {
        missingEvidences.push({
          id: asString(rawGap.id, `gap-${idx}`),
          case_id: caseId,
          title: asString(rawGap.title ?? rawGap.suggestion, `Evidencia sugerida #${idx}`),
          reason: asString(
            rawGap.detail ?? rawGap.reason ?? rawGap.description,
            'Requerida para sustentar el reclamo.',
          ),
          suggested_kind: rawGap.suggested_kind ?? 'document',
          related_fact_ids: [],
          resolved: false,
        });
      }
    }
  }

  // 4. Cache reporter + negotiator sections for ClaimReport fallback
  const reportSections: ClaimReportSection[] = [];
  const reporter = byAgent.get('reporter');
  if (reporter?.summary) {
    const codes = Array.from(new Set(normalizeCitations(caseId, reporter.citations).map((c) => c.folio_code)));
    reportSections.push({
      heading: 'Informe ejecutivo del caso',
      body: reporter.summary,
      folio_codes: codes,
    });
  }
  const contractual = byAgent.get('contractual');
  if (contractual?.summary) {
    const codes = Array.from(new Set(normalizeCitations(caseId, contractual.citations).map((c) => c.folio_code)));
    reportSections.push({
      heading: 'Análisis contractual y obligaciones',
      body: contractual.summary,
      folio_codes: codes,
    });
  }
  const negotiator = byAgent.get('negotiator');
  if (negotiator?.summary || (negotiator?.findings && negotiator.findings.length > 0)) {
    const proposals = (negotiator.findings ?? [])
      .map((f) => asString(f.detail ?? f.description ?? f.statement ?? f.title))
      .filter(Boolean);
    const body = [negotiator.summary, ...proposals].filter(Boolean).join('\n\n');
    if (body) {
      const codes = Array.from(new Set(normalizeCitations(caseId, negotiator.citations).map((c) => c.folio_code)));
      reportSections.push({
        heading: 'Propuestas de acuerdo y estrategia',
        body,
        folio_codes: codes,
      });
    }
  }
  const auditor = byAgent.get('auditor');
  if (auditor?.summary) {
    const codes = Array.from(new Set(normalizeCitations(caseId, auditor.citations).map((c) => c.folio_code)));
    reportSections.push({
      heading: 'Auditoría probatoria y riesgos',
      body: auditor.summary,
      folio_codes: codes,
    });
  }
  cachedReporterSections.set(caseId, reportSections);

  // 5. Map latest_run + 6 backend agents into Evidentia's 4 pipeline slots (respecting 30m abandoned window)
  const rawRunStatus = asString(latestRun?.status).toLowerCase();
  const runExpired =
    (rawRunStatus === 'queued' || rawRunStatus === 'running') && !isRunStillActive(latestRun);
  const runStatus = runExpired ? 'failed' : rawRunStatus;
  const runStep = asString(latestRun?.step).toLowerCase();
  const docsDone = asNumber(
    latestRun?.documents_analyzed ?? latestRun?.documents_processed ?? latestRun?.processed_count,
    docItems.length,
  );
  const docsTotal = asNumber(
    latestRun?.documents_total ?? latestRun?.total_count,
    Math.max(docItems.length, 1),
  );
  const failureMessage = runExpired
    ? 'La corrida anterior expiró por tiempo de espera. Puedes volver a analizar.'
    : latestRun?.failure_code
      ? resolveErrorMessage(latestRun.failure_code, undefined)
      : null;

  const statusForDocStep = (): AgentStatus => {
    if (!latestRun) return docItems.length > 0 ? 'completed' : 'idle';
    if (runStatus === 'queued') return 'queued';
    if (runStatus === 'running') return runStep === 'documents' ? 'running' : 'completed';
    if (runStatus === 'failed') return runStep === 'documents' ? 'failed' : 'completed';
    if (runStatus === 'completed') return 'completed';
    return 'idle';
  };

  const statusForCaseStep = (hasOutput: boolean): AgentStatus => {
    if (!latestRun) return hasOutput ? 'completed' : 'idle';
    if (runStatus === 'queued') return 'queued';
    if (runStatus === 'running') return runStep === 'case' ? 'running' : 'queued';
    if (runStatus === 'failed') return 'failed';
    if (runStatus === 'completed') return 'completed';
    return 'idle';
  };

  const docStatus = statusForDocStep();
  const caseStatus = statusForCaseStep(caseItems.length > 0);
  const updatedAt = asNullableString(latestRun?.completed_at ?? latestRun?.updated_at ?? latestRun?.started_at);

  const investigator = byAgent.get('investigator');
  const verifier = byAgent.get('verifier');

  const agents: AgentTask[] = [
    {
      agent: 'extractor',
      status: docStatus,
      detail:
        docStatus === 'running'
          ? `Analizando documentos: ${docsDone} de ${docsTotal}`
          : docStatus === 'queued'
            ? 'En cola para lectura documental…'
            : docStatus === 'failed'
              ? (failureMessage ?? 'Error al analizar documentos.')
              : investigator?.summary ?? `${docItems.length} documento(s) procesados por investigador.`,
      items_processed: docsDone,
      items_total: docsTotal,
      output_target: 'folios',
      output_count: docItems.length,
      updated_at: updatedAt,
    },
    {
      agent: 'cronista',
      status: caseStatus,
      detail:
        caseStatus === 'running'
          ? 'Analizando el caso y ordenando la cronología…'
          : caseStatus === 'queued'
            ? 'En cola…'
            : caseStatus === 'failed'
              ? (failureMessage ?? 'El análisis del caso falló.')
              : contractual?.summary ?? `${facts.length} hecho(s) cronológicos consolidados.`,
      items_processed: caseStatus === 'completed' ? facts.length : 0,
      items_total: Math.max(facts.length, 1),
      output_target: 'facts',
      output_count: facts.length,
      updated_at: updatedAt,
    },
    {
      agent: 'contradictor',
      status: caseStatus,
      detail:
        caseStatus === 'running'
          ? 'Verificando contradicciones y vacíos probatorios…'
          : caseStatus === 'queued'
            ? 'En cola…'
            : caseStatus === 'failed'
              ? (failureMessage ?? 'No se pudo completar la verificación.')
              : verifier?.summary ??
                `${contradictions.length} contradicción(es) y ${missingEvidences.length} faltante(s).`,
      items_processed: caseStatus === 'completed' ? contradictions.length : 0,
      items_total: Math.max(contradictions.length, 1),
      output_target: 'contradictions',
      output_count: contradictions.length,
      updated_at: updatedAt,
    },
    {
      agent: 'redactor',
      status: caseStatus,
      detail:
        caseStatus === 'running'
          ? 'Consolidando informe, propuestas y auditoría…'
          : caseStatus === 'queued'
            ? 'En cola…'
            : caseStatus === 'failed'
              ? (failureMessage ?? 'No se pudo redactar el informe.')
              : reporter?.summary ?? 'Informe del redactor y propuestas de acuerdo disponibles.',
      items_processed: caseStatus === 'completed' ? reportSections.length : 0,
      items_total: Math.max(reportSections.length, 1),
      output_target: 'report',
      output_count: reportSections.length,
      updated_at: updatedAt,
    },
  ];

  const anyStale =
    runExpired ||
    Boolean(latestRun?.stale) ||
    items.some((it) => Boolean(it.stale) || Boolean(it.is_stale));

  return {
    case_id: caseId,
    is_stale: anyStale,
    stale_reason: runExpired
      ? 'La corrida anterior expiró. Ejecuta «Volver a analizar» para reanudar.'
      : anyStale
        ? 'Hay evidencias nuevas o modificadas desde la última corrida. Ejecuta «Volver a analizar».'
        : null,
    last_run_at: updatedAt,
    agents,
    facts,
    contradictions,
    missing_evidences: missingEvidences,
    overview: reporter?.summary
      ? {
          summary: reporter.summary,
          confidence: auditor?.confidence ?? reporter.confidence ?? null,
          next_step: negotiator?.summary ?? null,
        }
      : null,
  };
}

export const authApi = {
  getMe: async (signal?: AbortSignal): Promise<UserProfile> => {
    try {
      const raw = await apiRequest<RawRecord>('/api/auth/me', { signal });
      return normalizeUserProfile(raw);
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        const raw = await apiRequest<RawRecord>('/api/me', { signal });
        return normalizeUserProfile(raw);
      }
      throw err;
    }
  },

  signInWithGoogle: async (credential: string): Promise<UserProfile | void> => {
    const res = await apiRequest<RawRecord | undefined>('/api/auth/google', {
      method: 'POST',
      body: { credential },
    });
    if (res && typeof res === 'object' && ('email' in res || 'id' in res)) {
      return normalizeUserProfile(res);
    }
    return undefined;
  },

  logout: () => apiRequest<void>('/api/auth/logout', { method: 'POST' }),
};

export const casesApi = {
  list: async (signal?: AbortSignal): Promise<CaseSummary[]> => {
    const raw = await apiRequest<RawRecord[] | { items?: RawRecord[] }>(
      '/api/cases?page=1&page_size=20',
      { signal },
    );
    const list = Array.isArray(raw) ? raw : Array.isArray(raw?.items) ? raw.items : [];
    return list.map(normalizeCaseSummary);
  },

  getMembers: async (caseId: string, signal?: AbortSignal): Promise<CaseMember[]> => {
    try {
      const raw = await apiRequest<{
        owner_email?: string;
        members?: Array<{ id?: string; email?: string; full_name?: string | null; invited_at?: string }>;
      }>(`/api/cases/${encodeURIComponent(caseId)}/members`, { signal });
      const list: CaseMember[] = [];
      if (raw?.owner_email) {
        list.push({
          id: 'owner',
          email: raw.owner_email,
          full_name: null,
          role: 'owner',
          status: 'active',
        });
      }
      if (Array.isArray(raw?.members)) {
        for (let i = 0; i < raw.members.length; i += 1) {
          const m = raw.members[i];
          if (!m?.email || m.email === raw?.owner_email) continue;
          list.push({
            id: m.id ?? `member-${i + 1}`,
            email: m.email,
            full_name: m.full_name ?? null,
            role: 'collaborator',
            status: 'active',
          });
        }
      }
      return list;
    } catch {
      return [];
    }
  },

  get: async (caseId: string, signal?: AbortSignal): Promise<CaseDetail> => {
    const raw = await apiRequest<RawRecord>(`/api/cases/${encodeURIComponent(caseId)}`, { signal });
    if (Array.isArray(raw.members) && raw.members.length > 0) {
      return normalizeCaseDetail(raw);
    }
    const members = await casesApi.getMembers(caseId, signal);
    return normalizeCaseDetail(raw, members);
  },

  create: async (payload: CreateCasePayload): Promise<CaseDetail> => {
    const raw = await apiRequest<RawRecord>('/api/cases', { method: 'POST', body: payload });
    const id = asString(raw?.id);
    if (id && !raw.title) {
      try {
        return await casesApi.get(id);
      } catch {
        return normalizeCaseDetail({
          id,
          title: payload.title,
          description: payload.description ?? null,
          counterparty: payload.counterparty ?? null,
          reference_number: payload.reference_number ?? null,
          status: 'draft',
        });
      }
    }
    return normalizeCaseDetail(raw);
  },

  update: async (
    caseId: string,
    payload: UpdateCasePayload,
    current?: CaseDetail | null,
  ): Promise<CaseDetail> => {
    // Real .NET backend uses PUT /api/cases/{id} with { title, description } and returns 204 No Content
    const putBody = {
      title: payload.title ?? current?.title ?? '',
      description:
        payload.description !== undefined ? payload.description : (current?.description ?? null),
    };
    try {
      const raw = await apiRequest<RawRecord | undefined>(
        `/api/cases/${encodeURIComponent(caseId)}`,
        { method: 'PUT', body: putBody },
      );
      if (raw && typeof raw === 'object' && 'id' in raw) {
        return normalizeCaseDetail(raw);
      }
      return await casesApi.get(caseId);
    } catch (err) {
      if (err instanceof ApiError && err.status === 405) {
        const raw = await apiRequest<RawRecord>(`/api/cases/${encodeURIComponent(caseId)}`, {
          method: 'PATCH',
          body: payload,
        });
        return normalizeCaseDetail(raw);
      }
      throw err;
    }
  },

  invite: async (caseId: string, payload: InviteMemberPayload): Promise<void> => {
    // Real .NET backend uses POST /api/cases/{id}/members with { email }
    try {
      await apiRequest<void>(`/api/cases/${encodeURIComponent(caseId)}/members`, {
        method: 'POST',
        body: { email: payload.email },
      });
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        await apiRequest<void>(`/api/cases/${encodeURIComponent(caseId)}/invite`, {
          method: 'POST',
          body: payload,
        });
        return;
      }
      throw err;
    }
  },
};

export const evidencesApi = {
  list: async (caseId: string, signal?: AbortSignal): Promise<Folio[]> => {
    const raw = await apiRequest<RawRecord[] | { items?: RawRecord[] }>(
      `/api/cases/${encodeURIComponent(caseId)}/evidences`,
      { signal },
    );
    const list = Array.isArray(raw) ? raw : Array.isArray(raw?.items) ? raw.items : [];
    const normalized = list.map((item, idx) => normalizeFolio(caseId, item, idx));
    const codeMap = new Map<string, string>();
    for (const f of normalized) codeMap.set(f.id, f.folio_code);
    cachedFolioCodes.set(caseId, codeMap);
    return normalized;
  },

  get: async (caseId: string, evidenceId: string, existing?: Folio): Promise<Folio> => {
    const raw = await apiRequest<RawRecord>(
      `/api/cases/${encodeURIComponent(caseId)}/evidences/${encodeURIComponent(evidenceId)}`,
    );
    const normalized = normalizeFolio(caseId, raw, 0);
    if (!existing) return normalized;
    return {
      ...existing,
      status: normalized.status,
      extracted_date: normalized.extracted_date ?? existing.extracted_date,
      transcription: normalized.transcription ?? existing.transcription,
      error_code: normalized.error_code ?? existing.error_code,
      error_message: normalized.error_message ?? existing.error_message,
      preview_url: normalized.preview_url ?? existing.preview_url,
    };
  },

  upload: async (caseId: string, files: File[]): Promise<Folio[]> => {
    const created: Folio[] = [];
    const createdIds: string[] = [];

    for (const file of files) {
      const formData = new FormData();
      formData.append('file', file);
      const raw = await apiRequest<RawRecord | RawRecord[]>(
        `/api/cases/${encodeURIComponent(caseId)}/evidences`,
        {
          method: 'POST',
          body: formData,
        },
      );

      if (Array.isArray(raw)) {
        for (const entry of raw) {
          created.push(normalizeFolio(caseId, entry, created.length));
        }
      } else if (raw && typeof raw === 'object') {
        if ('file_name' in raw || 'folio_code' in raw) {
          created.push(normalizeFolio(caseId, raw, created.length));
        } else if (typeof raw.id === 'string') {
          createdIds.push(raw.id);
        }
      }
    }

    if (createdIds.length > 0) {
      const all = await evidencesApi.list(caseId);
      const idSet = new Set(createdIds);
      const matched = all.filter((f) => idSet.has(f.id));
      return matched.length > 0 ? matched : all;
    }

    return created;
  },

  retry: async (caseId: string, evidenceId: string, existing?: Folio): Promise<Folio> => {
    try {
      const raw = await apiRequest<RawRecord | undefined>(
        `/api/cases/${encodeURIComponent(caseId)}/evidences/${encodeURIComponent(evidenceId)}/extract`,
        { method: 'POST' },
      );
      if (raw && typeof raw === 'object' && ('file_name' in raw || 'folio_code' in raw)) {
        return normalizeFolio(caseId, raw, 0);
      }
      if (existing) {
        return { ...existing, status: 'processing', error_code: null, error_message: null };
      }
      const all = await evidencesApi.list(caseId);
      const found = all.find((f) => f.id === evidenceId);
      if (found) return found;
      return normalizeFolio(caseId, { id: evidenceId, status: 'processing' }, 0);
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        const raw = await apiRequest<RawRecord>(
          `/api/cases/${encodeURIComponent(caseId)}/evidences/${encodeURIComponent(evidenceId)}/retry`,
          { method: 'POST' },
        );
        return normalizeFolio(caseId, raw, 0);
      }
      throw err;
    }
  },

  remove: (caseId: string, evidenceId: string) =>
    apiRequest<void>(
      `/api/cases/${encodeURIComponent(caseId)}/evidences/${encodeURIComponent(evidenceId)}`,
      { method: 'DELETE' },
    ),

  download: (folio: Folio) => downloadBinaryFile(folio.download_url, folio.file_name),
};

export const analysisApi = {
  get: async (caseId: string, signal?: AbortSignal): Promise<AnalysisResponse> => {
    try {
      const raw = await apiRequest<AnalysisResponse | BackendAnalysesPayload>(
        `/api/cases/${encodeURIComponent(caseId)}/analyses`,
        { signal },
      );
      if (
        raw &&
        typeof raw === 'object' &&
        'agents' in raw &&
        Array.isArray(raw.agents) &&
        'facts' in raw &&
        Array.isArray(raw.facts)
      ) {
        return normalizeExistingAnalysisResponse(raw as AnalysisResponse);
      }
      return adaptBackendAnalyses(caseId, (raw ?? {}) as BackendAnalysesPayload);
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        const raw = await apiRequest<AnalysisResponse>(
          `/api/cases/${encodeURIComponent(caseId)}/analysis`,
          { signal },
        );
        return normalizeExistingAnalysisResponse(raw);
      }
      throw err;
    }
  },

  run: async (caseId: string): Promise<AnalysisResponse> => {
    try {
      const raw = await apiRequest<AnalysisResponse | { id?: string }>(
        `/api/cases/${encodeURIComponent(caseId)}/analyze`,
        { method: 'POST' },
      );
      if (raw && typeof raw === 'object' && 'agents' in raw && Array.isArray(raw.agents)) {
        return normalizeExistingAnalysisResponse(raw as AnalysisResponse);
      }
      return await analysisApi.get(caseId);
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        const raw = await apiRequest<AnalysisResponse>(
          `/api/cases/${encodeURIComponent(caseId)}/analysis/run`,
          { method: 'POST' },
        );
        return normalizeExistingAnalysisResponse(raw);
      }
      throw err;
    }
  },

  updateFactStatus: async (
    caseId: string,
    factId: string,
    status: FactStatus,
    currentFact?: Fact,
  ): Promise<Fact> => {
    try {
      return await apiRequest<Fact>(
        `/api/cases/${encodeURIComponent(caseId)}/facts/${encodeURIComponent(factId)}`,
        { method: 'PATCH', body: { status } },
      );
    } catch (err) {
      // Backend does not yet expose /facts/{id}; persist review decision locally so polling never wipes it
      if (err instanceof ApiError && err.status === 404 && currentFact) {
        const now = new Date().toISOString();
        const store = readLocalReviewStore(caseId);
        store.facts[factId] = { status, reviewed_at: now };
        writeLocalReviewStore(caseId, store);
        return { ...currentFact, status, reviewed_at: now };
      }
      throw err;
    }
  },

  updateContradiction: async (
    caseId: string,
    contradictionId: string,
    status: ContradictionStatus,
    resolution_note?: string,
    currentContradiction?: Contradiction,
  ): Promise<Contradiction> => {
    try {
      return await apiRequest<Contradiction>(
        `/api/cases/${encodeURIComponent(caseId)}/contradictions/${encodeURIComponent(contradictionId)}`,
        {
          method: 'PATCH',
          body: {
            status,
            ...(resolution_note !== undefined ? { resolution_note } : {}),
          },
        },
      );
    } catch (err) {
      // Backend does not yet expose /contradictions/{id}; persist locally
      if (err instanceof ApiError && err.status === 404 && currentContradiction) {
        const now = new Date().toISOString();
        const nextNote =
          resolution_note !== undefined ? resolution_note : currentContradiction.resolution_note;
        const store = readLocalReviewStore(caseId);
        store.contradictions[contradictionId] = {
          status,
          resolution_note: nextNote,
          updated_at: now,
        };
        writeLocalReviewStore(caseId, store);
        return {
          ...currentContradiction,
          status,
          resolution_note: nextNote,
          updated_at: now,
        };
      }
      throw err;
    }
  },
};

function normalizeClaimReport(raw: ClaimReport): ClaimReport {
  return {
    ...raw,
    approved_facts: Array.isArray(raw.approved_facts) ? raw.approved_facts : [],
    sections: Array.isArray(raw.sections)
      ? raw.sections.map((s) => ({
          ...s,
          folio_codes: Array.isArray(s.folio_codes) ? s.folio_codes : [],
        }))
      : [],
    cited_folios: Array.isArray(raw.cited_folios) ? raw.cited_folios : [],
    pdf_url: typeof raw.pdf_url === 'string' ? raw.pdf_url : '',
  };
}

export const reportApi = {
  get: async (caseId: string, signal?: AbortSignal): Promise<ClaimReport> => {
    try {
      const raw = await apiRequest<ClaimReport>(
        `/api/cases/${encodeURIComponent(caseId)}/report`,
        { signal },
      );
      return normalizeClaimReport(raw);
    } catch (err) {
      if (err instanceof ApiError && err.status === 404) {
        const [detail, folios, analysis] = await Promise.all([
          casesApi.get(caseId, signal),
          evidencesApi.list(caseId, signal),
          analysisApi.get(caseId, signal),
        ]);
        const approvedFacts = analysis.facts.filter((f) => f.status === 'approved');
        const nonRejectedFacts = analysis.facts.filter((f) => f.status !== 'rejected');
        const sections = cachedReporterSections.get(caseId) ?? [];
        return {
          case_id: detail.id,
          case_title: detail.title,
          counterparty: detail.counterparty,
          reference_number: detail.reference_number,
          generated_at: analysis.last_run_at ?? new Date().toISOString(),
          approved_facts: approvedFacts.length > 0 ? approvedFacts : nonRejectedFacts,
          sections:
            sections.length > 0
              ? sections
              : [
                  {
                    heading: 'Resumen del expediente',
                    body:
                      detail.description ??
                      'Ejecuta el análisis del caso para generar el informe del agente redactor.',
                    folio_codes: folios.map((f) => f.folio_code),
                  },
                ],
          cited_folios: folios.map((f) => ({
            folio_id: f.id,
            folio_code: f.folio_code,
            file_name: f.file_name,
            extracted_date: f.extracted_date,
          })),
          pdf_url: '',
        };
      }
      throw err;
    }
  },

  downloadPdf: (
    caseId: string,
    caseTitle: string,
    pdfUrl?: string | null,
    options?: { paper?: 'letter' | 'a4'; includeFolios?: boolean; includeFooter?: boolean },
  ) => {
    const safeSlug = caseTitle
      .toLowerCase()
      .normalize('NFD')
      .replace(/[\u0300-\u036f]/g, '')
      .replace(/[^a-z0-9]+/g, '-')
      .replace(/^-|-$/g, '');
    const base = pdfUrl || `/api/cases/${encodeURIComponent(caseId)}/report/pdf`;
    const params = new URLSearchParams();
    if (options?.paper) params.set('paper', options.paper);
    if (options?.includeFolios !== undefined) {
      params.set('include_folios', String(options.includeFolios));
    }
    if (options?.includeFooter !== undefined) {
      params.set('include_footer', String(options.includeFooter));
    }
    const qs = params.toString();
    const targetUrl = qs ? `${base}${base.includes('?') ? '&' : '?'}${qs}` : base;
    return downloadBinaryFile(targetUrl, `informe-${safeSlug || caseId}.pdf`);
  },
};
