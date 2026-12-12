import { X } from 'lucide-react';

export interface ToastItem {
  id: string;
  tone: 'neutral' | 'verified' | 'dispute';
  message: string;
}

interface ToastRegionProps {
  toasts: ToastItem[];
  onDismiss: (id: string) => void;
}

const DOT_TONE: Record<ToastItem['tone'], string> = {
  neutral: 'bg-ink-muted',
  verified: 'bg-state-verified',
  dispute: 'bg-state-dispute',
};

export function ToastRegion({ toasts, onDismiss }: ToastRegionProps) {
  return (
    <div
      aria-live="polite"
      aria-atomic="false"
      className="no-print pointer-events-none fixed top-14 right-3 left-3 z-40 flex flex-col gap-2 sm:top-2 sm:right-6 sm:bottom-auto sm:left-auto sm:w-auto sm:max-w-sm"
    >
      {toasts.map((toast) => (
        <div
          key={toast.id}
          role={toast.tone === 'dispute' ? 'alert' : 'status'}
          className="animate-toast-in pointer-events-auto flex items-center justify-between gap-3 rounded-[var(--radius-md)] border border-border-strong bg-surface-raised py-2 pr-1.5 pl-3.5 text-xs font-medium text-ink shadow-lg"
        >
          <span className="flex min-w-0 items-center gap-2.5">
            <span
              aria-hidden="true"
              className={`h-1.5 w-1.5 shrink-0 rounded-full ${DOT_TONE[toast.tone]}`}
            />
            <span className="leading-snug">{toast.message}</span>
          </span>
          <button
            type="button"
            onClick={() => onDismiss(toast.id)}
            aria-label="Descartar aviso"
            className="inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-[var(--radius-sm)] text-ink-muted transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle hover:text-ink sm:h-6 sm:w-6"
          >
            <X className="h-3.5 w-3.5" aria-hidden="true" />
          </button>
        </div>
      ))}
    </div>
  );
}
