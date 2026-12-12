import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError } from '../api/client';
import { analysisApi, casesApi, evidencesApi, normalizeFolio } from '../api/endpoints';
import { resolveErrorMessage } from '../api/errorCatalog';
import { CaseRealtimeClient } from '../api/signalr';
import type {
  AnalysisResponse,
  CaseDetail,
  ContradictionStatus,
  FactStatus,
  Folio,
  UpdateCasePayload,
} from '../types/api';

export interface UseCaseWorkspaceResult {
  caseDetail: CaseDetail | null;
  folios: Folio[];
  analysis: AnalysisResponse | null;
  loading: boolean;
  error: string | null;
  uploading: boolean;
  runningAnalysis: boolean;
  busyFactIds: Set<string>;
  realtimeState: 'connected' | 'reconnecting' | 'disconnected';
  reload: () => Promise<void>;
  updateCase: (payload: UpdateCasePayload) => Promise<CaseDetail>;
  uploadFiles: (files: File[]) => Promise<Folio[]>;
  retryFolio: (evidenceId: string) => Promise<void>;
  deleteFolio: (evidenceId: string) => Promise<boolean>;
  ensureFolioTranscription: (evidenceId: string) => Promise<void>;
  setFactStatus: (factId: string, status: FactStatus) => Promise<void>;
  updateContradiction: (
    contradictionId: string,
    status: ContradictionStatus,
    note?: string,
  ) => Promise<boolean>;
  runAnalysis: () => Promise<void>;
}

