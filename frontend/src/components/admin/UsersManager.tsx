import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { KeyRound, Pencil, Power, UserPlus } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { DataTable, Pagination, type Column } from '@/components/ui/DataTable';
import { Dialog } from '@/components/ui/Dialog';
import { ConfirmDialog } from '@/components/ui/Dialogs';
import { Badge, Card } from '@/components/ui/Display';
import { SearchInput, Toolbar } from '@/components/ui/Filters';
import { Field, FormError, Input, Select } from '@/components/ui/Form';
import { api, type User } from '@/lib/api';
import { ApiError, errorMessage } from '@/lib/api/client';
import { useDebouncedValue, useSettings } from '@/lib/hooks';
import { ROLE_LABELS } from '@/lib/labels';
import { resetPasswordSchema, userFormSchema } from '@/lib/schemas';
import { toast } from '@/lib/toast';

function UsersManagerContent({ currentUserId }: { currentUserId: number }) {
  const { dateTime } = useSettings();
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<User | null | undefined>(undefined);
  const [resetting, setResetting] = useState<User | null>(null);
  const [toggling, setToggling] = useState<User | null>(null);

  const debouncedSearch = useDebouncedValue(search);
  const filters = { search: debouncedSearch, includeInactive: true, page, pageSize: 25 };
  const usersQuery = useQuery({ queryKey: ['users', filters], queryFn: () => api.users.search(filters), placeholderData: (previous) => previous });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['users'] });

  const columns: Column<User>[] = [
    {
      header: 'Usuario',
      cell: (user) => (
        <div>
          <p className="font-medium text-stone-900">
            {user.fullName} {user.id === currentUserId && <span className="text-xs font-normal text-stone-500">(tú)</span>}
          </p>
          <p className="text-xs text-stone-500">@{user.username}</p>
        </div>
      ),
    },
    { header: 'Rol', cell: (user) => <Badge tone={user.role === 'Admin' ? 'info' : 'neutral'}>{ROLE_LABELS[user.role]}</Badge> },
    {
      header: 'Estado',
      cell: (user) => (
        <div className="flex flex-wrap gap-1">
          {user.isActive ? <Badge tone="success">Activo</Badge> : <Badge>Inactivo</Badge>}
          {user.isLockedOut && <Badge tone="danger">Bloqueado</Badge>}
          {user.mustChangePassword && <Badge tone="warning">Contraseña temporal</Badge>}
        </div>
      ),
    },
    { header: 'Último acceso', cell: (user) => (user.lastLoginAt ? dateTime(user.lastLoginAt) : 'Nunca') },
    {
      header: 'Acciones',
      align: 'right',
      cell: (user) => (
        <div className="flex justify-end gap-1">
          <Button variant="ghost" size="sm" onClick={() => setEditing(user)} icon={<Pencil className="size-4" />} aria-label={`Editar ${user.fullName}`} />
          <Button variant="ghost" size="sm" onClick={() => setResetting(user)} icon={<KeyRound className="size-4" />} aria-label={`Restablecer contraseña de ${user.fullName}`} />
          <Button
            variant="ghost"
            size="sm"
            onClick={() => setToggling(user)}
            disabled={user.id === currentUserId}
            icon={<Power className="size-4" />}
            aria-label={user.isActive ? `Desactivar ${user.fullName}` : `Activar ${user.fullName}`}
          />
        </div>
      ),
    },
  ];

  const result = usersQuery.data;

  return (
    <>
      <Card>
        <Toolbar>
          <SearchInput value={search} onChange={(value) => { setSearch(value); setPage(1); }} placeholder="Buscar por nombre o usuario" />
          <Button className="ml-auto" onClick={() => setEditing(null)} icon={<UserPlus className="size-4" />}>
            Nuevo usuario
          </Button>
        </Toolbar>
        <DataTable columns={columns} rows={result?.items} rowKey={(user) => user.id} loading={usersQuery.isFetching} rowClassName={(user) => (user.isActive ? undefined : 'opacity-60')} />
        {result && <Pagination page={result.page} totalPages={result.totalPages} totalCount={result.totalCount} onPageChange={setPage} />}
      </Card>

      <UserDialog
        key={editing === undefined ? 'closed' : (editing?.id ?? 'new')}
        user={editing}
        onClose={() => setEditing(undefined)}
        onSaved={(user, created) => {
          toast.success(created ? `Usuario @${user.username} creado. Deberá cambiar la contraseña al entrar.` : `Usuario @${user.username} actualizado.`);
          setEditing(undefined);
          void refresh();
        }}
      />

      <ResetPasswordDialog
        user={resetting}
        onClose={() => setResetting(null)}
        onSaved={(user) => {
          toast.success(`Contraseña temporal asignada a @${user.username}.`);
          setResetting(null);
          void refresh();
        }}
      />

      <ConfirmDialog
        open={toggling !== null}
        onClose={() => setToggling(null)}
        title={toggling?.isActive ? 'Desactivar usuario' : 'Activar usuario'}
        description={toggling?.isActive ? `@${toggling.username} no podrá iniciar sesión y se cerrarán sus sesiones abiertas.` : `@${toggling?.username} podrá volver a iniciar sesión.`}
        confirmLabel={toggling?.isActive ? 'Desactivar' : 'Activar'}
        tone={toggling?.isActive ? 'danger' : 'primary'}
        onConfirm={async () => {
          await api.users.setStatus(toggling!.id, !toggling!.isActive);
          await refresh();
        }}
      />
    </>
  );
}

