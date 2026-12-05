import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { ledgerApi } from '@/api/endpoints';
import { Badge, Button, Card, DataTable, DownloadPdfButton, ErrorState, Loader, Modal, MonthYearPicker, PageHeader, StatCard, type Column } from '@/components/ui';
import { ApartmentPicker } from '@/features/apartments/ApartmentPicker';
import { usePeriodParam, useSelectedApartment } from '@/hooks/useUrlState';
import type { LedgerFlatRow, Period } from '@/types';
import { getErrorMessage } from '@/utils/errors';
import { currentMonth, formatINR, formatNumber, formatPeriod, previousMonth } from '@/utils/format';
import { CategoryBreakdown } from './CategoryBreakdown';
import { DownloadStatementButton } from './DownloadStatementButton';
import { FlatStatement } from './FlatStatement';

export function LedgerPage() {
  const { apartments, apartmentId, setApartmentId } = useSelectedApartment();
  const [period, setPeriod] = usePeriodParam(previousMonth());
  const [statementFlat, setStatementFlat] = useState<LedgerFlatRow | null>(null);

  const query = useQuery({
    queryKey: ['ledger', apartmentId, period.year, period.month],
    queryFn: () => ledgerApi.apartment(apartmentId!, period),
    enabled: !!apartmentId,
  });
  const ledger = query.data;
  const hasWater = !!ledger && (ledger.water.totalCost > 0 || ledger.totalWater !== 0);

  const columns: Column<LedgerFlatRow>[] = [
    { key: 'flat', header: 'Flat No', sortValue: (r) => r.flatNumber, cell: (r) => <span className="font-medium text-slate-900">{r.flatNumber}</span> },
    { key: 'owner', header: 'Owner', className: 'whitespace-nowrap', sortValue: (r) => r.ownerName ?? '', cell: (r) => r.ownerName ?? <Badge tone="amber">Unassigned</Badge> },
    ...(ledger?.splitMethod === 'ByArea'
      ? [{ key: 'area', header: 'Area', align: 'right' as const, hideOnMobile: true, sortValue: (r: LedgerFlatRow) => r.areaSqFt, cell: (r: LedgerFlatRow) => formatNumber(r.areaSqFt) }]
      : []),
    {
      key: 'share', header: 'Common share', align: 'right', sortValue: (r) => r.commonShare,
      cell: (r) => r.isExcluded ? (
        <span title="No owner this month – excluded from common expenses; the other flats share this month's expenses">
          <Badge tone="blue">Excluded</Badge> <span className="text-slate-400">{formatINR(0)}</span>
        </span>
      ) : (
        <span title={r.roundingAdjustment ? `Includes ${formatINR(r.roundingAdjustment)} rounding adjustment` : undefined}>
          {formatINR(r.commonShare)}{r.roundingAdjustment !== 0 && <sup className="ml-0.5 text-amber-600">*</sup>}
        </span>
      ),
    },
    { key: 'specific', header: 'Flat-specific', align: 'right', sortValue: (r) => r.flatSpecificTotal, cell: (r) => formatINR(r.flatSpecificTotal) },
    ...(hasWater
      ? [{
          key: 'water', header: 'Water', align: 'right' as const, sortValue: (r: LedgerFlatRow) => r.waterCharge,
          cell: (r: LedgerFlatRow) => (
            <span title={r.waterLiters === null ? 'No closing meter reading this month' : `${formatNumber(r.waterLiters)} liters`}>
              {formatINR(r.waterCharge)}
              <span className="block text-[11px] text-slate-400">{r.waterLiters === null ? 'no reading' : `${formatNumber(r.waterLiters)} L`}</span>
            </span>
          ),
        }]
      : []),
    { key: 'total', header: 'Total due', align: 'right', sortValue: (r) => r.totalDue, cell: (r) => <span className="font-semibold text-slate-900">{formatINR(r.totalDue)}</span> },
    {
      key: 'view', header: <span className="sr-only">Statement</span>, align: 'right',
      cell: (r) => (
        <span className="inline-flex gap-1">
          <Button size="sm" variant="ghost" onClick={() => setStatementFlat(r)}>Statement</Button>
          <DownloadStatementButton size="sm" flatNumber={r.flatNumber} period={period} load={() => ledgerApi.flatPdf(r.flatId, period)} />
        </span>
      ),
    },
  ];

  const hasRounding = ledger?.flats.some((f) => f.roundingAdjustment !== 0);
  const excludedCount = ledger?.flats.filter((f) => f.isExcluded).length ?? 0;

  return (
    <>
      <PageHeader eyebrow="Monthly statement" title="Ledger" description="What each flat owes for the month." />
      <Card className="mb-[17px]">
        <div className="flex flex-wrap items-end gap-4">
          <ApartmentPicker apartments={apartments.data} value={apartmentId} loading={apartments.isLoading} onChange={setApartmentId} />
          <MonthYearPicker value={period} onChange={setPeriod} max={currentMonth()} />
          {ledger && apartmentId && (
            <div className="ml-auto">
              <DownloadPdfButton
                label="Export PDF"
                fileName={`Ledger-${ledger.apartmentName.replace(/[^a-z0-9]+/gi, '-').replace(/^-|-$/g, '') || `Apartment-${apartmentId}`}-${period.year}-${String(period.month).padStart(2, '0')}.pdf`}
                load={() => ledgerApi.apartmentPdf(apartmentId, period)} />
            </div>
          )}
        </div>
      </Card>

      {!apartmentId ? null : query.isLoading ? <Loader /> : query.error || !ledger ? (
        <ErrorState message={getErrorMessage(query.error)} onRetry={() => query.refetch()} />
      ) : (
        <div className="space-y-6">
          <div className={`grid grid-cols-2 gap-4 ${hasWater ? 'lg:grid-cols-5' : 'lg:grid-cols-4'}`}>
            <StatCard label="Common expenses" icon="↗" tint="mint" value={formatINR(ledger.totalCommonExpense)}
              hint={ledger.splitMethod === 'Equal'
                ? `÷ ${ledger.flatCount} flats = ${formatINR(ledger.flatCount ? ledger.totalCommonExpense / ledger.flatCount : 0)} each${excludedCount ? ` · ${excludedCount} excluded` : ''}`
                : `Split by area · ${formatNumber(ledger.totalAreaSqFt)} sq ft${excludedCount ? ` · ${excludedCount} flat${excludedCount === 1 ? '' : 's'} excluded` : ''}`} />
            <StatCard label="Flat-specific" icon="⊕" tint="peach" value={formatINR(ledger.totalFlatSpecific)} />
            {hasWater && (
              <StatCard label="Water" icon="≈" tint="mint" value={formatINR(ledger.totalWater)}
                hint={ledger.water.ratePerLiter === null
                  ? 'No consumption recorded'
                  : `${formatNumber(ledger.water.totalLiters)} L · ₹${ledger.water.ratePerLiter.toFixed(4)}/L`} />
            )}
            <StatCard label="Total to collect" icon="₹" tint="lavender" value={formatINR(ledger.grandTotal)} />
            <StatCard label="Flats" icon="⌂" tint="mint" value={ledger.flats.length}
              hint={`${ledger.flats.filter((f) => !f.ownerName).length} without owner${excludedCount ? ` · ${excludedCount} excluded from common expenses` : ''}`} />
          </div>

          <div className="grid gap-6 2xl:grid-cols-3">
            <Card kicker="By flat" title={`Flat ledger · ${formatPeriod(period)}`} className="2xl:col-span-2"
              actions={<Link to={`/admin/expenses?apartment=${apartmentId}&month=${period.month}&year=${period.year}`} className="text-sm font-medium text-brand-700 hover:underline">Edit expenses →</Link>}>
              <DataTable
                columns={columns}
                rows={ledger.flats}
                rowKey={(r) => r.flatId}
                pageSize={50}
                searchPlaceholder="Search flat or owner…"
                emptyTitle="No flats in this apartment"
                caption="Ledger by flat"
                footer={
                  <tr>
                    <th scope="row" className="px-3 py-2.5 text-left">Total</th>
                    <td />
                    {ledger.splitMethod === 'ByArea' && <td className="hidden md:table-cell" />}
                    <td className="tabular px-3 py-2.5 text-right">{formatINR(ledger.totalCommonExpense)}</td>
                    <td className="tabular px-3 py-2.5 text-right">{formatINR(ledger.totalFlatSpecific)}</td>
                    {hasWater && <td className="tabular px-3 py-2.5 text-right">{formatINR(ledger.totalWater)}</td>}
                    <td className="tabular px-3 py-2.5 text-right">{formatINR(ledger.grandTotal)}</td>
                    <td />
                  </tr>
                }
              />
              {hasRounding && (
                <p className="mt-3 text-xs text-slate-500"><span className="text-amber-600">*</span> Includes a rounding adjustment so that shares add up exactly to the total.</p>
              )}
              {hasWater && (ledger.water.flatsMissingReading > 0 || ledger.water.unallocated > 0) && (
                <p className="mt-2 text-xs text-amber-700">
                  {ledger.water.flatsMissingReading > 0 && <>{ledger.water.flatsMissingReading} flat{ledger.water.flatsMissingReading === 1 ? ' has' : 's have'} no closing water reading and pay no water. </>}
                  {ledger.water.unallocated > 0 && <>{formatINR(ledger.water.unallocated)} of tanker cost isn’t charged to any flat. </>}
                  <Link to={`/admin/water?apartment=${apartmentId}&month=${period.month}&year=${period.year}`} className="font-medium underline">Enter readings →</Link>
                </p>
              )}
              {excludedCount > 0 && (
                <p className="mt-2 text-xs text-slate-500">
                  <Badge tone="blue">Excluded</Badge> flats have no owner this month and are set to be excluded from maintenance while unassigned;
                  their share is split across the other {ledger.flatCount} flats. Change this under Flats &amp; owners → Edit.
                </p>
              )}
            </Card>
            <Card kicker="Breakdown" title="Common expenses by category">
              <CategoryBreakdown items={ledger.categoryBreakdown} total={ledger.totalCommonExpense} />
            </Card>
          </div>
        </div>
      )}

      {statementFlat && <StatementModal flat={statementFlat} period={period} onClose={() => setStatementFlat(null)} />}
    </>
  );
}

function StatementModal({ flat, period, onClose }: { flat: LedgerFlatRow; period: Period; onClose: () => void }) {
  const query = useQuery({ queryKey: ['ledger', 'flat', flat.flatId, period.year, period.month], queryFn: () => ledgerApi.flat(flat.flatId, period) });
  return (
    <Modal open onClose={onClose} size="lg" kicker="Owner statement" title={`Flat ${flat.flatNumber} – statement`} description="Exactly what the owner sees on their dashboard."
      footer={query.data && (
        <>
          <Button variant="ghost" onClick={onClose}>Close</Button>
          <DownloadStatementButton flatNumber={flat.flatNumber} period={period} load={() => ledgerApi.flatPdf(flat.flatId, period)} />
        </>
      )}>
      {query.isLoading ? <Loader /> : query.error || !query.data
        ? <ErrorState message={getErrorMessage(query.error)} onRetry={() => query.refetch()} />
        : <FlatStatement ledger={query.data} />}
    </Modal>
  );
}
