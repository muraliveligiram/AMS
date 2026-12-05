import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useFieldArray, useForm, useWatch } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Link } from 'react-router-dom';
import { waterApi } from '@/api/endpoints';
import { Badge, Button, Card, ConfirmDialog, ErrorState, Loader, MonthYearPicker, PageHeader, StatCard, useToast } from '@/components/ui';
import { ApartmentPicker } from '@/features/apartments/ApartmentPicker';
import { usePeriodParam, useSelectedApartment } from '@/hooks/useUrlState';
import type { MonthlyWater, Period } from '@/types';
import { getErrorMessage } from '@/utils/errors';
import { currentMonth, formatINR, formatNumber, formatPeriod, previousMonth } from '@/utils/format';

const twoDecimals = (v: number) => Number(v.toFixed(2)) === v;
/** Optional numeric input kept as a string; '' means "not entered". */
const optionalReading = z.string().trim().refine((v) => v === '' || (Number.isFinite(Number(v)) && Number(v) >= 0), 'Enter a reading ≥ 0')
  .refine((v) => v === '' || twoDecimals(Number(v)), 'Max 2 decimals');

const tankerSchema = z.object({
  id: z.number().nullable(),
  tankerCount: z.coerce.number({ invalid_type_error: 'Enter a number' }).int('Whole tankers').min(1, 'At least 1'),
  pricePerTanker: z.coerce.number({ invalid_type_error: 'Enter a price' }).positive('Must be > 0').refine(twoDecimals, 'Max 2 decimals'),
  deliveredOn: z.string().optional(),
  description: z.string().trim().max(200).optional(),
});
const readingSchema = z.object({
  flatId: z.number(),
  opening: optionalReading,
  closing: optionalReading,
}).superRefine((r, ctx) => {
  if (r.closing !== '' && r.opening === '')
    ctx.addIssue({ code: z.ZodIssueCode.custom, path: ['opening'], message: 'Enter the opening reading' });
  if (r.closing !== '' && r.opening !== '' && Number(r.closing) < Number(r.opening))
    ctx.addIssue({ code: z.ZodIssueCode.custom, path: ['closing'], message: 'Below opening reading' });
});
const schema = z.object({ tankers: z.array(tankerSchema), readings: z.array(readingSchema) });
type FormValues = z.infer<typeof schema>;
type TankerLine = FormValues['tankers'][number];

const emptyTanker = (): TankerLine => ({ id: null, tankerCount: 1, pricePerTanker: '' as unknown as number, deliveredOn: '', description: '' });
const str = (v: number | null) => (v === null ? '' : String(v));

const toForm = (d: MonthlyWater): FormValues => ({
  tankers: d.tankers.map((t) => ({
    id: t.id, tankerCount: t.tankerCount, pricePerTanker: t.pricePerTanker, deliveredOn: t.deliveredOn ?? '', description: t.description ?? '',
  })),
  readings: d.readings.map((r) => ({ flatId: r.flatId, opening: str(r.openingReading), closing: str(r.closingReading) })),
});

const num = (v: unknown) => (v === '' || v === null || v === undefined || !Number.isFinite(Number(v)) ? null : Number(v));
const round2 = (v: number) => Math.round((v + Number.EPSILON) * 100) / 100;

/** Same split as the server's WaterCalculator: by liters, remainder on the last flat that used water. */
function estimateCharges(totalCost: number, liters: (number | null)[]) {
  const used = liters.map((l) => (l !== null && l > 0 ? l : 0));
  const total = used.reduce((a, b) => a + b, 0);
  if (total === 0) return { total, rate: null as number | null, charges: used.map(() => 0) };
  const last = used.map((l, i) => (l > 0 ? i : -1)).filter((i) => i >= 0).pop()!;
  const charges = used.map((l) => round2((totalCost * l) / total));
  charges[last] = round2(totalCost - charges.reduce((a, c, i) => (i === last ? a : a + c), 0));
  return { total, rate: totalCost / total, charges };
}

