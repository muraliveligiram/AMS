import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { authApi } from '@/api/endpoints';
import { Button, Input, Modal, useToast } from '@/components/ui';
import { applyServerErrors, getErrorMessage } from '@/utils/errors';
import { passwordSchema } from './passwordSchema';

const schema = z
  .object({
    currentPassword: z.string().min(1, 'Enter your current password'),
    newPassword: passwordSchema,
    confirmPassword: z.string(),
  })
  .refine((v) => v.newPassword === v.confirmPassword, { path: ['confirmPassword'], message: 'Passwords do not match' })
  .refine((v) => v.newPassword !== v.currentPassword, { path: ['newPassword'], message: 'Choose a different password' });
type FormValues = z.infer<typeof schema>;

export function ChangePasswordModal({ open, onClose }: { open: boolean; onClose: () => void }) {
  const toast = useToast();
  const { register, handleSubmit, reset, setError, formState: { errors, isSubmitting } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { currentPassword: '', newPassword: '', confirmPassword: '' },
  });

  const close = () => {
    reset();
    onClose();
  };

  const onSubmit = async (v: FormValues) => {
    try {
      await authApi.changePassword(v.currentPassword, v.newPassword);
      toast.success('Password changed. Other sessions have been signed out.');
      close();
    } catch (e) {
      if (!applyServerErrors(e, setError)) toast.error(getErrorMessage(e));
    }
  };

  return (
    <Modal
      open={open}
      onClose={close}
      title="Change password"
      dismissible={!isSubmitting}
      footer={
        <>
          <Button variant="secondary" onClick={close} disabled={isSubmitting}>Cancel</Button>
          <Button type="submit" form="change-password-form" loading={isSubmitting}>Change password</Button>
        </>
      }
    >
      <form id="change-password-form" onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-4">
        <Input label="Current password" type="password" autoComplete="current-password" required error={errors.currentPassword?.message} {...register('currentPassword')} />
        <Input label="New password" type="password" autoComplete="new-password" required error={errors.newPassword?.message}
          hint="At least 8 characters with upper & lower case, a digit and a symbol." {...register('newPassword')} />
        <Input label="Confirm new password" type="password" autoComplete="new-password" required error={errors.confirmPassword?.message} {...register('confirmPassword')} />
      </form>
    </Modal>
  );
}
