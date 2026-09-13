import { zodResolver } from '@hookform/resolvers/zod';
import { useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useForm } from 'react-hook-form';
import type { z } from 'zod';
import { withProviders } from '@/components/providers/AppProviders';
import { Button } from '@/components/ui/Button';
import { Card, Spinner } from '@/components/ui/Display';
import { Field, FormError, Input, Select } from '@/components/ui/Form';
import { api } from '@/lib/api';
import { errorMessage } from '@/lib/api/client';
import { formatMoney } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { emptyToNull, settingsSchema } from '@/lib/schemas';
import { toast } from '@/lib/toast';

type SettingsValues = z.infer<typeof settingsSchema>;

const CURRENCIES = [
  ['COP', 'Peso colombiano'],
  ['MXN', 'Peso mexicano'],
  ['PEN', 'Sol peruano'],
  ['CLP', 'Peso chileno'],
  ['ARS', 'Peso argentino'],
  ['USD', 'Dólar estadounidense'],
  ['EUR', 'Euro'],
] as const;

const TIME_ZONES = [
  'America/Bogota',
  'America/Mexico_City',
  'America/Lima',
  'America/Santiago',
  'America/Argentina/Buenos_Aires',
  'America/Caracas',
  'America/Guayaquil',
  'America/Panama',
  'America/New_York',
  'Europe/Madrid',
];

function SettingsFormContent() {
  const queryClient = useQueryClient();
  const { settings, isLoading } = useSettings();
  const [serverError, setServerError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    reset,
    watch,
    formState: { errors, isSubmitting, isDirty },
  } = useForm<SettingsValues>({ resolver: zodResolver(settingsSchema) });

  useEffect(() => {
    if (isLoading) return;
    reset({
      businessName: settings.businessName,
      taxId: settings.taxId ?? '',
      address: settings.address ?? '',
      phone: settings.phone ?? '',
      currencyCode: settings.currencyCode,
      timeZoneId: settings.timeZoneId,
      ticketFooter: settings.ticketFooter ?? '',
    });
  }, [isLoading, settings, reset]);

  const currencyCode = watch('currencyCode');

  async function onSubmit(values: SettingsValues) {
    setServerError(null);
    try {
      const saved = await api.settings.update({
        businessName: values.businessName,
        taxId: emptyToNull(values.taxId),
        address: emptyToNull(values.address),
        phone: emptyToNull(values.phone),
        currencyCode: values.currencyCode.toUpperCase(),
        timeZoneId: values.timeZoneId,
        ticketFooter: emptyToNull(values.ticketFooter),
      });
      queryClient.setQueryData(['settings'], saved);
      toast.success('Configuración guardada.');
    } catch (exception) {
      setServerError(errorMessage(exception));
    }
  }

  if (isLoading) return <Spinner />;

  const zeroDecimals = ['COP', 'CLP'].includes(currencyCode);

  return (
    <form onSubmit={handleSubmit(onSubmit)} className="max-w-3xl space-y-4" noValidate>
      <FormError message={serverError} />
      <Card title="Datos del negocio" className="overflow-hidden">
        <div className="grid grid-cols-1 gap-4 p-4 sm:grid-cols-2">
          <p className="text-sm text-stone-500 sm:col-span-2">Aparecen en el encabezado de los tickets y en los reportes exportados.</p>
          <Field label="Nombre del negocio" required error={errors.businessName?.message} className="sm:col-span-2">
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.businessName} {...register('businessName')} />}
          </Field>
          <Field label="NIT / identificación" error={errors.taxId?.message}>
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.taxId} {...register('taxId')} />}
          </Field>
          <Field label="Teléfono" error={errors.phone?.message}>
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.phone} {...register('phone')} />}
          </Field>
          <Field label="Dirección" error={errors.address?.message} className="sm:col-span-2">
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} invalid={!!errors.address} {...register('address')} />}
          </Field>
          <Field label="Pie del ticket" error={errors.ticketFooter?.message} hint="Mensaje corto al final del ticket." className="sm:col-span-2">
            {(id, describedBy) => <Input id={id} aria-describedby={describedBy} maxLength={250} invalid={!!errors.ticketFooter} {...register('ticketFooter')} />}
          </Field>
        </div>
      </Card>

      <Card title="Moneda y zona horaria" className="overflow-hidden">
        <div className="grid grid-cols-1 gap-4 p-4 sm:grid-cols-2">
          <Field
            label="Moneda"
            required
            error={errors.currencyCode?.message}
            hint={`Ejemplo: ${formatMoney(12500, { currencyCode: currencyCode || 'COP', currencyDecimals: zeroDecimals ? 0 : 2, timeZoneId: 'UTC' })}`}
          >
            {(id, describedBy) => (
              <Select id={id} aria-describedby={describedBy} {...register('currencyCode')}>
                {CURRENCIES.map(([code, name]) => (
                  <option key={code} value={code}>
                    {code} — {name}
                  </option>
                ))}
              </Select>
            )}
          </Field>
          <Field label="Zona horaria" required error={errors.timeZoneId?.message} hint="Define qué es «hoy» en ventas y reportes.">
            {(id, describedBy) => (
              <Select id={id} aria-describedby={describedBy} {...register('timeZoneId')}>
                {[...new Set([settings.timeZoneId, ...TIME_ZONES])].map((zone) => (
                  <option key={zone} value={zone}>
                    {zone.replaceAll('_', ' ')}
                  </option>
                ))}
              </Select>
            )}
          </Field>
        </div>
      </Card>

      <div className="flex justify-end">
        <Button type="submit" loading={isSubmitting} disabled={!isDirty} icon={<Save className="size-4" />}>
          Guardar configuración
        </Button>
      </div>
    </form>
  );
}

export default withProviders(SettingsFormContent);
