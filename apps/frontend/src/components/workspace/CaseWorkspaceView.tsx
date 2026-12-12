import { useEffect, useId, useMemo, useRef, useState } from 'react';
import { AlertCircle, FileText, PanelRightOpen, Pencil, RefreshCw, UserPlus, WifiOff } from 'lucide-react';
import { ApiError } from '../../api/client';
import { casesApi } from '../../api/endpoints';
import type { UseCaseWorkspaceResult } from '../../hooks/useCaseWorkspace';
import { useIsWideDesktop } from '../../hooks/useIsWideDesktop';
import type { CaseDetail, CaseTabKey, FolioCitation } from '../../types/api';
import { CASE_STATUS_LABELS } from '../../utils/format';
import { InviteMemberModal } from '../cases/InviteMemberModal';
import { Badge } from '../ui/Badge';
import { Button } from '../ui/Button';
import { Modal } from '../ui/Modal';
import { AgentsTaskList } from './AgentsTaskList';
import { CaseOverviewCard } from './CaseOverviewCard';
import { ContradictionsPanel } from './ContradictionsPanel';
import { FactsPanel } from './FactsPanel';
import { FinalReviewPanel } from './FinalReviewPanel';
import { FolioInspector } from './FolioInspector';
import { FoliosPanel } from './FoliosPanel';
import { MissingEvidencePanel } from './MissingEvidencePanel';

interface CaseWorkspaceViewProps {
  workspace: UseCaseWorkspaceResult;
  activeTab: CaseTabKey;
  onTabChange: (tab: CaseTabKey) => void;
  inspectedFolioId: string | null;
  activeCitation: FolioCitation | null;
  onInspectFolio: (folioId: string, citation?: FolioCitation | null) => void;
  onCloseInspector: () => void;
  autoOpenInspector?: boolean;
  onOpenReport: () => void;
  onCaseUpdated?: (updated: CaseDetail) => void;
  uploadTriggerRef?: React.MutableRefObject<(() => void) | null>;
  onNotify: (tone: 'neutral' | 'verified' | 'dispute', message: string) => void;
}

