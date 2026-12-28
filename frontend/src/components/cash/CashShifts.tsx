import { useQuery } from '@tanstack/react-query';
import { Eye, LockKeyhole } from 'lucide-react';
import { useState } from 'react';
import { CloseShiftDialog, ShiftActions, ShiftBalance, useCurrentShift } from '@/components/cash/CurrentShift';
import { withProviders } from '@/components/providers/AppProviders';
import { Button, buttonClasses } from '@/components/ui/Button';
import { DataTable, Pagination, type Column } from '@/components/ui/DataTable';
import { Dialog } from '@/components/ui/Dialog';
import { Card, Spinner } from '@/components/ui/Display';
import { DateRangeFilter, Toolbar, type DateRange } from '@/components/ui/Filters';
import { api, type CashShift } from '@/lib/api';
import { cn } from '@/lib/cn';
import { addDays, todayIn } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { CASH_MOVEMENT_LABELS, PAYMENT_METHOD_LABELS } from '@/lib/labels';

function CashShiftsContent({ isAdmin }: { isAdmin: boolean }) {
  const { settings, money, dateTime } = useSettings();
  const today = todayIn(settings.timeZoneId);
  const currentQuery = useCurrentShift();

  const [range, setRange] = useState<DateRange>({ from: addDays(today, -29), to: today });
  const [page, setPage] = useState(1);
  const [detailId, setDetailId] = useState<number | null>(null);
  const [closing, setClosing] = useState<CashShift | null>(null);

  const filters = { ...range, page, pageSize: 25 };
  const shiftsQuery = useQuery({ queryKey: ['cash-shifts', 'search', filters], queryFn: () => api.cashShifts.search(filters), placeholderData: (previous) => previous });
  const detailQuery = useQuery({ queryKey: ['cash-shifts', detailId], queryFn: () => api.cashShifts.get(detailId!), enabled: detailId !== null });

  const current = currentQuery.data;
  const detail = detailQuery.data;
  const result = shiftsQuery.data;

  const columns: Column<CashShift>[] = [
    { header: 'Turno', cell: (shift) => <span className="font-medium text-stone-900">{shift.number}</span> },
    ...(isAdmin ? [{ header: 'Cajero', cell: (shift: CashShift) => shift.cashierName }] : []),
    { header: 'Abierto', cell: (shift) => <span className="whitespace-nowrap">{dateTime(shift.openedAt)}</span> },
    { header: 'Cerrado', cell: (shift) => (shift.closedAt ? <span className="whitespace-nowrap">{dateTime(shift.closedAt)}</span> : <span className="font-medium text-emerald-700">Sigue abierto</span>) },
    { header: 'Ventas', align: 'right', cell: (shift) => shift.salesCount },
    { header: 'Debía haber', align: 'right', cell: (shift) => (shift.expectedAmount === null ? '—' : money(shift.expectedAmount)) },
    { header: 'Contado', align: 'right', cell: (shift) => (shift.countedAmount === null ? '—' : money(shift.countedAmount)) },
    { header: 'Diferencia', align: 'right', cell: (shift) => <Difference value={shift.difference} /> },
    {
      header: 'Acciones',
      align: 'right',
      cell: (shift) => (
        <div className="flex justify-end gap-1">
          <Button variant="ghost" size="sm" onClick={() => setDetailId(shift.id)} icon={<Eye className="size-4" />} aria-label={`Ver ${shift.number}`} />
          {isAdmin && shift.closedAt === null && (
            <Button variant="ghost" size="sm" onClick={() => setClosing(shift)} icon={<LockKeyhole className="size-4" />} aria-label={`Cerrar ${shift.number}`} />
          )}
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-4">
      {current !== undefined && (
        <Card>
          <div className="flex flex-wrap items-center justify-between gap-3 p-4">
            {current ? (
              <>
                <p className="text-sm text-stone-700">
                  Tu turno <strong>{current.number}</strong> está abierto desde {dateTime(current.openedAt)}, con base de {money(current.openingAmount)}.
                </p>
                <ShiftActions shift={current} />
              </>
            ) : (
              <>
                <p className="text-sm text-stone-700">No tienes un turno abierto.</p>
                <a href="/pos" className={buttonClasses('primary', 'sm')}>
                  Abrir en el punto de venta
                </a>
              </>
            )}
          </div>
        </Card>
      )}

      <Card>
        <Toolbar>
          <DateRangeFilter
            value={range}
            today={today}
            onChange={(value) => {
              setRange(value);
              setPage(1);
            }}
          />
        </Toolbar>
        <DataTable columns={columns} rows={result?.items} rowKey={(shift) => shift.id} loading={shiftsQuery.isFetching} emptyTitle="No hay turnos en este periodo" />
        {result && <Pagination page={result.page} totalPages={result.totalPages} totalCount={result.totalCount} onPageChange={setPage} />}
      </Card>

      <CloseShiftDialog shift={closing} onClose={() => setClosing(null)} />

      <Dialog open={detailId !== null} onClose={() => setDetailId(null)} title={detail ? `Turno ${detail.shift.number}` : 'Turno'} size="md">
        {!detail ? (
          <Spinner />
        ) : (
          <div className="space-y-5 text-sm">
            <p className="text-stone-600">
              {detail.shift.cashierName}, desde {dateTime(detail.shift.openedAt)}
              {detail.shift.closedAt && ` hasta ${dateTime(detail.shift.closedAt)}`}
              {detail.shift.closedByName && detail.shift.closedByName !== detail.shift.cashierName && `. Lo cerró ${detail.shift.closedByName}`}.
            </p>
            <ShiftBalance shift={detail.shift} />
            {detail.shift.note && <p className="text-stone-700">Nota: {detail.shift.note}</p>}

            {detail.totals && detail.totals.length > 0 && (
              <section>
                <h3 className="mb-1 font-semibold text-stone-900">Ventas del turno</h3>
                <ul className="divide-y divide-stone-100">
                  {detail.totals.map((total) => (
                    <li key={total.paymentMethod} className="flex justify-between py-1.5">
                      <span>
                        {PAYMENT_METHOD_LABELS[total.paymentMethod]} ({total.salesCount})
                      </span>
                      <span className="tabular">{money(total.total)}</span>
                    </li>
                  ))}
                </ul>
              </section>
            )}

            {detail.movements.length > 0 && (
              <section>
                <h3 className="mb-1 font-semibold text-stone-900">Entradas y salidas</h3>
                <ul className="divide-y divide-stone-100">
                  {detail.movements.map((movement) => (
                    <li key={movement.id} className="flex justify-between gap-4 py-1.5">
                      <span>
                        {CASH_MOVEMENT_LABELS[movement.type]}: {movement.reason}
                        <span className="block text-xs text-stone-500">
                          {movement.userName}, {dateTime(movement.occurredAt)}
                        </span>
                      </span>
                      <span className="whitespace-nowrap tabular">
                        {movement.type === 'In' ? '+' : '−'}
                        {money(movement.amount)}
                      </span>
                    </li>
                  ))}
                </ul>
              </section>
            )}
          </div>
        )}
      </Dialog>
    </div>
  );
}

function Difference({ value }: { value: number | null }) {
  const { money } = useSettings();
  if (value === null) return <>—</>;
  return (
    <span className={cn('font-medium', value < 0 && 'text-red-700', value > 0 && 'text-amber-800')}>
      {value === 0 ? 'Cuadra' : `${value < 0 ? '−' : '+'}${money(Math.abs(value))}`}
    </span>
  );
}

export default withProviders(CashShiftsContent);
