import { createPortal } from 'react-dom';
import bg3dHeaderStrip from '../../assets/bg-3d-header-strip.webp';
import bg3dModalBase from '../../assets/bg-3d-modal-base.webp';
import { useEffect, useId, useMemo, useRef, useState } from 'react';
import {
  ClipboardCheck,
  FileText,
  FolderOpen,
  GitCompare,
  Plus,
  Scale,
  Search,
  Upload,
  X,
} from 'lucide-react';
import { useDialogFocusTrap } from '../../hooks/useDialogFocusTrap';
import type { CaseSummary, Contradiction, Fact, Folio } from '../../types/api';
import { formatDate, normalizeSearch } from '../../utils/format';

type CommandIconType =
  | 'create'
  | 'upload'
  | 'review'
  | 'report'
  | 'case'
  | 'folio'
  | 'fact'
  | 'contradiction';

export interface CommandItem {
  id: string;
  group: 'Acciones' | 'Casos' | 'Folios' | 'Hechos' | 'Contradicciones';
  icon: CommandIconType;
  label: string;
  meta?: string;
  keywords?: string;
  onSelect: () => void;
}

interface CommandPaletteProps {
  open: boolean;
  onClose: () => void;
  cases: CaseSummary[];
  activeCaseId: string | null;
  folios: Folio[];
  facts: Fact[];
  contradictions: Contradiction[];
  onCreateCase: () => void;
  onSelectCase: (caseId: string) => void;
  onInspectFolio: (folioId: string) => void;
  onJumpToTab: (tab: 'facts' | 'folios' | 'contradictions' | 'missing' | 'agents' | 'review') => void;
  onOpenReport: () => void;
  onTriggerUpload?: () => void;
}

const GROUP_ORDER: CommandItem['group'][] = [
  'Acciones',
  'Casos',
  'Folios',
  'Hechos',
  'Contradicciones',
];

