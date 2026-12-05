import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { Navigate, useLocation, useNavigate } from 'react-router-dom';
import { useState } from 'react';
import { Button, Input } from '@/components/ui';
import { cn } from '@/components/ui/cn';
import { homePathFor, useAuth } from '@/hooks/useAuth';
import { getErrorMessage } from '@/utils/errors';
import type { LoginCredentials } from '@/types';

type LoginMethod = 'phone' | 'email';

const METHODS: { value: LoginMethod; label: string }[] = [
  { value: 'phone', label: 'Mobile number' },
  { value: 'email', label: 'Email' },
];

/** Digits only, last 10 kept, so "+91 98450 11111" and "9845011111" are the same number (matches the API). */
const phoneDigits = (v: string) => v.replace(/\D/g, '').slice(-10);

const schema = z
  .object({
    method: z.enum(['phone', 'email']),
    phone: z.string().trim(),
    email: z.string().trim(),
    password: z.string().min(1, 'Password is required'),
  })
  .superRefine((v, ctx) => {
    if (v.method === 'phone') {
      if (!v.phone) ctx.addIssue({ code: 'custom', path: ['phone'], message: 'Mobile number is required' });
      else if (!/^[0-9+\-\s()]*$/.test(v.phone) || v.phone.replace(/\D/g, '').length < 10)
        ctx.addIssue({ code: 'custom', path: ['phone'], message: 'Enter a valid 10-digit mobile number' });
    } else if (!v.email) {
      ctx.addIssue({ code: 'custom', path: ['email'], message: 'Email is required' });
    } else if (!z.string().email().safeParse(v.email).success) {
      ctx.addIssue({ code: 'custom', path: ['email'], message: 'Enter a valid email address' });
    }
  });
type FormValues = z.infer<typeof schema>;

export function LoginPage() {
  const { status, user, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [formError, setFormError] = useState<string | null>(null);
  const { register, handleSubmit, watch, setValue, clearErrors, formState: { errors, isSubmitting } } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { method: 'phone', phone: '', email: '', password: '' },
  });
  const method = watch('method');

  if (status === 'authenticated' && user) return <Navigate to={homePathFor(user)} replace />;

  const switchMethod = (next: LoginMethod) => {
    if (next === method) return;
    setValue('method', next);
    setFormError(null);
    clearErrors();
  };

  const onSubmit = async (values: FormValues) => {
    setFormError(null);
    const credentials: LoginCredentials = values.method === 'phone'
      ? { phone: phoneDigits(values.phone), password: values.password }
      : { email: values.email, password: values.password };
    try {
      const signedIn = await login(credentials);
      const from = (location.state as { from?: string } | null)?.from;
      const home = homePathFor(signedIn);
      // Only return to the requested page if it belongs to this user's area.
      const target = from && from.startsWith(home.split('/').slice(0, 2).join('/')) ? from : home;
      navigate(target, { replace: true });
    } catch (e) {
      setFormError(getErrorMessage(e, 'Sign in failed.'));
    }
  };

  return (
    <main className="flex min-h-screen items-center justify-center bg-slate-50 px-4">
      <div className="w-full max-w-sm">
        <div className="mb-8 flex flex-col items-center text-center">
          <span className="brand-mark mb-4 !h-11 !w-11 !rounded-xl !text-2xl" aria-hidden="true">B</span>
          <p className="wordmark text-2xl">block<span className="wordmark-light">ledger</span></p>
          <h1 className="mt-6 text-[25px] font-bold text-slate-900">Welcome back<span className="text-[#81a78b]" aria-hidden="true">.</span></h1>
          <p className="mt-1 text-sm text-slate-500">Sign in to view and manage apartment expenses.</p>
        </div>
        <form onSubmit={handleSubmit(onSubmit)} noValidate className="space-y-4 rounded-[10px] border border-[#e5ebe6] bg-white p-6 shadow-modal">
          <div role="group" aria-label="Sign in with" className="grid grid-cols-2 rounded-md border border-[#e3e9e4] bg-white p-0.5 text-sm font-semibold">
            {METHODS.map((m) => (
              <button key={m.value} type="button" onClick={() => switchMethod(m.value)} aria-pressed={method === m.value}
                className={cn('rounded px-2.5 py-1.5', method === m.value ? 'bg-brand-100 text-brand-700' : 'text-slate-500 hover:text-brand-700')}>
                {m.label}
              </button>
            ))}
          </div>
          {formError && (
            <div role="alert" className="rounded-[5px] bg-[#fff3f1] px-3 py-2 text-sm text-[#a24f44]">{formError}</div>
          )}
          {method === 'phone' ? (
            <Input key="phone" label="Mobile number" type="tel" inputMode="tel" autoComplete="tel" placeholder="98450 11111"
              autoFocus required error={errors.phone?.message} {...register('phone')} />
          ) : (
            <Input key="email" label="Email" type="email" autoComplete="username" placeholder="you@example.com"
              autoFocus required error={errors.email?.message} {...register('email')} />
          )}
          <Input label="Password" type="password" autoComplete="current-password" required error={errors.password?.message} {...register('password')} />
          <Button type="submit" className="w-full" loading={isSubmitting}>Sign in <span aria-hidden="true">→</span></Button>
        </form>
        <p className="mt-6 text-center text-xs text-slate-400">Forgot your password? Ask your apartment administrator to reset it.</p>
      </div>
    </main>
  );
}