type UserFormValues = z.infer<ReturnType<typeof userFormSchema>>;

function UserDialog({ user, onClose, onSaved }: { user: User | null | undefined; onClose: () => void; onSaved: (user: User, created: boolean) => void }) {
  const isEdit = !!user;
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<UserFormValues>({ resolver: zodResolver(userFormSchema(!isEdit)) });

  useEffect(() => {
    if (user === undefined) return;
    setServerError(null);
    reset({ fullName: user?.fullName ?? '', username: user?.username ?? '', password: '', role: user?.role ?? 'Cashier' });
  }, [user, reset]);

  async function onSubmit(values: UserFormValues) {
    setServerError(null);
    try {
      const saved = user
        ? await api.users.update(user.id, { fullName: values.fullName, username: values.username, role: values.role })
        : await api.users.create({ fullName: values.fullName, username: values.username, password: values.password ?? '', role: values.role });
      onSaved(saved, !user);
    } catch (exception) {
      if (exception instanceof ApiError && exception.code === 'user.duplicate_username') {
        setError('username', { message: exception.message });
      } else {
        setServerError(errorMessage(exception));
      }
    }
  }

  return (
    <Dialog
      open={user !== undefined}
      onClose={onClose}
      title={isEdit ? `Editar @${user.username}` : 'Nuevo usuario'}
      description={isEdit ? 'Cambiar el rol cierra las sesiones abiertas del usuario.' : 'El usuario deberá cambiar la contraseña temporal en su primer inicio de sesión.'}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            Cancelar
          </Button>
          <Button type="submit" form="user-form" loading={isSubmitting}>
            Guardar
          </Button>
        </>
      }
    >
      <form id="user-form" onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
        <FormError message={serverError} />
        <Field label="Nombre completo" required error={errors.fullName?.message}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} autoFocus invalid={!!errors.fullName} {...register('fullName')} />}
        </Field>
        <Field label="Usuario" required error={errors.username?.message} hint="Con este nombre inicia sesión.">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} autoCapitalize="none" invalid={!!errors.username} {...register('username')} />}
        </Field>
        {!isEdit && (
          <Field label="Contraseña temporal" required error={errors.password?.message} hint="Mínimo 8 caracteres, con letras y números.">
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="text" autoComplete="off" invalid={!!errors.password} {...register('password')} />}
          </Field>
        )}
        <Field label="Rol" required error={errors.role?.message}>
          {(id, describedBy) => (
            <Select id={id} aria-describedby={describedBy} {...register('role')}>
              <option value="Cashier">Cajero — punto de venta y consulta de stock</option>
              <option value="Admin">Administrador — acceso total</option>
            </Select>
          )}
        </Field>
      </form>
    </Dialog>
  );
}

type ResetPasswordValues = z.infer<typeof resetPasswordSchema>;

function ResetPasswordDialog({ user, onClose, onSaved }: { user: User | null; onClose: () => void; onSaved: (user: User) => void }) {
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<ResetPasswordValues>({ resolver: zodResolver(resetPasswordSchema) });

  useEffect(() => {
    if (!user) return;
    setServerError(null);
    reset({ newPassword: '' });
  }, [user, reset]);

  async function onSubmit(values: ResetPasswordValues) {
    try {
      await api.users.resetPassword(user!.id, values.newPassword);
      onSaved(user!);
    } catch (exception) {
      setServerError(errorMessage(exception));
    }
  }

  return (
    <Dialog
      open={user !== null}
      onClose={onClose}
      title={`Restablecer contraseña de @${user?.username ?? ''}`}
      description="Se desbloquea la cuenta, se cierran sus sesiones y deberá cambiarla al entrar."
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            Cancelar
          </Button>
          <Button type="submit" form="reset-password-form" loading={isSubmitting}>
            Asignar contraseña
          </Button>
        </>
      }
    >
      <form id="reset-password-form" onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
        <FormError message={serverError} />
        <Field label="Contraseña temporal" required error={errors.newPassword?.message} hint="Compártela con el usuario por un medio seguro.">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="text" autoComplete="off" autoFocus invalid={!!errors.newPassword} {...register('newPassword')} />}
        </Field>
      </form>
    </Dialog>
  );
}

export default withProviders(UsersManagerContent);
