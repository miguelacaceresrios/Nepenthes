import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Pencil, Power, Truck } from 'lucide-react';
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
import { Checkbox, Field, FormError, Input, Textarea } from '@/components/ui/Form';
import { api, type Supplier } from '@/lib/api';
import { ApiError, errorMessage } from '@/lib/api/client';
import { formatDate } from '@/lib/format';
import { useDebouncedValue } from '@/lib/hooks';
import { emptyToNull, supplierSchema } from '@/lib/schemas';
import { toast } from '@/lib/toast';

type SupplierValues = z.infer<typeof supplierSchema>;

function SuppliersManagerContent() {
  const queryClient = useQueryClient();
  const [search, setSearch] = useState('');
  const [includeInactive, setIncludeInactive] = useState(false);
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState<Supplier | null | undefined>(undefined);
  const [toggling, setToggling] = useState<Supplier | null>(null);

  const debouncedSearch = useDebouncedValue(search);
  const filters = { search: debouncedSearch, includeInactive, page, pageSize: 25 };
  const suppliersQuery = useQuery({ queryKey: ['suppliers', filters], queryFn: () => api.suppliers.search(filters), placeholderData: (previous) => previous });
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['suppliers'] });

  const columns: Column<Supplier>[] = [
    {
      header: 'Proveedor',
      cell: (supplier) => (
        <div>
          <p className="font-medium text-stone-900">{supplier.name}</p>
          {supplier.taxId && <p className="text-xs text-stone-500">NIT {supplier.taxId}</p>}
        </div>
      ),
    },
    {
      header: 'Contacto',
      cell: (supplier) => (
        <div className="text-xs text-stone-600">
          {supplier.contactName && <p className="text-sm text-stone-800">{supplier.contactName}</p>}
          {supplier.phone && <p>{supplier.phone}</p>}
          {supplier.email && <p>{supplier.email}</p>}
          {!supplier.contactName && !supplier.phone && !supplier.email && '—'}
        </div>
      ),
    },
    { header: 'Compras', align: 'right', cell: (supplier) => supplier.purchaseCount },
    { header: 'Última compra', cell: (supplier) => (supplier.lastPurchaseDate ? formatDate(supplier.lastPurchaseDate) : '—') },
    { header: 'Estado', cell: (supplier) => (supplier.isActive ? <Badge tone="success">Activo</Badge> : <Badge>Inactivo</Badge>) },
    {
      header: 'Acciones',
      align: 'right',
      cell: (supplier) => (
        <div className="flex justify-end gap-1">
          <Button variant="ghost" size="sm" onClick={() => setEditing(supplier)} icon={<Pencil className="size-4" />} aria-label={`Editar ${supplier.name}`} />
          <Button variant="ghost" size="sm" onClick={() => setToggling(supplier)} icon={<Power className="size-4" />} aria-label={supplier.isActive ? `Desactivar ${supplier.name}` : `Activar ${supplier.name}`} />
        </div>
      ),
    },
  ];

  const result = suppliersQuery.data;

  return (
    <>
      <Card>
        <Toolbar>
          <SearchInput value={search} onChange={(value) => { setSearch(value); setPage(1); }} placeholder="Buscar por nombre, NIT o contacto" />
          <Checkbox label="Incluir inactivos" checked={includeInactive} onChange={(event) => { setIncludeInactive(event.target.checked); setPage(1); }} className="h-10" />
          <Button className="ml-auto" onClick={() => setEditing(null)} icon={<Truck className="size-4" />}>
            Nuevo proveedor
          </Button>
        </Toolbar>
        <DataTable columns={columns} rows={result?.items} rowKey={(supplier) => supplier.id} loading={suppliersQuery.isFetching} emptyTitle="No hay proveedores" />
        {result && <Pagination page={result.page} totalPages={result.totalPages} totalCount={result.totalCount} onPageChange={setPage} />}
      </Card>

      <SupplierDialog
        supplier={editing}
        onClose={() => setEditing(undefined)}
        onSaved={(supplier) => {
          toast.success(`Proveedor "${supplier.name}" guardado.`);
          setEditing(undefined);
          void refresh();
        }}
      />

      <ConfirmDialog
        open={toggling !== null}
        onClose={() => setToggling(null)}
        title={toggling?.isActive ? 'Desactivar proveedor' : 'Activar proveedor'}
        description={toggling?.isActive ? `No podrás registrar nuevas compras a "${toggling.name}". Su historial se conserva.` : `"${toggling?.name}" volverá a estar disponible para compras.`}
        confirmLabel={toggling?.isActive ? 'Desactivar' : 'Activar'}
        tone={toggling?.isActive ? 'danger' : 'primary'}
        onConfirm={async () => {
          await api.suppliers.setStatus(toggling!.id, !toggling!.isActive);
          await refresh();
        }}
      />
    </>
  );
}

