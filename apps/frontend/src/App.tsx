import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  Bot,
  ClipboardCheck,
  FileSearch,
  FileText,
  Files,
  GitCompareArrows,
  ListChecks,
} from 'lucide-react';
import { ApiError } from './api/client';
import { casesApi } from './api/endpoints';
import { LoginView } from './components/auth/LoginView';
import { CaseListView } from './components/cases/CaseListView';
import { CreateCaseModal } from './components/cases/CreateCaseModal';
import {
  AppShell,
  type SidebarCaseContext,
  type SidebarNavItem,
} from './components/layout/AppShell';
import { CommandPalette } from './components/layout/CommandPalette';
import { SettingsModal } from './components/layout/SettingsModal';
import { ReportView } from './components/report/ReportView';
import { ErrorBoundary } from './components/ui/ErrorBoundary';
import { ToastRegion, type ToastItem } from './components/ui/Toast';
import { CaseWorkspaceView } from './components/workspace/CaseWorkspaceView';
import { useAuth } from './hooks/useAuth';
import { useCaseWorkspace } from './hooks/useCaseWorkspace';
import { useCommandK, useWorkspaceShortcuts } from './hooks/useKeyboardShortcut';
import { useUserSettings, type UserSettings } from './hooks/useUserSettings';
import type {
  CaseDetail,
  CaseSummary,
  CaseTabKey,
  CreateCasePayload,
  FolioCitation,
} from './types/api';

type RouteState =
  | { view: 'cases' }
  | { view: 'case'; caseId: string }
  | { view: 'report'; caseId: string };

function safeDecode(value: string): string | null {
  try {
    return decodeURIComponent(value);
  } catch {
    return null;
  }
}

function parseLocation(pathname: string): RouteState {
  const reportMatch = pathname.match(/^\/cases\/([^/]+)\/report\/?$/);
  if (reportMatch?.[1]) {
    const id = safeDecode(reportMatch[1]);
    return id ? { view: 'report', caseId: id } : { view: 'cases' };
  }
  const caseMatch = pathname.match(/^\/cases\/([^/]+)\/?$/);
  if (caseMatch?.[1]) {
    const id = safeDecode(caseMatch[1]);
    return id ? { view: 'case', caseId: id } : { view: 'cases' };
  }
  return { view: 'cases' };
}

function routeToPath(route: RouteState): string {
  if (route.view === 'case') return `/cases/${encodeURIComponent(route.caseId)}`;
  if (route.view === 'report') return `/cases/${encodeURIComponent(route.caseId)}/report`;
  return '/';
}

interface ActiveCaseControllerProps {
  caseId: string;
  mode: 'workspace' | 'report';
  user: NonNullable<ReturnType<typeof useAuth>['user']>;
  cases: CaseSummary[];
  settings: UserSettings;
  onUpdateSettings: (patch: Partial<UserSettings>) => void;
  hasBlockingModal: boolean;
  onGoHome: () => void;
  onOpenCase: (caseId: string) => void;
  onOpenReport: (caseId: string) => void;
  onOpenSettings: () => void;
  onCreateCase: () => void;
  onCaseUpdated: (updated: CaseDetail) => void;
  onLogout: () => void;
  onNotify: (tone: 'neutral' | 'verified' | 'dispute', message: string) => void;
}

