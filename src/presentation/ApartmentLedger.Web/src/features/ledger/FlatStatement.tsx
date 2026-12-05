import { Card } from '@/components/ui';
import type { FlatLedger } from '@/types';
import { PaymentStatusBadge } from '@/features/payments/PaymentStatusBadge';
import { formatDate, formatINR, formatNumber, formatPeriod, paymentModeLabel } from '@/utils/format';
import { CategoryBreakdown } from './CategoryBreakdown';

/** One flat's monthly statement – used by the owner dashboard and the admin ledger drill-down. */
export function FlatStatement({ ledger }: { ledger: FlatLedger }) {
  const f = ledger.shareFormula;
  const baseShare = f.share - f.roundingAdjustment;
  const pay = ledger.payment;
  const w = ledger.water;
  const hasWater = w.totalCost > 0 || w.openingReading !== null || w.charge !== 0;

  return (
    <div className="space-y-4">
      <section aria-labelledby="payable-heading" className="rounded-lg bg-brand-700 p-5 text-white shadow-button sm:p-6">
        <p id="payable-heading" className="text-[10px] font-bold uppercase tracking-[1.1px] text-brand-200">Total amount payable · {formatPeriod(ledger)}</p>
        <p className="tabular mt-2 font-display text-3xl font-bold sm:text-4xl" style={{ letterSpacing: '-0.8px' }}>{formatINR(pay.totalPayable)}</p>
        {pay.previousArrears > 0 && (
          <p className="mt-1 text-sm text-brand-200">
            {formatINR(ledger.totalPayable)} this month + {formatINR(pay.previousArrears)} arrears from earlier months
          </p>
        )}
        <p className="mt-2 text-sm text-brand-200">
          Flat {ledger.flatNumber} · {ledger.apartmentName}{ledger.ownerName ? ` · ${ledger.ownerName}` : ''}
        </p>
        <p className="mt-3 inline-flex items-center gap-2 rounded bg-white/10 px-2.5 py-1 text-sm">
          {pay.status === 'Paid' || pay.status === 'Overpaid' || pay.status === 'NoDues'
            ? <>✓ Settled{pay.amountPaid > 0 && <> · paid {formatINR(pay.amountPaid)}</>}</>
            : pay.status === 'Partial'
              ? <>Paid {formatINR(pay.amountPaid)} · <strong>{formatINR(pay.balanceDue)} still due</strong></>
              : <>Not paid yet</>}
        </p>
        <dl className={`mt-4 grid gap-3 border-t border-white/20 pt-4 text-sm ${hasWater ? 'grid-cols-3' : 'grid-cols-2'}`}>
          <div>
            <dt className="text-brand-200">Share of common expenses</dt>
            <dd className="tabular font-semibold">{formatINR(ledger.commonShare)}</dd>
          </div>
          <div>
            <dt className="text-brand-200">Flat-specific charges</dt>
            <dd className="tabular font-semibold">{formatINR(ledger.flatSpecificTotal)}</dd>
          </div>
          {hasWater && (
            <div>
              <dt className="text-brand-200">Water</dt>
              <dd className="tabular font-semibold">{formatINR(w.charge)}</dd>
            </div>
          )}
        </dl>
      </section>

      <Card kicker="Your share" title="How it is calculated">
        {ledger.totalCommonExpense === 0 ? (
          <p className="text-sm text-slate-500">No common expenses were recorded for this month.</p>
        ) : f.isExcluded ? (
          <>
            <p className="rounded-md bg-brand-50 px-4 py-3 font-display text-sm font-semibold text-slate-800 sm:text-base">
              Excluded from common expenses this month · share <strong>{formatINR(0)}</strong>
            </p>
            <p className="mt-2 text-sm text-slate-500">
              This flat had no owner this month and is set to be excluded from maintenance while unassigned. The
              {' '}{formatINR(f.totalCommonExpense)} of common expenses is shared by the other {f.flatCount} flat{f.flatCount === 1 ? '' : 's'}.
            </p>
          </>
        ) : (
          <>
            <p className="tabular rounded-md bg-brand-50 px-4 py-3 font-display text-sm font-semibold text-slate-800 sm:text-base">
              {f.splitMethod === 'Equal' ? (
                <>{formatINR(f.totalCommonExpense)} ÷ {f.flatCount} flats = <strong>{formatINR(baseShare)}</strong></>
              ) : (
                <>{formatINR(f.totalCommonExpense)} × ({formatNumber(f.flatAreaSqFt)} ÷ {formatNumber(f.totalAreaSqFt)} sq ft) = <strong>{formatINR(baseShare)}</strong></>
              )}
            </p>
            <p className="mt-2 text-sm text-slate-500">
              {f.splitMethod === 'Equal'
                ? 'Common expenses are split equally between the flats sharing them this month.'
                : 'Common expenses are split in proportion to the area of each flat sharing them this month.'}
              {f.roundingAdjustment !== 0 && (
                <> Your share includes a {formatINR(Math.abs(f.roundingAdjustment))} rounding {f.roundingAdjustment > 0 ? 'addition' : 'reduction'} so
                  that all shares add up exactly to the total ({formatINR(f.share)}).</>
              )}
            </p>
          </>
        )}
      </Card>

      <div className="grid gap-4 md:grid-cols-2">
        <Card kicker="Shared costs" title="Apartment common expenses" description={`${ledger.apartmentName} · ${formatPeriod(ledger)}`}>
          <CategoryBreakdown items={ledger.categoryBreakdown} total={ledger.totalCommonExpense} />
        </Card>
        <Card kicker="Only your flat" title="Flat-specific charges" description={`Only for flat ${ledger.flatNumber}`}>
          {ledger.flatExpenses.length === 0 ? (
            <p className="text-sm text-slate-500">No flat-specific charges this month.</p>
          ) : (
            <table className="w-full text-sm">
              <caption className="sr-only">Flat-specific charges</caption>
              <thead className="text-left text-xs uppercase tracking-wide text-slate-500">
                <tr><th scope="col" className="pb-2">Item</th><th scope="col" className="pb-2 text-right">Amount</th></tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {ledger.flatExpenses.map((e) => (
                  <tr key={e.id}>
                    <td className="py-2">
                      <p className="text-slate-800">{e.categoryName}</p>
                      {e.description && <p className="text-xs text-slate-500">{e.description}</p>}
                    </td>
                    <td className="tabular py-2 text-right font-medium text-slate-800">{formatINR(e.amount)}</td>
                  </tr>
                ))}
              </tbody>
              <tfoot>
                <tr className="border-t-2 border-slate-200">
                  <th scope="row" className="pt-2 text-left font-semibold text-slate-700">Total</th>
                  <td className="tabular pt-2 text-right font-semibold text-slate-900">{formatINR(ledger.flatSpecificTotal)}</td>
                </tr>
              </tfoot>
            </table>
          )}
        </Card>
      </div>

      {hasWater && (
        <Card kicker="Metered" title="Water usage" description={`Flat ${ledger.flatNumber} · ${formatPeriod(ledger)}`}>
          <dl className="grid grid-cols-2 gap-2 rounded-md bg-brand-50 p-3 text-center sm:grid-cols-4">
            <div><dt className="kicker">Opening</dt><dd className="tabular mt-1 font-semibold text-slate-800">{w.openingReading === null ? '—' : `${formatNumber(w.openingReading)} L`}</dd></div>
            <div><dt className="kicker">Closing</dt><dd className="tabular mt-1 font-semibold text-slate-800">{w.closingReading === null ? '—' : `${formatNumber(w.closingReading)} L`}</dd></div>
            <div><dt className="kicker">Used</dt><dd className="tabular mt-1 font-semibold text-slate-800">{w.liters === null ? '—' : `${formatNumber(w.liters)} L`}</dd></div>
            <div><dt className="kicker">Charge</dt><dd className="tabular mt-1 font-semibold text-brand-700">{formatINR(w.charge)}</dd></div>
          </dl>
          {w.text && (
            <p className="tabular mt-3 rounded-md bg-brand-50 px-4 py-3 font-display text-sm font-semibold text-slate-800">{w.text}</p>
          )}
          <p className="mt-2 text-sm text-slate-500">
            {w.ratePerLiter !== null
              ? <>{w.tankerCount} tanker{w.tankerCount === 1 ? '' : 's'} cost {formatINR(w.totalCost)} for {formatNumber(w.totalLiters)} L used by all flats
                  (≈ ₹{w.ratePerLiter.toFixed(4)} per liter). Each flat pays for the liters its meter recorded.</>
              : w.closingReading === null
                ? 'The closing meter reading for this month has not been recorded yet.'
                : 'No water consumption was recorded for the apartment this month.'}
          </p>
        </Card>
      )}

      <Card kicker="Payments" title="Payment status" actions={<PaymentStatusBadge status={pay.status} />}>
        <dl className={`grid gap-2 rounded-md bg-brand-50 p-3 text-center ${pay.previousArrears > 0 ? 'grid-cols-4' : 'grid-cols-3'}`}>
          {pay.previousArrears > 0 && (
            <div><dt className="kicker">Arrears</dt><dd className="tabular mt-1 font-semibold text-[#a24f44]">{formatINR(pay.previousArrears)}</dd></div>
          )}
          <div><dt className="kicker">Paid</dt><dd className="tabular mt-1 font-semibold text-slate-800">{formatINR(pay.amountPaid)}</dd></div>
          <div><dt className="kicker">Balance due</dt><dd className={`tabular mt-1 font-semibold ${pay.balanceDue > 0 ? 'text-[#a24f44]' : 'text-slate-800'}`}>{formatINR(pay.balanceDue)}</dd></div>
          <div><dt className="kicker">Extra</dt><dd className="tabular mt-1 font-semibold text-brand-700">{formatINR(pay.extraAmount)}</dd></div>
        </dl>
        {pay.extraAmount > 0 && (
          <p className="mt-3 text-sm text-slate-600">
            You paid {formatINR(pay.extraAmount)} more than the total payable. The extra has been credited to the apartment’s spare fund.
          </p>
        )}
        {pay.balanceDue > 0 && (
          <p className="mt-3 text-sm text-slate-600">
            The unpaid {formatINR(pay.balanceDue)} carries forward to next month. Later payments clear the oldest arrears first.
          </p>
        )}
        {pay.payments.length === 0 ? (
          <p className="mt-3 text-sm text-slate-500">No payments recorded for {formatPeriod(ledger)} yet.</p>
        ) : (
          <ul className="mt-3 divide-y divide-slate-100 text-sm">
            {pay.payments.map((p) => (
              <li key={p.id} className="flex flex-wrap items-center justify-between gap-2 py-2">
                <span className="text-slate-600">
                  {formatDate(p.paidOn)} · {paymentModeLabel(p.mode)}{p.reference && <span className="text-slate-400"> · {p.reference}</span>}
                </span>
                <span className="tabular font-semibold text-slate-800">{formatINR(p.amount)}</span>
              </li>
            ))}
          </ul>
        )}
      </Card>

      <Card kicker="Summary" title="Amount payable">
        <dl className="divide-y divide-slate-100 text-sm">
          <div className="flex justify-between py-2"><dt className="text-slate-600">Share of common expenses</dt><dd className="tabular">{formatINR(ledger.commonShare)}</dd></div>
          <div className="flex justify-between py-2"><dt className="text-slate-600">Flat-specific charges</dt><dd className="tabular">{formatINR(ledger.flatSpecificTotal)}</dd></div>
          {hasWater && (
            <div className="flex justify-between py-2"><dt className="text-slate-600">Water charge</dt><dd className="tabular">{formatINR(w.charge)}</dd></div>
          )}
          {pay.previousArrears > 0 && (
            <div className="flex justify-between py-2"><dt className="text-slate-600">Arrears from earlier months</dt><dd className="tabular text-[#a24f44]">{formatINR(pay.previousArrears)}</dd></div>
          )}
          <div className="flex justify-between py-2 text-base font-semibold"><dt>Total payable</dt><dd className="tabular">{formatINR(pay.totalPayable)}</dd></div>
          <div className="flex justify-between py-2"><dt className="text-slate-600">Paid</dt><dd className="tabular">− {formatINR(pay.amountPaid - pay.extraAmount)}</dd></div>
          <div className="flex justify-between py-2 text-base font-semibold"><dt>Balance due</dt><dd className={`tabular ${pay.balanceDue > 0 ? 'text-[#a24f44]' : ''}`}>{formatINR(pay.balanceDue)}</dd></div>
        </dl>
      </Card>
    </div>
  );
}