function SupplierDialog({ supplier, onClose, onSaved }: { supplier: Supplier | null | undefined; onClose: () => void; onSaved: (supplier: Supplier) => void }) {
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<SupplierValues>({ resolver: zodResolver(supplierSchema) });

  useEffect(() => {
    if (supplier === undefined) return;
    setServerError(null);
    reset({
      name: supplier?.name ?? '',
      taxId: supplier?.taxId ?? '',
      contactName: supplier?.contactName ?? '',
      phone: supplier?.phone ?? '',
      email: supplier?.email ?? '',
      address: supplier?.address ?? '',
      notes: supplier?.notes ?? '',
    });
  }, [supplier, reset]);

  async function onSubmit(values: SupplierValues) {
    setServerError(null);
    const body = {
      name: values.name,
      taxId: emptyToNull(values.taxId),
      contactName: emptyToNull(values.contactName),
      phone: emptyToNull(values.phone),
      email: emptyToNull(values.email),
      address: emptyToNull(values.address),
      notes: emptyToNull(values.notes),
    };

    try {
      onSaved(supplier ? await api.suppliers.update(supplier.id, body) : await api.suppliers.create(body));
    } catch (exception) {
      if (exception instanceof ApiError && exception.code === 'supplier.duplicate_tax_id') {
        setError('taxId', { message: exception.message });
      } else {
        setServerError(errorMessage(exception));
      }
    }
  }

  return (
    <Dialog
      open={supplier !== undefined}
      onClose={onClose}
      title={supplier ? `Editar ${supplier.name}` : 'Nuevo proveedor'}
      size="lg"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            Cancelar
          </Button>
          <Button type="submit" form="supplier-form" loading={isSubmitting}>
            Guardar
          </Button>
        </>
      }
    >
      <form id="supplier-form" onSubmit={handleSubmit(onSubmit)} className="grid grid-cols-1 gap-4 sm:grid-cols-2" noValidate>
        <FormError message={serverError} />
        <Field label="Razón social o nombre" required error={errors.name?.message} className="sm:col-span-2">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} autoFocus invalid={!!errors.name} {...register('name')} />}
        </Field>
        <Field label="NIT / identificación" error={errors.taxId?.message}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.taxId} {...register('taxId')} />}
        </Field>
        <Field label="Persona de contacto" error={errors.contactName?.message}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.contactName} {...register('contactName')} />}
        </Field>
        <Field label="Teléfono" error={errors.phone?.message}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="tel" invalid={!!errors.phone} {...register('phone')} />}
        </Field>
        <Field label="Correo" error={errors.email?.message}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="email" invalid={!!errors.email} {...register('email')} />}
        </Field>
        <Field label="Dirección" error={errors.address?.message} className="sm:col-span-2">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.address} {...register('address')} />}
        </Field>
        <Field label="Notas" error={errors.notes?.message} className="sm:col-span-2">
          {(id, describedBy) => <Textarea id={id} aria-describedby={describedBy} rows={2} invalid={!!errors.notes} {...register('notes')} />}
        </Field>
      </form>
    </Dialog>
  );
}

export default withProviders(SuppliersManagerContent);
