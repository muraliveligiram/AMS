import { Link } from 'react-router-dom';

/** BlockLedger wordmark from the prototype. */
export function Brand({ to = '/' }: { to?: string }) {
  return (
    <Link to={to} className="flex items-center gap-2.5" aria-label="BlockLedger home">
      <span className="brand-mark" aria-hidden="true">B</span>
      <span className="wordmark">block<span className="wordmark-light">ledger</span></span>
    </Link>
  );
}

export function Footer() {
  return (
    <footer className="flex flex-wrap justify-between gap-2 py-5 text-xs text-slate-400">
      <span>Made for better-run buildings.</span>
      <span>BlockLedger <span className="px-1 text-brand-500">·</span> Apartment management</span>
    </footer>
  );
}

export function Avatar({ name, small = false }: { name: string; small?: boolean }) {
  const initials = name.split(/\s+/).map((p) => p[0]).slice(0, 2).join('').toUpperCase();
  return (
    <span
      className={`grid shrink-0 place-items-center rounded-full bg-brand-200 font-bold text-[#50705c] ${small ? 'h-7 w-7 text-[10px]' : 'h-8 w-8 text-[11px]'}`}
      aria-hidden="true"
    >
      {initials}
    </span>
  );
}

export const todayLabel = () =>
  new Intl.DateTimeFormat('en-IN', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }).format(new Date());
