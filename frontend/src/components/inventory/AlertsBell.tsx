import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, Check, ShoppingBag } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Spinner } from '@/components/ui/Display';
import { api } from '@/lib/api';
import { errorMessage } from '@/lib/api/client';
import { cn } from '@/lib/cn';
import { useSettings } from '@/lib/hooks';
import { toast } from '@/lib/toast';

function AlertsBellContent() {
  const { dateTime } = useSettings();
  const queryClient = useQueryClient();
  const [open, setOpen] = useState(false);
  const containerRef = useRef<HTMLDivElement>(null);

  const countQuery = useQuery({ queryKey: ['alerts', 'count'], queryFn: api.alerts.count, refetchInterval: 60_000 });
  const alertsQuery = useQuery({ queryKey: ['alerts', 'open'], queryFn: api.alerts.open, enabled: open });

  const acknowledge = useMutation({
    mutationFn: api.alerts.acknowledge,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['alerts'] }),
    onError: (error) => toast.error(errorMessage(error)),
  });

  useEffect(() => {
    if (!open) return;

    function onPointerDown(event: PointerEvent) {
      if (!containerRef.current?.contains(event.target as Node)) setOpen(false);
    }
    function onKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') setOpen(false);
    }

    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);
    return () => {
      document.removeEventListener('pointerdown', onPointerDown);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, [open]);

  const unacknowledged = countQuery.data?.unacknowledged ?? 0;
  const openCount = countQuery.data?.open ?? 0;

  return (
    <div ref={containerRef} className="relative">
      <button
        type="button"
        onClick={() => setOpen((value) => !value)}
        className="relative rounded-lg p-2 text-stone-600 hover:bg-stone-100"
        aria-label={`Alertas de stock: ${openCount} abiertas`}
        aria-expanded={open}
      >
        <Bell className="size-5" />
        {openCount > 0 && (
          <span
            className={cn(
              'absolute top-1 right-1 flex min-w-4 items-center justify-center rounded-full px-1 text-[10px] leading-4 font-semibold text-white',
              unacknowledged > 0 ? 'bg-red-600' : 'bg-stone-400',
            )}
          >
            {openCount}
          </span>
        )}
      </button>

      {open && (
        <div className="absolute right-0 z-50 mt-2 w-[min(22rem,calc(100vw-2rem))] overflow-hidden rounded-xl bg-white shadow-xl ring-1 ring-stone-200">
          <div className="flex items-center justify-between border-b border-stone-100 px-4 py-3">
            <p className="font-semibold text-stone-900">Alertas de stock</p>
            <a href="/admin/reportes?tab=low-stock" className="text-xs font-medium text-brand-700 hover:underline">
              Ver reporte
            </a>
          </div>
          <div className="max-h-96 overflow-y-auto">
            {alertsQuery.isLoading ? (
              <Spinner />
            ) : (alertsQuery.data ?? []).length === 0 ? (
              <p className="px-4 py-8 text-center text-sm text-stone-500">Todo el inventario está sobre el mínimo.</p>
            ) : (
              <ul className="divide-y divide-stone-100">
                {alertsQuery.data!.map((alert) => (
                  <li key={alert.id} className={cn('px-4 py-3', !alert.acknowledgedAt && 'bg-amber-50/50')}>
                    <p className="text-sm font-medium text-stone-900">{alert.productName}</p>
                    <p className="text-xs text-stone-600">
                      Stock {alert.currentStock} · mínimo {alert.minimumStock} · desde {dateTime(alert.triggeredAt)}
                    </p>
                    <div className="mt-2 flex gap-3 text-xs font-medium">
                      <a href={`/admin/compras/nueva?producto=${alert.productId}`} className="inline-flex items-center gap-1 text-brand-700 hover:underline">
                        <ShoppingBag className="size-3.5" /> Registrar compra
                      </a>
                      {!alert.acknowledgedAt ? (
                        <button type="button" onClick={() => acknowledge.mutate(alert.id)} className="inline-flex items-center gap-1 text-stone-600 hover:text-stone-900">
                          <Check className="size-3.5" /> Marcar como vista
                        </button>
                      ) : (
                        <span className="text-stone-400">Vista por {alert.acknowledgedByName}</span>
                      )}
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      )}
    </div>
  );
}

export default withProviders(AlertsBellContent);
