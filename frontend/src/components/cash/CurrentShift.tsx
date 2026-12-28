import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ArrowLeftRight, LockKeyhole } from 'lucide-react';
import { useEffect, useState, type SyntheticEvent, type ReactNode } from 'react';
import { Button } from '@/components/ui/Button';
import { Dialog } from '@/components/ui/Dialog';
import { Field, FormError, Input, Select, Textarea } from '@/components/ui/Form';
import { api, type CashMovementRequest, type CashShift, type CashShiftDetail } from '@/lib/api';
import { errorMessage } from '@/lib/api/client';
import { cn } from '@/lib/cn';
import { parseMoney } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { toast } from '@/lib/toast';

export function useCurrentShift() {
  return useQuery({ queryKey: ['cash-shifts', 'current'], queryFn: api.cashShifts.current });
}

/** Envío de un formulario con su error y su espera; avisa a todas las consultas de caja al terminar. */
function useCashForm() {
  const queryClient = useQueryClient();
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit(event: SyntheticEvent, action: () => Promise<unknown>) {
    event.preventDefault();
    setPending(true);
    setError(null);
    try {
      await action();
      await queryClient.invalidateQueries({ queryKey: ['cash-shifts'] });
    } catch (exception) {
      setError(errorMessage(exception));
    } finally {
      setPending(false);
    }
  }

  return { pending, error, setError, submit };
}

function MoneyField({ label, hint, value, onChange }: { label: string; hint?: string; value: string; onChange: (value: string) => void }) {
  const { settings, money } = useSettings();
  const amount = parseMoney(value, settings.currencyDecimals);
  return (
    <Field label={label} required hint={amount === null ? hint : money(amount)}>
      {(id, describedBy) => (
        <Input id={id} aria-describedby={describedBy} inputMode="decimal" autoComplete="off" autoFocus className="text-right text-lg tabular" value={value} onChange={(event) => onChange(event.target.value)} />
      )}
    </Field>
  );
}

export function OpenShiftForm() {
  const { settings } = useSettings();
  const { pending, error, submit } = useCashForm();
  const [text, setText] = useState('');
  const amount = parseMoney(text, settings.currencyDecimals);

  return (
    <form
      className="mx-auto mt-10 max-w-md space-y-5 rounded-xl bg-white p-6 shadow-xs ring-1 ring-stone-200"
      onSubmit={(event) => submit(event, () => api.cashShifts.open(amount!))}
    >
      <div className="space-y-1">
        <h1 className="text-xl font-semibold text-stone-900">Abre tu turno de caja</h1>
        <p className="text-sm text-stone-600">Cuenta el efectivo con el que empiezas. Todo lo que cobres queda en este turno hasta que lo cierres.</p>
      </div>
      <MoneyField label="Base en efectivo" hint="Escribe 0 si empiezas sin dinero." value={text} onChange={setText} />
      <FormError message={error} />
      <Button type="submit" size="lg" className="w-full" disabled={amount === null} loading={pending}>
        Abrir turno
      </Button>
    </form>
  );
}

export function ShiftActions({ shift, className }: { shift: CashShift; className?: string }) {
  const [dialog, setDialog] = useState<'movement' | 'close' | null>(null);

  return (
    <div className={cn('flex flex-wrap items-center gap-2', className)}>
      <Button variant="secondary" size="sm" icon={<ArrowLeftRight className="size-4" />} onClick={() => setDialog('movement')}>
        Entrada o salida
      </Button>
      <Button variant="secondary" size="sm" icon={<LockKeyhole className="size-4" />} onClick={() => setDialog('close')}>
        Cerrar turno
      </Button>
      <MovementDialog open={dialog === 'movement'} onClose={() => setDialog(null)} />
      <CloseShiftDialog shift={dialog === 'close' ? shift : null} onClose={() => setDialog(null)} />
    </div>
  );
}

function MovementDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const { settings } = useSettings();
  const { pending, error, setError, submit } = useCashForm();
  const [type, setType] = useState<CashMovementRequest['type']>('Out');
  const [text, setText] = useState('');
  const [reason, setReason] = useState('');
  const amount = parseMoney(text, settings.currencyDecimals);

  useEffect(() => {
    if (!open) return;
    setType('Out');
    setText('');
    setReason('');
    setError(null);
  }, [open, setError]);

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title="Entrada o salida de efectivo"
      size="sm"
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={pending}>
            Cancelar
          </Button>
          <Button type="submit" form="movimiento-caja" disabled={!amount || reason.trim().length < 5} loading={pending}>
            Registrar
          </Button>
        </>
      }
    >
      <form
        id="movimiento-caja"
        className="space-y-4"
        onSubmit={(event) =>
          submit(event, async () => {
            await api.cashShifts.addMovement({ type, amount: amount!, reason: reason.trim() });
            toast.success(type === 'In' ? 'Entrada registrada.' : 'Salida registrada.');
            onClose();
          })
        }
      >
        <Field label="Movimiento">
          {(id) => (
            <Select id={id} value={type} onChange={(event) => setType(event.target.value as CashMovementRequest['type'])}>
              <option value="Out">Sale efectivo</option>
              <option value="In">Entra efectivo</option>
            </Select>
          )}
        </Field>
        <MoneyField label="Monto" value={text} onChange={setText} />
        <Field label="Motivo" required hint="Queda registrado en la auditoría. Mínimo 5 caracteres.">
          {(id, describedBy) => (
            <Input id={id} aria-describedby={describedBy} maxLength={250} value={reason} onChange={(event) => setReason(event.target.value)} placeholder="Ej.: pago del domicilio" />
          )}
        </Field>
        <FormError message={error} />
      </form>
    </Dialog>
  );
}

