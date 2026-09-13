import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Pencil, Plus, Power } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { DataTable, type Column } from '@/components/ui/DataTable';
import { Dialog } from '@/components/ui/Dialog';
import { Badge, Card } from '@/components/ui/Display';
import { Tabs } from '@/components/ui/Filters';
import { Field, FormError, Input } from '@/components/ui/Form';
import { api } from '@/lib/api';
import { errorMessage } from '@/lib/api/client';
import { catalogItemSchema, emptyToNull } from '@/lib/schemas';
import { toast } from '@/lib/toast';

interface CatalogItem {
  id: number;
  name: string;
  secondary: string | null;
  isActive: boolean;
  productCount: number;
}

interface CatalogConfig {
  id: 'categories' | 'brands' | 'units';
  label: string;
  singular: string;
  secondaryLabel?: string;
  secondaryRequired?: boolean;
  nameMaxLength: number;
  list: () => Promise<CatalogItem[]>;
  save: (id: number | null, name: string, secondary: string | null) => Promise<unknown>;
  setStatus: (id: number, isActive: boolean) => Promise<void>;
}

const CATALOGS: CatalogConfig[] = [
  {
    id: 'categories',
    label: 'Categorías',
    singular: 'categoría',
    secondaryLabel: 'Descripción',
    nameMaxLength: 60,
    list: async () => (await api.categories.list(true)).map((item) => ({ ...item, secondary: item.description })),
    save: (id, name, description) => (id ? api.categories.update(id, { name, description }) : api.categories.create({ name, description })),
    setStatus: api.categories.setStatus,
  },
  {
    id: 'brands',
    label: 'Marcas',
    singular: 'marca',
    nameMaxLength: 60,
    list: async () => (await api.brands.list(true)).map((item) => ({ ...item, secondary: null })),
    save: (id, name) => (id ? api.brands.update(id, { name }) : api.brands.create({ name })),
    setStatus: api.brands.setStatus,
  },
  {
    id: 'units',
    label: 'Unidades de medida',
    singular: 'unidad',
    secondaryLabel: 'Abreviatura',
    secondaryRequired: true,
    nameMaxLength: 40,
    list: async () => (await api.units.list(true)).map((item) => ({ ...item, secondary: item.abbreviation })),
    save: (id, name, abbreviation) =>
      id ? api.units.update(id, { name, abbreviation: abbreviation ?? '' }) : api.units.create({ name, abbreviation: abbreviation ?? '' }),
    setStatus: api.units.setStatus,
  },
];

function CatalogManagerContent() {
  const [activeTab, setActiveTab] = useState<CatalogConfig['id']>('categories');
  const catalog = CATALOGS.find((item) => item.id === activeTab)!;

  return (
    <Card>
      <div className="px-4 pt-2">
        <Tabs tabs={CATALOGS.map(({ id, label }) => ({ id, label }))} value={activeTab} onChange={setActiveTab} />
      </div>
      <CatalogSection key={catalog.id} catalog={catalog} />
    </Card>
  );
}

