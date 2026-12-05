import { useState } from 'react';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Link } from 'react-router-dom';
import { apartmentsApi } from '@/api/endpoints';
import { Badge, Button, ConfirmDialog, DataTable, Input, Modal, PageHeader, Select, useToast, type Column, type SortState } from '@/components/ui';
import { isFullAdmin, useAuth } from '@/hooks/useAuth';
import { queryKeys } from '@/hooks/useLookups';
import type { Apartment, ApartmentInput } from '@/types';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';

const schema = z.object({
  name: z.string().trim().min(1, 'Name is required').max(150),
  address: z.string().trim().min(1, 'Address is required').max(300),
  city: z.string().trim().min(1, 'City is required').max(100),
  totalFlats: z.coerce.number({ invalid_type_error: 'Enter a number' }).int('Whole number').min(1, 'At least 1').max(5000),
  splitMethod: z.enum(['Equal', 'ByArea']),
});
type FormValues = z.infer<typeof schema>;

export function ApartmentsPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState<SortState>({ sortBy: 'name', sortDir: 'asc' });
  const [editing, setEditing] = useState<Apartment | 'new' | null>(null);
  const [deleting, setDeleting] = useState<Apartment | null>(null);
  // Apartment admins see only their assigned apartments, read-only.
  const canEdit = isFullAdmin(useAuth().user);

  const query = useQuery({
    queryKey: [...queryKeys.apartments, { page, search, ...sort }],
    queryFn: () => apartmentsApi.list({ page, pageSize: 10, search, ...sort }),
    placeholderData: keepPreviousData,
  });

  const remove = useMutation({
    mutationFn: (id: number) => apartmentsApi.remove(id),
    onSuccess: () => {
      toast.success('Apartment deleted');
      setDeleting(null);
      void qc.invalidateQueries({ queryKey: queryKeys.apartments });
    },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  const columns: Column<Apartment>[] = [
    { key: 'name', header: 'Name', sortable: true, cell: (a) => <span className="font-medium text-slate-900">{a.name}</span> },
    { key: 'city', header: 'City', sortable: true, cell: (a) => a.city },
    { key: 'address', header: 'Address', cell: (a) => <span className="line-clamp-1">{a.address}</span>, hideOnMobile: true },
    { key: 'totalFlats', header: 'Flats', sortable: true, align: 'right', cell: (a) => `${a.registeredFlats} / ${a.totalFlats}` },
    { key: 'split', header: 'Split', cell: (a) => <Badge tone={a.splitMethod === 'Equal' ? 'blue' : 'amber'}>{a.splitMethod === 'Equal' ? 'Equal' : 'By area'}</Badge> },
    {
      key: 'actions', header: <span className="sr-only">Actions</span>, align: 'right',
      cell: (a) => (
        <div className="flex justify-end gap-1">
          <Link to={`/admin/flats?apartment=${a.id}`} className="rounded-md px-2 py-1 text-sm font-medium text-brand-700 hover:bg-brand-50">Flats</Link>
          {canEdit && <>
            <Button size="sm" variant="ghost" onClick={() => setEditing(a)}>Edit</Button>
            <Button size="sm" variant="dangerGhost" onClick={() => setDeleting(a)}>Delete</Button>
          </>}
        </div>
      ),
    },
  ];

  return (
    <>
      <PageHeader eyebrow="Property directory" title="Apartments"
        description={canEdit ? 'Buildings, their address and how common expenses are split.' : 'The buildings assigned to you. Ask the administrator to change their details.'}
        actions={canEdit ? <Button onClick={() => setEditing('new')}><span aria-hidden="true">＋</span> Add apartment</Button> : undefined} />
      <DataTable
        columns={columns}
        rows={query.data?.items}
        rowKey={(a) => a.id}
        loading={query.isFetching}
        error={query.error ? getErrorMessage(query.error) : null}
        onRetry={() => query.refetch()}
        emptyTitle={canEdit ? 'No apartments found' : 'No apartments assigned to you'}
        searchPlaceholder="Search name, city, address…"
        caption="Apartments"
        server={{
          page, pageSize: 10, totalCount: query.data?.totalCount ?? 0, search, ...sort,
          onPageChange: setPage,
          onSearchChange: (s) => { setSearch(s); setPage(1); },
          onSortChange: (s) => setSort(s),
        }}
      />
      {editing && <ApartmentFormModal apartment={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      <ConfirmDialog
        open={!!deleting}
        title="Delete apartment?"
        message={<>This removes <strong>{deleting?.name}</strong> and its flats from all lists. Recorded expenses are kept for audit.</>}
        confirmLabel="Delete"
        loading={remove.isPending}
        onConfirm={() => deleting && remove.mutate(deleting.id)}
        onCancel={() => setDeleting(null)}
      />
    </>
  );
}

function ApartmentFormModal({ apartment, onClose }: { apartment: Apartment | null; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const { register, handleSubmit, setError, formState: { errors } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: apartment
      ? { name: apartment.name, address: apartment.address, city: apartment.city, totalFlats: apartment.totalFlats, splitMethod: apartment.splitMethod }
      : { name: '', address: '', city: '', totalFlats: 10, splitMethod: 'Equal' },
  });

  const save = useMutation({
    mutationFn: (v: ApartmentInput) => (apartment ? apartmentsApi.update(apartment.id, v) : apartmentsApi.create(v)),
    onSuccess: () => {
      toast.success(apartment ? 'Apartment updated' : 'Apartment created');
      void qc.invalidateQueries({ queryKey: queryKeys.apartments });
      onClose();
    },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <Modal open onClose={onClose} kicker="Property directory" title={apartment ? 'Edit apartment' : 'Add apartment'} dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="apartment-form" loading={save.isPending}>Save</Button>
      </>}>
      <form id="apartment-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
        <Input label="Name" required error={errors.name?.message} containerClassName="sm:col-span-2" {...register('name')} />
        <Input label="Address" required error={errors.address?.message} containerClassName="sm:col-span-2" {...register('address')} />
        <Input label="City" required error={errors.city?.message} {...register('city')} />
        <Input label="Total flats" type="number" inputMode="numeric" min={1} required error={errors.totalFlats?.message}
          hint="Planned number of flats in the building" {...register('totalFlats')} />
        <Select label="Split method" required containerClassName="sm:col-span-2" error={errors.splitMethod?.message}
          hint="How common expenses are divided across flats"
          options={[{ value: 'Equal', label: 'Equal – every flat pays the same' }, { value: 'ByArea', label: 'By area – proportional to sq ft' }]}
          {...register('splitMethod')} />
      </form>
    </Modal>
  );
}
