import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { ledgerApi } from '@/api/endpoints';
import { isFullAdmin, useAuth } from '@/hooks/useAuth';
import { Card, ErrorState, Loader, PageHeader, StatCard } from '@/components/ui';
import { getErrorMessage } from '@/utils/errors';
import { formatINR, formatShortPeriod } from '@/utils/format';

export function AdminDashboardPage() {
  const { data, isLoading, error, refetch } = useQuery({ queryKey: ['dashboard'], queryFn: ledgerApi.dashboard });
  const fullAdmin = isFullAdmin(useAuth().user);

  if (isLoading) return <Loader />;
  if (error || !data) return <ErrorState message={getErrorMessage(error)} onRetry={() => refetch()} />;

  const months = [...data.recentMonths].reverse();
  const max = Math.max(1, ...months.map((m) => m.commonExpenses + m.flatSpecificExpenses));

  return (
    <>
      <PageHeader eyebrow="Your buildings at a glance" title={greeting()} description="Keep your community running smoothly." />
      <div className="grid grid-cols-2 gap-[15px] lg:grid-cols-4">
        <StatCard label="Apartments" value={data.apartments} icon="▦" tint="mint" hint={fullAdmin ? 'Buildings managed' : 'Assigned to you'} />
        <StatCard label="Total flats" icon="⌂" tint="lavender" value={data.flats} hint={data.flatsWithoutOwner ? `${data.flatsWithoutOwner} without an owner` : 'All flats have owners'} />
        <StatCard label="Flat owners" icon="☺" tint="peach" value={data.activeOwners} hint={fullAdmin ? 'Active owner accounts' : 'Current owners of your flats'} />
        <StatCard label="Categories" icon="◇" tint="mint" value={data.categories} hint={`${data.activeAdmins} active ${fullAdmin ? 'admin' : 'apartment admin'}${data.activeAdmins === 1 ? '' : 's'}`} />
      </div>

      <div className="mt-[19px] grid gap-[17px] lg:grid-cols-3">
        <Card kicker="Monthly overview" title="Expense activity" description={`Common + flat-specific, ${fullAdmin ? 'all apartments' : 'your apartments'} · last 6 months`} className="lg:col-span-2">
          <ul className="space-y-3">
            {months.map((m) => {
              const total = m.commonExpenses + m.flatSpecificExpenses;
              return (
                <li key={`${m.year}-${m.month}`} className="grid grid-cols-[72px_1fr_auto] items-center gap-3 text-sm">
                  <span className="text-slate-500">{formatShortPeriod(m)}</span>
                  <div className="flex h-2.5 overflow-hidden rounded-full bg-brand-50" aria-hidden="true">
                    <div className="bg-brand-500" style={{ width: `${(m.commonExpenses / max) * 100}%` }} />
                    <div className="bg-peach-dot" style={{ width: `${(m.flatSpecificExpenses / max) * 100}%` }} />
                  </div>
                  <span className="tabular w-32 text-right font-medium text-slate-800">{formatINR(total)}</span>
                </li>
              );
            })}
          </ul>
          <div className="mt-4 flex gap-4 text-xs text-slate-500">
            <span className="flex items-center gap-1.5"><span className="h-2.5 w-2.5 rounded-full bg-brand-500" />Common</span>
            <span className="flex items-center gap-1.5"><span className="h-2.5 w-2.5 rounded-full bg-peach-dot" />Flat-specific</span>
          </div>
        </Card>
        <Card kicker="Shortcuts" title="Quick actions">
          <ul className="space-y-2 text-sm">
            {[
              ['/admin/expenses', 'Enter monthly expenses'],
              ['/admin/flat-expenses', 'Add a flat-specific charge'],
              ['/admin/ledger', 'View the monthly ledger'],
              ['/admin/payments', 'Record a flat payment'],
              ['/admin/flats', 'Manage flats & owners'],
              ...(fullAdmin ? [['/admin/users', 'Add a user']] : []),
            ].map(([to, label]) => (
              <li key={to}>
                <Link to={to} className="flex items-center justify-between rounded-md bg-brand-50 px-3 py-2.5 font-semibold text-brand-700 hover:bg-brand-100">
                  {label} <span aria-hidden="true">→</span>
                </Link>
              </li>
            ))}
          </ul>
        </Card>
      </div>
    </>
  );
}

function greeting() {
  const h = new Date().getHours();
  return h < 12 ? 'Good morning' : h < 17 ? 'Good afternoon' : 'Good evening';
}
