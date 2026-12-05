import type { HTMLAttributes, ReactNode } from 'react';
import { cn } from './cn';

export interface CardProps extends Omit<HTMLAttributes<HTMLElement>, 'title'> {
  /** Small uppercase label above the title (e.g. "MONTHLY OVERVIEW"). */
  kicker?: ReactNode;
  title?: ReactNode;
  description?: ReactNode;
  actions?: ReactNode;
  padded?: boolean;
}

/** BlockLedger "panel". */
export function Card({ kicker, title, description, actions, padded = true, className, children, ...rest }: CardProps) {
  return (
    <section className={cn('overflow-hidden rounded-lg border border-slate-200 bg-white', className)} {...rest}>
      {(title || actions || kicker) && (
        <header className="flex flex-wrap items-center justify-between gap-3 px-4 pb-3.5 pt-[18px] sm:px-5">
          <div>
            {kicker && <p className="kicker">{kicker}</p>}
            {title && <h2 className={cn('text-base font-bold text-slate-900', !!kicker && 'mt-1')}>{title}</h2>}
            {description && <p className="mt-0.5 text-sm text-slate-500">{description}</p>}
          </div>
          {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
        </header>
      )}
      <div className={padded ? cn('px-4 pb-4 sm:px-5 sm:pb-5', !(title || actions || kicker) && 'pt-4 sm:pt-5') : undefined}>{children}</div>
    </section>
  );
}

type Tint = 'mint' | 'lavender' | 'peach';
const tints: Record<Tint, string> = {
  mint: 'bg-mint-bg text-mint-fg',
  lavender: 'bg-lavender-bg text-lavender-fg',
  peach: 'bg-peach-bg text-peach-fg',
};

export function StatCard({ label, value, hint, icon, tint = 'mint' }: {
  label: string; value: ReactNode; hint?: ReactNode; icon?: ReactNode; tint?: Tint;
}) {
  return (
    <article className="flex min-h-[120px] flex-col rounded-lg border border-slate-200 bg-white px-[19px] pb-3.5 pt-[17px]">
      <div className="flex items-center justify-between">
        <span className="kicker">{label}</span>
        {icon && <span className={cn('icon-tile', tints[tint])} aria-hidden="true">{icon}</span>}
      </div>
      <p className="tabular mt-2 font-display text-2xl font-bold text-slate-900" style={{ letterSpacing: '-0.8px' }}>{value}</p>
      {hint && <p className="mt-1 text-xs text-slate-400">{hint}</p>}
    </article>
  );
}
