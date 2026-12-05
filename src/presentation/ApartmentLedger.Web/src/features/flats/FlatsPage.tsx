import { useState } from 'react';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm, type UseFormRegisterReturn } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { flatsApi } from '@/api/endpoints';
import { Badge, Button, Card, ConfirmDialog, DataTable, Input, Modal, MonthYearPicker, PageHeader, useToast, type Column, type SortState } from '@/components/ui';
import { ApartmentPicker } from '@/features/apartments/ApartmentPicker';
import { OwnerModal } from '@/features/owners/OwnerModal';
import { useSelectedApartment } from '@/hooks/useUrlState';
import type { Flat, FlatInput, Period } from '@/types';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';
import { currentMonth, formatNumber, formatShortPeriod, periodFromIso, periodToIso } from '@/utils/format';

/** "Exclude from maintenance while unassigned" + the month it starts from (shared by the add/edit and bulk forms). */
function exclusionShape() {
  return {
    excludeWhenUnassigned: z.boolean(),
    excludeFrom: z.object({ month: z.number().int().min(1).max(12), year: z.number().int() }),
  };
}
type ExclusionValues = { excludeWhenUnassigned: boolean; excludeFrom: { month: number; year: number } };
const toExcludeFromIso = (v: ExclusionValues) => (v.excludeWhenUnassigned ? periodToIso(v.excludeFrom) : null);

const flatSchema = z.object({
  flatNumber: z.string().trim().min(1, 'Flat number is required').max(20),
  floor: z.coerce.number({ invalid_type_error: 'Enter a number' }).int().min(-5).max(200),
  areaSqFt: z.coerce.number({ invalid_type_error: 'Enter the area' }).positive('Area must be greater than 0').max(99_999),
  isOccupied: z.boolean(),
  ...exclusionShape(),
});
type FlatValues = z.infer<typeof flatSchema>;

const bulkSchema = z
  .object({
    from: z.coerce.number().int().positive('Start number must be > 0'),
    to: z.coerce.number().int().positive('End number must be > 0'),
    prefix: z.string().trim().max(10).optional(),
    floor: z.union([z.literal(''), z.coerce.number().int().min(-5).max(200)]).optional(),
    areaSqFt: z.coerce.number({ invalid_type_error: 'Enter the area' }).positive('Area must be greater than 0'),
    isOccupied: z.boolean(),
    ...exclusionShape(),
  })
  .refine((v) => v.to >= v.from, { path: ['to'], message: 'Must be ≥ start number' })
  .refine((v) => v.to - v.from < 500, { path: ['to'], message: 'At most 500 flats at a time' });
type BulkValues = z.infer<typeof bulkSchema>;