/** Primero se cuenta y después se muestra cuánto debía haber: así el conteo no se acomoda al resultado. */
export function CloseShiftDialog({ shift, onClose }: { shift: CashShift | null; onClose: () => void }) {
  const { settings } = useSettings();
  const queryClient = useQueryClient();
  const [text, setText] = useState('');
  const [note, setNote] = useState('');
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<CashShiftDetail | null>(null);
  const amount = parseMoney(text, settings.currencyDecimals);
  const shiftId = shift?.id;

  useEffect(() => {
    setText('');
    setNote('');
    setError(null);
    setResult(null);
  }, [shiftId]);

  async function close(event: SyntheticEvent) {
    event.preventDefault();
    setPending(true);
    setError(null);
    try {
      setResult(await api.cashShifts.close(shiftId!, { countedAmount: amount!, note: note.trim() || null }));
    } catch (exception) {
      setError(errorMessage(exception));
    } finally {
      setPending(false);
    }
  }

  // Las consultas se refrescan al salir: hacerlo antes quitaría de la pantalla este resultado.
  function finish() {
    onClose();
    if (result) void queryClient.invalidateQueries({ queryKey: ['cash-shifts'] });
  }

  return (
    <Dialog
      open={shift !== null}
      onClose={finish}
      title={result ? 'Turno cerrado' : 'Cerrar turno de caja'}
      size="sm"
      footer={
        result ? (
          <Button onClick={finish}>Listo</Button>
        ) : (
          <>
            <Button variant="secondary" onClick={onClose} disabled={pending}>
              Cancelar
            </Button>
            <Button type="submit" form="cierre-caja" disabled={amount === null} loading={pending}>
              Cerrar turno
            </Button>
          </>
        )
      }
    >
      {result ? (
        <ShiftBalance shift={result.shift} />
      ) : (
        <form id="cierre-caja" className="space-y-4" onSubmit={close}>
          <p className="text-sm text-stone-600">Cuenta todo el efectivo de la caja, con la base incluida. Al cerrar verás si cuadra, y ya no se podrá cambiar.</p>
          <MoneyField label="Efectivo contado" value={text} onChange={setText} />
          <Field label="Nota" hint="Opcional. Sirve para explicar una diferencia.">
            {(id, describedBy) => <Textarea id={id} aria-describedby={describedBy} rows={2} maxLength={250} value={note} onChange={(event) => setNote(event.target.value)} />}
          </Field>
          <FormError message={error} />
        </form>
      )}
    </Dialog>
  );
}

export function ShiftBalance({ shift }: { shift: CashShift }) {
  const { money } = useSettings();
  const difference = shift.difference;

  return (
    <div className="space-y-3 text-sm">
      <dl className="divide-y divide-stone-100">
        <BalanceRow label="Base">{money(shift.openingAmount)}</BalanceRow>
        <BalanceRow label="Debía haber">{shift.expectedAmount === null ? 'Se muestra al cerrar' : money(shift.expectedAmount)}</BalanceRow>
        {shift.countedAmount !== null && <BalanceRow label="Contaste">{money(shift.countedAmount)}</BalanceRow>}
      </dl>
      {difference !== null && (
        <p className={cn('rounded-lg px-3 py-2 text-center text-lg font-semibold ring-1', differenceTone(difference))}>
          {difference === 0 ? 'La caja cuadra' : `${difference < 0 ? 'Faltan' : 'Sobran'} ${money(Math.abs(difference))}`}
        </p>
      )}
    </div>
  );
}

function BalanceRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex justify-between py-2">
      <dt className="text-stone-500">{label}</dt>
      <dd className="font-medium text-stone-900 tabular">{children}</dd>
    </div>
  );
}

function differenceTone(difference: number): string {
  if (difference === 0) return 'bg-emerald-50 text-emerald-800 ring-emerald-200';
  return difference < 0 ? 'bg-red-50 text-red-800 ring-red-200' : 'bg-amber-50 text-amber-900 ring-amber-200';
}