export function CaseWorkspaceView({
  workspace,
  activeTab,
  onTabChange,
  inspectedFolioId,
  activeCitation,
  onInspectFolio,
  onCloseInspector,
  autoOpenInspector = true,
  onOpenReport,
  onCaseUpdated,
  uploadTriggerRef,
  onNotify,
}: CaseWorkspaceViewProps) {
  const [inviteOpen, setInviteOpen] = useState(false);
  const [editOpen, setEditOpen] = useState(false);
  const [editTitle, setEditTitle] = useState('');
  const [editCounterparty, setEditCounterparty] = useState('');
  const [editRef, setEditRef] = useState('');
  const [editError, setEditError] = useState<string | null>(null);
  const [savingEdit, setSavingEdit] = useState(false);
  const [inspectorDismissed, setInspectorDismissed] = useState(false);
  const isWideDesktop = useIsWideDesktop();

  const uploadInputRef = useRef<HTMLInputElement>(null);
  const tabRefs = useRef<Partial<Record<CaseTabKey, HTMLButtonElement | null>>>({});
  const tabIdPrefix = useId();

  const { caseDetail, folios, analysis, loading, error } = workspace;

  const triggerFilePicker = () => {
    if (workspace.uploading) return;
    uploadInputRef.current?.click();
  };

  useEffect(() => {
    if (!uploadTriggerRef) return;
    uploadTriggerRef.current = () => {
      onTabChange('folios');
      uploadInputRef.current?.click();
    };
    return () => {
      uploadTriggerRef.current = null;
    };
  }, [onTabChange, uploadTriggerRef]);

  useEffect(() => {
    const activeBtn = tabRefs.current[activeTab];
    if (activeBtn && typeof activeBtn.scrollIntoView === 'function') {
      activeBtn.scrollIntoView({ inline: 'center', block: 'nearest', behavior: 'auto' });
    }
  }, [activeTab]);

  const sortedFolios = useMemo(
    () =>
      [...folios].sort((a, b) =>
        a.folio_code.localeCompare(b.folio_code, undefined, { numeric: true }),
      ),
    [folios],
  );

  const effectiveInspectedFolioId = useMemo(() => {
    if (inspectedFolioId) return inspectedFolioId;
    if (
      autoOpenInspector &&
      !inspectorDismissed &&
      isWideDesktop &&
      (activeTab === 'facts' || activeTab === 'folios') &&
      sortedFolios.length > 0
    ) {
      return sortedFolios[0]?.id ?? null;
    }
    return null;
  }, [activeTab, autoOpenInspector, inspectedFolioId, inspectorDismissed, isWideDesktop, sortedFolios]);

  const inspectedFolio = useMemo(
    () => folios.find((f) => f.id === effectiveInspectedFolioId) ?? null,
    [folios, effectiveInspectedFolioId],
  );

  const approvedFactsCount = useMemo(
    () => analysis?.facts.filter((f) => f.status === 'approved').length ?? 0,
    [analysis],
  );

  const openContradictionsCount = useMemo(
    () => analysis?.contradictions.filter((c) => c.status !== 'resolved').length ?? 0,
    [analysis],
  );

  const pendingMissingCount = useMemo(
    () => analysis?.missing_evidences.filter((m) => !m.resolved).length ?? 0,
    [analysis],
  );

  if (loading) {
    return (
      <div
        className="w-full space-y-4 px-6 pt-6 lg:px-10 lg:pt-8"
        aria-busy="true"
        aria-label="Cargando expediente"
      >
        <div className="h-8 w-72 rounded-[var(--radius-sm)] bg-surface-raised" />
        <div className="h-4 w-56 rounded-[var(--radius-sm)] bg-surface-raised" />
        <div className="h-48 border-t border-border bg-surface" />
      </div>
    );
  }

  if (error || !caseDetail) {
    return (
      <div className="w-full px-6 pt-6 lg:px-10 lg:pt-8">
        <section
          role="alert"
          className="max-w-lg rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-4 py-4"
        >
          <h1 className="font-display text-platinum text-[26px] font-semibold leading-[1.22] tracking-[-0.025em] text-balance">No fue posible abrir el expediente</h1>
          <p className="mt-1 text-sm text-ink-secondary">
            {error ?? 'El caso solicitado no está disponible.'}
          </p>
          <div className="mt-4">
            <Button variant="secondary" size="sm" onClick={() => void workspace.reload()}>
              Reintentar
            </Button>
          </div>
        </section>
      </div>
    );
  }

  const tabs: Array<{ key: CaseTabKey; label: string; count?: number; alert?: boolean }> = [
    { key: 'facts', label: 'Qué pasó', count: analysis?.facts.length ?? 0 },
    { key: 'folios', label: 'Documentos', count: folios.length },
    {
      key: 'contradictions',
      label: 'No cuadra',
      count: openContradictionsCount,
      alert: openContradictionsCount > 0,
    },
    { key: 'missing', label: 'Te falta', count: pendingMissingCount },
    { key: 'agents', label: 'Análisis con IA' },
    { key: 'review', label: 'Revisar y enviar' },
  ];

  const handleTabKeyDown = (e: React.KeyboardEvent<HTMLButtonElement>, index: number) => {
    let nextIndex = -1;
    if (e.key === 'ArrowRight') nextIndex = (index + 1) % tabs.length;
    else if (e.key === 'ArrowLeft') nextIndex = (index - 1 + tabs.length) % tabs.length;
    else if (e.key === 'Home') nextIndex = 0;
    else if (e.key === 'End') nextIndex = tabs.length - 1;

    if (nextIndex !== -1) {
      e.preventDefault();
      const targetTab = tabs[nextIndex];
      if (targetTab) {
        onTabChange(targetTab.key);
        tabRefs.current[targetTab.key]?.focus();
      }
    }
  };

  const openEditModal = () => {
    setEditTitle(caseDetail.title);
    setEditCounterparty(caseDetail.counterparty ?? '');
    setEditRef(caseDetail.reference_number ?? '');
    setEditError(null);
    setEditOpen(true);
  };

  const handleSaveEdit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editTitle.trim()) {
      setEditError('El título del caso es obligatorio.');
      return;
    }
    setSavingEdit(true);
    setEditError(null);
    try {
      const updated = await workspace.updateCase({
        title: editTitle.trim(),
        counterparty: editCounterparty.trim() ? editCounterparty.trim() : null,
        reference_number: editRef.trim() ? editRef.trim() : null,
      });
      if (updated) {
        onCaseUpdated?.(updated);
        setEditOpen(false);
      } else {
        setEditError('No fue posible guardar los cambios. Intenta de nuevo.');
      }
    } catch (err) {
      setEditError(err instanceof ApiError ? err.message : 'No fue posible guardar los cambios.');
    } finally {
      setSavingEdit(false);
    }
  };

  const handleInvite = async (email: string) => {
    await casesApi.invite(caseDetail.id, { email, role: 'collaborator' });
    await workspace.reload();
    onNotify('verified', `Invitación enviada a ${email}.`);
  };

  const handleGlobalFileSelect = async (fileList: FileList | null) => {
    if (workspace.uploading || !fileList || fileList.length === 0) return;
    const files = Array.from(fileList);
    try {
      await workspace.uploadFiles(files);
    } catch {
      // Errors are surfaced via workspace toast notification.
    } finally {
      if (uploadInputRef.current) uploadInputRef.current.value = '';
    }
  };

  const handleOpenFolio = (folioId: string, citation?: FolioCitation | null) => {
    if (!folioId) {
      onNotify(
        'neutral',
        citation?.folio_code === 'Descripción'
          ? 'Esta cita proviene de la descripción general del expediente.'
          : 'Esta cita no está vinculada a un folio descargable.',
      );
      return;
    }
    if (!folios.some((f) => f.id === folioId)) {
      onNotify('neutral', 'El folio citado fue eliminado o ya no está disponible en el expediente.');
      return;
    }
    setInspectorDismissed(false);
    onInspectFolio(folioId, citation);
    void workspace.ensureFolioTranscription(folioId);
  };

  const handleCloseInspector = () => {
    setInspectorDismissed(true);
    onCloseInspector();
  };

  const showTopStaleBanner = Boolean(analysis?.is_stale);

  return (
    <div className="flex min-w-0 flex-1 items-start">
      <input
        ref={uploadInputRef}
        type="file"
        multiple
        tabIndex={-1}
        aria-hidden="true"
        onChange={(e) => void handleGlobalFileSelect(e.target.files)}
        className="hidden"
      />

      <div className="min-w-0 flex-1">
        <header className="border-b border-border px-4 py-6 sm:px-8">
          <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
            <div className="min-w-0">
              <h1 className="font-display text-platinum text-[21px] sm:text-[23px] font-semibold tracking-[-0.025em] leading-[1.22]">
                {caseDetail.title}
              </h1>

              <div className="mt-2.5 flex flex-wrap items-center gap-x-3 gap-y-1.5 text-xs text-ink-muted tabular-nums">
                <Badge tone={caseDetail.status === 'ready_to_file' ? 'verified' : 'review'}>
                  {CASE_STATUS_LABELS[caseDetail.status]}
                </Badge>
                {workspace.realtimeState === 'reconnecting' ? (
                  <span className="inline-flex items-center gap-1 text-state-warning">
                    <WifiOff className="h-3 w-3" aria-hidden="true" />
                    Reconectando…
                  </span>
                ) : null}
                {caseDetail.reference_number ? (
                  <>
                    <span aria-hidden="true" className="h-3 w-px bg-border-strong" />
                    <span className="font-code text-xs text-ink-secondary">
                      {caseDetail.reference_number}
                    </span>
                  </>
                ) : null}
                {caseDetail.counterparty ? (
                  <>
                    <span aria-hidden="true" className="h-3 w-px bg-border-strong" />
                    <span className="text-ink-secondary">{caseDetail.counterparty}</span>
                  </>
                ) : null}
              </div>
            </div>

            <div className="flex shrink-0 flex-wrap items-center gap-1.5">
              {!inspectedFolio && sortedFolios.length > 0 ? (
                <Button
                  size="sm"
                  variant="ghost"
                  onClick={() => {
                    setInspectorDismissed(false);
                    if (sortedFolios[0]) handleOpenFolio(sortedFolios[0].id, null);
                  }}
                  aria-label="Abrir inspector"
                  title="Inspector de folios"
                  className="hidden xl:inline-flex !px-0 w-7 sm:w-7"
                >
                  <PanelRightOpen className="h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                </Button>
              ) : null}
              <Button size="sm" variant="ghost" onClick={openEditModal}>
                <Pencil className="h-3.5 w-3.5" aria-hidden="true" />
                Editar
              </Button>
              <Button size="sm" variant="ghost" onClick={() => setInviteOpen(true)}>
                <UserPlus className="h-3.5 w-3.5" aria-hidden="true" />
                Invitar
              </Button>
              <Button
                size="sm"
                variant="secondary"
                disabled={approvedFactsCount === 0}
                onClick={onOpenReport}
              >
                <FileText className="h-3.5 w-3.5" aria-hidden="true" />
                Informe
              </Button>
            </div>
          </div>
        </header>

        <div className="space-y-6 px-4 py-6 pb-20 sm:px-8 lg:pb-16">
          {showTopStaleBanner ? (
            <div
              role="status"
              className="glass-panel flex flex-col gap-2.5 rounded-[var(--radius-md)] px-4 py-3 text-xs text-state-warning sm:flex-row sm:items-center sm:justify-between"
            >
              <div className="flex items-center gap-2">
                <AlertCircle className="h-3.5 w-3.5 shrink-0 text-accent" aria-hidden="true" />
                <p>{analysis?.stale_reason ?? 'Hay cambios recientes sin analizar.'}</p>
              </div>
              {activeTab !== 'agents' ? (
                <Button
                  size="sm"
                  variant="secondary"
                  disabled={workspace.runningAnalysis}
                  onClick={() => void workspace.runAnalysis()}
                  className="self-start sm:self-center"
                >
                  <RefreshCw className="h-3.5 w-3.5" aria-hidden="true" />
                  {workspace.runningAnalysis ? 'Actualizando…' : 'Actualizar análisis'}
                </Button>
              ) : null}
            </div>
          ) : null}

          {activeTab === 'facts' && analysis?.overview ? (
            <CaseOverviewCard
              overview={analysis.overview}
              factsCount={analysis.facts.length}
              contradictionsCount={openContradictionsCount}
              missingCount={pendingMissingCount}
              onTabChange={onTabChange}
              onOpenReport={onOpenReport}
            />
          ) : null}

          <nav
            aria-label="Secciones del caso"
            className="mask-fade-right no-scrollbar -mx-4 overflow-x-auto border-b border-border px-4 sm:-mx-8 sm:px-8 lg:hidden"
          >
            <div role="tablist" className="flex min-w-max items-center gap-5 pr-8">
              {tabs.map((tab, idx) => {
                const active = activeTab === tab.key;
                return (
                  <button
                    key={tab.key}
                    ref={(el) => {
                      tabRefs.current[tab.key] = el;
                    }}
                    id={`${tabIdPrefix}-tab-${tab.key}`}
                    type="button"
                    role="tab"
                    tabIndex={active ? 0 : -1}
                    aria-selected={active}
                    aria-controls={`${tabIdPrefix}-panel`}
                    onClick={() => onTabChange(tab.key)}
                    onKeyDown={(e) => handleTabKeyDown(e, idx)}
                    className={`relative inline-flex min-h-11 scroll-mt-20 items-center gap-1.5 py-2.5 text-sm whitespace-nowrap transition-colors duration-[var(--duration-fast)] ${
                      active ? 'font-semibold text-ink' : 'text-ink-muted hover:text-ink'
                    }`}
                  >
                    <span>{tab.label}</span>
                    {tab.count !== undefined ? (
                      <span
                        className={`text-xs tabular-nums ${
                          tab.alert ? 'font-semibold text-ink' : 'text-ink-muted'
                        }`}
                      >
                        {tab.count}
                      </span>
                    ) : null}
                    {active ? (
                      <span
                        aria-hidden="true"
                        className="absolute right-0 bottom-0 left-0 h-0.5 bg-accent"
                      />
                    ) : null}
                  </button>
                );
              })}
            </div>
          </nav>

          <div
            id={`${tabIdPrefix}-panel`}
            role="tabpanel"
            aria-labelledby={`${tabIdPrefix}-tab-${activeTab}`}
          >
            {activeTab === 'facts' ? (
              <FactsPanel
                facts={analysis?.facts ?? []}
                activeFolioId={effectiveInspectedFolioId}
                busyFactIds={workspace.busyFactIds}
                onSetStatus={workspace.setFactStatus}
                onOpenCitation={(citation) => handleOpenFolio(citation.folio_id, citation)}
              />
            ) : null}

            {activeTab === 'folios' ? (
              <FoliosPanel
                folios={folios}
                activeFolioId={effectiveInspectedFolioId}
                uploading={workspace.uploading}
                onUpload={workspace.uploadFiles}
                onTriggerUpload={triggerFilePicker}
                onInspect={(id) => handleOpenFolio(id, null)}
                onRetry={workspace.retryFolio}
                onDelete={workspace.deleteFolio}
                onNotify={onNotify}
              />
            ) : null}

            {activeTab === 'contradictions' ? (
              <ContradictionsPanel
                contradictions={analysis?.contradictions ?? []}
                onUpdateStatus={workspace.updateContradiction}
                onOpenCitation={(citation) => handleOpenFolio(citation.folio_id, citation)}
              />
            ) : null}

            {activeTab === 'missing' ? (
              <MissingEvidencePanel
                items={analysis?.missing_evidences ?? []}
                onUploadEvidence={() => {
                  onTabChange('folios');
                  triggerFilePicker();
                }}
              />
            ) : null}

            {activeTab === 'agents' ? (
              <AgentsTaskList
                agents={analysis?.agents ?? []}
                lastRunAt={analysis?.last_run_at ?? null}
                running={workspace.runningAnalysis}
                onRunAnalysis={workspace.runAnalysis}
                onNavigateTarget={(target) => {
                  if (target === 'report') {
                    onOpenReport();
                  } else {
                    onTabChange(target);
                  }
                }}
              />
            ) : null}

            {activeTab === 'review' ? (
              <FinalReviewPanel
                facts={analysis?.facts ?? []}
                contradictions={analysis?.contradictions ?? []}
                missingEvidences={analysis?.missing_evidences ?? []}
                isStale={analysis?.is_stale ?? false}
                runningAnalysis={workspace.runningAnalysis}
                onRunAnalysis={workspace.runAnalysis}
                onJumpToTab={onTabChange}
                onOpenReport={onOpenReport}
              />
            ) : null}
          </div>
        </div>
      </div>

      <FolioInspector
        folio={inspectedFolio}
        folios={folios}
        highlightCitation={activeCitation}
        onSelectFolio={(folioId) => handleOpenFolio(folioId, null)}
        onEnsureTranscription={workspace.ensureFolioTranscription}
        onClose={handleCloseInspector}
        onRetry={workspace.retryFolio}
        onDelete={workspace.deleteFolio}
        onNotify={onNotify}
      />

      <InviteMemberModal
        open={inviteOpen}
        members={caseDetail.members}
        onClose={() => setInviteOpen(false)}
        onInvite={handleInvite}
      />

      <Modal
        open={editOpen}
        title="Editar caso"
        onClose={() => {
          setEditError(null);
          setEditOpen(false);
        }}
      >
        <form onSubmit={handleSaveEdit} className="space-y-4">
          <div>
            <label htmlFor="edit-case-title" className="block text-xs font-medium text-ink">
              Título
            </label>
            <input
              id="edit-case-title"
              type="text"
              required
              value={editTitle}
              onChange={(e) => setEditTitle(e.target.value)}
              className="mt-1 h-11 w-full rounded-[var(--radius-sm)] border border-border-strong bg-surface px-3 text-base text-ink focus:border-focus focus:outline-2 focus:outline-offset-0 focus:outline-focus sm:h-9 sm:text-sm"
            />
          </div>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <div>
              <label htmlFor="edit-case-cp" className="block text-xs font-medium text-ink">
                Contraparte
              </label>
              <input
                id="edit-case-cp"
                type="text"
                value={editCounterparty}
                onChange={(e) => setEditCounterparty(e.target.value)}
                className="mt-1 h-11 w-full rounded-[var(--radius-sm)] border border-border-strong bg-surface px-3 text-base text-ink focus:border-focus focus:outline-2 focus:outline-offset-0 focus:outline-focus sm:h-9 sm:text-sm"
              />
            </div>
            <div>
              <label htmlFor="edit-case-ref" className="block text-xs font-medium text-ink">
                Referencia
              </label>
              <input
                id="edit-case-ref"
                type="text"
                value={editRef}
                onChange={(e) => setEditRef(e.target.value)}
                className="font-code mt-1 h-11 w-full rounded-[var(--radius-sm)] border border-border-strong bg-surface px-3 text-base text-ink tabular-nums focus:border-focus focus:outline-2 focus:outline-offset-0 focus:outline-focus sm:h-9 sm:text-sm"
              />
            </div>
          </div>
          {editError ? (
            <p role="alert" className="text-xs text-state-dispute">
              {editError}
            </p>
          ) : null}
          <div className="flex justify-end gap-2 pt-2">
            <Button
              variant="secondary"
              onClick={() => {
                setEditError(null);
                setEditOpen(false);
              }}
              disabled={savingEdit}
            >
              Cancelar
            </Button>
            <Button type="submit" variant="primary" disabled={savingEdit}>
              {savingEdit ? 'Guardando…' : 'Guardar'}
            </Button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
