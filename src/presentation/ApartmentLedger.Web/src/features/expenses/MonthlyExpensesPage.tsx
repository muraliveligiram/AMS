import { useEffect, useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useFieldArray, useForm, useWatch } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Link } from 'react-router-dom';
import { expensesApi } from '@/api/endpoints';
import { Button, Card, ConfirmDialog, EmptyState, ErrorState, Loader, MonthYearPicker, PageHeader, useToast } from '@/components/ui';
import { ApartmentPicker } from '@/features/apartments/ApartmentPicker';
import { useCategories } from '@/hooks/useLookups';
import { usePeriodParam, useSelectedApartment } from '@/hooks/useUrlState';
import type { MonthlyApartmentExpenses, Period } from '@/types';
import { getErrorMessage } from '@/utils/errors';
import { currentMonth, formatINR, formatPeriod, previousMonth } from '@/utils/format';

const lineSchema = z.object({
  id: z.number().nullable(),
  categoryId: z.coerce.number().int().positive('Choose a category'),
  amount: z.coerce
    .number({ invalid_type_error: 'Enter an amount' })
    .positive('Must be > 0')
    .refine((v) => Number(v.toFixed(2)) === v, 'Max 2 decimals'),
  expenseDate: z.string().optional(),
  description: z.string().trim().max(500).optional(),
  billReference: z.string().trim().max(100).optional(),
});
const schema = z.object({ items: z.array(lineSchema) });
type FormValues = z.infer<typeof schema>;
type Line = FormValues['items'][number];

const emptyLine = (): Line => ({ id: null, categoryId: 0, amount: '' as unknown as number, expenseDate: '', description: '', billReference: '' });

const toForm = (data: MonthlyApartmentExpenses): FormValues => ({
  items: data.items.map((i) => ({
    id: i.id, categoryId: i.categoryId, amount: i.amount, expenseDate: i.expenseDate,
    description: i.description ?? '', billReference: i.billReference ?? '',
  })),
});

export function MonthlyExpensesPage() {
  const { apartments, apartmentId, setApartmentId } = useSelectedApartment();
  const [period, setPeriod] = usePeriodParam(previousMonth());
  const [pending, setPending] = useState<{ period?: Period; apartmentId?: number } | null>(null);
  const [dirty, setDirty] = useState(false);

  // Guard against losing unsaved edits when switching month/apartment.
  const requestChange = (change: { period?: Period; apartmentId?: number }) => {
    if (dirty) setPending(change);
    else apply(change);
  };
  const apply = (change: { period?: Period; apartmentId?: number }) => {
    if (change.period) setPeriod(change.period);
    if (change.apartmentId) setApartmentId(change.apartmentId);
    setPending(null);
  };

  return (
    <>
      <PageHeader eyebrow="Shared building costs" title="Monthly expenses" description="Common expenses shared by all flats. Add one line per bill." />
      <Card className="mb-[17px]">
        <div className="flex flex-wrap items-end gap-4">
          <ApartmentPicker apartments={apartments.data} value={apartmentId} loading={apartments.isLoading}
            onChange={(id) => requestChange({ apartmentId: id })} />
          <MonthYearPicker value={period} onChange={(p) => requestChange({ period: p })} max={currentMonth()} />
        </div>
      </Card>
      {apartmentId && (
        <ExpenseGrid key={`${apartmentId}-${period.year}-${period.month}`} apartmentId={apartmentId} period={period} onDirtyChange={setDirty} />
      )}
      <ConfirmDialog
        open={!!pending}
        title="Discard unsaved changes?"
        message="You have edits that haven’t been saved. Switching will discard them."
        confirmLabel="Discard changes"
        onConfirm={() => { setDirty(false); pending && apply(pending); }}
        onCancel={() => setPending(null)}
      />
    </>
  );
}

