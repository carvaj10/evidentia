# 1. Tipos

Todas las respuestas de la API en TypeScript, para copiar a `apps/frontend/src/types/api.ts`. Los
nombres de los campos están en snake_case porque así viajan. No los conviertas: un solo nombre
para cada cosa, igual en la red, en `packages/contracts/` y en el código.

Si la API cambia, el OpenAPI en `http://localhost:8000/openapi/v1.json` es la referencia. Un
generador como `openapi-typescript` puede producir estos tipos desde ahí.

```ts
// src/types/api.ts
export type Uuid = string;
export type IsoDateTime = string; // ISO 8601, UTC

// ---------- Errors ----------

export type ErrorType =
  | "validation" // 400, one entry per invalid field
  | "problem" // 400, a business rule
  | "unauthorized" // 401
  | "forbidden" // 403
  | "not_found" // 404
  | "conflict" // 409
  | "failure"; // 500

export type ApiError = {
  code: string; // key of GET /api/error-catalog, e.g. "Cases.NotFound"
  type: ErrorType;
  parameters: Record<string, unknown>; // fill the {placeholders} of the catalog text
};

export type ProblemDetails = {
  type: string;
  title: string;
  status: number;
  errors: ApiError[];
  trace_id?: string; // show it in "contact support" messages
};

export type ErrorCatalog = Record<string, { type: ErrorType; es: string; en: string }>;

// ---------- Common ----------

export type IdResponse = { id: Uuid };

export type PagedList<T> = {
  items: T[];
  page: number;
  page_size: number;
  total_count: number;
  total_pages: number;
};

// ---------- Session ----------

export type UserRole = "client" | "team";

export type CurrentUser = {
  id: Uuid;
  email: string;
  name: string;
  picture_url: string | null;
  role: UserRole;
};

// ---------- Cases ----------

export type CaseStatus = "draft" | "collecting" | "analyzing" | "negotiating" | "closed";

export type CaseSummary = {
  id: Uuid;
  title: string;
  status: CaseStatus;
  is_owner: boolean; // false: someone shared it with me
  created_at: IsoDateTime;
  updated_at: IsoDateTime;
};

export type Case = {
  id: Uuid;
  title: string;
  description: string | null;
  status: CaseStatus;
  created_at: IsoDateTime;
  updated_at: IsoDateTime;
};

export type CaseMembers = {
  owner_email: string;
  can_invite: boolean; // true only for the owner
  members: { email: string; invited_at: IsoDateTime }[];
};

export type CaseRequest = { title: string; description?: string | null }; // create and edit

// ---------- Evidences ----------

export type EvidenceType = "pdf" | "image" | "whatsapp" | "document" | "receipt";
export type EvidenceStatus = "uploaded" | "processing" | "processed" | "failed";

export type EvidenceSummary = {
  id: Uuid;
  case_id: Uuid;
  type: EvidenceType;
  file_name: string;
  content_type: string; // MIME type, e.g. "application/pdf"
  size_bytes: number;
  sha256: string;
  status: EvidenceStatus;
  failure_code: string | null; // error catalog code while status is "failed"
  metadata: { pages: number } | null; // set once processed
  created_at: IsoDateTime; // when it was uploaded
  updated_at: IsoDateTime;
};

export type EvidencePage = { number: number; text: string };

export type Evidence = EvidenceSummary & {
  extracted_text: string | null; // every page joined by a blank line; null until processed
  pages: EvidencePage[]; // empty until processed; citation.page is a page number
};

// ---------- Analyses ----------

export type AnalysisRunStatus = "queued" | "running" | "completed" | "failed";
export type AnalysisRunStep = "documents" | "case";

export type AnalysisRun = {
  id: Uuid;
  status: AnalysisRunStatus;
  step: AnalysisRunStep;
  documents_analyzed: number;
  documents_total: number;
  failure_code: string | null; // error catalog code when status is "failed"
  created_at: IsoDateTime;
  updated_at: IsoDateTime;
};

export type AnalysisScope = "document" | "case";
export type AnalysisAgent =
  | "investigator"
  | "verifier"
  | "contractual"
  | "negotiator"
  | "reporter"
  | "auditor";
export type Severity = "info" | "low" | "medium" | "high";

export type Citation = {
  source: "evidence" | "description"; // "description": the case description
  evidence_id: Uuid | null; // null when source is "description"
  page: number | null;
  quote: string; // exact text, verified by the backend
};

export type Finding = {
  title: string;
  detail: string | null;
  severity: Severity;
  evidence_ids: Uuid[];
  citations: Citation[];
};

export type Contradiction = {
  statement_a: string;
  statement_b: string;
  explanation: string | null;
  evidence_ids: Uuid[];
  citations: Citation[];
};

export type TimelineEvent = {
  timestamp: IsoDateTime;
  description: string;
  evidence_id: Uuid | null;
  citations: Citation[];
};

export type Gap = {
  title: string;
  detail: string | null;
  severity: Severity | null;
};

export type Analysis = {
  id: Uuid;
  case_id: Uuid;
  scope: AnalysisScope;
  evidence_id: Uuid | null; // set when scope is "document"
  agent: AnalysisAgent;
  summary: string | null;
  findings: Finding[];
  contradictions: Contradiction[];
  timeline: TimelineEvent[];
  gaps: Gap[];
  stale: boolean; // true: something changed after this analysis, analyze again
  confidence: number | null; // 0..1
  created_at: IsoDateTime;
};

export type CaseAnalyses = {
  latest_run: AnalysisRun | null; // null: never analyzed
  items: Analysis[];
};

// ---------- Statistics (role "team") ----------

export type CaseStatistics = {
  total_cases: number;
  new_cases_last_month: number;
  users_with_cases: number;
  total_invitations: number;
  by_status: Record<CaseStatus, number>;
};

export type UserStatistics = {
  total_users: number;
  team_users: number;
  client_users: number;
  new_users_last_month: number;
  active_users_last_week: number;
};

// ---------- Real time (/hubs/cases) ----------

export type CaseEventPayloads = {
  "evidence.uploaded": { evidence_id: Uuid };
  "evidence.processed": { evidence_id: Uuid; pages: number };
  "evidence.failed": { evidence_id: Uuid; error_code: string };
  "evidence.deleted": { evidence_id: Uuid };
  "agent.progress": { run_id: Uuid; step: AnalysisRunStep; done: number; total: number };
  "evidence.analyzed": { analysis_id: Uuid; evidence_id: Uuid };
  "analysis.completed": { run_id: Uuid };
  "analysis.failed": { run_id: Uuid; error_code: string };
};

export type CaseEventType = keyof CaseEventPayloads;

export type CaseEvent<T extends CaseEventType = CaseEventType> = {
  [K in T]: { type: K; case_id: Uuid; timestamp: IsoDateTime; payload: CaseEventPayloads[K] };
}[T];
```

## Notas

- `receipt` existe en el contrato, pero hoy ninguna subida lo produce: un recibo en PDF sale como
  `pdf`, y en foto como `image`.
- `CaseStatus` tiene cinco valores, pero hoy todo caso se queda en `draft`.
- `agent.started`, `agent.completed` y `report.ready` están en `event.schema.json`, pero la API
  aún no los emite.
- `facts[]` de `evidence.schema.json` no se envía: el backend no guarda esos datos.
