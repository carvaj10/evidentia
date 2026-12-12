export type Locale = 'es' | 'en';

export interface UserProfile {
  id: string;
  email: string;
  full_name: string;
  avatar_url: string | null;
}

export type CaseStatus = 'open' | 'in_review' | 'ready_to_file' | 'filed';

export interface CaseMember {
  id: string;
  email: string;
  full_name: string | null;
  role: 'owner' | 'collaborator';
  status: 'active' | 'invited';
}

export interface CaseSummary {
  id: string;
  title: string;
  counterparty: string | null;
  reference_number: string | null;
  description: string | null;
  status: CaseStatus;
  folio_count: number;
  approved_facts_count: number;
  total_facts_count: number;
  open_contradictions_count: number;
  updated_at: string;
  created_at: string;
}

export interface CaseDetail extends CaseSummary {
  members: CaseMember[];
}

export interface CreateCasePayload {
  title: string;
  counterparty?: string;
  reference_number?: string;
  description?: string;
}

export interface UpdateCasePayload {
  title?: string;
  counterparty?: string | null;
  reference_number?: string | null;
  description?: string | null;
  status?: CaseStatus;
}

export interface InviteMemberPayload {
  email: string;
  role: 'collaborator';
}

export type EvidenceStatus = 'pending' | 'processing' | 'ready' | 'failed';
export type EvidenceKind = 'photo' | 'chat' | 'receipt' | 'document' | 'other';

export interface Folio {
  id: string;
  case_id: string;
  folio_code: string; // e.g. F-01, F-02
  file_name: string;
  mime_type: string;
  size_bytes: number;
  kind: EvidenceKind;
  status: EvidenceStatus;
  extracted_date: string | null;
  transcription: string | null;
  error_code: string | null;
  error_message: string | null;
  preview_url: string | null;
  download_url: string;
  uploaded_at: string;
}

export type FactStatus = 'proposed' | 'approved' | 'rejected';

export interface FolioCitation {
  folio_id: string;
  folio_code: string;
  excerpt: string;
  char_start: number | null;
  char_end: number | null;
}

export interface FactConfidence {
  supporting_count: number;
  contradicting_count: number;
  unsourced: boolean;
}

export interface Fact {
  id: string;
  case_id: string;
  event_date: string | null;
  statement: string;
  status: FactStatus;
  citations: FolioCitation[];
  confidence: FactConfidence;
  reviewed_at: string | null;
}

export type ContradictionStatus = 'detected' | 'in_review' | 'resolved';

export interface ContradictionSide {
  folio_id: string;
  folio_code: string;
  claim: string;
  excerpt: string;
  char_start: number | null;
  char_end: number | null;
}

export interface Contradiction {
  id: string;
  case_id: string;
  summary: string;
  difference: string;
  side_a: ContradictionSide;
  side_b: ContradictionSide;
  status: ContradictionStatus;
  resolution_note: string | null;
  updated_at: string;
}

export interface MissingEvidenceItem {
  id: string;
  case_id: string;
  title: string;
  reason: string;
  suggested_kind: EvidenceKind;
  related_fact_ids: string[];
  resolved: boolean;
}

export type AgentName = 'extractor' | 'cronista' | 'contradictor' | 'redactor';
export type AgentStatus = 'idle' | 'queued' | 'running' | 'completed' | 'failed';
export type CaseTabKey = 'facts' | 'folios' | 'contradictions' | 'missing' | 'agents' | 'review';

export interface AgentTask {
  agent: AgentName;
  status: AgentStatus;
  detail: string | null;
  items_processed: number;
  items_total: number;
  output_target: CaseTabKey | 'report';
  output_count: number;
  updated_at: string | null;
}

export interface AnalysisResponse {
  case_id: string;
  is_stale: boolean;
  stale_reason: string | null;
  last_run_at: string | null;
  agents: AgentTask[];
  facts: Fact[];
  contradictions: Contradiction[];
  missing_evidences: MissingEvidenceItem[];
  /** Plain-language verdict built from the case-wide agents; null until a case analysis exists. */
  overview: CaseOverview | null;
}

export interface CaseOverview {
  summary: string;
  confidence: number | null;
  next_step: string | null;
}

export interface ClaimReportSection {
  heading: string;
  body: string;
  folio_codes: string[];
}

export interface ClaimReport {
  case_id: string;
  case_title: string;
  counterparty: string | null;
  reference_number: string | null;
  generated_at: string;
  approved_facts: Fact[];
  sections: ClaimReportSection[];
  cited_folios: Array<{
    folio_id: string;
    folio_code: string;
    file_name: string;
    extracted_date: string | null;
  }>;
  pdf_url: string;
}

export interface ErrorCatalogEntry {
  code: string;
  es: string;
  en: string;
}

export interface ErrorCatalogResponse {
  errors: Record<string, { es: string; en: string }>;
}

export interface ApiErrorPayload {
  code?: string;
  message?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}
