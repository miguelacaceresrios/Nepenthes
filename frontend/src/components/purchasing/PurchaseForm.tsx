import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery } from '@tanstack/react-query';
import { Plus, Save, Trash2 } from 'lucide-react';
import { useEffect, useMemo, useState } from 'react';
import { useFieldArray, useForm } from 'react-hook-form';
import type { z } from 'zod';
import { withProviders } from '@/components/providers/AppProviders';
import { Button, buttonClasses } from '@/components/ui/Button';
import { Card, Spinner } from '@/components/ui/Display';
import { Field, FormError, Input, Select, Textarea } from '@/components/ui/Form';
import { api } from '@/lib/api';
import { errorMessage } from '@/lib/api/client';
import { todayIn } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { emptyToNull, purchaseSchema } from '@/lib/schemas';
import { toast } from '@/lib/toast';

type PurchaseValues = z.infer<typeof purchaseSchema>;

function PurchaseFormContent({ initialProductId }: { initialProductId?: number }) {
  const { settings, money } = useSettings();
  const [serverError, setServerError] = useState<string | null>(null);

  const suppliersQuery = useQuery({ queryKey: ['suppliers', 'options'], queryFn: api.suppliers.options });
  const productsQuery = useQuery({ queryKey: ['products', 'all-active'], queryFn: () => api.products.all(false) });
  const products = useMemo(() => productsQuery.data ?? [], [productsQuery.data]);
  const productById = useMemo(() => new Map(products.map((product) => [product.id, product])), [products]);

  const {
    register,
    control,
    handleSubmit,
    watch,
    setValue,
    getValues,
    reset,
    formState: { errors, isSubmitting },
  } = useForm<PurchaseValues>({
    resolver: zodResolver(purchaseSchema),
    defaultValues: { supplierInvoiceNumber: '', notes: '', purchaseDate: todayIn(settings.timeZoneId), items: [] },
  });
  const { fields, append, remove } = useFieldArray({ control, name: 'items' });

  // Precarga desde una alerta de stock: el producto con la cantidad sugerida y su costo actual.
  useEffect(() => {
    if (!productsQuery.data || getValues('items').length > 0) return;
    const product = initialProductId ? productById.get(initialProductId) : undefined;
    const suggested = product ? Math.max(product.minimumStock * 2 - product.currentStock, 1) : 1;
    reset({ ...getValues(), purchaseDate: todayIn(settings.timeZoneId), items: [{ productId: product?.id ?? Number.NaN, quantity: suggested, unitCost: product?.costPrice ?? Number.NaN }] });
  }, [productsQuery.data, initialProductId, productById, getValues, reset, settings.timeZoneId]);

  const items = watch('items');
  const total = items.reduce((sum, item) => sum + (Number.isFinite(item.quantity) && Number.isFinite(item.unitCost) ? item.quantity * item.unitCost : 0), 0);

  function onProductChange(index: number, productId: number) {
    const product = productById.get(productId);
    if (product && !Number.isFinite(getValues(`items.${index}.unitCost`))) {
      setValue(`items.${index}.unitCost`, product.costPrice);
    }
  }

  async function onSubmit(values: PurchaseValues) {
    setServerError(null);
    try {
      const purchase = await api.purchases.register({
        supplierId: values.supplierId,
        supplierInvoiceNumber: emptyToNull(values.supplierInvoiceNumber),
        purchaseDate: values.purchaseDate,
        notes: emptyToNull(values.notes),
        items: values.items,
      });
      toast.success(`Compra #${purchase.id} registrada por ${money(purchase.total)}. El stock fue actualizado.`);
      window.setTimeout(() => window.location.assign('/admin/compras'), 800);
    } catch (exception) {
      setServerError(errorMessage(exception));
    }
  }

  if (productsQuery.isLoading || suppliersQuery.isLoading) return <Spinner />;

  const itemsError = errors.items?.message ?? errors.items?.root?.message;

  return (
    <form onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
      <FormError message={serverError} />

      <Card title="Datos de la compra">
        <div className="grid grid-cols-1 gap-4 p-4 sm:grid-cols-2 lg:grid-cols-4">
          <Field label="Proveedor" required error={errors.supplierId?.message} className="lg:col-span-2">
            {(id, describedBy) => (
              <Select id={id} aria-describedby={describedBy} invalid={!!errors.supplierId} {...register('supplierId', { valueAsNumber: true })}>
                <option value="">Selecciona…</option>
                {(suppliersQuery.data ?? []).map((supplier) => (
                  <option key={supplier.id} value={supplier.id}>
                    {supplier.name}
                  </option>
                ))}
              </Select>
            )}
          </Field>
          <Field label="N.º de factura" error={errors.supplierInvoiceNumber?.message} hint="Evita registrar la misma factura dos veces.">
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.supplierInvoiceNumber} {...register('supplierInvoiceNumber')} />}
          </Field>
          <Field label="Fecha de compra" required error={errors.purchaseDate?.message}>
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="date" max={todayIn(settings.timeZoneId)} invalid={!!errors.purchaseDate} {...register('purchaseDate')} />}
          </Field>
          <Field label="Notas" error={errors.notes?.message} className="sm:col-span-2 lg:col-span-4">
            {(id, describedBy) => <Textarea id={id} aria-describedby={describedBy} rows={2} invalid={!!errors.notes} {...register('notes')} />}
          </Field>
        </div>
      </Card>

      <Card
        title="Productos recibidos"
        actions={
          <Button variant="secondary" size="sm" onClick={() => append({ productId: Number.NaN, quantity: 1, unitCost: Number.NaN })} icon={<Plus className="size-4" />}>
            Agregar producto
          </Button>
        }
      >
        <div className="overflow-x-auto">
          <table className="min-w-full text-sm">
            <thead className="bg-stone-50 text-xs font-semibold tracking-wide text-stone-600 uppercase">
              <tr>
                <th className="px-4 py-2 text-left">Producto</th>
                <th className="w-28 px-2 py-2 text-right">Cantidad</th>
                <th className="w-40 px-2 py-2 text-right">Costo unitario</th>
                <th className="w-36 px-2 py-2 text-right">Subtotal</th>
                <th className="w-12 px-2 py-2" />
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-100">
              {fields.map((field, index) => {
                const item = items[index];
                const product = item ? productById.get(item.productId) : undefined;
                const lineErrors = errors.items?.[index];
                const subtotal = item && Number.isFinite(item.quantity) && Number.isFinite(item.unitCost) ? item.quantity * item.unitCost : null;

                return (
                  <tr key={field.id} className="align-top">
                    <td className="min-w-64 px-4 py-2">
                      <Select
                        aria-label="Producto"
                        invalid={!!lineErrors?.productId}
                        {...register(`items.${index}.productId`, { valueAsNumber: true, onChange: (event) => onProductChange(index, Number(event.target.value)) })}
                      >
                        <option value="">Selecciona…</option>
                        {products.map((option) => (
                          <option key={option.id} value={option.id}>
                            {option.name} ({option.sku})
                          </option>
                        ))}
                      </Select>
                      {product && (
                        <p className="mt-1 text-xs text-stone-500">
                          Stock actual {product.currentStock} · costo promedio {money(product.costPrice)}
                        </p>
                      )}
                      {lineErrors?.productId && <p className="mt-1 text-xs text-red-700">{lineErrors.productId.message}</p>}
                    </td>
                    <td className="px-2 py-2">
                      <Input aria-label="Cantidad" type="number" min={1} step={1} className="text-right" invalid={!!lineErrors?.quantity} {...register(`items.${index}.quantity`, { valueAsNumber: true })} />
                      {lineErrors?.quantity && <p className="mt-1 text-xs text-red-700">{lineErrors.quantity.message}</p>}
                    </td>
                    <td className="px-2 py-2">
                      <Input aria-label="Costo unitario" type="number" min={0} step="any" className="text-right" invalid={!!lineErrors?.unitCost} {...register(`items.${index}.unitCost`, { valueAsNumber: true })} />
                      {lineErrors?.unitCost && <p className="mt-1 text-xs text-red-700">{lineErrors.unitCost.message}</p>}
                    </td>
                    <td className="px-2 py-2 pt-4 text-right font-medium tabular">{subtotal !== null ? money(subtotal) : '—'}</td>
                    <td className="px-2 py-2">
                      <Button variant="ghost" size="sm" onClick={() => remove(index)} disabled={fields.length === 1} icon={<Trash2 className="size-4" />} aria-label="Quitar producto" />
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        {itemsError && <p className="px-4 pb-2 text-sm text-red-700">{itemsError}</p>}
        <div className="flex flex-wrap items-center justify-end gap-4 border-t border-stone-100 px-4 py-4">
          <p className="text-sm text-stone-600">
            Total de la compra <span className="ml-2 text-2xl font-semibold text-stone-900">{money(total)}</span>
          </p>
        </div>
      </Card>

      <div className="flex justify-end gap-2">
        <a href="/admin/compras" className={buttonClasses('secondary')}>
          Cancelar
        </a>
        <Button type="submit" loading={isSubmitting} icon={<Save className="size-4" />}>
          Registrar compra
        </Button>
      </div>
    </form>
  );
}

export default withProviders(PurchaseFormContent);
