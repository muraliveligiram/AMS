import { forwardRef, type ButtonHTMLAttributes } from 'react';
import { cn } from './cn';
import { Spinner } from './Loader';

type Variant = 'primary' | 'secondary' | 'soft' | 'danger' | 'ghost' | 'dangerGhost' | 'successGhost';
type Size = 'sm' | 'md';

export interface ButtonProps extends ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: Variant;
  size?: Size;
  loading?: boolean;
}

// BlockLedger button styles: dark (primary), outline (secondary), soft.
const variants: Record<Variant, string> = {
  primary: 'border-transparent bg-brand-700 text-white shadow-button hover:bg-brand-800',
  secondary: 'border-[#e3e9e4] bg-white text-slate-600 hover:border-[#a8bbac] hover:text-brand-700',
  soft: 'border-transparent bg-brand-100 text-brand-700 hover:bg-[#e4eee5]',
  danger: 'border-transparent bg-[#b3544c] text-white hover:bg-[#9a453e]',
  ghost: 'border-transparent text-slate-600 hover:bg-brand-100 hover:text-brand-700',
  dangerGhost: 'border-transparent text-[#a24f44] hover:bg-[#fff3f1]',
  successGhost: 'border-transparent text-brand-700 hover:bg-brand-100',
};
const sizes: Record<Size, string> = {
  sm: 'h-8 px-2.5 text-xs gap-1.5',
  md: 'h-[38px] px-3.5 text-sm gap-2',
};

export const Button = forwardRef<HTMLButtonElement, ButtonProps>(function Button(
  { variant = 'primary', size = 'md', loading = false, disabled, className, children, type = 'button', ...rest },
  ref,
) {
  return (
    <button
      ref={ref}
      type={type}
      disabled={disabled || loading}
      aria-busy={loading || undefined}
      className={cn(
        'inline-flex items-center justify-center whitespace-nowrap rounded-md border font-semibold transition duration-150',
        'disabled:cursor-not-allowed disabled:opacity-60',
        variants[variant],
        sizes[size],
        className,
      )}
      {...rest}
    >
      {loading && <Spinner className="h-4 w-4" />}
      {children}
    </button>
  );
});