function ActiveCaseController({
  caseId,
  mode,
  user,
  cases,
  settings,
  onUpdateSettings,
  hasBlockingModal,
  onGoHome,
  onOpenCase,
  onOpenReport,
  onOpenSettings,
  onCreateCase,
  onCaseUpdated,
  onLogout,
  onNotify,
}: ActiveCaseControllerProps) {
  const workspace = useCaseWorkspace(caseId, onNotify);
  const [activeTab, setActiveTab] = useState<CaseTabKey>('facts');
  const [inspectedFolioId, setInspectedFolioId] = useState<string | null>(null);
  const [activeCitation, setActiveCitation] = useState<FolioCitation | null>(null);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const uploadTriggerRef = useRef<(() => void) | null>(null);

  const togglePalette = useCallback(() => {
    if (hasBlockingModal) return;
    setPaletteOpen((prev) => {
      if (!prev && document.querySelector('[role="dialog"]')) return prev;
      return !prev;
    });
  }, [hasBlockingModal]);

  useEffect(() => {
    if (inspectedFolioId && !workspace.folios.some((f) => f.id === inspectedFolioId)) {
      setInspectedFolioId(null);
      setActiveCitation(null);
    }
  }, [inspectedFolioId, workspace.folios]);

  useCommandK(togglePalette);

  const handleShortcutTarget = useCallback(
    (target: CaseTabKey | 'report') => {
      if (target === 'report') {
        onOpenReport(caseId);
        return;
      }
      if (mode === 'report') onOpenCase(caseId);
      setActiveTab(target);
    },
    [caseId, mode, onOpenCase, onOpenReport],
  );

  useWorkspaceShortcuts(settings.enableShortcuts && !paletteOpen && !hasBlockingModal, handleShortcutTarget);

  const handleInspectFolio = useCallback((folioId: string, citation?: FolioCitation | null) => {
    setInspectedFolioId(folioId);
    setActiveCitation(citation ?? null);
  }, []);

  const caseTitle = workspace.caseDetail?.title ?? 'Caso';
  const totalFacts = workspace.analysis?.facts.length ?? 0;
  const approvedFacts =
    workspace.analysis?.facts.filter((f) => f.status === 'approved').length ?? 0;
  const openContradictions =
    workspace.analysis?.contradictions.filter((c) => c.status !== 'resolved').length ?? 0;
  const pendingMissing =
    workspace.analysis?.missing_evidences.filter((m) => !m.resolved).length ?? 0;

  const sidebarCaseContext = useMemo<SidebarCaseContext | undefined>(() => {
    if (!workspace.caseDetail) return undefined;
    return {
      title: workspace.caseDetail.title,
      approvedFacts,
      totalFacts,
      openContradictions,
      foliosCount: workspace.folios.length,
    };
  }, [
    approvedFacts,
    openContradictions,
    totalFacts,
    workspace.caseDetail,
    workspace.folios.length,
  ]);

  const sidebarItems = useMemo<SidebarNavItem[]>(() => {
    const goTab = (tab: CaseTabKey) => {
      if (mode === 'report') onOpenCase(caseId);
      setActiveTab(tab);
    };
    return [
      {
        key: 'facts',
        label: 'Qué pasó',
        shortcut: '1',
        group: 'expediente',
        icon: <ListChecks className="h-[15px] w-[15px]" strokeWidth={1.65} />,
        count: totalFacts,
        active: mode === 'workspace' && activeTab === 'facts',
        onClick: () => goTab('facts'),
      },
      {
        key: 'folios',
        label: 'Documentos',
        shortcut: '2',
        group: 'expediente',
        icon: <Files className="h-[15px] w-[15px]" strokeWidth={1.65} />,
        count: workspace.folios.length,
        active: mode === 'workspace' && activeTab === 'folios',
        onClick: () => goTab('folios'),
      },
      {
        key: 'contradictions',
        label: 'No cuadra',
        shortcut: '3',
        group: 'expediente',
        icon: <GitCompareArrows className="h-[15px] w-[15px]" strokeWidth={1.65} />,
        count: openContradictions,
        alert: openContradictions > 0,
        active: mode === 'workspace' && activeTab === 'contradictions',
        onClick: () => goTab('contradictions'),
      },
      {
        key: 'missing',
        label: 'Te falta',
        shortcut: '4',
        group: 'expediente',
        icon: <FileSearch className="h-[15px] w-[15px]" strokeWidth={1.65} />,
        count: pendingMissing,
        active: mode === 'workspace' && activeTab === 'missing',
        onClick: () => goTab('missing'),
      },
      {
        key: 'agents',
        label: 'Análisis con IA',
        shortcut: '5',
        group: 'sintesis',
        icon: <Bot className="h-[15px] w-[15px]" strokeWidth={1.65} />,
        active: mode === 'workspace' && activeTab === 'agents',
        onClick: () => goTab('agents'),
      },
      {
        key: 'review',
        label: 'Revisar y enviar',
        shortcut: '6',
        group: 'sintesis',
        icon: <ClipboardCheck className="h-[15px] w-[15px]" strokeWidth={1.65} />,
        active: mode === 'workspace' && activeTab === 'review',
        onClick: () => goTab('review'),
      },
      {
        key: 'report',
        label: 'Informe',
        shortcut: '7',
        group: 'sintesis',
        icon: <FileText className="h-[15px] w-[15px]" strokeWidth={1.65} />,
        active: mode === 'report',
        onClick: () => onOpenReport(caseId),
      },
    ];
  }, [
    activeTab,
    caseId,
    mode,
    onOpenCase,
    onOpenReport,
    openContradictions,
    pendingMissing,
    totalFacts,
    workspace.folios.length,
  ]);

  const breadcrumb =
    mode === 'report'
      ? [
          { label: caseTitle, onClick: () => onOpenCase(caseId) },
          { label: 'Informe de reclamación' },
        ]
      : [{ label: caseTitle }];

  return (
    <AppShell
      user={user}
      breadcrumb={breadcrumb}
      sidebarItems={sidebarItems}
      sidebarCaseContext={sidebarCaseContext}
      fullBleed={mode === 'workspace'}
      backdropKey={mode === 'report' ? 'report' : activeTab}
      onGoHome={onGoHome}
      onOpenCommandPalette={() => setPaletteOpen(true)}
      onOpenSettings={onOpenSettings}
      onLogout={onLogout}
    >
      {mode === 'report' ? (
        <ReportView
          caseId={caseId}
          settings={settings}
          onUpdateSettings={onUpdateSettings}
          onBack={() => onOpenCase(caseId)}
          onNotify={onNotify}
        />
      ) : (
        <CaseWorkspaceView
          workspace={workspace}
          activeTab={activeTab}
          onTabChange={setActiveTab}
          inspectedFolioId={inspectedFolioId}
          activeCitation={activeCitation}
          onInspectFolio={handleInspectFolio}
          onCloseInspector={() => {
            setInspectedFolioId(null);
            setActiveCitation(null);
          }}
          autoOpenInspector={settings.autoOpenInspector}
          onOpenReport={() => onOpenReport(caseId)}
          onCaseUpdated={onCaseUpdated}
          uploadTriggerRef={uploadTriggerRef}
          onNotify={onNotify}
        />
      )}

      <CommandPalette
        open={paletteOpen}
        onClose={() => setPaletteOpen(false)}
        cases={cases}
        activeCaseId={caseId}
        folios={workspace.folios}
        facts={workspace.analysis?.facts ?? []}
        contradictions={workspace.analysis?.contradictions ?? []}
        onCreateCase={onCreateCase}
        onSelectCase={onOpenCase}
        onInspectFolio={(folioId) => {
          if (mode === 'report') onOpenCase(caseId);
          handleInspectFolio(folioId, null);
        }}
        onJumpToTab={(tab) => {
          if (mode === 'report') onOpenCase(caseId);
          setActiveTab(tab);
        }}
        onOpenReport={() => onOpenReport(caseId)}
        onTriggerUpload={() => {
          if (mode === 'report') {
            onOpenCase(caseId);
            setActiveTab('folios');
          } else {
            uploadTriggerRef.current?.();
          }
        }}
      />
    </AppShell>
  );
}

