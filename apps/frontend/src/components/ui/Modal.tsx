import bg3dHeaderStrip from '../../assets/bg-3d-header-strip.webp';
import bg3dModalBase from '../../assets/bg-3d-modal-base.webp';
import { useId, useRef, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { X } from 'lucide-react';
import { useDialogFocusTrap } from '../../hooks/useDialogFocusTrap';

interface ModalProps {
  open: boolean;
  title: string;
  description?: string;
  onClose: () => void;
  maxWidthClass?: string;
  children: ReactNode;
}

export function Modal({ open, title, description, onClose, maxWidthClass = 'max-w-lg', children }: ModalProps) {
  const panelRef = useRef<HTMLDivElement>(null);
  const titleId = useId();
  const descId = useId();

  useDialogFocusTrap(open, panelRef, onClose);

  if (!open) return null;

  return createPortal(
    <div
      className="fixed inset-0 z-50 flex items-end justify-center bg-obsidian/75 p-0 sm:items-center sm:p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby={titleId}
      aria-describedby={description ? descId : undefined}
      onMouseDown={(e) => {
        if (e.target === e.currentTarget) onClose();
      }}
    >
      <div
        ref={panelRef}
        tabIndex={-1}
        className={`glass-panel-elevated relative max-h-[90dvh] w-full ${maxWidthClass} overflow-x-hidden overflow-y-auto rounded-t-xl p-5 pb-[calc(1.25rem+env(safe-area-inset-bottom))] outline-none sm:rounded-[var(--radius-md)] sm:pb-5`}
      >
        <div aria-hidden="true" className="pointer-events-none absolute top-0 right-0 z-0 h-36 w-72 select-none overflow-hidden opacity-22 [mask-image:radial-gradient(ellipse_closest-side_at_top_right,black_0%,transparent_100%)] [-webkit-mask-image:radial-gradient(ellipse_closest-side_at_top_right,black_0%,transparent_100%)]">
          <img src={bg3dHeaderStrip} alt="" className="h-full w-full object-cover object-right-top" />
        </div>
        <div className="relative z-10 flex items-start justify-between gap-3">
          <div>
              <h2 id={titleId} className="font-display text-platinum text-[18px] font-semibold">
                {title}
              </h2>
            {description ? (
              <p id={descId} className="mt-1 text-sm text-ink-secondary">
                {description}
              </p>
            ) : null}
          </div>
          <button
            type="button"
            onClick={onClose}
            aria-label="Cerrar ventana"
            className="-mt-2 -mr-2 inline-flex h-11 w-11 shrink-0 items-center justify-center rounded-[var(--radius-sm)] text-ink-muted transition-colors duration-[var(--duration-fast)] hover:bg-surface-subtle hover:text-ink sm:mt-0 sm:mr-0 sm:h-8 sm:w-8"
          >
            <X className="h-4 w-4" aria-hidden="true" />
          </button>
        </div>
        <div aria-hidden="true" className="pointer-events-none absolute right-0 bottom-0 z-0 h-32 w-56 select-none overflow-hidden opacity-32 [mask-image:radial-gradient(ellipse_closest-side_at_bottom_right,black_0%,transparent_100%)] [-webkit-mask-image:radial-gradient(ellipse_closest-side_at_bottom_right,black_0%,transparent_100%)]">
          <img src={bg3dModalBase} alt="" className="h-full w-full object-cover object-right-bottom" />
        </div>
        <div className="relative z-10 mt-4">{children}</div>
      </div>
    </div>,
    document.body,
  );
}