export function WaterPage() {
  const { apartments, apartmentId, setApartmentId } = useSelectedApartment();
  const [period, setPeriod] = usePeriodParam(previousMonth());
  const [pending, setPending] = useState<{ period?: Period; apartmentId?: number } | null>(null);
  const [dirty, setDirty] = useState(false);

  const requestChange = (change: { period?: Period; apartmentId?: number }) => (dirty ? setPending(change) : apply(change));
  const apply = (change: { period?: Period; apartmentId?: number }) => {
    if (change.period) setPeriod(change.period);
    if (change.apartmentId) setApartmentId(change.apartmentId);
    setPending(null);
  };

  return (
    <>
      <PageHeader eyebrow="Metered water" title="Water"
        description="Record tankers bought and each flat's meter readings. The tanker cost is shared by liters used." />
      <Card className="mb-[17px]">
        <div className="flex flex-wrap items-end gap-4">
          <ApartmentPicker apartments={apartments.data} value={apartmentId} loading={apartments.isLoading}
            onChange={(id) => requestChange({ apartmentId: id })} />
          <MonthYearPicker value={period} onChange={(p) => requestChange({ period: p })} max={currentMonth()} />
        </div>
      </Card>
      {apartmentId && (
        <WaterForm key={`${apartmentId}-${period.year}-${period.month}`} apartmentId={apartmentId} period={period} onDirtyChange={setDirty} />
      )}
      <ConfirmDialog open={!!pending} title="Discard unsaved changes?"
        message="You have edits that haven’t been saved. Switching will discard them."
        confirmLabel="Discard changes"
        onConfirm={() => { setDirty(false); pending && apply(pending); }}
        onCancel={() => setPending(null)} />
    </>
  );
}

