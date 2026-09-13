import { zodResolver } from '@hookform/resolvers/zod';
import { useQuery } from '@tanstack/react-query';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { Button } from '@/components/ui/Button';
import { Dialog } from '@/components/ui/Dialog';
import { Field, FormError, Input, Select, Textarea } from '@/components/ui/Form';
import { api, type StockAdjustmentKind, type StockAdjustmentResult } from '@/lib/api';
import { errorMessage } from '@/lib/api/client';
import { cn } from '@/lib/cn';
import { ADJUSTMENT_KIND_LABELS } from '@/lib/labels';
import { stockAdjustmentSchema } from '@/lib/schemas';

type AdjustmentValues = z.infer<typeof stockAdjustmentSchema>;

interface StockAdjustmentDialogProps {
  open: boolean;
  productId?: number;
  onClose: () => void;
  onSaved: (result: StockAdjustmentResult) => void;
}

const KINDS = Object.keys(ADJUSTMENT_KIND_LABELS) as StockAdjustmentKind[];

export function StockAdjustmentDialog({ open, productId, onClose, onSaved }: StockAdjustmentDialogProps) {
  const [serverError, setServerError] = useState<string | null>(null);
  const productsQuery = useQuery({ queryKey: ['products', 'pos'], queryFn: api.products.pos, enabled: open });

  const {
    register,
    handleSubmit,
    reset,
    watch,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<AdjustmentValues>({ resolver: zodResolver(stockAdjustmentSchema) });

  useEffect(() => {
    if (!open) return;
    setServerError(null);
    reset({ productId, kind: 'Entry', quantity: undefined, reason: '' });
  }, [open, productId, reset]);

  const [selectedProductId, kind, quantity] = watch(['productId', 'kind', 'quantity']);
  const product = productsQuery.data?.find((item) => item.id === selectedProductId);

  const resultingStock = (() => {
    if (!product || !Number.isFinite(quantity)) return null;
    switch (kind) {
      case 'Entry':
        return product.currentStock + quantity;
      case 'PhysicalCount':
        return quantity;
      default:
        return product.currentStock - quantity;
    }
  })();

  async function onSubmit(values: AdjustmentValues) {
    setServerError(null);
    try {
      onSaved(await api.inventory.adjust(values));
    } catch (exception) {
      setServerError(errorMessage(exception));
    }
  }

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title="Registrar ajuste de stock"
      description="Queda en el historial de movimientos y en la auditoría."
      size="md"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
            Cancelar
          </Button>
          <Button type="submit" form="adjustment-form" loading={isSubmitting} disabled={resultingStock !== null && resultingStock < 0}>
            Registrar ajuste
          </Button>
        </>
      }
    >
      <form id="adjustment-form" onSubmit={handleSubmit(onSubmit)} className="space-y-4" noValidate>
        <FormError message={serverError} />
        <Field label="Producto" required error={errors.productId?.message}>
          {(id, describedBy) => (
            <Select id={id} aria-describedby={describedBy} invalid={!!errors.productId} {...register('productId', { valueAsNumber: true })}>
              <option value="">Selecciona…</option>
              {(productsQuery.data ?? []).map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name} — stock {item.currentStock}
                </option>
              ))}
            </Select>
          )}
        </Field>

        <fieldset>
          <legend className="mb-1.5 text-sm font-medium text-stone-700">Tipo de ajuste</legend>
          <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
            {KINDS.map((item) => (
              <label
                key={item}
                className={cn(
                  'cursor-pointer rounded-lg p-3 ring-1 transition-colors',
                  kind === item ? 'bg-brand-50 ring-2 ring-brand-500' : 'ring-stone-200 hover:bg-stone-50',
                )}
              >
                <input type="radio" name="kind" value={item} className="sr-only" onChange={() => setValue('kind', item)} checked={kind === item} />
                <span className="block text-sm font-medium text-stone-900">{ADJUSTMENT_KIND_LABELS[item].label}</span>
                <span className="block text-xs text-stone-500">{ADJUSTMENT_KIND_LABELS[item].description}</span>
              </label>
            ))}
          </div>
        </fieldset>

        <Field label={kind === 'PhysicalCount' ? 'Unidades contadas' : 'Cantidad'} required error={errors.quantity?.message}>
          {(id, describedBy) => <Input id={id} aria-describedby={describedBy} type="number" min={0} step={1} invalid={!!errors.quantity} {...register('quantity', { valueAsNumber: true })} />}
        </Field>

        {product && resultingStock !== null && (
          <p className={cn('rounded-lg px-3 py-2 text-sm ring-1', resultingStock < 0 ? 'bg-red-50 text-red-800 ring-red-200' : 'bg-stone-50 text-stone-700 ring-stone-200')}>
            Stock actual <strong>{product.currentStock}</strong> → quedará en <strong>{resultingStock}</strong>
            {resultingStock < 0 && ' (no puede quedar negativo)'}
          </p>
        )}

        <Field label="Motivo" required error={errors.reason?.message}>
          {(id, describedBy) => <Textarea id={id} aria-describedby={describedBy} rows={2} maxLength={250} placeholder="Ej.: 2 latas golpeadas en la nevera" invalid={!!errors.reason} {...register('reason')} />}
        </Field>
      </form>
    </Dialog>
  );
}
