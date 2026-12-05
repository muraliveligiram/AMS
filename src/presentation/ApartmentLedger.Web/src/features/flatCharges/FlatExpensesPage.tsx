import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { flatExpensesApi } from '@/api/endpoints';
import { Button, Card, ConfirmDialog, DataTable, Input, Modal, MonthYearPicker, PageHeader, Select, useToast, type Column } from '@/components/ui';
import { ApartmentPicker } from '@/features/apartments/ApartmentPicker';
import { useCategories, useFlatOptions } from '@/hooks/useLookups';
import { usePeriodParam, useSelectedApartment } from '@/hooks/useUrlState';
import type { FlatExpense, Period } from '@/types';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';
import { currentMonth, formatINR, formatPeriod, previousMonth } from '@/utils/format';

const schema = z.object({
  flatId: z.coerce.number().int().positive('Choose a flat'),
  categoryId: z.coerce.number().int().positive('Choose a category'),
  amount: z.coerce.number({ invalid_type_error: 'Enter an amount' }).positive('Amount must be greater than 0')
    .refine((v) => Number(v.toFixed(2)) === v, 'At most 2 decimal places'),
  description: z.string().trim().max(500).optional(),
});
type FormValues = z.infer<typeof schema>;

export function FlatExpensesPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const { apartments, apartmentId, setApartmentId } = useSelectedApartment();
  const [period, setPeriod] = usePeriodParam(previousMonth());
  const [editing, setEditing] = useState<FlatExpense | 'new' | null>(null);
  const [deleting, setDeleting] = useState<FlatExpense | null>(null);

  const queryKey = ['flat-expenses', apartmentId, period.year, period.month];
  const query = useQuery({ queryKey, queryFn: () => flatExpensesApi.apartmentMonth(apartmentId!, period), enabled: !!apartmentId });
  const invalidate = () => {
    void qc.invalidateQueries({ queryKey: ['flat-expenses'] });
    void qc.invalidateQueries({ queryKey: ['ledger'] });
      void qc.invalidateQueries({ queryKey: ['payments'] });
      void qc.invalidateQueries({ queryKey: ['spare-fund'] });
    void qc.invalidateQueries({ queryKey: ['dashboard'] });
    void qc.invalidateQueries({ queryKey: ['categories'] });
  };

  const remove = useMutation({
    mutationFn: (e: FlatExpense) => flatExpensesApi.remove(e.flatId, e.id),
    onSuccess: () => { toast.success('Charge deleted'); setDeleting(null); invalidate(); },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  const columns: Column<FlatExpense>[] = [
    { key: 'flat', header: 'Flat', sortValue: (e) => e.flatNumber, cell: (e) => <span className="font-medium text-slate-900">{e.flatNumber}</span> },
    { key: 'category', header: 'Category', sortValue: (e) => e.categoryName, cell: (e) => e.categoryName },
    { key: 'description', header: 'Description', searchValue: (e) => e.description ?? '', cell: (e) => e.description ?? '—' },
    { key: 'amount', header: 'Amount', align: 'right', sortValue: (e) => e.amount, cell: (e) => formatINR(e.amount) },
    { key: 'by', header: 'Added by', hideOnMobile: true, cell: (e) => <span className="text-xs text-slate-500">{e.createdBy ?? '—'}</span> },
    {
      key: 'actions', header: <span className="sr-only">Actions</span>, align: 'right',
      cell: (e) => (
        <div className="flex justify-end gap-1">
          <Button size="sm" variant="ghost" onClick={() => setEditing(e)}>Edit</Button>
          <Button size="sm" variant="dangerGhost" onClick={() => setDeleting(e)}>Delete</Button>
        </div>
      ),
    },
  ];

  return (
    <>
      <PageHeader eyebrow="Flat-specific charges" title="Flat expenses" description="Charges that apply to a single flat – penalties, parking, personal repairs…" />
      <Card className="mb-[17px]">
        <div className="flex flex-wrap items-end justify-between gap-4">
          <div className="flex flex-wrap items-end gap-4">
            <ApartmentPicker apartments={apartments.data} value={apartmentId} loading={apartments.isLoading} onChange={setApartmentId} />
            <MonthYearPicker value={period} onChange={setPeriod} max={currentMonth()} />
          </div>
          {apartmentId && <Button onClick={() => setEditing('new')}>Add flat charge</Button>}
        </div>
      </Card>

      {apartmentId && (
        <Card padded={false} kicker="Charges" title={`Charges for ${formatPeriod(period)}`}
          actions={<span className="tabular text-sm font-semibold text-slate-700">Total {formatINR(query.data?.total)}</span>}>
          <div className="p-4 sm:p-5">
            <DataTable columns={columns} rows={query.data?.items} rowKey={(e) => e.id} loading={query.isFetching}
              error={query.error ? getErrorMessage(query.error) : null} onRetry={() => query.refetch()}
              emptyTitle={`No flat-specific charges for ${formatPeriod(period)}`}
              emptyAction={<Button size="sm" onClick={() => setEditing('new')}>Add a charge</Button>}
              searchPlaceholder="Search flat, category, description…" pageSize={15} caption="Flat-specific charges" />
          </div>
        </Card>
      )}

      {editing && apartmentId && (
        <FlatChargeModal apartmentId={apartmentId} period={period} expense={editing === 'new' ? null : editing}
          onClose={() => setEditing(null)} onSaved={invalidate} />
      )}
      <ConfirmDialog open={!!deleting} title="Delete charge?"
        message={<>Delete the {deleting?.categoryName} charge of <strong>{formatINR(deleting?.amount)}</strong> for flat {deleting?.flatNumber}?</>}
        confirmLabel="Delete" loading={remove.isPending} onConfirm={() => deleting && remove.mutate(deleting)} onCancel={() => setDeleting(null)} />
    </>
  );
}

function FlatChargeModal({ apartmentId, period, expense, onClose, onSaved }: {
  apartmentId: number; period: Period; expense: FlatExpense | null; onClose: () => void; onSaved: () => void;
}) {
  const toast = useToast();
  const flats = useFlatOptions(apartmentId);
  const categories = useCategories(true);
  const { register, handleSubmit, setError, formState: { errors } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: expense
      ? { flatId: expense.flatId, categoryId: expense.categoryId, amount: expense.amount, description: expense.description ?? '' }
      : { flatId: 0, categoryId: 0, amount: '' as unknown as number, description: '' },
  });

  const save = useMutation({
    mutationFn: (v: FormValues) => {
      const input = { categoryId: v.categoryId, amount: v.amount, description: v.description || null, month: period.month, year: period.year };
      return expense ? flatExpensesApi.update(expense.flatId, expense.id, input) : flatExpensesApi.create(v.flatId, input);
    },
    onSuccess: () => { toast.success(expense ? 'Charge updated' : 'Charge added'); onSaved(); onClose(); },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  const categoryOptions = (categories.data ?? [])
    .filter((c) => c.isActive || c.id === expense?.categoryId)
    .map((c) => ({ value: c.id, label: c.isActive ? c.name : `${c.name} (inactive)` }));

  return (
    <Modal open onClose={onClose} kicker="Flat charge" title={expense ? 'Edit flat charge' : 'Add flat charge'} description={formatPeriod(period)} dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="flat-charge-form" loading={save.isPending}>Save</Button>
      </>}>
      <form id="flat-charge-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
        <Select label="Flat" required disabled={!!expense} placeholder={flats.isLoading ? 'Loading…' : 'Select flat'}
          options={(flats.data ?? []).map((f) => ({ value: f.id, label: `${f.flatNumber}${f.currentOwnerName ? ` – ${f.currentOwnerName}` : ''}` }))}
          error={errors.flatId?.message} {...register('flatId')} />
        <Select label="Category" required placeholder="Select category" options={categoryOptions} error={errors.categoryId?.message} {...register('categoryId')} />
        <Input label="Amount (₹)" type="number" step="0.01" min="0" inputMode="decimal" required error={errors.amount?.message} {...register('amount')} />
        <Input label="Description" placeholder="e.g. Late payment penalty" error={errors.description?.message} {...register('description')} />
      </form>
    </Modal>
  );
}
