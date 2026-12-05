import { useQuery } from '@tanstack/react-query';
import { useSearchParams } from 'react-router-dom';
import { meApi } from '@/api/endpoints';
import { EmptyState, ErrorState, Loader, MonthYearPicker, Select } from '@/components/ui';
import { useAuth } from '@/hooks/useAuth';
import { usePeriodParam } from '@/hooks/useUrlState';
import { getErrorMessage } from '@/utils/errors';
import { currentMonth, previousMonth } from '@/utils/format';
import { DownloadStatementButton } from './DownloadStatementButton';
import { FlatStatement } from './FlatStatement';

/** Owner dashboard: defaults to the PREVIOUS month; flat selector when the owner has several flats. */
export function OwnerDashboardPage() {
  const { user } = useAuth();
  const [params, setParams] = useSearchParams();
  const [period, setPeriod] = usePeriodParam(previousMonth());

  const flats = useQuery({ queryKey: ['me', 'flats'], queryFn: meApi.flats });
  const requestedFlat = Number(params.get('flat'));
  const flatId = flats.data?.find((f) => f.flatId === requestedFlat)?.flatId ?? flats.data?.[0]?.flatId;

  const ledger = useQuery({
    queryKey: ['me', 'ledger', flatId, period.year, period.month],
    queryFn: () => meApi.ledger(flatId, period),
    enabled: !!flatId,
  });

  return (
    <div className="space-y-5">
      <div className="pt-8">
        <p className="kicker flex items-center gap-2" style={{ letterSpacing: '1.35px' }}>
          <span className="status-dot" aria-hidden="true" />Your monthly statement
        </p>
        <h1 className="mb-1 mt-2.5 text-2xl font-bold text-slate-900 sm:text-[31px]">
          Hello, {user?.fullName.split(' ')[0]}<span className="text-[#81a78b]" aria-hidden="true">.</span>
        </h1>
        <p className="text-sm text-slate-500">Here’s what you owe for maintenance this period.</p>
      </div>

      {flats.isLoading ? <Loader /> : flats.error ? (
        <ErrorState message={getErrorMessage(flats.error)} onRetry={() => flats.refetch()} />
      ) : !flats.data?.length ? (
        <EmptyState title="No flats linked to your account" description="Please contact your apartment administrator to link your flat." />
      ) : (
        <>
          <div className="flex flex-col gap-4 rounded-lg border border-slate-200 bg-white p-4 sm:flex-row sm:items-end">
            {flats.data.length > 1 && (
              <Select
                label="Flat"
                value={flatId}
                onChange={(e) => setParams((p) => { p.set('flat', e.target.value); return p; })}
                options={flats.data.map((f) => ({ value: f.flatId, label: `Flat ${f.flatNumber} · ${f.apartmentName}` }))}
                containerClassName="sm:min-w-[260px]"
              />
            )}
            <MonthYearPicker value={period} onChange={setPeriod} max={currentMonth()} label="Month" />
            {ledger.data && (
              <div className="sm:ml-auto">
                <DownloadStatementButton flatNumber={ledger.data.flatNumber} period={period}
                  load={() => meApi.ledgerPdf(ledger.data.flatId, period)} />
              </div>
            )}
          </div>

          {ledger.isLoading ? <Loader label="Loading your statement…" /> : ledger.error || !ledger.data ? (
            <ErrorState message={getErrorMessage(ledger.error)} onRetry={() => ledger.refetch()} />
          ) : (
            <FlatStatement ledger={ledger.data} />
          )}
        </>
      )}
    </div>
  );
}
