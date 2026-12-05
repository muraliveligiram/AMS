import type { ReactNode } from 'react';

/** BlockLedger page heading: status-dot eyebrow, display title with a green full stop. */
export function PageHeader({ title, description, actions, eyebrow }: {
  title: string; description?: ReactNode; actions?: ReactNode; eyebrow?: string;
}) {
  return (
    <div className="flex flex-wrap items-end justify-between gap-4 pb-6 pt-8 sm:pb-7 sm:pt-10">
      <div>
        {eyebrow && (
          <p className="kicker flex items-center gap-2" style={{ letterSpacing: '1.35px' }}>
            <span className="status-dot" aria-hidden="true" />
            {eyebrow}
          </p>
        )}
        <h1 className="mb-1 mt-2.5 text-2xl font-bold text-slate-900 sm:text-[31px] sm:leading-tight">
          {title}<span className="text-[#81a78b]" aria-hidden="true">.</span>
        </h1>
        {description && <p className="text-sm text-slate-500">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}