export function useCaseWorkspace(
  caseId: string,
  onNotify: (tone: 'neutral' | 'verified' | 'dispute', message: string) => void,
): UseCaseWorkspaceResult {
  const [caseDetail, setCaseDetail] = useState<CaseDetail | null>(null);
  const caseDetailRef = useRef<CaseDetail | null>(null);
  caseDetailRef.current = caseDetail;
  const [folios, setFolios] = useState<Folio[]>([]);
  const foliosRef = useRef<Folio[]>([]);
  foliosRef.current = folios;
  const [analysis, setAnalysis] = useState<AnalysisResponse | null>(null);
  const analysisRef = useRef<AnalysisResponse | null>(null);
  analysisRef.current = analysis;
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [uploading, setUploading] = useState(false);
  const [runningAnalysis, setRunningAnalysis] = useState(false);
  const [busyFactIds, setBusyFactIds] = useState<Set<string>>(() => new Set());
  const [realtimeState, setRealtimeState] = useState<'connected' | 'reconnecting' | 'disconnected'>(
    'disconnected',
  );

  const realtimeRef = useRef<CaseRealtimeClient | null>(null);
  const reloadSeqRef = useRef(0);
  const analysisSeqRef = useRef(0);
  const evidencesSeqRef = useRef(0);
  const busyFactsRef = useRef<Set<string>>(new Set());
  const fetchingTranscriptIdsRef = useRef<Set<string>>(new Set());
  const evidencesDebounceRef = useRef<number | null>(null);
  const analysisDebounceRef = useRef<number | null>(null);

  const reload = useCallback(async () => {
    const seq = ++reloadSeqRef.current;
    evidencesSeqRef.current += 1;
    analysisSeqRef.current += 1;
    setError(null);
    try {
      const [detailRes, foliosRes, analysisRes] = await Promise.all([
        casesApi.get(caseId),
        evidencesApi.list(caseId),
        analysisApi.get(caseId),
      ]);
      if (seq !== reloadSeqRef.current) return;
      setCaseDetail(detailRes);
      setFolios(foliosRes);
      setAnalysis(analysisRes);
    } catch (err) {
      if (seq !== reloadSeqRef.current) return;
      const msg = err instanceof ApiError ? err.message : 'No fue posible cargar el expediente.';
      setError(msg);
    } finally {
      if (seq === reloadSeqRef.current) {
        setLoading(false);
      }
    }
  }, [caseId]);

  useEffect(() => {
    setLoading(true);
    void reload();
  }, [reload]);

  const refreshEvidences = useCallback(() => {
    if (evidencesDebounceRef.current !== null) {
      window.clearTimeout(evidencesDebounceRef.current);
    }
    evidencesDebounceRef.current = window.setTimeout(() => {
      evidencesDebounceRef.current = null;
      const seq = ++evidencesSeqRef.current;
      void evidencesApi
        .list(caseId)
        .then((res) => {
          if (seq !== evidencesSeqRef.current) return;
          // Preserve already-fetched transcriptions from on-demand GET /evidences/{id}
          setFolios((prev) => {
            const byId = new Map(prev.map((f) => [f.id, f]));
            return res.map((f) => {
              const existing = byId.get(f.id);
              if (existing?.transcription && !f.transcription) {
                return { ...f, transcription: existing.transcription };
              }
              return f;
            });
          });
        })
        .catch(() => undefined);
    }, 300);
  }, [caseId]);

  const refreshAnalysis = useCallback(() => {
    if (analysisDebounceRef.current !== null) {
      window.clearTimeout(analysisDebounceRef.current);
    }
    analysisDebounceRef.current = window.setTimeout(() => {
      analysisDebounceRef.current = null;
      const seq = ++analysisSeqRef.current;
      void analysisApi
        .get(caseId)
        .then((res) => {
          if (seq === analysisSeqRef.current) setAnalysis(res);
        })
        .catch(() => undefined);
    }, 300);
  }, [caseId]);

  useEffect(() => {
    return () => {
      if (evidencesDebounceRef.current !== null) window.clearTimeout(evidencesDebounceRef.current);
      if (analysisDebounceRef.current !== null) window.clearTimeout(analysisDebounceRef.current);
    };
  }, [caseId]);

  useEffect(() => {
    const client = new CaseRealtimeClient();
    realtimeRef.current = client;

    void client.connect(caseId, {
      onConnectionStateChange: setRealtimeState,
      onReconnected: () => {
        void reload();
      },
      onEvidenceUpdated: (rawFolio) => {
        setFolios((prev) => {
          const existingIdx = prev.findIndex((f) => f.id === rawFolio.id);
          const normalized = normalizeFolio(
            caseId,
            rawFolio as unknown as Record<string, unknown>,
            existingIdx >= 0 ? existingIdx : prev.length,
          );
          if (existingIdx < 0) return [normalized, ...prev];
          const existing = prev[existingIdx]!;
          const merged: Folio = {
            ...existing,
            ...normalized,
            folio_code: rawFolio.folio_code || existing.folio_code,
            transcription: normalized.transcription ?? existing.transcription,
          };
          return prev.map((f) => (f.id === merged.id ? merged : f));
        });
      },
      onEvidencesChanged: refreshEvidences,
      onAgentUpdated: (updatedTask) => {
        setAnalysis((prev) => {
          if (!prev) return prev;
          const exists = prev.agents.some((a) => a.agent === updatedTask.agent);
          return {
            ...prev,
            agents: exists
              ? prev.agents.map((a) => (a.agent === updatedTask.agent ? updatedTask : a))
              : [...prev.agents, updatedTask],
          };
        });
      },
      onAnalysisUpdated: refreshAnalysis,
      onErrorCode: (code) => {
        onNotify('dispute', resolveErrorMessage(code, undefined));
      },
      onAnalysisStale: (reason) => {
        setAnalysis((prev) =>
          prev
            ? {
                ...prev,
                is_stale: true,
                stale_reason:
                  reason ?? 'Hay cambios recientes en los folios desde el último análisis.',
              }
            : prev,
        );
      },
    });

    return () => {
      void client.disconnect();
    };
  }, [caseId, reload, refreshEvidences, refreshAnalysis, onNotify]);

  // Automatic 4-second polling fallback while evidences or analysis agents are actively processing
  const hasInFlightEvidences = folios.some(
    (f) => f.status === 'pending' || f.status === 'processing',
  );
  const hasInFlightAnalysis = Boolean(
    analysis?.agents.some((a) => a.status === 'queued' || a.status === 'running'),
  );

  useEffect(() => {
    if (!hasInFlightEvidences && !hasInFlightAnalysis) return;
    const timer = window.setInterval(() => {
      if (hasInFlightEvidences) refreshEvidences();
      if (hasInFlightAnalysis) refreshAnalysis();
    }, 4000);
    return () => window.clearInterval(timer);
  }, [hasInFlightEvidences, hasInFlightAnalysis, refreshEvidences, refreshAnalysis]);

  const updateCase = useCallback(
    async (payload: UpdateCasePayload) => {
      const updated = await casesApi.update(caseId, payload, caseDetailRef.current);
      setCaseDetail(updated);
      if (payload.description !== undefined) {
        refreshAnalysis();
      }
      onNotify('verified', 'Datos del caso actualizados.');
      return updated;
    },
    [caseId, onNotify, refreshAnalysis],
  );

  const uploadFiles = useCallback(
    async (files: File[]) => {
      setUploading(true);
      try {
        const created = await evidencesApi.upload(caseId, files);
        setFolios((prev) => {
          const createdIds = new Set(created.map((f) => f.id));
          return [...created, ...prev.filter((f) => !createdIds.has(f.id))];
        });
        setAnalysis((prev) =>
          prev
            ? {
                ...prev,
                is_stale: true,
                stale_reason: 'Se incorporaron nuevos folios después del último análisis.',
              }
            : prev,
        );
        onNotify(
          'verified',
          created.length === 1
            ? `Folio ${created[0]?.folio_code ?? ''} incorporado.`
            : `${created.length} folios incorporados.`,
        );
        return created;
      } catch (err) {
        const msg = err instanceof ApiError ? err.message : 'No fue posible subir la evidencia.';
        onNotify('dispute', msg);
        throw err;
      } finally {
        setUploading(false);
      }
    },
    [caseId, onNotify],
  );

  const retryFolio = useCallback(
    async (evidenceId: string) => {
      try {
        const existing = foliosRef.current.find((f) => f.id === evidenceId);
        const updated = await evidencesApi.retry(caseId, evidenceId, existing);
        setFolios((prev) => prev.map((f) => (f.id === evidenceId ? updated : f)));
        onNotify('neutral', `Reintento iniciado para ${updated.folio_code}.`);
      } catch (err) {
        const msg = err instanceof ApiError ? err.message : 'No fue posible reintentar el folio.';
        onNotify('dispute', msg);
      }
    },
    [caseId, onNotify],
  );

  const deleteFolio = useCallback(
    async (evidenceId: string): Promise<boolean> => {
      try {
        await evidencesApi.remove(caseId, evidenceId);
        setFolios((prev) => prev.filter((f) => f.id !== evidenceId));
        setAnalysis((prev) =>
          prev
            ? {
                ...prev,
                is_stale: true,
                stale_reason: 'Se eliminó un folio después del último análisis.',
              }
            : prev,
        );
        onNotify('neutral', 'Folio eliminado del expediente.');
        return true;
      } catch (err) {
        const msg = err instanceof ApiError ? err.message : 'No fue posible eliminar el folio.';
        onNotify('dispute', msg);
        return false;
      }
    },
    [caseId, onNotify],
  );

  const ensureFolioTranscription = useCallback(
    async (evidenceId: string) => {
      const target = foliosRef.current.find((f) => f.id === evidenceId);
      if (!target || target.transcription || target.status !== 'ready') return;
      if (fetchingTranscriptIdsRef.current.has(evidenceId)) return;
      fetchingTranscriptIdsRef.current.add(evidenceId);
      try {
        const hydrated = await evidencesApi.get(caseId, evidenceId, target);
        setFolios((prev) => prev.map((f) => (f.id === evidenceId ? hydrated : f)));
      } catch {
        // Ignore on-demand hydration failure (e.g. legacy mock without GET /evidences/{id})
      } finally {
        fetchingTranscriptIdsRef.current.delete(evidenceId);
      }
    },
    [caseId],
  );

  const setFactStatus = useCallback(
    async (factId: string, status: FactStatus) => {
      if (busyFactsRef.current.has(factId)) return;
      busyFactsRef.current.add(factId);
      setBusyFactIds(new Set(busyFactsRef.current));

      const previousFact = analysisRef.current?.facts.find((f) => f.id === factId);
      setAnalysis((prev) => {
        if (!prev) return prev;
        return {
          ...prev,
          facts: prev.facts.map((f) => (f.id === factId ? { ...f, status } : f)),
        };
      });

      try {
        const updated = await analysisApi.updateFactStatus(caseId, factId, status, previousFact);
        setAnalysis((prev) =>
          prev
            ? {
                ...prev,
                facts: prev.facts.map((f) => (f.id === factId ? updated : f)),
              }
            : prev,
        );
      } catch (err) {
        if (previousFact) {
          const rollback = previousFact;
          setAnalysis((prev) =>
            prev
              ? {
                  ...prev,
                  facts: prev.facts.map((f) => (f.id === factId ? rollback : f)),
                }
              : prev,
          );
        }
        const msg = err instanceof ApiError ? err.message : 'No fue posible actualizar el hecho.';
        onNotify('dispute', msg);
      } finally {
        busyFactsRef.current.delete(factId);
        setBusyFactIds(new Set(busyFactsRef.current));
      }
    },
    [caseId, onNotify],
  );

  const updateContradiction = useCallback(
    async (
      contradictionId: string,
      status: ContradictionStatus,
      note?: string,
    ): Promise<boolean> => {
      try {
        const currentCon = analysisRef.current?.contradictions.find((c) => c.id === contradictionId);
        const updated = await analysisApi.updateContradiction(
          caseId,
          contradictionId,
          status,
          note,
          currentCon,
        );
        setAnalysis((prev) =>
          prev
            ? {
                ...prev,
                contradictions: prev.contradictions.map((c) =>
                  c.id === contradictionId ? updated : c,
                ),
              }
            : prev,
        );
        onNotify('verified', 'Estado de contradicción actualizado.');
        return true;
      } catch (err) {
        const msg =
          err instanceof ApiError ? err.message : 'No fue posible actualizar la contradicción.';
        onNotify('dispute', msg);
        return false;
      }
    },
    [caseId, onNotify],
  );

  const runAnalysis = useCallback(async () => {
    setRunningAnalysis(true);
    const seq = ++analysisSeqRef.current;
    try {
      const updated = await analysisApi.run(caseId);
      if (seq === analysisSeqRef.current) {
        setAnalysis(updated);
      }
      onNotify('neutral', 'Análisis iniciado sobre los folios vigentes.');
    } catch (err) {
      const msg = err instanceof ApiError ? err.message : 'No fue posible ejecutar el análisis.';
      onNotify('dispute', msg);
    } finally {
      setRunningAnalysis(false);
    }
  }, [caseId, onNotify]);

  return {
    caseDetail,
    folios,
    analysis,
    loading,
    error,
    uploading,
    runningAnalysis,
    busyFactIds,
    realtimeState,
    reload,
    updateCase,
    uploadFiles,
    retryFolio,
    deleteFolio,
    ensureFolioTranscription,
    setFactStatus,
    updateContradiction,
    runAnalysis,
  };
}