function ExpenseGrid({ apartmentId, period, onDirtyChange }: { apartmentId: number; period: Period; onDirtyChange: (d: boolean) => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const categories = useCategories(true);
  const queryKey = ['expenses', apartmentId, period.year, period.month];
  const query = useQuery({ queryKey, queryFn: () => expensesApi.month(apartmentId, period) });
  const [deletedIds, setDeletedIds] = useState<number[]>([]);

  const { control, register, handleSubmit, reset, formState: { errors, isDirty } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { items: [] },
  });
  const { fields, append, remove } = useFieldArray({ control, name: 'items', keyName: 'key' });
  const items = useWatch({ control, name: 'items' });

  useEffect(() => {
    if (query.data) {
      reset(toForm(query.data));
      setDeletedIds([]);
    }
  }, [query.data, reset]);

  const hasChanges = isDirty || deletedIds.length > 0;
  useEffect(() => onDirtyChange(hasChanges), [hasChanges, onDirtyChange]);
  useEffect(() => () => onDirtyChange(false), [onDirtyChange]);

  // Warn before closing the tab with unsaved changes.
  useEffect(() => {
    if (!hasChanges) return;
    const handler = (e: BeforeUnloadEvent) => e.preventDefault();
    window.addEventListener('beforeunload', handler);
    return () => window.removeEventListener('beforeunload', handler);
  }, [hasChanges]);

  const total = useMemo(
    () => (items ?? []).reduce((sum, i) => sum + (Number.isFinite(Number(i?.amount)) ? Number(i.amount) : 0), 0),
    [items],
  );

  const save = useMutation({
    mutationFn: (v: FormValues) => expensesApi.saveMonth(apartmentId, {
      month: period.month,
      year: period.year,
      deletedIds,
      items: v.items.map((i) => ({
        id: i.id, categoryId: i.categoryId, amount: i.amount,
        expenseDate: i.expenseDate || null, description: i.description || null, billReference: i.billReference || null,
      })),
    }),
    onSuccess: (data) => {
      qc.setQueryData(queryKey, data);
      reset(toForm(data));
      setDeletedIds([]);
      void qc.invalidateQueries({ queryKey: ['ledger'] });
      void qc.invalidateQueries({ queryKey: ['payments'] });
      void qc.invalidateQueries({ queryKey: ['spare-fund'] });
      void qc.invalidateQueries({ queryKey: ['dashboard'] });
      void qc.invalidateQueries({ queryKey: ['categories'] });
      toast.success(`Saved ${formatPeriod(period)} expenses`);
    },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  if (query.isLoading || categories.isLoading) return <Loader />;
  if (query.error) return <ErrorState message={getErrorMessage(query.error)} onRetry={() => query.refetch()} />;

  const categoryOptions = (selectedId: number) =>
    (categories.data ?? []).filter((c) => c.isActive || c.id === selectedId);

  const removeRow = (index: number) => {
    const id = items?.[index]?.id;
    if (id) setDeletedIds((d) => [...d, id]);
    remove(index);
  };

  return (
    <form noValidate onSubmit={handleSubmit((v) => save.mutate(v))}>
      <Card
        padded={false}
        kicker="Expense activity"
        title={`${query.data?.apartmentName} · ${formatPeriod(period)}`}
        description={`${fields.length} line item${fields.length === 1 ? '' : 's'}`}
        actions={
          <Link to={`/admin/ledger?apartment=${apartmentId}&month=${period.month}&year=${period.year}`}
            className="text-sm font-medium text-brand-700 hover:underline">
            View ledger →
          </Link>
        }
      >
        {fields.length === 0 ? (
          <div className="p-5">
            <EmptyState title={`No expenses for ${formatPeriod(period)}`} description="Add a line for each bill or payment."
              action={<Button size="sm" onClick={() => append(emptyLine())}>Add first expense</Button>} />
          </div>
        ) : (
          <div className="overflow-x-auto">
            <table className="min-w-full text-sm">
              <caption className="sr-only">Expense line items</caption>
              <thead className="bg-brand-50 text-left text-[10px] uppercase tracking-[1.1px] text-slate-500">
                <tr>
                  <th scope="col" className="px-3 py-2 font-semibold">#</th>
                  <th scope="col" className="min-w-[170px] px-3 py-2 font-semibold">Category <span className="text-red-600">*</span></th>
                  <th scope="col" className="min-w-[140px] px-3 py-2 text-right font-semibold">Amount (₹) <span className="text-red-600">*</span></th>
                  <th scope="col" className="min-w-[220px] px-3 py-2 font-semibold">Description</th>
                  <th scope="col" className="min-w-[140px] px-3 py-2 font-semibold">Bill ref.</th>
                  <th scope="col" className="min-w-[150px] px-3 py-2 font-semibold">Bill date</th>
                  <th scope="col" className="px-3 py-2"><span className="sr-only">Remove</span></th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {fields.map((field, index) => {
                  const err = errors.items?.[index];
                  const cell = 'h-9 w-full rounded-md border bg-white px-2 text-sm focus:border-brand-500 focus:outline-none focus:ring-2 focus:ring-brand-500/30';
                  return (
                    <tr key={field.key} className="align-top">
                      <td className="px-3 py-2 pt-4 text-slate-400">{index + 1}</td>
                      <td className="px-3 py-2">
                        <select aria-label={`Category for line ${index + 1}`} aria-invalid={!!err?.categoryId}
                          className={`${cell} ${err?.categoryId ? 'border-red-400' : 'border-slate-300'}`}
                          {...register(`items.${index}.categoryId`)}>
                          <option value={0}>Select…</option>
                          {categoryOptions(Number(items?.[index]?.categoryId)).map((c) => (
                            <option key={c.id} value={c.id}>{c.name}{c.isActive ? '' : ' (inactive)'}</option>
                          ))}
                        </select>
                        {err?.categoryId && <p className="mt-1 text-xs text-red-600">{err.categoryId.message}</p>}
                      </td>
                      <td className="px-3 py-2">
                        <input type="number" step="0.01" min="0" inputMode="decimal" aria-label={`Amount for line ${index + 1}`}
                          aria-invalid={!!err?.amount}
                          className={`${cell} tabular text-right ${err?.amount ? 'border-red-400' : 'border-slate-300'}`}
                          {...register(`items.${index}.amount`)} />
                        {err?.amount && <p className="mt-1 text-xs text-red-600">{err.amount.message}</p>}
                      </td>
                      <td className="px-3 py-2">
                        <input type="text" maxLength={500} aria-label={`Description for line ${index + 1}`} placeholder="e.g. BESCOM bill"
                          className={`${cell} border-slate-300`} {...register(`items.${index}.description`)} />
                      </td>
                      <td className="px-3 py-2">
                        <input type="text" maxLength={100} aria-label={`Bill reference for line ${index + 1}`}
                          className={`${cell} border-slate-300`} {...register(`items.${index}.billReference`)} />
                      </td>
                      <td className="px-3 py-2">
                        <input type="date" aria-label={`Bill date for line ${index + 1}`}
                          className={`${cell} border-slate-300`} {...register(`items.${index}.expenseDate`)} />
                      </td>
                      <td className="px-3 py-2">
                        <button type="button" onClick={() => removeRow(index)} aria-label={`Remove line ${index + 1}`}
                          className="mt-1 rounded-md p-1.5 text-slate-400 hover:bg-red-50 hover:text-red-600">
                          <svg className="h-4 w-4" viewBox="0 0 20 20" fill="currentColor" aria-hidden="true">
                            <path fillRule="evenodd" d="M8.75 1A2.75 2.75 0 006 3.75v.443c-.795.077-1.584.176-2.365.298a.75.75 0 10.23 1.482l.149-.022.841 10.518A2.75 2.75 0 007.596 19h4.807a2.75 2.75 0 002.742-2.53l.841-10.52.149.023a.75.75 0 00.23-1.482A41.03 41.03 0 0014 4.193V3.75A2.75 2.75 0 0011.25 1h-2.5zM10 4c.84 0 1.673.025 2.5.075V3.75c0-.69-.56-1.25-1.25-1.25h-2.5c-.69 0-1.25.56-1.25 1.25v.325C8.327 4.025 9.16 4 10 4z" clipRule="evenodd" />
                          </svg>
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
              <tfoot className="bg-brand-50">
                <tr>
                  <td />
                  <th scope="row" className="px-3 py-3 text-left"><span className="kicker">Total spent</span></th>
                  <td className="tabular px-3 py-3 text-right font-display text-xl font-bold text-slate-900" aria-live="polite">{formatINR(total)}</td>
                  <td colSpan={4} />
                </tr>
              </tfoot>
            </table>
          </div>
        )}
        <div className="flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 px-4 py-3 sm:px-5">
          <Button variant="soft" onClick={() => append(emptyLine())}>＋ Add row</Button>
          <div className="flex items-center gap-3">
            {hasChanges && <span className="text-sm text-amber-700">Unsaved changes</span>}
            {hasChanges && (
              <Button variant="ghost" onClick={() => { if (query.data) reset(toForm(query.data)); setDeletedIds([]); }} disabled={save.isPending}>
                Discard
              </Button>
            )}
            <Button type="submit" loading={save.isPending} disabled={!hasChanges}>Save {formatPeriod(period)}</Button>
          </div>
        </div>
      </Card>
    </form>
  );
}
