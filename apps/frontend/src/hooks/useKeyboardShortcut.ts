import { useEffect } from 'react';
import type { CaseTabKey } from '../types/api';

function isEditableElement(target: EventTarget | null): boolean {
  if (!(target instanceof HTMLElement)) return false;
  const tag = target.tagName;
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || target.isContentEditable;
}

export function useCommandK(onTrigger: () => void, enabled = true): void {
  useEffect(() => {
    if (!enabled) return;
    const handleKeyDown = (event: KeyboardEvent) => {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'k') {
        if (isEditableElement(event.target)) return;
        event.preventDefault();
        onTrigger();
      }
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [onTrigger, enabled]);
}

const WORKSPACE_SHORTCUT_MAP: Record<string, CaseTabKey | 'report'> = {
  '1': 'facts',
  '2': 'folios',
  '3': 'contradictions',
  '4': 'missing',
  '5': 'agents',
  '6': 'review',
  r: 'report',
};

export function useWorkspaceShortcuts(
  enabled: boolean,
  onNavigate: (target: CaseTabKey | 'report') => void,
): void {
  useEffect(() => {
    if (!enabled) return;
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.defaultPrevented || event.metaKey || event.ctrlKey || event.altKey) return;
      if (isEditableElement(event.target)) return;
      if (document.querySelector('[role="dialog"]')) return;
      const target = WORKSPACE_SHORTCUT_MAP[event.key.toLowerCase()];
      if (!target) return;
      event.preventDefault();
      onNavigate(target);
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [enabled, onNavigate]);
}