function WaterForm({ apartmentId, period, onDirtyChange }: { apartmentId: number; period: Period; onDirtyChange: (d: boolean) => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const queryKey = ['water', apartmentId, period.year, period.month];
  const query = useQuery({ queryKey, queryFn: () => waterApi.month(apartmentId, period) });
  const [deletedTankerIds, setDeletedTankerIds] = useState<number[]>([]);

  const { control, register, handleSubmit, reset, formState: { errors, isDirty } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { tankers: [], readings: [] },
  });
  const tankerFields = useFieldArray({ control, name: 'tankers', keyName: 'key' });
  const tankers = useWatch({ control, name: 'tankers' });
  const readings = useWatch({ control, name: 'readings' });

  useEffect(() => {
    if (query.data) { reset(toForm(query.data)); setDeletedTankerIds([]); }
  }, [query.data, reset]);

  const hasChanges = isDirty || deletedTankerIds.length > 0;
  useEffect(() => onDirtyChange(hasChanges), [hasChanges, onDirtyChange]);
  useEffect(() => () => onDirtyChange(false), [onDirtyChange]);
  useEffect(() => {
    if (!hasChanges) return;
    const handler = (e: BeforeUnloadEvent) => e.preventDefault();
    window.addEventListener('beforeunload', handler);
    return () => window.removeEventListener('beforeunload', handler);
  }, [hasChanges]);

  // Live figures from the form, so the admin sees the effect before saving.
  const totalCost = useMemo(() => (tankers ?? []).reduce((sum, t) => {
    const c = num(t?.tankerCount); const p = num(t?.pricePerTanker);
    return sum + (c !== null && p !== null ? c * p : 0);
  }, 0), [tankers]);
  const tankerCount = useMemo(() => (tankers ?? []).reduce((s, t) => s + (num(t?.tankerCount) ?? 0), 0), [tankers]);
  const liters = useMemo(() => (readings ?? []).map((r) => {
    const o = num(r?.opening); const c = num(r?.closing);
    return o !== null && c !== null && c >= o ? round2(c - o) : null;
  }), [readings]);
  const estimate = useMemo(() => estimateCharges(totalCost, liters), [totalCost, liters]);
  const missing = liters.filter((l) => l === null).length;

  const save = useMutation({
    mutationFn: (v: FormValues) => waterApi.saveMonth(apartmentId, {
      month: period.month, year: period.year, deletedTankerIds,
      tankers: v.tankers.map((t) => ({
        id: t.id, tankerCount: t.tankerCount, pricePerTanker: t.pricePerTanker,
        deliveredOn: t.deliveredOn || null, description: t.description || null,
      })),
      readings: v.readings.map((r) => ({ flatId: r.flatId, openingReading: num(r.opening), closingReading: num(r.closing) })),
    }),
    onSuccess: (data) => {
      qc.setQueryData(queryKey, data);
      reset(toForm(data));
      setDeletedTankerIds([]);
      for (const key of ['water', 'ledger', 'payments', 'spare-fund', 'dashboard']) void qc.invalidateQueries({ queryKey: [key] });
      toast.success(`Saved ${formatPeriod(period)} water`);
    },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  if (query.isLoading) return <Loader />;
  if (query.error || !query.data) return <ErrorState message={getErrorMessage(query.error)} onRetry={() => query.refetch()} />;
  const data = query.data;

  const removeTanker = (index: number) => {
    const id = tankers?.[index]?.id;
    if (id) setDeletedTankerIds((d) => [...d, id]);
    tankerFields.remove(index);
  };

  const cell = 'h-9 w-full rounded-md border bg-white px-2 text-sm focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/30';
  const th = 'px-3 py-2 font-semibold';

  return (
    <form noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="space-y-6">
      <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
        <StatCard label="Tanker cost" icon="⛟" tint="peach" value={formatINR(totalCost)}
          hint={`${tankerCount} tanker${tankerCount === 1 ? '' : 's'}`} />
        <StatCard label="Liters used" icon="≈" tint="mint" value={`${formatNumber(estimate.total)} L`}
          hint={`${liters.length - missing} of ${liters.length} flats metered`} />
        <StatCard label="Cost per liter" icon="₹" tint="lavender"
          value={estimate.rate === null ? '—' : `₹${estimate.rate.toFixed(4)}`} hint="Tanker cost ÷ liters used" />
        <StatCard label="Missing readings" icon="!" tint={missing ? 'peach' : 'mint'} value={missing}
          hint={missing ? 'These flats pay no water this month' : 'All flats have a closing reading'} />
      </div>

      {totalCost > 0 && estimate.total === 0 && (
        <p role="alert" className="rounded-md bg-amber-50 px-4 py-3 text-sm text-amber-800">
          {formatINR(totalCost)} of tanker cost can’t be charged yet: no flat has a closing reading for {formatPeriod(period)}.
        </p>
      )}

      <Card padded={false} kicker="Purchases" title={`Water tankers · ${formatPeriod(period)}`}
        description="One line per delivery or price. Amount = tankers × price per tanker.">
        {tankerFields.fields.length === 0 ? (
          <p className="px-5 pb-2 text-sm text-slate-500">No tankers recorded for this month.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full text-sm">
              <caption className="sr-only">Water tankers</caption>
              <thead className="bg-brand-50 text-left text-[10px] uppercase tracking-[1.1px] text-slate-500">
                <tr>
                  <th scope="col" className={`${th} min-w-[110px] text-right`}>Tankers <span className="text-red-600">*</span></th>
                  <th scope="col" className={`${th} min-w-[140px] text-right`}>Price / tanker (₹) <span className="text-red-600">*</span></th>
                  <th scope="col" className={`${th} min-w-[120px] text-right`}>Amount</th>
                  <th scope="col" className={`${th} min-w-[150px]`}>Delivered on</th>
                  <th scope="col" className={`${th} min-w-[220px]`}>Supplier / note</th>
                  <th scope="col" className="px-3 py-2"><span className="sr-only">Remove</span></th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {tankerFields.fields.map((field, i) => {
                  const err = errors.tankers?.[i];
                  const c = num(tankers?.[i]?.tankerCount); const p = num(tankers?.[i]?.pricePerTanker);
                  return (
                    <tr key={field.key} className="align-top">
                      <td className="px-3 py-2">
                        <input type="number" min="1" step="1" inputMode="numeric" aria-label={`Tankers on line ${i + 1}`}
                          className={`${cell} tabular text-right ${err?.tankerCount ? 'border-red-400' : 'border-slate-300'}`}
                          {...register(`tankers.${i}.tankerCount`)} />
                        {err?.tankerCount && <p className="mt-1 text-xs text-red-600">{err.tankerCount.message}</p>}
                      </td>
                      <td className="px-3 py-2">
                        <input type="number" min="0" step="0.01" inputMode="decimal" aria-label={`Price per tanker on line ${i + 1}`}
                          className={`${cell} tabular text-right ${err?.pricePerTanker ? 'border-red-400' : 'border-slate-300'}`}
                          {...register(`tankers.${i}.pricePerTanker`)} />
                        {err?.pricePerTanker && <p className="mt-1 text-xs text-red-600">{err.pricePerTanker.message}</p>}
                      </td>
                      <td className="tabular px-3 py-2 pt-4 text-right font-medium text-slate-800">
                        {c !== null && p !== null ? formatINR(c * p) : '—'}
                      </td>
                      <td className="px-3 py-2">
                        <input type="date" aria-label={`Delivery date on line ${i + 1}`} className={`${cell} border-slate-300`}
                          {...register(`tankers.${i}.deliveredOn`)} />
                      </td>
                      <td className="px-3 py-2">
                        <input type="text" maxLength={200} placeholder="e.g. Sri Sai Water Supply" aria-label={`Note on line ${i + 1}`}
                          className={`${cell} border-slate-300`} {...register(`tankers.${i}.description`)} />
                      </td>
                      <td className="px-3 py-2">
                        <button type="button" onClick={() => removeTanker(i)} aria-label={`Remove tanker line ${i + 1}`}
                          className="mt-1 rounded-md p-1.5 text-slate-400 hover:bg-red-50 hover:text-red-600">✕</button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
              <tfoot className="bg-brand-50">
                <tr>
                  <th scope="row" className="px-3 py-3 text-right"><span className="kicker">{tankerCount} tankers</span></th>
                  <td />
                  <td className="tabular px-3 py-3 text-right font-display text-lg font-bold text-slate-900" aria-live="polite">{formatINR(totalCost)}</td>
                  <td colSpan={3} />
                </tr>
              </tfoot>
            </table>
          </div>
        )}
        <div className="border-t border-slate-100 px-4 py-3 sm:px-5">
          <Button variant="soft" onClick={() => tankerFields.append(emptyTanker())}>＋ Add tankers</Button>
        </div>
      </Card>

      <Card padded={false} kicker="Meters" title={`Meter readings (liters) · ${formatPeriod(period)}`}
        description="Opening readings carry over from last month’s closing reading. Enter each flat’s closing reading at month end."
        actions={<Link to={`/admin/ledger?apartment=${apartmentId}&month=${period.month}&year=${period.year}`}
          className="text-sm font-medium text-brand-700 hover:underline">View ledger →</Link>}>
        {data.readings.length === 0 ? (
          <p className="px-5 pb-5 text-sm text-slate-500">This apartment has no flats yet.</p>
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full text-sm">
              <caption className="sr-only">Water meter readings by flat</caption>
              <thead className="bg-brand-50 text-left text-[10px] uppercase tracking-[1.1px] text-slate-500">
                <tr>
                  <th scope="col" className={th}>Flat</th>
                  <th scope="col" className={`${th} hidden md:table-cell`}>Owner</th>
                  <th scope="col" className={`${th} min-w-[150px] text-right`}>Opening reading</th>
                  <th scope="col" className={`${th} min-w-[150px] text-right`}>Closing reading</th>
                  <th scope="col" className={`${th} text-right`}>Liters used</th>
                  <th scope="col" className={`${th} text-right`}>Water charge</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {data.readings.map((row, i) => {
                  const err = errors.readings?.[i];
                  const opening = num(readings?.[i]?.opening);
                  const meterChanged = row.previousClosingReading !== null && opening !== null && opening !== row.previousClosingReading;
                  return (
                    <tr key={row.flatId} className="align-top">
                      <td className="px-3 py-2 pt-4 font-medium text-slate-900">{row.flatNumber}</td>
                      <td className="hidden px-3 py-2 pt-4 text-slate-600 md:table-cell">{row.ownerName ?? <Badge tone="amber">Unassigned</Badge>}</td>
                      <td className="px-3 py-2">
                        <input type="number" min="0" step="0.01" inputMode="decimal" aria-label={`Opening reading for flat ${row.flatNumber}`}
                          className={`${cell} tabular text-right ${err?.opening ? 'border-red-400' : 'border-slate-300'}`}
                          {...register(`readings.${i}.opening`)} />
                        {err?.opening ? <p className="mt-1 text-xs text-red-600">{err.opening.message}</p>
                          : row.openingCarriedForward ? <p className="mt-1 text-right text-[11px] text-slate-400">from last month</p>
                          : meterChanged ? <p className="mt-1 text-right text-[11px] text-amber-700">last month closed at {formatNumber(row.previousClosingReading)}</p>
                          : null}
                      </td>
                      <td className="px-3 py-2">
                        <input type="number" min="0" step="0.01" inputMode="decimal" aria-label={`Closing reading for flat ${row.flatNumber}`}
                          className={`${cell} tabular text-right ${err?.closing ? 'border-red-400' : 'border-slate-300'}`}
                          {...register(`readings.${i}.closing`)} />
                        {err?.closing && <p className="mt-1 text-xs text-red-600">{err.closing.message}</p>}
                      </td>
                      <td className="tabular px-3 py-2 pt-4 text-right text-slate-800">
                        {liters[i] === null ? <span className="text-slate-400">—</span> : `${formatNumber(liters[i])} L`}
                      </td>
                      <td className="tabular px-3 py-2 pt-4 text-right font-semibold text-slate-900">{formatINR(estimate.charges[i])}</td>
                    </tr>
                  );
                })}
              </tbody>
              <tfoot className="bg-brand-50">
                <tr>
                  <th scope="row" className="px-3 py-3 text-left"><span className="kicker">Total</span></th>
                  <td className="hidden md:table-cell" />
                  <td colSpan={2} />
                  <td className="tabular px-3 py-3 text-right font-semibold">{formatNumber(estimate.total)} L</td>
                  <td className="tabular px-3 py-3 text-right font-display text-lg font-bold" aria-live="polite">
                    {formatINR(estimate.charges.reduce((a, b) => a + b, 0))}
                  </td>
                </tr>
              </tfoot>
            </table>
          </div>
        )}
        <div className="flex flex-wrap items-center justify-end gap-3 border-t border-slate-100 px-4 py-3 sm:px-5">
          {hasChanges && <span className="text-sm text-amber-700">Unsaved changes</span>}
          {hasChanges && (
            <Button variant="ghost" onClick={() => { reset(toForm(data)); setDeletedTankerIds([]); }} disabled={save.isPending}>Discard</Button>
          )}
          <Button type="submit" loading={save.isPending} disabled={!hasChanges && !data.readings.some((r) => r.openingCarriedForward)}>
            Save {formatPeriod(period)}
          </Button>
        </div>
      </Card>
      <p className="text-xs text-slate-500">
        Water is charged separately from common expenses. Don’t also add tanker bills under the “Water” category in Monthly Expenses, or flats will pay twice.
      </p>
    </form>
  );
}
