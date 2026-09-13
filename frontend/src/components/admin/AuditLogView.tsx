import { useQuery } from '@tanstack/react-query';
import { ChevronDown, ChevronRight } from 'lucide-react';
import { Fragment, useState } from 'react';
import { withProviders } from '@/components/providers/AppProviders';
import { Pagination } from '@/components/ui/DataTable';
import { Badge, Card, EmptyState, Spinner } from '@/components/ui/Display';
import { FilterField, Toolbar } from '@/components/ui/Filters';
import { Input, Select } from '@/components/ui/Form';
import { api, type AuditAction, type AuditLog } from '@/lib/api';
import { todayIn } from '@/lib/format';
import { useSettings } from '@/lib/hooks';
import { AUDIT_ACTION_LABELS } from '@/lib/labels';

const DANGER_ACTIONS: AuditAction[] = ['SaleVoided', 'PurchaseVoided', 'UserLockedOut', 'LoginFailed', 'UserDeactivated'];
const WARNING_ACTIONS: AuditAction[] = ['ProductPriceChanged', 'StockAdjusted', 'WasteRecorded', 'UserRoleChanged', 'PasswordReset'];

function toneFor(action: AuditAction) {
  if (DANGER_ACTIONS.includes(action)) return 'danger' as const;
  if (WARNING_ACTIONS.includes(action)) return 'warning' as const;
  return 'neutral' as const;
}

function prettyJson(value: string | null): string {
  if (!value) return '—';
  try {
    return JSON.stringify(JSON.parse(value), null, 2);
  } catch {
    return value;
  }
}

function AuditLogViewContent() {
  const { settings, dateTime } = useSettings();
  const [action, setAction] = useState<AuditAction | ''>('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [page, setPage] = useState(1);
  const [expandedId, setExpandedId] = useState<number | null>(null);

  const filters = { action: action || undefined, from: from || undefined, to: to || undefined, page, pageSize: 30 };
  const logsQuery = useQuery({ queryKey: ['audit', filters], queryFn: () => api.auditLogs.search(filters), placeholderData: (previous) => previous });
  const today = todayIn(settings.timeZoneId);
  const result = logsQuery.data;

  return (
    <Card>
      <Toolbar>
        <FilterField label="Acción" className="min-w-56">
          <Select value={action} onChange={(event) => { setAction(event.target.value as AuditAction | ''); setPage(1); }}>
            <option value="">Todas</option>
            {Object.entries(AUDIT_ACTION_LABELS).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </Select>
        </FilterField>
        <FilterField label="Desde">
          <Input type="date" value={from} max={to || today} onChange={(event) => { setFrom(event.target.value); setPage(1); }} />
        </FilterField>
        <FilterField label="Hasta">
          <Input type="date" value={to} min={from || undefined} max={today} onChange={(event) => { setTo(event.target.value); setPage(1); }} />
        </FilterField>
      </Toolbar>

      {logsQuery.isLoading ? (
        <Spinner />
      ) : !result || result.items.length === 0 ? (
        <EmptyState title="Sin registros de auditoría" description="Aquí aparecen anulaciones, cambios de precio, ajustes de stock y acciones sobre usuarios." />
      ) : (
        <div className="overflow-x-auto">
          <table className="min-w-full divide-y divide-stone-200 text-sm">
            <thead className="bg-stone-50 text-xs font-semibold tracking-wide text-stone-600 uppercase">
              <tr>
                <th className="w-8 px-2 py-2.5" />
                <th className="px-4 py-2.5 text-left">Fecha</th>
                <th className="px-4 py-2.5 text-left">Usuario</th>
                <th className="px-4 py-2.5 text-left">Acción</th>
                <th className="px-4 py-2.5 text-left">Registro</th>
                <th className="px-4 py-2.5 text-left">Motivo</th>
                <th className="px-4 py-2.5 text-left">IP</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-stone-100 bg-white">
              {result.items.map((log: AuditLog) => {
                const expanded = expandedId === log.id;
                const hasDetail = !!(log.oldValues || log.newValues);
                return (
                  <Fragment key={log.id}>
                    <tr className="hover:bg-stone-50/70">
                      <td className="px-2 py-2.5">
                        {hasDetail && (
                          <button type="button" onClick={() => setExpandedId(expanded ? null : log.id)} className="rounded p-1 text-stone-500 hover:bg-stone-100" aria-expanded={expanded} aria-label="Ver detalle">
                            {expanded ? <ChevronDown className="size-4" /> : <ChevronRight className="size-4" />}
                          </button>
                        )}
                      </td>
                      <td className="px-4 py-2.5 whitespace-nowrap">{dateTime(log.occurredAt)}</td>
                      <td className="px-4 py-2.5">{log.userName ?? '—'}</td>
                      <td className="px-4 py-2.5">
                        <Badge tone={toneFor(log.action)}>{AUDIT_ACTION_LABELS[log.action]}</Badge>
                      </td>
                      <td className="px-4 py-2.5 text-stone-600">
                        {log.entityType} #{log.entityId}
                      </td>
                      <td className="max-w-72 px-4 py-2.5 text-stone-700">{log.reason ?? '—'}</td>
                      <td className="px-4 py-2.5 text-xs text-stone-500">{log.ipAddress ?? '—'}</td>
                    </tr>
                    {expanded && (
                      <tr className="bg-stone-50">
                        <td />
                        <td colSpan={6} className="px-4 py-3">
                          <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                            <div>
                              <p className="mb-1 text-xs font-semibold text-stone-500 uppercase">Antes</p>
                              <pre className="overflow-x-auto rounded-lg bg-white p-3 text-xs text-stone-800 ring-1 ring-stone-200">{prettyJson(log.oldValues)}</pre>
                            </div>
                            <div>
                              <p className="mb-1 text-xs font-semibold text-stone-500 uppercase">Después</p>
                              <pre className="overflow-x-auto rounded-lg bg-white p-3 text-xs text-stone-800 ring-1 ring-stone-200">{prettyJson(log.newValues)}</pre>
                            </div>
                          </div>
                        </td>
                      </tr>
                    )}
                  </Fragment>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
      {result && <Pagination page={result.page} totalPages={result.totalPages} totalCount={result.totalCount} onPageChange={setPage} />}
    </Card>
  );
}

export default withProviders(AuditLogViewContent);
