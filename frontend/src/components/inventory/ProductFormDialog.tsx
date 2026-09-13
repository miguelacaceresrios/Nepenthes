import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { Button } from '@/components/ui/Button';
import { Dialog } from '@/components/ui/Dialog';
import { Field, FormError, Input, Select } from '@/components/ui/Form';
import { api, type Product } from '@/lib/api';
import { ApiError, errorMessage } from '@/lib/api/client';
import { formatPercent } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { emptyToNull, productSchema } from '@/lib/schemas';

type ProductValues = z.infer<typeof productSchema>;

interface ProductFormDialogProps {
  open: boolean;
  product: Product | null;
  onClose: () => void;
  onSaved: (product: Product) => void;
}

const EMPTY_VALUES: Partial<ProductValues> = { sku: '', barcode: '', name: '', minimumStock: 0, initialStock: 0 };

export function ProductFormDialog({ open, product, onClose, onSaved }: ProductFormDialogProps) {
  const { money } = useSettings();
  const [serverError, setServerError] = useState<string | null>(null);
  const isEdit = product !== null;

  const categories = useQuery({ queryKey: ['categories', 'all'], queryFn: () => api.categories.list(true), enabled: open });
  const brands = useQuery({ queryKey: ['brands', 'all'], queryFn: () => api.brands.list(true), enabled: open });
  const units = useQuery({ queryKey: ['units', 'all'], queryFn: () => api.units.list(true), enabled: open });

  const {
    register,
    handleSubmit,
    reset,
    watch,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<ProductValues>({ resolver: zodResolver(productSchema) });

  useEffect(() => {
    if (!open) return;
    setServerError(null);
    reset(
      product
        ? {
            sku: product.sku,
            barcode: product.barcode ?? '',
            name: product.name,
            categoryId: product.categoryId,
            brandId: product.brandId,
            unitOfMeasureId: product.unitOfMeasureId,
            costPrice: product.costPrice,
            salePrice: product.salePrice,
            minimumStock: product.minimumStock,
            initialStock: 0,
          }
        : EMPTY_VALUES,
    );
  }, [open, product, reset]);

  const [costPrice, salePrice] = watch(['costPrice', 'salePrice']);
  const margin = Number.isFinite(costPrice) && Number.isFinite(salePrice) && salePrice > 0 ? ((salePrice - costPrice) / salePrice) * 100 : null;

  async function onSubmit(values: ProductValues) {
    setServerError(null);
    const body = { ...values, barcode: emptyToNull(values.barcode) };

    try {
      const saved = isEdit ? await api.products.update(product.id, body) : await api.products.create(body);
      onSaved(saved);
    } catch (exception) {
      if (exception instanceof ApiError && exception.code === 'product.duplicate_sku') {
        setError('sku', { message: exception.message });
      } else if (exception instanceof ApiError && exception.code === 'product.duplicate_barcode') {
        setError('barcode', { message: exception.message });
      } else {
        setServerError(errorMessage(exception));
      }
    }
  }

  const activeOrCurrent = <T extends { id: number; isActive: boolean }>(items: T[] | undefined, currentId: number | undefined) =>
    (items ?? []).filter((item) => item.isActive || item.id === currentId);

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title={isEdit ? `Editar ${product.name}` : 'Nuevo producto'}
      description={isEdit ? 'Los cambios de precio quedan registrados en la auditoría.' : undefined}
      size="lg"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            Cancelar
          </Button>
          <Button type="submit" form="product-form" loading={isSubmitting}>
            {isEdit ? 'Guardar cambios' : 'Crear producto'}
          </Button>
        </>
      }
    >
      <form id="product-form" onSubmit={handleSubmit(onSubmit)} className="grid grid-cols-1 gap-4 sm:grid-cols-2" noValidate>
        <FormError message={serverError} />
        <Field label="Nombre" required error={errors.name?.message} className="sm:col-span-2">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} placeholder="Gatorade Naranja 500 ml" invalid={!!errors.name} {...register('name')} />}
        </Field>
        <Field label="SKU" required error={errors.sku?.message} hint="Código interno único.">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} className="uppercase" invalid={!!errors.sku} {...register('sku')} />}
        </Field>
        <Field label="Código de barras" error={errors.barcode?.message} hint="Opcional; permite vender con lector.">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} inputMode="numeric" invalid={!!errors.barcode} {...register('barcode')} />}
        </Field>
        <Field label="Categoría" required error={errors.categoryId?.message}>
          {(id, describedBy) => (
            <Select id={id} aria-describedby={describedBy} invalid={!!errors.categoryId} {...register('categoryId', { valueAsNumber: true })}>
              <option value="">Selecciona…</option>
              {activeOrCurrent(categories.data, product?.categoryId).map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field label="Marca" required error={errors.brandId?.message}>
          {(id, describedBy) => (
            <Select id={id} aria-describedby={describedBy} invalid={!!errors.brandId} {...register('brandId', { valueAsNumber: true })}>
              <option value="">Selecciona…</option>
              {activeOrCurrent(brands.data, product?.brandId).map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field label="Unidad de medida" required error={errors.unitOfMeasureId?.message}>
          {(id, describedBy) => (
            <Select id={id} aria-describedby={describedBy} invalid={!!errors.unitOfMeasureId} {...register('unitOfMeasureId', { valueAsNumber: true })}>
              <option value="">Selecciona…</option>
              {activeOrCurrent(units.data, product?.unitOfMeasureId).map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name} ({item.abbreviation})
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field label="Stock mínimo" required error={errors.minimumStock?.message} hint="Al llegar a este nivel se genera una alerta.">
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="number" min={0} step={1} invalid={!!errors.minimumStock} {...register('minimumStock', { valueAsNumber: true })} />}
        </Field>
        <Field label="Precio de compra (costo)" required error={errors.costPrice?.message} hint={isEdit ? 'Costo promedio actual; se recalcula con cada compra.' : undefined}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="number" min={0} step="any" invalid={!!errors.costPrice} {...register('costPrice', { valueAsNumber: true })} />}
        </Field>
        <Field
          label="Precio de venta"
          required
          error={errors.salePrice?.message}
          hint={margin !== null ? `Margen: ${formatPercent(margin)} · ganancia por unidad ${money(salePrice - costPrice)}` : undefined}
        >
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="number" min={0} step="any" invalid={!!errors.salePrice} {...register('salePrice', { valueAsNumber: true })} />}
        </Field>
        {!isEdit && (
          <Field label="Stock inicial" error={errors.initialStock?.message} hint="Se registra como movimiento de entrada «Stock inicial».">
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="number" min={0} step={1} invalid={!!errors.initialStock} {...register('initialStock', { valueAsNumber: true })} />}
          </Field>
        )}
        {margin !== null && margin < 0 && <p className="text-sm text-amber-800 sm:col-span-2">El precio de venta es menor que el costo: este producto se vendería con pérdida.</p>}
      </form>
    </Dialog>
  );
}
