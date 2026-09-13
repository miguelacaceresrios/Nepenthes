import { AlertTriangle, CheckCircle2, Info, LoaderCircle, PackageOpen, XCircle } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '@/lib/cn';
import { dismissToast, useToasts, type ToastTone } from '@/lib/toast';

type Tone = 'neutral' | 'success' | 'warning' | 'danger' | 'info';

const BADGE_TONES: Record<Tone, string> = {
  neutral: 'bg-stone-100 text-stone-700 ring-stone-200',
  success: 'bg-emerald-50 text-emerald-800 ring-emerald-200',
  warning: 'bg-amber-50 text-amber-800 ring-amber-200',
  danger: 'bg-red-50 text-red-800 ring-red-200',
  info: 'bg-brand-50 text-brand-800 ring-brand-200',
};

export function Badge({ tone = 'neutral', children, className }: { tone?: Tone; children: ReactNode; className?: string }) {
  return (
    <span className={cn('inline-flex items-center gap-1 rounded-full px-2 py-0.5 text-xs font-medium ring-1 ring-inset whitespace-nowrap', BADGE_TONES[tone], className)}>
      {children}
    </span>
  );
}

export function StockBadge({ stock, minimum }: { stock: number; minimum: number }) {
  if (stock <= 0) {
    return (
      <Badge tone="danger">
        <XCircle className="size-3" aria-hidden /> Sin stock
      </Badge>
    );
  }

  if (stock <= minimum) {
    return (
      <Badge tone="warning">
        <AlertTriangle className="size-3" aria-hidden /> Bajo · {stock}
      </Badge>
    );
  }

  return <Badge tone="success">{stock} disp.</Badge>;
}

export function Spinner({ label = 'Cargando…', className }: { label?: string; className?: string }) {
  return (
    <div className={cn('flex items-center justify-center gap-2 py-10 text-sm text-stone-500', className)} role="status">
      <LoaderCircle className="size-5 animate-spin" aria-hidden />
      {label}
    </div>
  );
}

export function EmptyState({ title, description, action }: { title: string; description?: string; action?: ReactNode }) {
  return (
    <div className="flex flex-col items-center justify-center px-6 py-12 text-center">
      <PackageOpen className="size-10 text-stone-300" aria-hidden />
      <p className="mt-3 font-medium text-stone-800">{title}</p>
      {description && <p className="mt-1 max-w-sm text-sm text-stone-500">{description}</p>}
      {action && <div className="mt-4">{action}</div>}
    </div>
  );
}

export function Card({ children, className, title, actions }: { children: ReactNode; className?: string; title?: string; actions?: ReactNode }) {
  return (
    <section className={cn('rounded-xl bg-white shadow-xs ring-1 ring-stone-200', className)}>
      {(title || actions) && (
        <header className="flex flex-wrap items-center justify-between gap-2 border-b border-stone-100 px-4 py-3">
          {title && <h2 className="font-semibold text-stone-900">{title}</h2>}
          {actions}
        </header>
      )}
      {children}
    </section>
  );
}

interface StatCardProps {
  label: string;
  value: string;
  hint?: ReactNode;
  icon?: ReactNode;
}

export function StatCard({ label, value, hint, icon }: StatCardProps) {
  return (
    <div className="rounded-xl bg-white p-4 shadow-xs ring-1 ring-stone-200">
      <div className="flex items-center justify-between gap-2">
        <p className="text-sm text-stone-600">{label}</p>
        {icon && <span className="text-stone-400">{icon}</span>}
      </div>
      <p className="mt-1 text-2xl font-semibold tracking-tight text-stone-900">{value}</p>
      {hint && <div className="mt-1 text-xs text-stone-500">{hint}</div>}
    </div>
  );
}

const TOAST_STYLES: Record<ToastTone, { className: string; icon: ReactNode }> = {
  success: { className: 'ring-emerald-200', icon: <CheckCircle2 className="size-5 text-emerald-600" aria-hidden /> },
  error: { className: 'ring-red-200', icon: <XCircle className="size-5 text-red-600" aria-hidden /> },
  warning: { className: 'ring-amber-200', icon: <AlertTriangle className="size-5 text-amber-600" aria-hidden /> },
  info: { className: 'ring-brand-200', icon: <Info className="size-5 text-brand-600" aria-hidden /> },
};

export function Toaster() {
  const toasts = useToasts();

  return (
    <div className="pointer-events-none fixed inset-x-0 bottom-4 z-[60] flex flex-col items-center gap-2 px-4 sm:items-end sm:px-6" aria-live="polite">
      {toasts.map((item) => (
        <button
          key={item.id}
          type="button"
          onClick={() => dismissToast(item.id)}
          className={cn(
            'pointer-events-auto flex w-full max-w-sm items-start gap-3 rounded-xl bg-white px-4 py-3 text-left text-sm text-stone-800 shadow-lg ring-1',
            TOAST_STYLES[item.tone].className,
          )}
        >
          {TOAST_STYLES[item.tone].icon}
          <span className="flex-1">{item.message}</span>
        </button>
      ))}
    </div>
  );
}
