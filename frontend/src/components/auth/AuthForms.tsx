import { zodResolver } from '@hookform/resolvers/zod';
import { KeyRound, LogIn } from 'lucide-react';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { Field, FormError, Input } from '@/components/ui/Form';
import { api, type SessionUser } from '@/lib/api';
import { errorMessage } from '@/lib/api/client';
import { changePasswordSchema, loginSchema } from '@/lib/schemas';

function homeFor(user: SessionUser): string {
  if (user.mustChangePassword) return '/cambiar-contrasena';
  return user.role === 'Admin' ? '/admin/dashboard' : '/pos';
}

function safeNext(): string | null {
  const next = new URLSearchParams(window.location.search).get('next');
  return next && next.startsWith('/') && !next.startsWith('//') && !next.startsWith('/login') ? next : null;
}

type LoginValues = z.infer<typeof loginSchema>;

function LoginFormContent() {
  const [error, setError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({ resolver: zodResolver(loginSchema) });

  async function onSubmit(values: LoginValues) {
    setError(null);
    try {
      const { user } = await api.auth.login(values);
      const next = user.mustChangePassword ? null : safeNext();
      window.location.assign(next ?? homeFor(user));
    } catch (exception) {
      setError(errorMessage(exception));
    }
  }

  return (
    <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
      <div>
        <h1 className="text-lg font-semibold text-stone-900">Iniciar sesión</h1>
        <p className="text-sm text-stone-500">Ingresa con tu usuario del mostrador.</p>
      </div>
      <FormError message={error} />
      <Field label="Usuario" error={errors.username?.message}>
        {(id, describedBy) => (
          <Input id={id} aria-describedby={describedBy} autoComplete="username" autoCapitalize="none" autoFocus invalid={!!errors.username} {...register('username')} />
        )}
      </Field>
      <Field label="Contraseña" error={errors.password?.message}>
        {(id, describedBy) => (
          <Input id={id} aria-describedby={describedBy} type="password" autoComplete="current-password" invalid={!!errors.password} {...register('password')} />
        )}
      </Field>
      <Button type="submit" size="lg" className="w-full" loading={isSubmitting} icon={<LogIn className="size-4" />}>
        Entrar
      </Button>
    </form>
  );
}

type ChangePasswordValues = z.infer<typeof changePasswordSchema>;

function ChangePasswordFormContent({ forced }: { forced: boolean }) {
  const [error, setError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<ChangePasswordValues>({ resolver: zodResolver(changePasswordSchema) });

  async function onSubmit(values: ChangePasswordValues) {
    setError(null);
    try {
      const { user } = await api.auth.changePassword({ currentPassword: values.currentPassword, newPassword: values.newPassword });
      window.location.assign(homeFor(user));
    } catch (exception) {
      setError(errorMessage(exception));
    }
  }

  return (
    <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
      <div>
        <h1 className="text-lg font-semibold text-stone-900">Cambiar contraseña</h1>
        <p className="text-sm text-stone-500">
          {forced ? 'Por seguridad, reemplaza la contraseña temporal antes de continuar.' : 'Tus otras sesiones se cerrarán al guardar.'}
        </p>
      </div>
      <FormError message={error} />
      <Field label="Contraseña actual" error={errors.currentPassword?.message}>
        {(id, describedBy) => (
          <Input id={id} aria-describedby={describedBy} type="password" autoComplete="current-password" autoFocus invalid={!!errors.currentPassword} {...register('currentPassword')} />
        )}
      </Field>
      <Field label="Nueva contraseña" error={errors.newPassword?.message} hint="Mínimo 8 caracteres, con letras y números.">
        {(id, describedBy) => (
          <Input id={id} aria-describedby={describedBy} type="password" autoComplete="new-password" invalid={!!errors.newPassword} {...register('newPassword')} />
        )}
      </Field>
      <Field label="Confirmar nueva contraseña" error={errors.confirmPassword?.message}>
        {(id, describedBy) => (
          <Input id={id} aria-describedby={describedBy} type="password" autoComplete="new-password" invalid={!!errors.confirmPassword} {...register('confirmPassword')} />
        )}
      </Field>
      <Button type="submit" size="lg" className="w-full" loading={isSubmitting} icon={<KeyRound className="size-4" />}>
        Guardar contraseña
      </Button>
      {!forced && (
        <a href="/" className="block text-center text-sm text-stone-500 hover:text-stone-800">
          Volver
        </a>
      )}
    </form>
  );
}

export const LoginForm = withProviders(LoginFormContent);
export const ChangePasswordForm = withProviders(ChangePasswordFormContent);