export function CommandPalette({
  open,
  onClose,
  cases,
  activeCaseId,
  folios,
  facts,
  contradictions,
  onCreateCase,
  onSelectCase,
  onInspectFolio,
  onJumpToTab,
  onOpenReport,
  onTriggerUpload,
}: CommandPaletteProps) {
  const [query, setQuery] = useState('');
  const [activeIndex, setActiveIndex] = useState(0);
  const panelRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const optionRefs = useRef<Map<number, HTMLLIElement>>(new Map());
  const listboxId = useId();

  useDialogFocusTrap(open, panelRef, onClose, inputRef);

  useEffect(() => {
    if (!open) return;
    setQuery('');
    setActiveIndex(0);
  }, [open]);

  const items = useMemo<CommandItem[]>(() => {
    const list: CommandItem[] = [
      {
        id: 'action-create-case',
        group: 'Acciones',
        icon: 'create',
        label: 'Nuevo caso',
        meta: 'Crear expediente',
        keywords: 'crear nuevo expediente caso',
        onSelect: () => {
          onClose();
          onCreateCase();
        },
      },
    ];

    if (activeCaseId) {
      if (onTriggerUpload) {
        list.push({
          id: 'action-upload-folio',
          group: 'Acciones',
          icon: 'upload',
          label: 'Subir evidencia al caso actual',
          meta: 'Nuevo folio',
          keywords: 'subir archivo evidencia folio',
          onSelect: () => {
            onClose();
            onTriggerUpload();
          },
        });
      }
      list.push(
        {
          id: 'action-open-review',
          group: 'Acciones',
          icon: 'review',
          label: 'Ir a revisión final antes de radicar',
          meta: 'Lista de control',
          keywords: 'radicar revision final',
          onSelect: () => {
            onClose();
            onJumpToTab('review');
          },
        },
        {
          id: 'action-open-report',
          group: 'Acciones',
          icon: 'report',
          label: 'Ver informe de reclamación',
          meta: 'Solo lectura · PDF',
          keywords: 'informe reclamacion pdf',
          onSelect: () => {
            onClose();
            onOpenReport();
          },
        },
      );
    }

    for (const c of cases) {
      list.push({
        id: `case-${c.id}`,
        group: 'Casos',
        icon: 'case',
        label: c.title,
        meta: c.counterparty ?? `${c.folio_count} folios`,
        keywords: `${c.title} ${c.counterparty ?? ''} ${c.reference_number ?? ''}`,
        onSelect: () => {
          onClose();
          onSelectCase(c.id);
        },
      });
    }

    if (activeCaseId) {
      const sortedFolios = [...folios].sort((a, b) => a.folio_code.localeCompare(b.folio_code, undefined, { numeric: true }));
      for (const f of sortedFolios) {
        list.push({
          id: `folio-${f.id}`,
          group: 'Folios',
          icon: 'folio',
          label: `${f.folio_code} · ${f.file_name}`,
          meta: formatDate(f.extracted_date),
          keywords: `${f.folio_code} ${f.file_name} ${f.transcription ?? ''}`,
          onSelect: () => {
            onClose();
            onInspectFolio(f.id);
          },
        });
      }

      for (const fact of facts) {
        list.push({
          id: `fact-${fact.id}`,
          group: 'Hechos',
          icon: 'fact',
          label: fact.statement,
          meta: fact.citations.map((c) => c.folio_code).join(', ') || 'Sin fuente',
          keywords: `${fact.statement} ${fact.event_date ?? ''}`,
          onSelect: () => {
            onClose();
            onJumpToTab('facts');
          },
        });
      }

      for (const contradiction of contradictions) {
        list.push({
          id: `contradiction-${contradiction.id}`,
          group: 'Contradicciones',
          icon: 'contradiction',
          label: contradiction.summary,
          meta: `${contradiction.side_a.folio_code} vs ${contradiction.side_b.folio_code}`,
          keywords: `${contradiction.summary} ${contradiction.difference}`,
          onSelect: () => {
            onClose();
            onJumpToTab('contradictions');
          },
        });
      }
    }

    const q = normalizeSearch(query);
    if (!q) return list.slice(0, 12);

    return list
      .filter((item) => {
        const haystack = normalizeSearch(
          `${item.label} ${item.meta ?? ''} ${item.keywords ?? ''}`,
        );
        return haystack.includes(q);
      })
      .slice(0, 15);
  }, [
    activeCaseId,
    cases,
    contradictions,
    facts,
    folios,
    onClose,
    onCreateCase,
    onInspectFolio,
    onJumpToTab,
    onOpenReport,
    onSelectCase,
    onTriggerUpload,
    query,
  ]);

  useEffect(() => {
    setActiveIndex(0);
  }, [query]);

  useEffect(() => {
    setActiveIndex((prev) => (items.length === 0 ? 0 : Math.min(prev, items.length - 1)));
  }, [items.length]);

  useEffect(() => {
    if (!open) return;
    optionRefs.current.get(activeIndex)?.scrollIntoView({ block: 'nearest' });
  }, [activeIndex, open]);

  if (!open) return null;

  const groupedSections = GROUP_ORDER.map((group) => ({
    group,
    entries: items
      .map((item, idx) => ({ item, idx }))
      .filter(({ item }) => item.group === group),
  })).filter((section) => section.entries.length > 0);

  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'ArrowDown') {
      e.preventDefault();
      setActiveIndex((prev) => (items.length === 0 ? 0 : (prev + 1) % items.length));
    } else if (e.key === 'ArrowUp') {
      e.preventDefault();
      setActiveIndex((prev) =>
        items.length === 0 ? 0 : (prev - 1 + items.length) % items.length,
      );
    } else if (e.key === 'Enter' && items[activeIndex]) {
      e.preventDefault();
      items[activeIndex].onSelect();
    }
  };

  const renderIcon = (icon: CommandIconType) => {
    const cls = 'h-4 w-4 shrink-0 text-ink-muted';
    switch (icon) {
      case 'create':
        return <Plus className={cls} aria-hidden="true" />;
      case 'upload':
        return <Upload className={cls} aria-hidden="true" />;
      case 'review':
        return <ClipboardCheck className={cls} aria-hidden="true" />;
      case 'report':
        return <FileText className={cls} aria-hidden="true" />;
      case 'case':
        return <FolderOpen className={cls} aria-hidden="true" />;
      case 'folio':
        return <FileText className={cls} aria-hidden="true" />;
      case 'fact':
        return <Scale className={cls} aria-hidden="true" />;
      case 'contradiction':
        return <GitCompare className="h-4 w-4 shrink-0 text-state-dispute" aria-hidden="true" />;
    }
  };

  const activeOptionId = items[activeIndex] ? `cmd-opt-${items[activeIndex].id}` : undefined;

  return createPortal(
    <div
      className="fixed inset-0 z-50 flex items-start justify-center bg-obsidian/75 px-3 pt-14 sm:pt-24"
      role="dialog"
      aria-modal="true"
      aria-label="Buscador rápido"
      onMouseDown={(e) => {
        if (e.target === e.currentTarget) onClose();
      }}
    >
      <div
        ref={panelRef}
        tabIndex={-1}
        className="glass-panel-elevated relative w-full max-w-xl overflow-hidden rounded-[var(--radius-lg)] outline-none"
      >
        <div aria-hidden="true" className="pointer-events-none absolute top-0 right-0 z-0 h-28 w-64 select-none overflow-hidden opacity-20 [mask-image:radial-gradient(ellipse_closest-side_at_top_right,black_0%,transparent_100%)] [-webkit-mask-image:radial-gradient(ellipse_closest-side_at_top_right,black_0%,transparent_100%)]">
          <img src={bg3dHeaderStrip} alt="" className="h-full w-full object-cover object-right-top" />
        </div>
        <div className="relative z-10 flex items-center gap-2.5 border-b border-border px-4 py-3 transition-colors duration-[var(--duration-fast)] focus-within:border-border-strong focus-within:bg-surface-subtle/35">
          <Search className="h-4 w-4 shrink-0 text-ink-muted" aria-hidden="true" />
          <input
            ref={inputRef}
            type="text"
            role="combobox"
            aria-expanded="true"
            aria-controls={listboxId}
            aria-activedescendant={activeOptionId}
            aria-autocomplete="list"
            value={query}
            onKeyDown={handleKeyDown}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Buscar casos, folios, hechos o acciones…"
            aria-label="Buscar casos, folios, hechos o acciones"
            className="w-full bg-transparent text-base text-ink placeholder:text-ink-muted focus:outline-none sm:text-sm"
          />
          <button
            type="button"
            onClick={onClose}
            aria-label="Cerrar buscador rápido"
            className="inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-[var(--radius-sm)] text-ink-muted transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle hover:text-ink sm:hidden"
          >
            <X className="h-4 w-4" aria-hidden="true" />
          </button>
          <kbd className="font-code hidden rounded-[var(--radius-sm)] border border-border bg-surface-subtle px-1.5 py-0.5 text-[11px] leading-none font-medium text-ink-muted sm:inline-block">
            ESC
          </kbd>
        </div>

        <div aria-hidden="true" className="pointer-events-none absolute right-0 bottom-8 z-0 h-32 w-56 select-none overflow-hidden opacity-28 [mask-image:radial-gradient(ellipse_closest-side_at_bottom_right,black_0%,transparent_100%)] [-webkit-mask-image:radial-gradient(ellipse_closest-side_at_bottom_right,black_0%,transparent_100%)]">
          <img src={bg3dModalBase} alt="" className="h-full w-full object-cover object-right-bottom" />
        </div>
        <ul
          id={listboxId}
          role="listbox"
          aria-label="Resultados de búsqueda"
          className="thin-scrollbar relative z-10 max-h-[min(60vh,380px)] overflow-y-auto pt-1.5 pb-2.5"
        >
          {items.length === 0 ? (
            <li role="presentation" className="px-4 py-8 text-center text-sm text-ink-muted">
              No se encontraron coincidencias para «{query}».
            </li>
          ) : (
            groupedSections.map((section) => (
              <li key={section.group} role="presentation" className="mt-1 first:mt-0">
                <div className="label-micro px-3.5 pt-2.5 pb-1">
                  {section.group}
                </div>
                <ul role="group" aria-label={section.group}>
                  {section.entries.map(({ item, idx }) => {
                    const isSelected = idx === activeIndex;
                    return (
                      <li
                        key={item.id}
                        id={`cmd-opt-${item.id}`}
                        ref={(el) => {
                          if (el) optionRefs.current.set(idx, el);
                          else optionRefs.current.delete(idx);
                        }}
                        role="option"
                        aria-selected={isSelected}
                        onMouseEnter={() => setActiveIndex(idx)}
                        onClick={item.onSelect}
                        className={`mx-1.5 flex min-h-10 cursor-pointer items-center justify-between gap-3 rounded-[var(--radius-sm)] px-2.5 py-2 text-sm transition-colors duration-[var(--duration-fast)] sm:min-h-9 ${
                          isSelected
                            ? 'bg-surface-subtle text-ink'
                            : 'text-ink-secondary hover:bg-surface-subtle'
                        }`}
                      >
                        <span className="flex min-w-0 items-center gap-2.5">
                          {renderIcon(item.icon)}
                          <span className="truncate font-medium text-ink">{item.label}</span>
                        </span>
                        {item.meta ? (
                          <span className="shrink-0 text-xs text-ink-muted tabular-nums">
                            {item.meta}
                          </span>
                        ) : null}
                      </li>
                    );
                  })}
                </ul>
              </li>
            ))
          )}
        </ul>
        <div className="relative z-10 hidden items-center justify-between border-t border-border bg-rail/60 px-3.5 py-2 text-[11px] text-ink-muted sm:flex">
          <div className="flex items-center gap-3">
            <span className="inline-flex items-center gap-1">
              <kbd className="font-code rounded-[3px] border border-border bg-surface-subtle px-1 py-0.5 text-[10px] leading-none">↑↓</kbd>
              <span>Navegar</span>
            </span>
            <span className="inline-flex items-center gap-1">
              <kbd className="font-code rounded-[3px] border border-border bg-surface-subtle px-1 py-0.5 text-[10px] leading-none">↵</kbd>
              <span>Abrir</span>
            </span>
          </div>
          <span className="inline-flex items-center gap-1">
            <kbd className="font-code rounded-[3px] border border-border bg-surface-subtle px-1 py-0.5 text-[10px] leading-none">ESC</kbd>
            <span>Cerrar</span>
          </span>
        </div>
      </div>
    </div>,
    document.body,
  );
}
