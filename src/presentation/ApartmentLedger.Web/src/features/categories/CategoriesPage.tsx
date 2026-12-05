import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { categoriesApi } from '@/api/endpoints';
import { Badge, Button, ConfirmDialog, DataTable, Input, Modal, PageHeader, useToast, type Column } from '@/components/ui';
import { useCategories } from '@/hooks/useLookups';
import type { Category, CategoryInput } from '@/types';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';

const schema = z.object({ name: z.string().trim().min(1, 'Name is required').max(100), isActive: z.boolean() });
type FormValues = z.infer<typeof schema>;

export function CategoriesPage() {
  const qc = useQueryClient();
  const toast = useToast();
  const query = useCategories(true);
  const [editing, setEditing] = useState<Category | 'new' | null>(null);
  const [deleting, setDeleting] = useState<Category | null>(null);
  const invalidate = () => qc.invalidateQueries({ queryKey: ['categories'] });

  const toggle = useMutation({
    mutationFn: (c: Category) => categoriesApi.update(c.id, { name: c.name, isActive: !c.isActive }),
    onSuccess: (c) => { toast.success(`${c.name} ${c.isActive ? 'activated' : 'deactivated'}`); void invalidate(); },
    onError: (e) => toast.error(getErrorMessage(e)),
  });
  const remove = useMutation({
    mutationFn: (id: number) => categoriesApi.remove(id),
    onSuccess: () => { toast.success('Category deleted'); setDeleting(null); void invalidate(); },
    onError: (e) => { toast.error(getErrorMessage(e)); setDeleting(null); },
  });

  const columns: Column<Category>[] = [
    { key: 'name', header: 'Name', sortValue: (c) => c.name, cell: (c) => <span className="font-medium text-slate-900">{c.name}</span> },
    { key: 'status', header: 'Status', sortValue: (c) => (c.isActive ? 0 : 1), cell: (c) => <Badge tone={c.isActive ? 'green' : 'gray'}>{c.isActive ? 'Active' : 'Inactive'}</Badge> },
    { key: 'used', header: 'In use', sortValue: (c) => (c.isInUse ? 0 : 1), cell: (c) => (c.isInUse ? 'Yes' : 'No') },
    {
      key: 'actions', header: <span className="sr-only">Actions</span>, align: 'right',
      cell: (c) => (
        <div className="flex justify-end gap-1">
          <Button size="sm" variant="ghost" onClick={() => setEditing(c)}>Edit</Button>
          <Button size="sm" variant="ghost" onClick={() => toggle.mutate(c)} disabled={toggle.isPending}>{c.isActive ? 'Deactivate' : 'Activate'}</Button>
          <Button size="sm" variant="dangerGhost" disabled={c.isInUse}
            title={c.isInUse ? 'Used by expenses – deactivate instead' : undefined} onClick={() => setDeleting(c)}>
            Delete
          </Button>
        </div>
      ),
    },
  ];

  return (
    <>
      <PageHeader eyebrow="Settings" title="Expense categories" description="Used for both common and flat-specific expenses. Inactive categories stay on old records but can’t be chosen for new ones."
        actions={<Button onClick={() => setEditing('new')}>Add category</Button>} />
      <DataTable columns={columns} rows={query.data} rowKey={(c) => c.id} loading={query.isLoading}
        error={query.error ? getErrorMessage(query.error) : null} onRetry={() => query.refetch()}
        emptyTitle="No categories" searchPlaceholder="Search categories…" caption="Expense categories" pageSize={20} />
      {editing && <CategoryModal category={editing === 'new' ? null : editing} onClose={() => setEditing(null)} onSaved={() => void invalidate()} />}
      <ConfirmDialog open={!!deleting} title="Delete category?" message={<>Delete <strong>{deleting?.name}</strong>? This can’t be undone from the UI.</>}
        confirmLabel="Delete" loading={remove.isPending} onConfirm={() => deleting && remove.mutate(deleting.id)} onCancel={() => setDeleting(null)} />
    </>
  );
}

function CategoryModal({ category, onClose, onSaved }: { category: Category | null; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const { register, handleSubmit, setError, formState: { errors } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { name: category?.name ?? '', isActive: category?.isActive ?? true },
  });
  const save = useMutation({
    mutationFn: (v: CategoryInput) => (category ? categoriesApi.update(category.id, v) : categoriesApi.create(v)),
    onSuccess: () => { toast.success(category ? 'Category updated' : 'Category added'); onSaved(); onClose(); },
    onError: (e) => { if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e)); },
  });
  return (
    <Modal open onClose={onClose} size="sm" kicker="Settings" title={category ? 'Edit category' : 'Add category'} dismissible={!save.isPending}
      footer={<>
        <Button variant="secondary" onClick={onClose} disabled={save.isPending}>Cancel</Button>
        <Button type="submit" form="category-form" loading={save.isPending}>Save</Button>
      </>}>
      <form id="category-form" noValidate onSubmit={handleSubmit((v) => save.mutate(v))} className="space-y-4">
        <Input label="Name" required error={errors.name?.message} {...register('name')} />
        <label className="flex items-center gap-2 text-sm text-slate-700">
          <input type="checkbox" className="h-4 w-4 rounded border-slate-300 text-brand-600" {...register('isActive')} /> Active
        </label>
      </form>
    </Modal>
  );
}