export function FlatsPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const { apartments, apartment, apartmentId, setApartmentId } = useSelectedApartment();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState<SortState>({});
  const [editing, setEditing] = useState<Flat | 'new' | null>(null);
  const [bulk, setBulk] = useState(false);
  const [deleting, setDeleting] = useState<Flat | null>(null);
  const [ownerFlat, setOwnerFlat] = useState<Flat | null>(null);

  const query = useQuery({
    queryKey: ['flats', apartmentId, { page, search, ...sort }],
    queryFn: () => flatsApi.list(apartmentId!, { page, pageSize: 15, search, ...sort }),
    enabled: !!apartmentId,
    placeholderData: keepPreviousData,
  });

  const invalidate = () => {
    void qc.invalidateQueries({ queryKey: ['flats'] });
    void qc.invalidateQueries({ queryKey: ['apartments'] });
  };

  const remove = useMutation({
    mutationFn: (id: number) => flatsApi.remove(id),
    onSuccess: () => {
      toast.success('Flat deleted');
      setDeleting(null);
      invalidate();
    },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  const columns: Column<Flat>[] = [
    { key: 'flatNumber', header: 'Flat', sortable: true, cell: (f) => <span className="font-medium text-slate-900">{f.flatNumber}</span> },
    { key: 'floor', header: 'Floor', sortable: true, align: 'right', cell: (f) => f.floor },
    { key: 'area', header: 'Area (sq ft)', sortable: true, align: 'right', cell: (f) => formatNumber(f.areaSqFt) },
    {
      key: 'owner', header: 'Current owner',
      cell: (f) => f.currentOwnerName ? <span>{f.currentOwnerName}</span> : (
        <span className="inline-flex flex-wrap gap-1">
          <Badge tone="amber">Unassigned</Badge>
          {f.excludeWhenUnassignedFrom && (
            <Badge tone="blue">Excluded from maintenance{periodToIso(currentMonth()) < f.excludeWhenUnassignedFrom ? ` from ${formatShortPeriod(periodFromIso(f.excludeWhenUnassignedFrom))}` : ''}</Badge>
          )}
        </span>
      ),
    },
    { key: 'occupied', header: 'Occupied', hideOnMobile: true, cell: (f) => (f.isOccupied ? 'Yes' : 'No') },
    {
      key: 'actions', header: <span className="sr-only">Actions</span>, align: 'right',
      cell: (f) => (
        <div className="flex justify-end gap-1">
          <Button size="sm" variant="ghost" onClick={() => setOwnerFlat(f)}>Owner</Button>
          <Button size="sm" variant="ghost" onClick={() => setEditing(f)}>Edit</Button>
          <Button size="sm" variant="dangerGhost" onClick={() => setDeleting(f)}>Delete</Button>
        </div>
      ),
    },
  ];

  return (
    <>
      <PageHeader eyebrow="Property directory" title="Flats & owners" description="Register flats and assign their owners (ownership history is kept)." />
      <Card className="mb-[17px]">
        <div className="flex flex-wrap items-end justify-between gap-4">
          <ApartmentPicker apartments={apartments.data} value={apartmentId} loading={apartments.isLoading}
            onChange={(id) => { setApartmentId(id); setPage(1); }} />
          {apartment && (
            <div className="flex flex-wrap items-center gap-2">
              <span className="text-sm text-slate-500">
                {apartment.registeredFlats} of {apartment.totalFlats} flats registered · split {apartment.splitMethod === 'Equal' ? 'equally' : 'by area'}
              </span>
              <Button variant="secondary" onClick={() => setBulk(true)}>Bulk add</Button>
              <Button onClick={() => setEditing('new')}>Add flat</Button>
            </div>
          )}
        </div>
      </Card>

      {apartmentId && (
        <DataTable
          columns={columns}
          rows={query.data?.items}
          rowKey={(f) => f.id}
          loading={query.isFetching}
          error={query.error ? getErrorMessage(query.error) : null}
          onRetry={() => query.refetch()}
          emptyTitle="No flats yet"
          emptyDescription="Add flats one at a time or create a numbered range with Bulk add."
          emptyAction={<Button size="sm" onClick={() => setBulk(true)}>Bulk add flats</Button>}
          searchPlaceholder="Search flat number or owner…"
          caption="Flats"
          server={{
            page, pageSize: 15, totalCount: query.data?.totalCount ?? 0, search, ...sort,
            onPageChange: setPage,
            onSearchChange: (s) => { setSearch(s); setPage(1); },
            onSortChange: setSort,
          }}
        />
      )}

      {editing && apartmentId && (
        <FlatFormModal apartmentId={apartmentId} flat={editing === 'new' ? null : editing} onClose={() => setEditing(null)} onSaved={invalidate} />
      )}
      {bulk && apartmentId && <BulkAddModal apartmentId={apartmentId} onClose={() => setBulk(false)} onSaved={invalidate} />}
      {ownerFlat && <OwnerModal flat={ownerFlat} onClose={() => setOwnerFlat(null)} onChanged={invalidate} />}
      <ConfirmDialog
        open={!!deleting}
        title={`Delete flat ${deleting?.flatNumber ?? ''}?`}
        message="The flat and its ownership records are removed from lists and future ledgers. Past flat charges are kept for audit."
        confirmLabel="Delete"
        loading={remove.isPending}
        onConfirm={() => deleting && remove.mutate(deleting.id)}
        onCancel={() => setDeleting(null)}
      />
    </>
  );
}

function FlatFormModal({ apartmentId, flat, onClose, onSaved }: { apartmentId: number; flat: Flat | null; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const exclusion: ExclusionValues = {
    excludeWhenUnassigned: !!flat?.excludeWhenUnassignedFrom,
    excludeFrom: flat?.excludeWhenUnassignedFrom ? periodFromIso(flat.excludeWhenUnassignedFrom) : currentMonth(),
  };
  const { register, watch, setValue, handleSubmit, setError, formState: { errors } } = useForm<FlatValues>({
    resolver: zodResolver(flatSchema),
    defaultValues: flat
      ? { flatNumber: flat.flatNumber, floor: flat.floor, areaSqFt: flat.areaSqFt, isOccupied: flat.isOccupied, ...exclusion }
      : { flatNumber: '', floor: 1, areaSqFt: 1000, isOccupied: true, ...exclusion },
  });
  const save = useMutation({
    mutationFn: ({ excludeWhenUnassigned, excludeFrom, ...rest }: FlatValues) => {
      const v: FlatInput = { ...rest, excludeWhenUnassignedFrom: toExcludeFromIso({ excludeWhenUnassigned, excludeFrom }) };
      return flat ? flatsApi.update(flat.id, v) : flatsApi.create(apartmentId, v);
    },
    onSuccess: () => {
      toast.success(flat ? 'Flat updated' : 'Flat added');
      onSaved();
      onClose();
    },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <Modal open onClose={onClose} kicker="Flats" title={flat ? `Edit flat ${flat.flatNumber}` : 'Add flat'} dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="flat-form" loading={save.isPending}>Save</Button>
      </>}>
      <form id="flat-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-3">
        <Input label="Flat number" required error={errors.flatNumber?.message} {...register('flatNumber')} />
        <Input label="Floor" type="number" inputMode="numeric" required error={errors.floor?.message} {...register('floor')} />
        <Input label="Area (sq ft)" type="number" inputMode="decimal" step="0.01" required error={errors.areaSqFt?.message} {...register('areaSqFt')} />
        <label className="flex items-center gap-2 text-sm text-slate-700 sm:col-span-3">
          <input type="checkbox" className="h-4 w-4 rounded border-slate-300 text-brand-600" {...register('isOccupied')} />
          Occupied
        </label>
        <ExclusionFields enabled={watch('excludeWhenUnassigned')} register={register('excludeWhenUnassigned')}
          from={watch('excludeFrom')} onFromChange={(p) => setValue('excludeFrom', p, { shouldDirty: true })} className="sm:col-span-3" />
      </form>
    </Modal>
  );
}

function BulkAddModal({ apartmentId, onClose, onSaved }: { apartmentId: number; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const { register, setValue, handleSubmit, watch, setError, formState: { errors } } = useForm<BulkValues>({
    resolver: zodResolver(bulkSchema),
    defaultValues: { from: 101, to: 110, prefix: '', floor: '', areaSqFt: 1000, isOccupied: true, excludeWhenUnassigned: false, excludeFrom: currentMonth() },
  });
  const [from, to, prefix] = watch(['from', 'to', 'prefix']);
  const count = Number(to) - Number(from) + 1;

  const save = useMutation({
    mutationFn: (v: BulkValues) => flatsApi.bulkCreate(apartmentId, {
      from: v.from, to: v.to, prefix: v.prefix || undefined,
      floor: v.floor === '' || v.floor === undefined ? null : v.floor, areaSqFt: v.areaSqFt, isOccupied: v.isOccupied,
      excludeWhenUnassignedFrom: toExcludeFromIso(v),
    }),
    onSuccess: (r) => {
      toast.success(`${r.created} flats created`);
      onSaved();
      onClose();
    },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <Modal open onClose={onClose} kicker="Flats" title="Bulk add flats" description="Create a numbered range, e.g. 101–110." dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="bulk-form" loading={save.isPending}>Create {count > 0 && count <= 500 ? count : ''} flats</Button>
      </>}>
      <form id="bulk-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
        <Input label="From" type="number" inputMode="numeric" required error={errors.from?.message} {...register('from')} />
        <Input label="To" type="number" inputMode="numeric" required error={errors.to?.message} {...register('to')} />
        <Input label="Prefix (optional)" placeholder="e.g. A-" error={errors.prefix?.message} {...register('prefix')} />
        <Input label="Floor (optional)" type="number" inputMode="numeric" error={errors.floor?.message}
          hint="Blank = derived from number (101 → 1, 1203 → 12)" {...register('floor')} />
        <Input label="Area per flat (sq ft)" type="number" step="0.01" inputMode="decimal" required error={errors.areaSqFt?.message}
          hint="Edit individual flats afterwards if sizes differ" {...register('areaSqFt')} />
        <label className="flex items-center gap-2 self-center text-sm text-slate-700">
          <input type="checkbox" className="h-4 w-4 rounded border-slate-300 text-brand-600" {...register('isOccupied')} />
          Mark as occupied
        </label>
        <ExclusionFields enabled={watch('excludeWhenUnassigned')} register={register('excludeWhenUnassigned')}
          from={watch('excludeFrom')} onFromChange={(p) => setValue('excludeFrom', p, { shouldDirty: true })} className="sm:col-span-2" />
        {count > 0 && count <= 500 && (
          <p className="text-sm text-slate-500 sm:col-span-2">
            Preview: {prefix}{from}, {prefix}{Number(from) + 1}{count > 2 ? ', …' : ''}{count > 1 ? `, ${prefix}${to}` : ''}
          </p>
        )}
      </form>
    </Modal>
  );
}

function ExclusionFields({ enabled, register, from, onFromChange, className }: {
  enabled: boolean;
  register: UseFormRegisterReturn;
  from: Period;
  onFromChange: (p: Period) => void;
  className?: string;
}) {
  return (
    <div className={`rounded-md border border-slate-200 p-3 ${className ?? ''}`}>
      <label className="flex items-start gap-2 text-sm text-slate-700">
        <input type="checkbox" className="mt-0.5 h-4 w-4 rounded border-slate-300 text-brand-600" {...register} />
        <span>
          Exclude from maintenance while unassigned
          <span className="block text-xs text-slate-500">
            In any month this flat has no owner it pays no share of the common expenses; that month&rsquo;s expenses are
            split across the other flats. Flat-specific charges still apply.
          </span>
        </span>
      </label>
      {enabled && (
        <MonthYearPicker label="Starting from" className="mt-3" value={from} onChange={onFromChange} />
      )}
      {enabled && (
        <p className="mt-2 text-xs text-slate-500">
          Choosing an earlier month changes the ledgers (and carried-forward arrears) of months already issued.
        </p>
      )}
    </div>
  );
}
