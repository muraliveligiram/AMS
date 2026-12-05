import { useState } from 'react';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Controller, useForm, type Control } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { usersApi } from '@/api/endpoints';
import { Badge, Button, ConfirmDialog, DataTable, Input, Modal, PageHeader, Select, useToast, type Column, type SortState } from '@/components/ui';
import { passwordSchema } from '@/features/auth/passwordSchema';
import { useAuth } from '@/hooks/useAuth';
import { useApartmentOptions } from '@/hooks/useLookups';
import type { Role, User } from '@/types';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';
import { formatDate } from '@/utils/format';

const baseSchema = z.object({
  fullName: z.string().trim().min(1, 'Full name is required').max(150),
  email: z.string().trim().min(1, 'Email is required').email('Enter a valid email'),
  phone: z.string().trim().max(20).regex(/^[0-9+\-\s()]*$/, 'Digits, spaces and + - ( ) only').optional().or(z.literal('')),
  role: z.enum(['Admin', 'ApartmentAdmin', 'FlatOwner']),
  apartmentIds: z.array(z.number()),
});
const requireApartments = (v: { role: Role; apartmentIds: number[] }, ctx: z.RefinementCtx) => {
  if (v.role === 'ApartmentAdmin' && v.apartmentIds.length === 0)
    ctx.addIssue({ code: 'custom', path: ['apartmentIds'], message: 'Select at least one apartment' });
};
const createSchema = baseSchema.extend({ password: passwordSchema }).superRefine(requireApartments);
const editSchema = baseSchema.extend({ isActive: z.boolean() }).superRefine(requireApartments);
type CreateValues = z.infer<typeof createSchema>;
type EditValues = z.infer<typeof editSchema>;

const USERS_KEY = ['users'] as const;

