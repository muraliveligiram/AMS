import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { ownersApi, usersApi } from '@/api/endpoints';
import { Badge, Button, ErrorState, Input, Loader, Modal, Select, useToast } from '@/components/ui';
import { isFullAdmin, useAuth } from '@/hooks/useAuth';
import type { Flat, FlatOwnership } from '@/types';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';
import { formatDate, todayIso } from '@/utils/format';

const optionalEmail = z.string().trim().email('Enter a valid email').optional().or(z.literal(''));
const optionalPhone = z.string().trim().max(20).regex(/^[0-9+\-\s()]*$/, 'Digits, spaces and + - ( ) only').optional().or(z.literal(''));

const assignSchema = z.object({
  userId: z.string().min(1, 'Select the owner’s user account'),
  ownerName: z.string().trim().max(150).optional(),
  phone: optionalPhone,
  email: optionalEmail,
  ownershipStartDate: z.string().min(1, 'Start date is required'),
});
type AssignValues = z.infer<typeof assignSchema>;

const updateSchema = z.object({
  ownerName: z.string().trim().min(1, 'Owner name is required').max(150),
  phone: optionalPhone,
  email: optionalEmail,
  ownershipStartDate: z.string().min(1, 'Start date is required'),
});
type UpdateValues = z.infer<typeof updateSchema>;

type Mode = 'view' | 'assign' | 'edit' | 'end';

/** Shows a flat's current owner + history; assign / edit / end ownership. */
export function OwnerModal({ flat, onClose, onChanged }: { flat: Flat; onClose: () => void; onChanged: () => void }) {
  const qc = useQueryClient();
  const [mode, setMode] = useState<Mode>('view');
  const key = ['owner', flat.id];
  const query = useQuery({ queryKey: key, queryFn: () => ownersApi.get(flat.id) });

  const done = (data: FlatOwnership) => {
    qc.setQueryData(key, data);
    onChanged();
    setMode('view');
  };

  return (
    <Modal open onClose={onClose} size="lg" kicker="Ownership" title={`Flat ${flat.flatNumber} – owner`}
      description="Owners log in with their user account to see this flat’s monthly statement.">
      {query.isLoading ? <Loader /> : query.error || !query.data ? (
        <ErrorState message={getErrorMessage(query.error)} onRetry={() => query.refetch()} />
      ) : mode === 'assign' ? (
        <AssignForm flatId={flat.id} hasCurrent={!!query.data.current} onCancel={() => setMode('view')} onDone={done} />
      ) : mode === 'edit' && query.data.current ? (
        <EditForm flatId={flat.id} ownership={query.data} onCancel={() => setMode('view')} onDone={done} />
      ) : mode === 'end' && query.data.current ? (
        <EndForm flatId={flat.id} start={query.data.current.ownershipStartDate} onCancel={() => setMode('view')} onDone={done} />
      ) : (
        <div className="space-y-6">
          <section>
            <h3 className="mb-2 text-sm font-semibold text-slate-700">Current owner</h3>
            {query.data.current ? (
              <div className="rounded-lg border border-slate-200 p-4">
                <p className="font-medium text-slate-900">{query.data.current.ownerName}</p>
                <p className="text-sm text-slate-500">
                  Login: {query.data.current.userEmail}
                  {query.data.current.phone && <> · {query.data.current.phone}</>}
                </p>
                <p className="mt-1 text-sm text-slate-500">Since {formatDate(query.data.current.ownershipStartDate)}</p>
                <div className="mt-3 flex flex-wrap gap-2">
                  <Button size="sm" variant="secondary" onClick={() => setMode('edit')}>Edit details</Button>
                  <Button size="sm" variant="secondary" onClick={() => setMode('assign')}>Transfer to new owner</Button>
                  <Button size="sm" variant="dangerGhost" onClick={() => setMode('end')}>End ownership</Button>
                </div>
              </div>
            ) : (
              <div className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-dashed border-slate-300 p-4">
                <p className="text-sm text-slate-600">No current owner.</p>
                <Button size="sm" onClick={() => setMode('assign')}>Assign owner</Button>
              </div>
            )}
          </section>
          <section>
            <h3 className="mb-2 text-sm font-semibold text-slate-700">Ownership history</h3>
            {query.data.history.length === 0 ? (
              <p className="text-sm text-slate-500">No ownership records yet.</p>
            ) : (
              <ol className="divide-y divide-slate-100 rounded-lg border border-slate-200">
                {query.data.history.map((o) => (
                  <li key={o.id} className="flex flex-wrap items-center justify-between gap-2 px-4 py-2.5 text-sm">
                    <span className="font-medium text-slate-800">{o.ownerName}</span>
                    <span className="text-slate-500">
                      {formatDate(o.ownershipStartDate)} – {o.ownershipEndDate ? formatDate(o.ownershipEndDate) : 'present'}
                    </span>
                    {o.isCurrent && <Badge tone="green">Current</Badge>}
                  </li>
                ))}
              </ol>
            )}
          </section>
        </div>
      )}
    </Modal>
  );
}

function FormActions({ onCancel, pending, label }: { onCancel: () => void; pending: boolean; label: string }) {
  return (
    <div className="flex justify-end gap-2 sm:col-span-2">
      <Button variant="secondary" onClick={onCancel} disabled={pending}>Back</Button>
      <Button type="submit" loading={pending}>{label}</Button>
    </div>
  );
}

