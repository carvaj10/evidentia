import type { ButtonHTMLAttributes, ReactNode } from 'react';

export type ButtonVariant = 'primary' | 'secondary' | 'ghost' | 'dispute';
export type ButtonSize = 'sm' | 'md';

interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: ButtonVariant;
  size?: ButtonSize;
  children: ReactNode;
}

const VARIANT_CLASSES: Record<ButtonVariant, string> = {
  primary:
    'btn-platinum font-semibold disabled:opacity-40',
  secondary:
    'btn-obsidian disabled:opacity-40',
  ghost:
    'bg-transparent text-ink-secondary border border-transparent hover:border-border hover:bg-surface-subtle hover:text-ink disabled:opacity-40',
  dispute:
    'bg-state-dispute-bg text-state-dispute border border-state-dispute-border hover:bg-state-dispute hover:text-ink-inverse disabled:opacity-40',
};

const SIZE_CLASSES: Record<ButtonSize, string> = {
  sm: 'min-h-9 px-3 text-xs gap-1.5 sm:min-h-7 sm:h-7 sm:px-2.5',
  md: 'min-h-11 px-4 text-sm gap-2 sm:min-h-8 sm:h-8 sm:px-3.5 sm:text-[13px]',
};

export function Button({
  variant = 'secondary',
  size = 'md',
  className = '',
  type = 'button',
  children,
  ...rest
}: ButtonProps) {
  return (
    <button
      type={type}
      className={`inline-flex items-center justify-center rounded-[var(--radius-sm)] font-medium tracking-[-0.005em] transition-colors duration-[var(--duration-fast)] whitespace-nowrap select-none disabled:cursor-not-allowed ${VARIANT_CLASSES[variant]} ${SIZE_CLASSES[size]} ${className}`}
      {...rest}
    >
      {children}
    </button>
  );
}
