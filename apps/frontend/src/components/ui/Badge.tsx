import type { ReactNode } from 'react';

export type BadgeTone = 'neutral' | 'review' | 'verified' | 'dispute';

interface BadgeProps {
  tone?: BadgeTone;
  children: ReactNode;
  className?: string;
}

const INDICATOR_CLASSES: Record<BadgeTone, string> = {
  neutral: 'h-1.5 w-1.5 rounded-full border border-state-neutral bg-transparent',
  review: 'h-1.5 w-1.5 rounded-full bg-state-review',
  verified: 'h-1.5 w-1.5 rounded-[1.5px] bg-state-verified shadow-[0_0_6px_rgba(245,245,247,0.35)]',
  dispute: 'h-1.5 w-1.5 rotate-45 bg-state-dispute',
};

const TEXT_CLASSES: Record<BadgeTone, string> = {
  neutral: 'text-state-neutral',
  review: 'text-state-review',
  verified: 'text-state-verified',
  dispute:
    'rounded-[var(--radius-sm)] border border-state-dispute-border bg-state-dispute-bg px-2 py-0.5 text-state-dispute shadow-[inset_0_1px_0_rgba(255,255,255,0.10)]',
};

export function Badge({ tone = 'neutral', children, className = '' }: BadgeProps) {
  return (
    <span
      className={`inline-flex items-center gap-1.5 text-xs font-medium leading-none whitespace-nowrap tabular-nums ${TEXT_CLASSES[tone]} ${className}`}
    >
      <span aria-hidden="true" className={`shrink-0 ${INDICATOR_CLASSES[tone]}`} />
      <span>{children}</span>
    </span>
  );
}