function AppContent() {
  const auth = useAuth();
  const [route, setRoute] = useState<RouteState>(() => parseLocation(window.location.pathname));
  const [cases, setCases] = useState<CaseSummary[]>([]);
  const [casesLoading, setCasesLoading] = useState(false);
  const [casesError, setCasesError] = useState<string | null>(null);
  const { settings, updateSettings, resetSettings } = useUserSettings();
  const [createOpen, setCreateOpen] = useState(false);
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [toasts, setToasts] = useState<ToastItem[]>([]);
  const toastTimersRef = useRef<Map<string, number>>(new Map());

  const dismissToast = useCallback((id: string) => {
    const timer = toastTimersRef.current.get(id);
    if (timer !== undefined) {
      window.clearTimeout(timer);
      toastTimersRef.current.delete(id);
    }
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const notify = useCallback(
    (tone: ToastItem['tone'], message: string) => {
      const id = `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;
      const duration = tone === 'dispute' ? 5000 : 2600;
      setToasts((prev) => {
        const filtered = prev.filter((t) => {
          if (t.message === message) return false;
          if (tone !== 'dispute' && t.tone !== 'dispute') return false;
          return true;
        });
        return [...filtered.slice(-1), { id, tone, message }];
      });
      const timer = window.setTimeout(() => {
        dismissToast(id);
      }, duration);
      toastTimersRef.current.set(id, timer);
    },
    [dismissToast],
  );

  useEffect(() => {
    const timers = toastTimersRef.current;
    return () => {
      timers.forEach((timer) => window.clearTimeout(timer));
      timers.clear();
    };
  }, []);

  const navigate = useCallback((next: RouteState) => {
    const targetPath = routeToPath(next);
    if (window.location.pathname !== targetPath) {
      window.history.pushState(null, '', targetPath);
    }
    setRoute(next);
  }, []);

  useEffect(() => {
    const onPopState = () => setRoute(parseLocation(window.location.pathname));
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);

  const loadCases = useCallback(async () => {
    setCasesLoading(true);
    setCasesError(null);
    try {
      const list = await casesApi.list();
      setCases(list);
    } catch (err) {
      setCasesError(err instanceof ApiError ? err.message : 'No fue posible cargar los casos.');
    } finally {
      setCasesLoading(false);
    }
  }, []);

  useEffect(() => {
    if (auth.status === 'authenticated') {
      void loadCases();
    } else if (auth.status === 'unauthenticated') {
      setCases([]);
      setCasesError(null);
      setPaletteOpen(false);
      setCreateOpen(false);
      setSettingsOpen(false);
      toastTimersRef.current.forEach((timer) => window.clearTimeout(timer));
      toastTimersRef.current.clear();
      setToasts([]);
    }
  }, [auth.status, loadCases]);

  const toggleRootPalette = useCallback(() => {
    if (
      auth.status === 'authenticated' &&
      route.view === 'cases' &&
      !createOpen &&
      !settingsOpen
    ) {
      setPaletteOpen((prev) => !prev);
    }
  }, [auth.status, createOpen, route.view, settingsOpen]);

  useCommandK(toggleRootPalette);

  const handleCreateCase = async (payload: CreateCasePayload) => {
    const created = await casesApi.create(payload);
    setCases((prev) => [created, ...prev]);
    notify('verified', 'Caso creado.');
    navigate({ view: 'case', caseId: created.id });
  };

  const handleCaseUpdated = useCallback((updated: CaseDetail) => {
    setCases((prev) =>
      prev.map((c) =>
        c.id === updated.id
          ? {
              ...c,
              title: updated.title,
              counterparty: updated.counterparty,
              reference_number: updated.reference_number,
              status: updated.status,
              updated_at: updated.updated_at,
            }
          : c,
      ),
    );
  }, []);

  const handleLogout = useCallback(() => {
    void auth.logout();
  }, [auth]);

  if (auth.status === 'loading') {
    return (
      <main className="flex min-h-dvh items-center justify-center bg-canvas px-4">
        <p className="text-sm text-ink-secondary">Verificando sesión…</p>
      </main>
    );
  }

  if (auth.status === 'unauthenticated' || !auth.user) {
    return <LoginView error={auth.error} onRetry={() => void auth.refresh()} />;
  }

  return (
    <>
      {route.view === 'cases' ? (
        <AppShell
          user={auth.user}
          backdropKey="cases"
          onGoHome={() => navigate({ view: 'cases' })}
          onOpenCommandPalette={() => setPaletteOpen(true)}
          onOpenSettings={() => setSettingsOpen(true)}
          onLogout={handleLogout}
        >
          <CaseListView
            cases={cases}
            loading={casesLoading}
            error={casesError}
            onRetry={() => void loadCases()}
            onCreateCase={() => setCreateOpen(true)}
            onOpenCase={(caseId) => navigate({ view: 'case', caseId })}
          />

          <CommandPalette
            open={paletteOpen}
            onClose={() => setPaletteOpen(false)}
            cases={cases}
            activeCaseId={null}
            folios={[]}
            facts={[]}
            contradictions={[]}
            onCreateCase={() => setCreateOpen(true)}
            onSelectCase={(caseId) => navigate({ view: 'case', caseId })}
            onInspectFolio={() => undefined}
            onJumpToTab={() => undefined}
            onOpenReport={() => undefined}
          />
        </AppShell>
      ) : (
        <ActiveCaseController
          key={route.caseId}
          caseId={route.caseId}
          mode={route.view === 'report' ? 'report' : 'workspace'}
          user={auth.user}
          cases={cases}
          settings={settings}
          onUpdateSettings={updateSettings}
          hasBlockingModal={createOpen || settingsOpen}
          onGoHome={() => {
            void loadCases();
            navigate({ view: 'cases' });
          }}
          onOpenCase={(caseId) => navigate({ view: 'case', caseId })}
          onOpenReport={(caseId) => navigate({ view: 'report', caseId })}
          onOpenSettings={() => setSettingsOpen(true)}
          onCreateCase={() => setCreateOpen(true)}
          onCaseUpdated={handleCaseUpdated}
          onLogout={handleLogout}
          onNotify={notify}
        />
      )}

      <CreateCaseModal
        open={createOpen}
        onClose={() => setCreateOpen(false)}
        onSubmit={handleCreateCase}
      />

      <SettingsModal
        open={settingsOpen}
        user={auth.user}
        settings={settings}
        onUpdate={updateSettings}
        onReset={resetSettings}
        onLogout={handleLogout}
        onClose={() => setSettingsOpen(false)}
      />

      <ToastRegion toasts={toasts} onDismiss={dismissToast} />
    </>
  );
}

export function App() {
  return (
    <ErrorBoundary>
      <AppContent />
    </ErrorBoundary>
  );
}

export default App;
