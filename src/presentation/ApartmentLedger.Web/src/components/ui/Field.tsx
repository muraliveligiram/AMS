import type { ReactNode } from 'react';
import { cn } from './cn';

export interface FieldProps {
  id: string;
  label?: ReactNode;
  error?: string;
  hint?: ReactNode;
  required?: boolean;
  className?: string;
  children: ReactNode;
}

/** Label + control + hint/error, wired up with aria-describedby by the controls below. */
export function Field({ id, label, error, hint, required, className, children }: FieldProps) {
  return (
    <div className={cn('flex flex-col gap-1', className)}>
      {label && (
        <label htmlFor={id} className="text-[13px] font-semibold text-slate-600">
          {label}
          {required && <span className="ml-0.5 text-red-600" aria-hidden="true">*</span>}
        </label>
      )}
      {children}
      {error ? (
        <p id={`${id}-error`} role="alert" className="text-xs text-[#a24f44]">{error}</p>
      ) : hint ? (
        <p id={`${id}-hint`} className="text-xs text-slate-500">{hint}</p>
      ) : null}
    </div>
  );
}

export const controlClass = (error?: string) =>
  cn(
    'block w-full rounded-[5px] border bg-white px-2.5 text-sm text-slate-800 transition-colors placeholder:text-slate-400',
    'focus:outline-none focus:ring-2 focus:ring-brand-400/25 disabled:bg-slate-50 disabled:text-slate-500',
    error ? 'border-[#e0a59d] focus:border-[#b3544c]' : 'border-slate-300 focus:border-brand-400',
  );

export const describedBy = (id: string, error?: string, hint?: ReactNode) =>
  error ? `${id}-error` : hint ? `${id}-hint` : undefined;