function CatalogSection({ catalog }: { catalog: CatalogConfig }) {
  const queryClient = useQueryClient();
  const [editing, setEditing] = useState<CatalogItem | null | undefined>(undefined);
  const query = useQuery({ queryKey: [catalog.id, 'all'], queryFn: catalog.list });

  async function toggle(item: CatalogItem) {
    try {
      await catalog.setStatus(item.id, !item.isActive);
      await queryClient.invalidateQueries({ queryKey: [catalog.id] });
      toast.success(`${item.name} ${item.isActive ? 'desactivada' : 'activada'}.`);
    } catch (exception) {
      toast.error(errorMessage(exception));
    }
  }

  const columns: Column<CatalogItem>[] = [
    { header: 'Nombre', cell: (item) => <span className="font-medium text-stone-900">{item.name}</span> },
    ...(catalog.secondaryLabel ? [{ header: catalog.secondaryLabel, cell: (item: CatalogItem) => item.secondary ?? '—' }] : []),
    { header: 'Productos', align: 'right', cell: (item) => item.productCount },
    { header: 'Estado', cell: (item) => (item.isActive ? <Badge tone="success">Activa</Badge> : <Badge>Inactiva</Badge>) },
    {
      header: 'Acciones',
      align: 'right',
      cell: (item) => (
        <div className="flex justify-end gap-1">
          <Button variant="ghost" size="sm" onClick={() => setEditing(item)} icon={<Pencil className="size-4" />} aria-label={`Editar ${item.name}`} />
          <Button variant="ghost" size="sm" onClick={() => toggle(item)} icon={<Power className="size-4" />} aria-label={item.isActive ? `Desactivar ${item.name}` : `Activar ${item.name}`} />
        </div>
      ),
    },
  ];

  return (
    <>
      <div className="flex items-center justify-between gap-3 px-4 py-3">
        <p className="text-sm text-stone-500">Desactivar no borra nada: los productos existentes conservan su {catalog.singular}.</p>
        <Button onClick={() => setEditing(null)} icon={<Plus className="size-4" />}>
          Nueva {catalog.singular}
        </Button>
      </div>
      <DataTable columns={columns} rows={query.data} rowKey={(item) => item.id} loading={query.isFetching} emptyTitle={`Sin ${catalog.label.toLowerCase()}`} />
      <CatalogItemDialog
        catalog={catalog}
        item={editing}
        onClose={() => setEditing(undefined)}
        onSaved={() => {
          setEditing(undefined);
          void queryClient.invalidateQueries({ queryKey: [catalog.id] });
        }}
      />
    </>
  );
}

type CatalogItemValues = z.infer<typeof catalogItemSchema>;

function CatalogItemDialog({ catalog, item, onClose, onSaved }: { catalog: CatalogConfig; item: CatalogItem | null | undefined; onClose: () => void; onSaved: () => void }) {
  const [serverError, setServerError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<CatalogItemValues>({ resolver: zodResolver(catalogItemSchema) });

  useEffect(() => {
    if (item === undefined) return;
    setServerError(null);
    reset({ name: item?.name ?? '', secondary: item?.secondary ?? '' });
  }, [item, reset]);

  async function onSubmit(values: CatalogItemValues) {
    if (values.name.length > catalog.nameMaxLength) {
      setError('name', { message: `Máximo ${catalog.nameMaxLength} caracteres.` });
      return;
    }
    if (catalog.secondaryRequired && !values.secondary) {
      setError('secondary', { message: 'Este campo es obligatorio.' });
      return;
    }

    try {
      await catalog.save(item?.id ?? null, values.name, emptyToNull(values.secondary));
      toast.success(`${values.name} guardada.`);
      onSaved();
    } catch (exception) {
      setServerError(errorMessage(exception));
    }
  }

  return (
    <Dialog
      open={item !== undefined}
      onClose={onClose}
      title={item ? `Editar ${catalog.singular}` : `Nueva ${catalog.singular}`}
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            Cancelar
          </Button>
          <Button type="submit" form="catalog-item-form" loading={isSubmitting}>
            Guardar
          </Button>
        </>
      }
    >
      <form id="catalog-item-form" onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
        <FormError message={serverError} />
        <Field label="Nombre" required error={errors.name?.message}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} autoFocus maxLength={catalog.nameMaxLength} invalid={!!errors.name} {...register('name')} />}
        </Field>
        {catalog.secondaryLabel && (
          <Field label={catalog.secondaryLabel} required={catalog.secondaryRequired} error={errors.secondary?.message}>
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} maxLength={catalog.id === 'units' ? 10 : 250} invalid={!!errors.secondary} {...register('secondary')} />}
          </Field>
        )}
      </form>
    </Dialog>
  );
}

export default withProviders(CatalogManagerContent);
