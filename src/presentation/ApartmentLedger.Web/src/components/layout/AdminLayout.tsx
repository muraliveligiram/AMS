import { useEffect, useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router-dom';
import { cn } from '@/components/ui';
import { isFullAdmin, roleLabel, useAuth } from '@/hooks/useAuth';
import { Avatar, Brand, Footer, todayLabel } from './Brand';
import { UserMenu } from './UserMenu';

/** adminOnly items are hidden from apartment admins (the routes and API refuse them too). */
const nav = [
  { to: '/admin/dashboard', label: 'Overview', icon: '◫' },
  { to: '/admin/users', label: 'Users', icon: '☺', adminOnly: true },
  { to: '/admin/apartments', label: 'Apartments', icon: '▦' },
  { to: '/admin/flats', label: 'Flats & Owners', icon: '⌂' },
  { to: '/admin/categories', label: 'Categories', icon: '◇', adminOnly: true },
  { to: '/admin/expenses', label: 'Monthly Expenses', icon: '↗' },
  { to: '/admin/flat-expenses', label: 'Flat Expenses', icon: '⊕' },
  { to: '/admin/water', label: 'Water', icon: '≈' },
  { to: '/admin/ledger', label: 'Ledger', icon: '☰' },
  { to: '/admin/payments', label: 'Payments', icon: '₹' },
];

function Sidebar({ onNavigate }: { onNavigate?: () => void }) {
  const location = useLocation();
  const { user } = useAuth();
  // Carry the selected apartment between pages.
  const apartment = new URLSearchParams(location.search).get('apartment');
  return (
    <div className="flex h-full flex-col px-[19px] pb-[18px] pt-[29px]">
      <div className="px-[5px] pb-10 pt-px"><Brand to="/admin/dashboard" /></div>
      <p className="kicker px-2.5 pb-3 text-slate-400">Management</p>
      <nav aria-label="Admin" className="flex flex-col gap-0.5">
        {nav.filter((item) => !item.adminOnly || isFullAdmin(user)).map((item) => (
          <NavLink
            key={item.to}
            to={apartment ? `${item.to}?apartment=${apartment}` : item.to}
            onClick={onNavigate}
            className={({ isActive }) =>
              cn(
                'flex items-center gap-3 rounded-[7px] p-[11px] text-[13px] font-semibold transition-colors',
                isActive ? 'bg-brand-100 text-brand-700' : 'text-[#7d8983] hover:bg-brand-50 hover:text-brand-700',
              )
            }
          >
            <span className="inline-flex w-[17px] justify-center text-base" aria-hidden="true">{item.icon}</span>
            {item.label}
          </NavLink>
        ))}
      </nav>
      <div className="mt-auto pt-6">
        <div className="mb-5 rounded-[9px] border border-[#edf1ed] px-[13px] pb-3 pt-3.5">
          <div className="mb-2.5 grid h-6 w-6 place-items-center rounded-[7px] bg-brand-100 text-xs font-bold text-brand-600">?</div>
          <strong className="text-xs text-slate-800">Need a hand?</strong>
          <p className="mt-1 text-[11px] leading-relaxed text-slate-400">Enter each month’s bills, then share the ledger with owners.</p>
        </div>
        {user && (
          <div className="flex items-center gap-2.5 border-t border-slate-100 pt-3">
            <Avatar name={user.fullName} />
            <div className="min-w-0">
              <strong className="block truncate text-xs font-semibold text-slate-800">{user.fullName}</strong>
              <span className="mt-0.5 block text-[11px] text-slate-400">{roleLabel(user.role)}</span>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}

export function AdminLayout() {
  const [mobileOpen, setMobileOpen] = useState(false);
  const location = useLocation();
  useEffect(() => setMobileOpen(false), [location.pathname]);
  const current = nav.find((n) => location.pathname.startsWith(n.to))?.label ?? 'Overview';

  return (
    <div className="min-h-screen">
      <a href="#main" className="sr-only focus:not-sr-only focus:fixed focus:left-2 focus:top-2 focus:z-50 focus:rounded focus:bg-white focus:px-3 focus:py-2">
        Skip to content
      </a>
      <aside className="fixed inset-y-0 left-0 z-30 hidden w-[246px] border-r border-[#edf0ed] bg-white lg:block">
        <Sidebar />
      </aside>

      {mobileOpen && (
        <div className="fixed inset-0 z-40 lg:hidden" role="dialog" aria-modal="true" aria-label="Navigation">
          <div className="absolute inset-0 bg-[#17241d66] backdrop-blur-[2px]" onClick={() => setMobileOpen(false)} aria-hidden="true" />
          <aside className="absolute inset-y-0 left-0 w-[260px] bg-white shadow-modal">
            <Sidebar onNavigate={() => setMobileOpen(false)} />
          </aside>
        </div>
      )}

      <div className="lg:pl-[246px]">
        <div className="mx-auto max-w-[1540px] px-4 sm:px-8 xl:px-12 2xl:px-16">
          <header className="flex h-[67px] items-center justify-between gap-4 border-b border-[#e8ede8]">
            <div className="flex items-center gap-3">
              <button
                type="button"
                className="rounded-md p-1.5 text-slate-600 hover:bg-brand-100 lg:hidden"
                onClick={() => setMobileOpen(true)}
                aria-label="Open navigation"
              >
                <svg className="h-6 w-6" fill="none" viewBox="0 0 24 24" strokeWidth={1.5} stroke="currentColor" aria-hidden="true">
                  <path strokeLinecap="round" strokeLinejoin="round" d="M3.75 6.75h16.5M3.75 12h16.5m-16.5 5.25h16.5" />
                </svg>
              </button>
              <nav aria-label="Breadcrumb" className="flex items-center gap-2.5 text-xs text-slate-400">
                <span>Workspace</span>
                <span className="text-[#c5cdc7]" aria-hidden="true">/</span>
                <strong className="font-semibold text-slate-700" aria-current="page">{current}</strong>
              </nav>
            </div>
            <div className="flex items-center gap-5">
              <span className="hidden text-xs text-[#89958e] md:inline">{todayLabel()}</span>
              <UserMenu />
            </div>
          </header>
          <main id="main">
            <Outlet />
          </main>
          <Footer />
        </div>
      </div>
    </div>
  );
}
