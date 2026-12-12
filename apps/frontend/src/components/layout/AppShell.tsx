import bg3dAgents from '../../assets/bg-3d-agents.webp';
import bg3dCases from '../../assets/bg-3d-cases.webp';
import bg3dContradictions from '../../assets/bg-3d-contradictions.webp';
import bg3dFolios from '../../assets/bg-3d-folios.webp';
import bg3dMissing from '../../assets/bg-3d-missing.webp';
import bg3dReview from '../../assets/bg-3d-review.webp';
import bg3dLouvers from '../../assets/bg-3d-louvers.webp';
import bg3dReportDesk from '../../assets/bg-3d-report-desk.webp';
import bg3dRail from '../../assets/bg-3d-rail.webp';
import bg3dWorkspace from '../../assets/bg-3d-workspace.webp';

export type BackdropKey =
  | 'cases'
  | 'facts'
  | 'folios'
  | 'contradictions'
  | 'missing'
  | 'agents'
  | 'review'
  | 'report';

const BACKDROP_MAP: Record<BackdropKey, string> = {
  cases: bg3dCases,
  facts: bg3dWorkspace,
  folios: bg3dFolios,
  contradictions: bg3dContradictions,
  missing: bg3dMissing,
  agents: bg3dAgents,
  review: bg3dReview,
  report: bg3dReportDesk,
};
import type { ReactNode } from 'react';
import { ChevronRight, FolderOpen, LogOut, Search, Settings } from 'lucide-react';
import type { UserProfile } from '../../types/api';
import { EvidentiaLogo } from '../ui/EvidentiaLogo';

export interface SidebarNavItem {
  key: string;
  label: string;
  icon?: ReactNode;
  shortcut?: string;
  group?: 'expediente' | 'sintesis';
  count?: number;
  alert?: boolean;
  active: boolean;
  onClick: () => void;
}

export interface SidebarCaseContext {
  title: string;
  approvedFacts: number;
  totalFacts: number;
  openContradictions: number;
  foliosCount: number;
}

interface AppShellProps {
  user: UserProfile;
  breadcrumb?: Array<{ label: string; onClick?: () => void }>;
  sidebarItems?: SidebarNavItem[];
  sidebarCaseContext?: SidebarCaseContext;
  fullBleed?: boolean;
  backdropKey?: BackdropKey;
  onGoHome: () => void;
  onOpenCommandPalette: () => void;
  onOpenSettings: () => void;
  onLogout: () => void;
  children: ReactNode;
}

