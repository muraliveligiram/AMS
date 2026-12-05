import { Fragment, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { paymentsApi } from '@/api/endpoints';
import {
  Button, Card, ConfirmDialog, DownloadPdfButton, EmptyState, ErrorState, Input, Loader, Modal, MonthYearPicker, PageHeader, Select, StatCard, cn, useToast,
} from '@/components/ui';
import { ApartmentPicker } from '@/features/apartments/ApartmentPicker';
import { usePeriodParam, useSelectedApartment } from '@/hooks/useUrlState';
import type { FlatPaymentRow, Payment, PaymentMode, Period } from '@/types';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';
import { PAYMENT_MODES, currentMonth, formatDate, formatINR, formatPeriod, formatShortPeriod, paymentModeLabel, previousMonth, todayIso } from '@/utils/format';
import { PaymentStatusBadge } from './PaymentStatusBadge';

type Filter = 'all' | 'outstanding' | 'settled';

export function PaymentsPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const { apartments, apartmentId, setApartmentId } = useSelectedApartment();
  const [period, setPeriod] = usePeriodParam(previousMonth());
  const [filter, setFilter] = useState<Filter>('all');
  const [expanded, setExpanded] = useState<number | null>(null);
  const [recording, setRecording] = useState<{ row: FlatPaymentRow; payment?: Payment } | null>(null);
  const [deleting, setDeleting] = useState<Payment | null>(null);
  const [showFund, setShowFund] = useState(false);

  const query = useQuery({
    queryKey: ['payments', apartmentId, period.year, period.month],
    queryFn: () => paymentsApi.month(apartmentId!, period),
    enabled: !!apartmentId,
  });
  const data = query.data;

  const invalidate = () => {
    void qc.invalidateQueries({ queryKey: ['payments'] });
    void qc.invalidateQueries({ queryKey: ['spare-fund'] });
    void qc.invalidateQueries({ queryKey: ['ledger'] });
  };

  const remove = useMutation({
    mutationFn: (p: Payment) => paymentsApi.remove(p.flatId, p.id),
    onSuccess: () => { toast.success('Payment deleted'); setDeleting(null); invalidate(); },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  const rows = (data?.flats ?? []).filter((r) =>
    filter === 'all' ? true : filter === 'outstanding' ? r.balanceDue > 0 : r.balanceDue === 0);

  return (
    <>
      <PageHeader eyebrow="Collections" title="Payments"
        description="Record what each flat paid for the month. Unpaid balances carry forward as arrears; a payment clears the oldest arrears first, and anything above the total payable goes to the apartment’s spare fund." />
      <Card className="mb-[17px]">
        <div className="flex flex-wrap items-end gap-4">
          <ApartmentPicker apartments={apartments.data} value={apartmentId} loading={apartments.isLoading} onChange={setApartmentId} />
          <MonthYearPicker value={period} onChange={setPeriod} max={currentMonth()} />
          {apartmentId && data && (
            <div className="ml-auto">
              <DownloadPdfButton
                fileName={`Payments-${data.apartmentName.replace(/[^a-z0-9]+/gi, '-').replace(/^-|-$/g, '') || `Apartment-${apartmentId}`}-${period.year}-${String(period.month).padStart(2, '0')}.pdf`}
                load={() => paymentsApi.monthPdf(apartmentId, period)} />
            </div>
          )}
        </div>
      </Card>

      {!apartmentId ? null : query.isLoading ? <Loader /> : query.error || !data ? (
        <ErrorState message={getErrorMessage(query.error)} onRetry={() => query.refetch()} />
      ) : (
        <div className="space-y-[17px]">
          <div className="grid grid-cols-2 gap-[15px] lg:grid-cols-5">
            <StatCard label="Total payable" icon="☰" tint="lavender" value={formatINR(data.totalPayable)}
              hint={data.totalPreviousArrears > 0 ? `${formatINR(data.totalDue)} this month + ${formatINR(data.totalPreviousArrears)} arrears` : formatPeriod(period)} />
            <StatCard label="Collected" icon="✓" tint="mint" value={formatINR(data.totalCollected)}
              hint={`${data.flatsPaid} paid · ${data.flatsPartial} partial`} />
            <StatCard label="Outstanding" icon="!" tint="peach" value={formatINR(data.totalOutstanding)}
              hint={`${data.flatsUnpaid} unpaid · ${data.flatsPartial} partial`} />
            <StatCard label="Extra this month" icon="+" tint="mint" value={formatINR(data.extraToSpareFund)} hint="Credited to spare fund" />
            <button type="button" onClick={() => setShowFund(true)}
              aria-label={`Spare fund balance ${formatINR(data.spareFundBalance)}. View details`}
              className="col-span-2 text-left lg:col-span-1 [&>article]:h-full [&>article]:transition-colors hover:[&>article]:border-brand-400">
              <StatCard label="Spare fund balance" icon="₹" tint="lavender" value={formatINR(data.spareFundBalance)} hint="All months · view details →" />
            </button>
          </div>

          <Card kicker="By flat" title={`Collections · ${formatPeriod(period)}`} padded={false}
            actions={
              <div role="group" aria-label="Filter flats" className="flex rounded-md border border-[#e3e9e4] bg-white p-0.5 text-xs font-semibold">
                {(['all', 'outstanding', 'settled'] as const).map((f) => (
                  <button key={f} type="button" onClick={() => setFilter(f)} aria-pressed={filter === f}
                    className={cn('rounded px-2.5 py-1.5 capitalize', filter === f ? 'bg-brand-100 text-brand-700' : 'text-slate-500 hover:text-brand-700')}>
                    {f}
                  </button>
                ))}
              </div>
            }>
            {rows.length === 0 ? (
              <div className="p-5"><EmptyState title={filter === 'outstanding' ? 'Nothing outstanding 🎉' : 'No flats match this filter'} /></div>
            ) : (
              <div className="overflow-x-auto">
                <table className="min-w-full text-sm">
                  <caption className="sr-only">Payments by flat</caption>
                  <thead className="bg-brand-50 text-[10px] font-bold uppercase tracking-[1.1px] text-slate-500">
                    <tr>
                      <th scope="col" className="px-4 py-2.5 text-left">Flat</th>
                      <th scope="col" className="hidden px-3 py-2.5 text-left md:table-cell">Owner</th>
                      <th scope="col" className="hidden px-3 py-2.5 text-right sm:table-cell">Arrears</th>
                      <th scope="col" className="hidden px-3 py-2.5 text-right sm:table-cell">This month</th>
                      <th scope="col" className="px-3 py-2.5 text-right">Total payable</th>
                      <th scope="col" className="px-3 py-2.5 text-right">Paid</th>
                      <th scope="col" className="px-3 py-2.5 text-right">Balance due</th>
                      <th scope="col" className="px-3 py-2.5 text-right">Extra → spare</th>
                      <th scope="col" className="px-3 py-2.5 text-left">Status</th>
                      <th scope="col" className="px-4 py-2.5"><span className="sr-only">Actions</span></th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {rows.map((r) => {
                      const open = expanded === r.flatId;
                      return (
                        <Fragment key={r.flatId}>
                          <tr className="hover:bg-brand-50/70">
                            <td className="px-4 py-3 font-medium text-slate-900">{r.flatNumber}</td>
                            <td className="hidden px-3 py-3 text-slate-600 md:table-cell">{r.ownerName ?? '—'}</td>
                            <td className={cn('tabular hidden px-3 py-3 text-right sm:table-cell', r.previousArrears > 0 ? 'text-[#a24f44]' : 'text-slate-400')}>
                              {r.previousArrears > 0 ? formatINR(r.previousArrears) : '—'}
                            </td>
                            <td className="tabular hidden px-3 py-3 text-right sm:table-cell">{formatINR(r.totalDue)}</td>
                            <td className="tabular px-3 py-3 text-right font-medium">{formatINR(r.totalPayable)}</td>
                            <td className="tabular px-3 py-3 text-right">{formatINR(r.amountPaid)}</td>
                            <td className={cn('tabular px-3 py-3 text-right font-semibold', r.balanceDue > 0 ? 'text-[#a24f44]' : 'text-slate-400')}>
                              {formatINR(r.balanceDue)}
                            </td>
                            <td className={cn('tabular px-3 py-3 text-right', r.extraAmount > 0 ? 'font-semibold text-brand-700' : 'text-slate-400')}>
                              {r.extraAmount > 0 ? `+${formatINR(r.extraAmount)}` : '—'}
                            </td>
                            <td className="px-3 py-3"><PaymentStatusBadge status={r.status} /></td>
                            <td className="whitespace-nowrap px-4 py-3 text-right">
                              <Button size="sm" variant="ghost" aria-expanded={open} aria-controls={`payments-${r.flatId}`}
                                onClick={() => setExpanded(open ? null : r.flatId)} disabled={r.payments.length === 0}>
                                {r.payments.length} payment{r.payments.length === 1 ? '' : 's'} {open ? '▴' : '▾'}
                              </Button>
                              <Button size="sm" variant="soft" className="ml-1" onClick={() => setRecording({ row: r })}>＋ Record</Button>
                            </td>
                          </tr>
                          {open && (
                            <tr id={`payments-${r.flatId}`} className="bg-brand-50/50">
                              <td colSpan={10} className="px-4 py-3">
                                <ul className="divide-y divide-slate-100 rounded-md border border-slate-200 bg-white">
                                  {r.payments.map((p) => (
                                    <li key={p.id} className="flex flex-wrap items-center gap-x-4 gap-y-1 px-3 py-2 text-sm">
                                      <span className="tabular w-28 font-semibold text-slate-800">{formatINR(p.amount)}</span>
                                      <span className="text-slate-600">{formatDate(p.paidOn)}</span>
                                      <span className="text-slate-600">{paymentModeLabel(p.mode)}{p.reference && <> · <span className="text-slate-500">{p.reference}</span></>}</span>
                                      {p.notes && <span className="text-xs text-slate-500">{p.notes}</span>}
                                      <span className="ml-auto flex gap-1">
                                        <Button size="sm" variant="ghost" onClick={() => setRecording({ row: r, payment: p })}>Edit</Button>
                                        <Button size="sm" variant="dangerGhost" onClick={() => setDeleting(p)}>Delete</Button>
                                      </span>
                                    </li>
                                  ))}
                                </ul>
                              </td>
                            </tr>
                          )}
                        </Fragment>
                      );
                    })}
                  </tbody>
                  <tfoot className="bg-brand-50 font-semibold">
                    <tr>
                      <th scope="row" className="px-4 py-3 text-left"><span className="kicker">Total</span></th>
                      <td className="hidden md:table-cell" />
                      <td className="tabular hidden px-3 py-3 text-right text-[#a24f44] sm:table-cell">{formatINR(data.totalPreviousArrears)}</td>
                      <td className="tabular hidden px-3 py-3 text-right sm:table-cell">{formatINR(data.totalDue)}</td>
                      <td className="tabular px-3 py-3 text-right">{formatINR(data.totalPayable)}</td>
                      <td className="tabular px-3 py-3 text-right">{formatINR(data.totalCollected)}</td>
                      <td className="tabular px-3 py-3 text-right text-[#a24f44]">{formatINR(data.totalOutstanding)}</td>
                      <td className="tabular px-3 py-3 text-right text-brand-700">{data.extraToSpareFund > 0 ? `+${formatINR(data.extraToSpareFund)}` : '—'}</td>
                      <td colSpan={2} />
                    </tr>
                  </tfoot>
                </table>
              </div>
            )}
          </Card>
        </div>
      )}

      {recording && (
        <PaymentModal row={recording.row} payment={recording.payment} period={period}
          onClose={() => setRecording(null)} onSaved={invalidate} />
      )}
      {showFund && apartmentId && <SpareFundModal apartmentId={apartmentId} onClose={() => setShowFund(false)} />}
      <ConfirmDialog open={!!deleting} title="Delete payment?"
        message={<>Delete the {formatINR(deleting?.amount)} payment received on {formatDate(deleting?.paidOn)}? Balances and the spare fund will be recalculated.</>}
        confirmLabel="Delete" loading={remove.isPending} onConfirm={() => deleting && remove.mutate(deleting)} onCancel={() => setDeleting(null)} />
    </>
  );
}

const schema = z.object({
  amount: z.coerce.number({ invalid_type_error: 'Enter an amount' }).positive('Amount must be greater than 0')
    .refine((v) => Number(v.toFixed(2)) === v, 'At most 2 decimal places'),
  paidOn: z.string().min(1, 'Payment date is required').refine((d) => d <= todayIso(), 'Can’t be in the future'),
  mode: z.enum(['Cash', 'Upi', 'BankTransfer', 'Cheque', 'Card', 'Other']),
  reference: z.string().trim().max(100).optional(),
  notes: z.string().trim().max(500).optional(),
});
type FormValues = z.infer<typeof schema>;

function PaymentModal({ row, payment, period, onClose, onSaved }: {
  row: FlatPaymentRow; payment?: Payment; period: Period; onClose: () => void; onSaved: () => void;
}) {
  const toast = useToast();
  const { register, handleSubmit, watch, setError, formState: { errors } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: payment
      ? { amount: payment.amount, paidOn: payment.paidOn, mode: payment.mode, reference: payment.reference ?? '', notes: payment.notes ?? '' }
      : { amount: (row.balanceDue > 0 ? row.balanceDue : ('' as unknown as number)), paidOn: todayIso(), mode: 'Upi' as PaymentMode, reference: '', notes: '' },
  });

  // Live preview of how this payment settles the month.
  const amount = Number(watch('amount')) || 0;
  const paidOthers = row.amountPaid - (payment?.amount ?? 0);
  const totalPaid = paidOthers + amount;
  const balance = Math.max(0, row.totalPayable - totalPaid);
  const extra = Math.max(0, totalPaid - row.totalPayable);
  const arrearsCleared = Math.min(row.previousArrears, totalPaid);

  const save = useMutation({
    mutationFn: (v: FormValues) => {
      const input = { ...v, month: period.month, year: period.year, reference: v.reference || null, notes: v.notes || null };
      return payment ? paymentsApi.update(row.flatId, payment.id, input) : paymentsApi.create(row.flatId, input);
    },
    onSuccess: () => {
      toast.success(extra > 0
        ? `Payment saved. ${formatINR(extra)} extra credited to the spare fund.`
        : `Payment saved for flat ${row.flatNumber}.`);
      onSaved();
      onClose();
    },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <Modal open onClose={onClose} kicker={`Flat ${row.flatNumber} · ${formatPeriod(period)}`}
      title={payment ? 'Edit payment' : 'Record payment'}
      description={row.ownerName ? `Owner: ${row.ownerName}` : undefined} dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="payment-form" loading={save.isPending}>Save payment <span aria-hidden="true">→</span></Button>
      </>}>
      <dl className={cn('mb-4 grid gap-2 rounded-md bg-brand-50 p-3 text-center text-xs', row.previousArrears > 0 ? 'grid-cols-4' : 'grid-cols-3')}>
        {row.previousArrears > 0 && (
          <div><dt className="kicker">Arrears</dt><dd className="tabular mt-1 text-sm font-semibold text-[#a24f44]">{formatINR(row.previousArrears)}</dd></div>
        )}
        <div><dt className="kicker">{row.previousArrears > 0 ? 'This month' : 'Due'}</dt><dd className="tabular mt-1 text-sm font-semibold text-slate-800">{formatINR(row.totalDue)}</dd></div>
        <div><dt className="kicker">Paid before</dt><dd className="tabular mt-1 text-sm font-semibold text-slate-800">{formatINR(paidOthers)}</dd></div>
        <div><dt className="kicker">Balance</dt><dd className="tabular mt-1 text-sm font-semibold text-[#a24f44]">{formatINR(Math.max(0, row.totalPayable - paidOthers))}</dd></div>
      </dl>
      <form id="payment-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
        <Input label="Amount received (₹)" type="number" step="0.01" min="0" inputMode="decimal" required autoFocus
          error={errors.amount?.message} {...register('amount')} />
        <Input label="Paid on" type="date" max={todayIso()} required error={errors.paidOn?.message} {...register('paidOn')} />
        <Select label="Mode" required options={PAYMENT_MODES.map((m) => ({ value: m.value, label: m.label }))} error={errors.mode?.message} {...register('mode')} />
        <Input label="Reference (optional)" placeholder="UTR / cheque no." error={errors.reference?.message} {...register('reference')} />
        <Input label="Notes (optional)" containerClassName="sm:col-span-2" error={errors.notes?.message} {...register('notes')} />
      </form>
      <p className="mt-4 rounded-md border border-slate-200 px-3 py-2 text-sm" aria-live="polite">
        {amount <= 0 ? <span className="text-slate-500">Enter an amount to see how it settles the month.</span>
          : <>
            {arrearsCleared > 0 && <>Clears {arrearsCleared < row.previousArrears ? 'part of the ' : 'all '}arrears ({formatINR(arrearsCleared)}) first. </>}
            {extra > 0 ? <>Settles everything due. <strong className="text-brand-700">{formatINR(extra)} extra</strong> goes to the apartment spare fund.</>
              : balance > 0 ? <>Leaves <strong className="text-[#a24f44]">{formatINR(balance)}</strong> unpaid, carried forward to the next month.</>
                : <strong className="text-brand-700">Settles everything due.</strong>}
          </>}
      </p>
    </Modal>
  );
}

function SpareFundModal({ apartmentId, onClose }: { apartmentId: number; onClose: () => void }) {
  const query = useQuery({ queryKey: ['spare-fund', apartmentId], queryFn: () => paymentsApi.spareFund(apartmentId) });
  return (
    <Modal open onClose={onClose} size="lg" kicker="Spare fund" title={query.data ? `${query.data.apartmentName} spare fund` : 'Spare fund'}
      description="Amounts paid above everything owed (arrears + the month’s due), credited to the apartment. Recalculated automatically if dues change.">
      {query.isLoading ? <Loader /> : query.error || !query.data ? (
        <ErrorState message={getErrorMessage(query.error)} onRetry={() => query.refetch()} />
      ) : (
        <>
          <div className="mb-4 rounded-lg bg-brand-700 p-4 text-white">
            <p className="text-[10px] font-bold uppercase tracking-[1.1px] text-brand-200">Balance</p>
            <p className="tabular mt-1 font-display text-2xl font-bold">{formatINR(query.data.balance)}</p>
          </div>
          {query.data.entries.length === 0 ? (
            <EmptyState title="No extra payments yet" description="When a flat pays more than everything it owes, the extra appears here." />
          ) : (
            <table className="w-full text-sm">
              <caption className="sr-only">Spare fund credits</caption>
              <thead className="text-[10px] font-bold uppercase tracking-[1.1px] text-slate-500">
                <tr>
                  <th scope="col" className="pb-2 text-left">Month</th>
                  <th scope="col" className="pb-2 text-left">Flat</th>
                  <th scope="col" className="pb-2 text-right">Payable</th>
                  <th scope="col" className="pb-2 text-right">Paid</th>
                  <th scope="col" className="pb-2 text-right">Extra</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {query.data.entries.map((e) => (
                  <tr key={`${e.year}-${e.month}-${e.flatId}`}>
                    <td className="py-2">{formatShortPeriod(e)}</td>
                    <td className="py-2 font-medium">{e.flatNumber}</td>
                    <td className="tabular py-2 text-right">{formatINR(e.previousArrears + e.totalDue)}</td>
                    <td className="tabular py-2 text-right">{formatINR(e.amountPaid)}</td>
                    <td className="tabular py-2 text-right font-semibold text-brand-700">+{formatINR(e.extraAmount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          )}
        </>
      )}
    </Modal>
  );
}