export function UsersPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const { user: me } = useAuth();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState<SortState>({ sortBy: 'fullName', sortDir: 'asc' });
  const [role, setRole] = useState<Role | ''>('');
  const [status, setStatus] = useState<'' | 'active' | 'inactive'>('');
  const [editing, setEditing] = useState<User | 'new' | null>(null);
  const [resetting, setResetting] = useState<User | null>(null);
  const [toggling, setToggling] = useState<User | null>(null);

  const query = useQuery({
    queryKey: [...USERS_KEY, { page, search, role, status, ...sort }],
    queryFn: () => usersApi.list({
      page, pageSize: 10, search, ...sort, role: role || undefined,
      isActive: status === '' ? undefined : status === 'active',
    }),
    placeholderData: keepPreviousData,
  });

  const toggle = useMutation({
    mutationFn: (u: User) => (u.isActive ? usersApi.deactivate(u.id) : usersApi.activate(u.id)),
    onSuccess: (u) => {
      toast.success(`${u.fullName} ${u.isActive ? 'activated' : 'deactivated'}`);
      setToggling(null);
      void qc.invalidateQueries({ queryKey: USERS_KEY });
    },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  const columns: Column<User>[] = [
    {
      key: 'fullName', header: 'Name', sortable: true,
      cell: (u) => (
        <div>
          <p className="font-medium text-slate-900">{u.fullName}{u.id === me?.id && <span className="ml-1 text-xs text-slate-400">(you)</span>}</p>
          <p className="text-xs text-slate-500 md:hidden">{u.email}</p>
        </div>
      ),
    },
    { key: 'email', header: 'Email', sortable: true, cell: (u) => u.email, hideOnMobile: true },
    { key: 'phone', header: 'Phone', cell: (u) => u.phone ?? '—', hideOnMobile: true },
    { key: 'role', header: 'Role', sortable: true, cell: (u) => <Badge tone={roleTone[u.role]}>{roleName[u.role]}</Badge> },
    {
      key: 'access', header: 'Access', hideOnMobile: true,
      cell: (u) => u.role === 'FlatOwner'
        ? `${u.ownedFlatCount} flat${u.ownedFlatCount === 1 ? '' : 's'}`
        : u.role === 'ApartmentAdmin'
          ? <span className="line-clamp-2 text-xs text-slate-600">{u.apartments.map((a) => a.name).join(', ') || '—'}</span>
          : 'All apartments',
    },
    { key: 'isActive', header: 'Status', sortable: true, cell: (u) => <Badge tone={u.isActive ? 'green' : 'red'}>{u.isActive ? 'Active' : 'Inactive'}</Badge> },
    { key: 'createdAt', header: 'Created', sortable: true, cell: (u) => formatDate(u.createdAt), hideOnMobile: true },
    {
      key: 'actions', header: <span className="sr-only">Actions</span>, align: 'right',
      cell: (u) => (
        <div className="flex justify-end gap-1">
          <Button size="sm" variant="ghost" onClick={() => setEditing(u)}>Edit</Button>
          <Button size="sm" variant="ghost" onClick={() => setResetting(u)}>Reset password</Button>
          {u.id !== me?.id && (
            <Button size="sm" variant={u.isActive ? 'dangerGhost' : 'successGhost'} onClick={() => setToggling(u)}>
              {u.isActive ? 'Deactivate' : 'Activate'}
            </Button>
          )}
        </div>
      ),
    },
  ];

  return (
    <>
      <PageHeader eyebrow="People" title="Users" description="Admin, apartment-admin and flat-owner login accounts." actions={<Button onClick={() => setEditing('new')}><span aria-hidden="true">＋</span> Add user</Button>} />
      <DataTable
        columns={columns}
        rows={query.data?.items}
        rowKey={(u) => u.id}
        loading={query.isFetching}
        error={query.error ? getErrorMessage(query.error) : null}
        onRetry={() => query.refetch()}
        emptyTitle="No users match"
        searchPlaceholder="Search name, email, phone…"
        caption="Users"
        toolbar={
          <>
            <label className="sr-only" htmlFor="role-filter">Role</label>
            <select id="role-filter" value={role} onChange={(e) => { setRole(e.target.value as Role | ''); setPage(1); }}
              className="h-10 rounded-lg border border-slate-300 bg-white px-2 text-sm">
              <option value="">All roles</option>
              <option value="Admin">Admins</option>
              <option value="ApartmentAdmin">Apartment admins</option>
              <option value="FlatOwner">Flat owners</option>
            </select>
            <label className="sr-only" htmlFor="status-filter">Status</label>
            <select id="status-filter" value={status} onChange={(e) => { setStatus(e.target.value as typeof status); setPage(1); }}
              className="h-10 rounded-lg border border-slate-300 bg-white px-2 text-sm">
              <option value="">Any status</option>
              <option value="active">Active</option>
              <option value="inactive">Inactive</option>
            </select>
          </>
        }
        server={{
          page, pageSize: 10, totalCount: query.data?.totalCount ?? 0, search, ...sort,
          onPageChange: setPage,
          onSearchChange: (s) => { setSearch(s); setPage(1); },
          onSortChange: setSort,
        }}
      />
      {editing === 'new' && <CreateUserModal onClose={() => setEditing(null)} />}
      {editing && editing !== 'new' && <EditUserModal user={editing} isSelf={editing.id === me?.id} onClose={() => setEditing(null)} />}
      {resetting && <ResetPasswordModal user={resetting} onClose={() => setResetting(null)} />}
      <ConfirmDialog
        open={!!toggling}
        title={toggling?.isActive ? 'Deactivate user?' : 'Activate user?'}
        message={toggling?.isActive
          ? <><strong>{toggling.fullName}</strong> will be signed out and won’t be able to log in until reactivated.</>
          : <><strong>{toggling?.fullName}</strong> will be able to log in again.</>}
        confirmLabel={toggling?.isActive ? 'Deactivate' : 'Activate'}
        tone={toggling?.isActive ? 'danger' : 'primary'}
        loading={toggle.isPending}
        onConfirm={() => toggling && toggle.mutate(toggling)}
        onCancel={() => setToggling(null)}
      />
    </>
  );
}

const roleOptions = [
  { value: 'FlatOwner', label: 'Flat owner (read-only, own flats)' },
  { value: 'ApartmentAdmin', label: 'Apartment admin (manages assigned apartments)' },
  { value: 'Admin', label: 'Admin (full access)' },
];
const roleName: Record<Role, string> = { Admin: 'Admin', ApartmentAdmin: 'Apartment admin', FlatOwner: 'Flat owner' };
const roleTone: Record<Role, 'blue' | 'amber' | 'gray'> = { Admin: 'blue', ApartmentAdmin: 'amber', FlatOwner: 'gray' };

/** Checkbox list of apartments, shown for the ApartmentAdmin role. */
function ApartmentChecklist({ control, error }: { control: Control<CreateValues> | Control<EditValues>; error?: string }) {
  const apartments = useApartmentOptions();
  return (
    <fieldset className="sm:col-span-2">
      <legend className="mb-1.5 text-sm font-medium text-slate-700">Apartments they manage <span className="text-[#a24f44]">*</span></legend>
      <Controller
        control={control as Control<CreateValues>}
        name="apartmentIds"
        render={({ field }) => (
          <div className="max-h-44 space-y-1 overflow-y-auto rounded-lg border border-slate-200 p-2" aria-invalid={error ? true : undefined}>
            {apartments.isLoading && <p className="text-sm text-slate-500">Loading…</p>}
            {apartments.data?.length === 0 && <p className="text-sm text-slate-500">No apartments yet. Create one under Apartments first.</p>}
            {apartments.data?.map((a) => (
              <label key={a.id} className="flex items-center gap-2 rounded px-1.5 py-1 text-sm text-slate-700 hover:bg-slate-50">
                <input type="checkbox" className="h-4 w-4 rounded border-slate-300 text-brand-600"
                  checked={field.value.includes(a.id)}
                  onChange={(e) => field.onChange(e.target.checked ? [...field.value, a.id] : field.value.filter((id) => id !== a.id))} />
                {a.name} <span className="text-xs text-slate-400">· {a.city}</span>
              </label>
            ))}
          </div>
        )}
      />
      {error && <p className="mt-1 text-xs text-[#a24f44]" role="alert">{error}</p>}
    </fieldset>
  );
}

function CreateUserModal({ onClose }: { onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const { register, handleSubmit, setError, control, watch, formState: { errors } } = useForm<CreateValues>({
    resolver: zodResolver(createSchema),
    defaultValues: { fullName: '', email: '', phone: '', role: 'FlatOwner', password: '', apartmentIds: [] },
  });
  const role = watch('role');
  const save = useMutation({
    mutationFn: (v: CreateValues) => usersApi.create({
      ...v, phone: v.phone || null, apartmentIds: v.role === 'ApartmentAdmin' ? v.apartmentIds : [],
    }),
    onSuccess: (u) => {
      toast.success(`User ${u.fullName} created`);
      void qc.invalidateQueries({ queryKey: USERS_KEY });
      onClose();
    },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <Modal open onClose={onClose} kicker="People" title="Add user" dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="user-form" loading={save.isPending}>Create user</Button>
      </>}>
      <form id="user-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
        <Input label="Full name" required error={errors.fullName?.message} containerClassName="sm:col-span-2" {...register('fullName')} />
        <Input label="Email (login)" type="email" required autoComplete="off" error={errors.email?.message} {...register('email')} />
        <Input label="Phone" type="tel" error={errors.phone?.message} {...register('phone')} />
        <Select label="Role" required options={roleOptions} error={errors.role?.message} {...register('role')} />
        <Input label="Initial password" type="password" required autoComplete="new-password" error={errors.password?.message}
          hint="8+ chars, upper & lower case, digit, symbol" {...register('password')} />
        {role === 'ApartmentAdmin' && <ApartmentChecklist control={control} error={errors.apartmentIds?.message} />}
      </form>
    </Modal>
  );
}

function EditUserModal({ user, isSelf, onClose }: { user: User; isSelf: boolean; onClose: () => void }) {
  const qc = useQueryClient();
  const toast = useToast();
  const { register, handleSubmit, setError, control, watch, formState: { errors } } = useForm<EditValues>({
    resolver: zodResolver(editSchema),
    defaultValues: {
      fullName: user.fullName, email: user.email, phone: user.phone ?? '', role: user.role, isActive: user.isActive,
      apartmentIds: user.apartments.map((a) => a.id),
    },
  });
  const role = watch('role');
  const save = useMutation({
    mutationFn: (v: EditValues) => usersApi.update(user.id, {
      ...v, phone: v.phone || null, apartmentIds: v.role === 'ApartmentAdmin' ? v.apartmentIds : [],
    }),
    onSuccess: () => {
      toast.success('User updated');
      void qc.invalidateQueries({ queryKey: USERS_KEY });
      onClose();
    },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <Modal open onClose={onClose} kicker="People" title="Edit user" description={user.email} dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="edit-user-form" loading={save.isPending}>Save</Button>
      </>}>
      <form id="edit-user-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
        <Input label="Full name" required error={errors.fullName?.message} containerClassName="sm:col-span-2" {...register('fullName')} />
        <Input label="Email (login)" type="email" required error={errors.email?.message} {...register('email')} />
        <Input label="Phone" type="tel" error={errors.phone?.message} {...register('phone')} />
        <Select label="Role" required options={roleOptions} disabled={isSelf} error={errors.role?.message}
          hint={isSelf ? 'You cannot change your own role.' : undefined} {...register('role')} />
        <label className="flex items-center gap-2 self-end pb-2 text-sm text-slate-700">
          <input type="checkbox" className="h-4 w-4 rounded border-slate-300 text-brand-600" disabled={isSelf} {...register('isActive')} />
          Account active
        </label>
        {role === 'ApartmentAdmin' && <ApartmentChecklist control={control} error={errors.apartmentIds?.message} />}
      </form>
    </Modal>
  );
}

function ResetPasswordModal({ user, onClose }: { user: User; onClose: () => void }) {
  const toast = useToast();
  const schema = z.object({ newPassword: passwordSchema });
  const { register, handleSubmit, setError, formState: { errors } } = useForm<{ newPassword: string }>({
    resolver: zodResolver(schema),
    defaultValues: { newPassword: '' },
  });
  const save = useMutation({
    mutationFn: (v: { newPassword: string }) => usersApi.resetPassword(user.id, v.newPassword),
    onSuccess: () => {
      toast.success(`Password reset for ${user.fullName}. Share it with them securely.`);
      onClose();
    },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <Modal open onClose={onClose} kicker="Security" title="Reset password" description={`Set a new password for ${user.fullName}. Their existing sessions will be signed out.`}
      size="sm" dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="reset-form" loading={save.isPending}>Reset password</Button>
      </>}>
      <form id="reset-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))}>
        <Input label="New password" type="password" autoComplete="new-password" required error={errors.newPassword?.message}
          hint="8+ chars, upper & lower case, digit, symbol" {...register('newPassword')} />
      </form>
    </Modal>
  );
}