export function AppShell({
  user,
  breadcrumb = [],
  sidebarItems,
  sidebarCaseContext,
  fullBleed = false,
  backdropKey = 'cases',
  onGoHome,
  onOpenCommandPalette,
  onOpenSettings,
  onLogout,
  children,
}: AppShellProps) {
  const safeName = (user.full_name ?? '').trim();
  const initials = safeName
    ? safeName
        .split(/\s+/)
        .slice(0, 2)
        .map((part) => part[0]?.toUpperCase() ?? '')
        .join('')
    : 'U';

  const expedienteItems =
    sidebarItems?.filter((i) => (i.group ?? 'expediente') === 'expediente') ?? [];
  const sintesisItems = sidebarItems?.filter((i) => i.group === 'sintesis') ?? [];

  return (
    <div className="print-shell flex min-h-dvh bg-canvas text-ink lg:h-dvh lg:overflow-hidden">
      <a
        href="#main-content"
        className="sr-only focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50 focus:rounded-[var(--radius-sm)] focus:bg-primary focus:px-3 py-2 focus:text-xs focus:font-semibold focus:text-on-primary focus:outline-2 focus:outline-offset-2 focus:outline-focus"
      >
        Saltar al contenido principal
      </a>

      {/* Quiet Linear-grade desktop sidebar (220px) */}
      <aside className="no-print relative z-20 hidden w-[220px] shrink-0 flex-col justify-between overflow-hidden border-r border-border bg-rail/95 lg:flex">
        <div aria-hidden="true" className="pointer-events-none absolute inset-0 z-0 select-none overflow-hidden [mask-image:linear-gradient(to_bottom,transparent_16%,black_42%,black_58%,transparent_78%)] [-webkit-mask-image:linear-gradient(to_bottom,transparent_16%,black_42%,black_58%,transparent_78%)]">
          <img
            src={bg3dRail}
            alt=""
            className="h-full w-full object-cover object-bottom opacity-35"
          />
        </div>
        <div className="thin-scrollbar relative z-10 flex-1 overflow-y-auto">
          <div className="flex h-14 items-center px-4">
            <button
              type="button"
              onClick={onGoHome}
              className="flex items-center gap-2.5 text-[15px] font-semibold transition-opacity duration-[var(--duration-fast)] hover:opacity-90"
            >
              <EvidentiaLogo variant="3d" className="h-7 w-7 rounded-[7px] ring-1 ring-white/15 shadow-[0_4px_14px_rgba(0,0,0,0.85)]" />
              <span className="brand-wordmark">Evidentia</span>
            </button>
          </div>

          <div className="px-3 pb-4">
            <button
              type="button"
              onClick={onOpenCommandPalette}
              aria-label="Abrir buscador rápido"
              className="flex h-8 w-full items-center justify-between rounded-[var(--radius-sm)] border border-border bg-surface px-2.5 text-xs text-ink-muted transition-colors duration-[var(--duration-fast)] hover:border-border-strong hover:text-ink"
            >
              <span className="flex items-center gap-2">
                <Search className="h-3.5 w-3.5" aria-hidden="true" />
                <span>Buscar…</span>
              </span>
              <kbd className="font-code text-[11px] leading-none text-ink-muted">⌘K</kbd>
            </button>

            <nav aria-label="Navegación lateral" className="mt-4 space-y-6">
              <div>
                <button
                  type="button"
                  onClick={onGoHome}
                  aria-current={!sidebarItems ? 'page' : undefined}
                  className={`flex w-full items-center gap-2.5 rounded-[var(--radius-sm)] px-2.5 py-2 text-[13px] transition-colors duration-[var(--duration-fast)] ${
                    !sidebarItems
                      ? 'bg-surface-subtle font-medium text-ink'
                      : 'text-ink-secondary hover:bg-surface-subtle/60 hover:text-ink'
                  }`}
                >
                  <FolderOpen
                    className={`h-[15px] w-[15px] shrink-0 ${
                      !sidebarItems ? 'text-accent' : 'text-ink-muted'
                    }`}
                    strokeWidth={1.65}
                    aria-hidden="true"
                  />
                  <span>Casos</span>
                </button>
              </div>

              {expedienteItems.length > 0 ? (
                <div>
                  <p className="label-micro px-2.5 pb-2">Expediente</p>
                  <ul className="space-y-1">
                    {expedienteItems.map((item) => (
                      <li key={item.key}>
                        <button
                          type="button"
                          onClick={item.onClick}
                          aria-current={item.active ? 'page' : undefined}
                          className={`group flex w-full items-center justify-between gap-2 rounded-[var(--radius-sm)] px-2.5 py-2 text-[13px] transition-colors duration-[var(--duration-fast)] ${
                            item.active
                              ? 'bg-surface-subtle font-medium text-ink'
                              : 'text-ink-secondary hover:bg-surface-subtle/50 hover:text-ink'
                          }`}
                        >
                          <span className="flex min-w-0 items-center gap-2.5">
                            {item.icon ? (
                              <span
                                className={`shrink-0 ${
                                  item.active ? 'text-accent' : 'text-ink-muted'
                                }`}
                                aria-hidden="true"
                              >
                                {item.icon}
                              </span>
                            ) : null}
                            <span className="truncate">{item.label}</span>
                          </span>
                          <span className="flex shrink-0 items-center gap-1.5">
                            {item.count !== undefined ? (
                              <span
                                className={`text-xs tabular-nums ${
                                  item.alert ? 'font-medium text-ink' : 'text-ink-muted'
                                }`}
                              >
                                {item.count}
                              </span>
                            ) : null}
                            {item.shortcut ? (
                              <kbd className="font-code hidden text-[10px] leading-none text-ink-muted/70 group-hover:inline">
                                {item.shortcut}
                              </kbd>
                            ) : null}
                          </span>
                        </button>
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}

              {sintesisItems.length > 0 ? (
                <div>
                  <p className="label-micro px-2.5 pb-2">Síntesis</p>
                  <ul className="space-y-1">
                    {sintesisItems.map((item) => (
                      <li key={item.key}>
                        <button
                          type="button"
                          onClick={item.onClick}
                          aria-current={item.active ? 'page' : undefined}
                          className={`group flex w-full items-center justify-between gap-2 rounded-[var(--radius-sm)] px-2.5 py-2 text-[13px] transition-colors duration-[var(--duration-fast)] ${
                            item.active
                              ? 'bg-surface-subtle font-medium text-ink'
                              : 'text-ink-secondary hover:bg-surface-subtle/50 hover:text-ink'
                          }`}
                        >
                          <span className="flex min-w-0 items-center gap-2.5">
                            {item.icon ? (
                              <span
                                className={`shrink-0 ${
                                  item.active ? 'text-accent' : 'text-ink-muted'
                                }`}
                                aria-hidden="true"
                              >
                                {item.icon}
                              </span>
                            ) : null}
                            <span className="truncate">{item.label}</span>
                          </span>
                          {item.shortcut ? (
                            <kbd className="font-code text-[10px] leading-none text-ink-muted/60 group-hover:text-ink-muted">
                              {item.shortcut}
                            </kbd>
                          ) : null}
                        </button>
                      </li>
                    ))}
                  </ul>
                </div>
              ) : null}
            </nav>
          </div>
        </div>

        {sidebarCaseContext ? (
          <div className="relative z-10 shrink-0 border-t border-border px-3 py-3">
            <div className="glass-panel rounded-[var(--radius-sm)] p-3">
            <div className="flex items-center justify-between gap-2">
              <p className="label-micro">Expediente activo</p>
              <span className="h-1.5 w-1.5 rounded-full bg-ink-secondary" aria-hidden="true" />
            </div>
            <p className="mt-1 line-clamp-2 text-xs font-medium leading-[1.45] text-ink">
              {sidebarCaseContext.title}
            </p>
            <div className="mt-3 space-y-2">
              <div>
                <div className="flex items-center justify-between text-[11px] tabular-nums">
                  <span className="text-ink-muted">Hechos aprobados</span>
                  <span className="font-medium text-ink-secondary">
                    {sidebarCaseContext.approvedFacts}/{sidebarCaseContext.totalFacts}
                  </span>
                </div>
                <div className="mt-1.5 h-1 w-full overflow-hidden rounded-full bg-surface-raised">
                  <div
                    className="h-full rounded-full bg-accent transition-[width] duration-[var(--duration-normal)]"
                    style={{
                      width: `${
                        sidebarCaseContext.totalFacts > 0
                          ? Math.round(
                              (sidebarCaseContext.approvedFacts / sidebarCaseContext.totalFacts) *
                                100,
                            )
                          : 0
                      }%`,
                    }}
                  />
                </div>
              </div>
              <div className="flex items-center justify-between pt-0.5 text-[11px] tabular-nums">
                <span className="text-ink-muted">Folios</span>
                <span className="text-ink-secondary">{sidebarCaseContext.foliosCount}</span>
              </div>
              <div className="flex items-center justify-between text-[11px] tabular-nums">
                <span className="text-ink-muted">Contradicciones</span>
                <span
                  className={
                    sidebarCaseContext.openContradictions > 0
                      ? 'font-medium text-ink'
                      : 'text-ink-secondary'
                  }
                >
                  {sidebarCaseContext.openContradictions === 0
                    ? 'Resueltas'
                    : `${sidebarCaseContext.openContradictions} abierta${
                        sidebarCaseContext.openContradictions === 1 ? '' : 's'
                      }`}
                </span>
              </div>
            </div>
            </div>
          </div>
        ) : null}

        <div className="relative z-10 shrink-0 border-t border-border bg-rail/85 px-2.5 py-2.5 backdrop-blur-sm">
          <div className="flex items-center justify-between gap-1">
            <button
              type="button"
              onClick={onOpenSettings}
              aria-label="Abrir ajustes de cuenta y preferencias"
              title="Ajustes"
              className="group flex min-w-0 flex-1 items-center justify-between gap-2 rounded-[var(--radius-sm)] px-1.5 py-1.5 text-left transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle"
            >
              <span className="flex min-w-0 items-center gap-2.5">
                <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-surface-raised text-[11px] font-medium text-ink">
                  {initials}
                </span>
                <span className="truncate text-xs font-medium text-ink-secondary group-hover:text-ink">
                  {safeName || 'Usuario'}
                </span>
              </span>
              <Settings
                className="h-3.5 w-3.5 shrink-0 text-ink-muted opacity-70 transition-opacity duration-[var(--duration-fast)] group-hover:text-ink group-hover:opacity-100"
                aria-hidden="true"
              />
            </button>
            <button
              type="button"
              onClick={onLogout}
              title="Cerrar sesión"
              aria-label="Cerrar sesión"
              className="shrink-0 rounded-[var(--radius-sm)] p-1.5 text-ink-muted transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle hover:text-ink"
            >
              <LogOut className="h-3.5 w-3.5" aria-hidden="true" />
            </button>
          </div>
        </div>
      </aside>

      {/* Main workstation column */}
      <div className="print-scroll-column thin-scrollbar relative flex min-w-0 flex-1 flex-col bg-canvas lg:h-dvh lg:overflow-y-auto">
        <div
          aria-hidden="true"
          className="no-print pointer-events-none fixed inset-y-0 right-0 left-0 z-0 select-none overflow-hidden lg:left-[220px]"
        >
          <img
            src={bg3dLouvers}
            alt=""
            className="absolute top-0 right-0 h-[320px] w-[760px] max-w-full object-cover object-right-top opacity-25 [mask-image:radial-gradient(ellipse_at_top_right,black_0%,transparent_70%)] [-webkit-mask-image:radial-gradient(ellipse_at_top_right,black_0%,transparent_70%)]"
          />
          <img
            key={backdropKey}
            src={BACKDROP_MAP[backdropKey]}
            alt=""
            className={`h-full w-full object-cover object-bottom transition-opacity duration-500 ${
              backdropKey === 'facts' ? 'opacity-20 lg:opacity-38' : 'opacity-20 lg:opacity-48'
            }`}
          />
          <div className="absolute inset-0 bg-gradient-to-b from-canvas/88 via-canvas/50 to-transparent" />
        </div>
        <header className="no-print sticky top-0 z-30 flex h-12 shrink-0 items-center justify-between gap-2 border-b border-border bg-canvas/80 px-4 backdrop-blur-md sm:px-8">
          <nav aria-label="Ruta actual" className="flex min-w-0 items-center gap-1.5 text-xs">
            <button
              type="button"
              onClick={onGoHome}
              className="flex shrink-0 items-center gap-2 text-sm font-semibold tracking-[-0.02em] text-ink lg:hidden"
            >
              <EvidentiaLogo variant="3d" className="h-6 w-6 rounded-[6px] ring-1 ring-white/15" />
              <span className="brand-wordmark">Evidentia</span>
            </button>

            <button
              type="button"
              onClick={onGoHome}
              className="hidden shrink-0 text-ink-muted transition-colors duration-[var(--duration-fast)] hover:text-ink lg:inline"
            >
              Casos
            </button>

            {breadcrumb.map((item, idx) => {
              const isLast = idx === breadcrumb.length - 1;
              const hideIntermediateOnMobile = breadcrumb.length > 1 && !isLast;
              return (
                <div
                  key={`${item.label}-${idx}`}
                  className={`${
                    hideIntermediateOnMobile ? 'hidden sm:flex' : 'flex'
                  } min-w-0 items-center gap-1.5`}
                >
                  <ChevronRight
                    className="h-3.5 w-3.5 shrink-0 text-ink-muted"
                    aria-hidden="true"
                  />
                  {item.onClick && !isLast ? (
                    <button
                      type="button"
                      onClick={item.onClick}
                      className="truncate text-ink-secondary transition-colors duration-[var(--duration-fast)] hover:text-ink"
                    >
                      {item.label}
                    </button>
                  ) : (
                    <span
                      aria-current={isLast ? 'page' : undefined}
                      className="truncate font-medium text-ink"
                    >
                      {item.label}
                    </span>
                  )}
                </div>
              );
            })}
          </nav>

          <div className="flex shrink-0 items-center gap-1.5 lg:hidden">
            <button
              type="button"
              onClick={onOpenCommandPalette}
              aria-label="Abrir buscador rápido"
              className="inline-flex h-10 w-10 items-center justify-center rounded-[var(--radius-sm)] text-ink-secondary hover:bg-surface-subtle hover:text-ink"
            >
              <Search className="h-4 w-4" aria-hidden="true" />
            </button>
            <button
              type="button"
              onClick={onOpenSettings}
              aria-label="Abrir ajustes"
              className="inline-flex h-10 w-10 items-center justify-center rounded-[var(--radius-sm)] text-ink-secondary hover:bg-surface-subtle hover:text-ink"
            >
              <span className="flex h-6 w-6 items-center justify-center rounded-full bg-surface-raised text-[11px] font-medium text-ink">
                {initials}
              </span>
            </button>
            <button
              type="button"
              onClick={onLogout}
              aria-label="Cerrar sesión"
              className="inline-flex h-10 w-10 items-center justify-center rounded-[var(--radius-sm)] text-ink-muted hover:bg-surface-subtle hover:text-ink"
            >
              <LogOut className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>
        </header>

        {fullBleed ? (
          <main id="main-content" tabIndex={-1} className="relative flex min-w-0 flex-1 flex-col outline-none">
            {children}
          </main>
        ) : (
          <main
            id="main-content"
            tabIndex={-1}
            className="relative w-full flex-1 px-4 pt-7 pb-20 outline-none sm:px-8 lg:px-10 lg:pt-8 lg:pb-16"
          >
            {children}
          </main>
        )}
        <p className="border-t border-border px-4 py-3 text-center text-[11px] text-ink-muted sm:px-8">
          Evidentia ordena y analiza tus pruebas con IA. No reemplaza la asesoría de un abogado. Puedes borrar tus documentos y casos cuando quieras.
        </p>
      </div>
    </div>
  );
}