function AssignForm({ flatId, hasCurrent, onCancel, onDone }: { flatId: number; hasCurrent: boolean; onCancel: () => void; onDone: (d: FlatOwnership) => void }) {
  const toast = useToast();
  const fullAdmin = isFullAdmin(useAuth().user);
  const owners = useQuery({
    queryKey: ['users', 'owner-lookup'],
    queryFn: usersApi.ownerOptions,
  });
  const { register, handleSubmit, setError, formState: { errors } } = useForm<AssignValues>({
    resolver: zodResolver(assignSchema),
    defaultValues: { userId: '', ownerName: '', phone: '', email: '', ownershipStartDate: todayIso() },
  });
  const save = useMutation({
    mutationFn: (v: AssignValues) => ownersApi.assign(flatId, {
      userId: v.userId, ownershipStartDate: v.ownershipStartDate,
      ownerName: v.ownerName || undefined, phone: v.phone || undefined, email: v.email || undefined,
    }),
    onSuccess: (d) => { toast.success('Owner assigned'); onDone(d); },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <form noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
      {hasCurrent && (
        <p className="rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-900 sm:col-span-2">
          The current ownership will end the day before the new start date and stay in the history.
        </p>
      )}
      <Select label="Owner’s user account" required containerClassName="sm:col-span-2"
        placeholder={owners.isLoading ? 'Loading…' : 'Select a flat-owner account'}
        options={(owners.data ?? []).map((u) => ({ value: u.id, label: `${u.fullName} – ${u.email}` }))}
        error={errors.userId?.message}
        hint={!owners.isLoading && owners.data?.length === 0 ? fullAdmin ? 'No active flat-owner accounts. Create one under Users first.' : 'No active flat-owner accounts. Ask the administrator to create one.' : 'One account can own several flats.'}
        {...register('userId')} />
      <Input label="Ownership start date" type="date" required error={errors.ownershipStartDate?.message} {...register('ownershipStartDate')} />
      <Input label="Owner name (optional)" placeholder="Defaults to account name" error={errors.ownerName?.message} {...register('ownerName')} />
      <Input label="Phone (optional)" type="tel" placeholder="Defaults to account phone" error={errors.phone?.message} {...register('phone')} />
      <Input label="Email (optional)" type="email" placeholder="Defaults to account email" error={errors.email?.message} {...register('email')} />
      <FormActions onCancel={onCancel} pending={save.isPending} label="Assign owner" />
    </form>
  );
}

function EditForm({ flatId, ownership, onCancel, onDone }: { flatId: number; ownership: FlatOwnership; onCancel: () => void; onDone: (d: FlatOwnership) => void }) {
  const toast = useToast();
  const c = ownership.current!;
  const { register, handleSubmit, setError, formState: { errors } } = useForm<UpdateValues>({
    resolver: zodResolver(updateSchema),
    defaultValues: { ownerName: c.ownerName, phone: c.phone ?? '', email: c.email ?? '', ownershipStartDate: c.ownershipStartDate },
  });
  const save = useMutation({
    mutationFn: (v: UpdateValues) => ownersApi.update(flatId, { ...v, phone: v.phone || null, email: v.email || null }),
    onSuccess: (d) => { toast.success('Owner details updated'); onDone(d); },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });

  return (
    <form noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
      <Input label="Owner name" required error={errors.ownerName?.message} {...register('ownerName')} />
      <Input label="Ownership start date" type="date" required error={errors.ownershipStartDate?.message} {...register('ownershipStartDate')} />
      <Input label="Phone" type="tel" error={errors.phone?.message} {...register('phone')} />
      <Input label="Email" type="email" error={errors.email?.message} {...register('email')} />
      <FormActions onCancel={onCancel} pending={save.isPending} label="Save" />
    </form>
  );
}

function EndForm({ flatId, start, onCancel, onDone }: { flatId: number; start: string; onCancel: () => void; onDone: (d: FlatOwnership) => void }) {
  const toast = useToast();
  const schema = z.object({ ownershipEndDate: z.string().min(1, 'End date is required').refine((d) => d >= start, 'Cannot be before the start date') });
  const { register, handleSubmit, formState: { errors } } = useForm<{ ownershipEndDate: string }>({
    resolver: zodResolver(schema),
    defaultValues: { ownershipEndDate: todayIso() },
  });
  const save = useMutation({
    mutationFn: (v: { ownershipEndDate: string }) => ownersApi.end(flatId, v.ownershipEndDate),
    onSuccess: (d) => { toast.success('Ownership ended'); onDone(d); },
    onError: (e) => toast.error(getErrorMessage(e)),
  });

  return (
    <form noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="grid gap-4 sm:grid-cols-2">
      <p className="text-sm text-slate-600 sm:col-span-2">
        The owner keeps their history but will no longer see this flat. The flat becomes unassigned.
      </p>
      <Input label="Ownership end date" type="date" required error={errors.ownershipEndDate?.message} {...register('ownershipEndDate')} />
      <FormActions onCancel={onCancel} pending={save.isPending} label="End ownership" />
    </form>
  );
}
