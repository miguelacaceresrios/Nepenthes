import { ChevronLeft, ChevronRight } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '@/lib/cn';
import { formatNumber } from '@/lib/format';
import { Button } from './Button';
import { EmptyState, Spinner } from './Display';

export interface Column<T> {
  header: string;
  cell: (row: T) => ReactNode;
  align?: 'left' | 'right' | 'center';
  className?: string;
}

interface DataTableProps<T> {
  columns: Column<T>[];
  rows: T[] | undefined;
  rowKey: (row: T) => string | number;
  loading?: boolean;
  emptyTitle?: string;
  emptyDescription?: string;
  rowClassName?: (row: T) => string | undefined;
}

const ALIGN = { left: 'text-left', right: 'text-right', center: 'text-center' };

export function DataTable<T>({ columns, rows, rowKey, loading, emptyTitle = 'Sin resultados', emptyDescription, rowClassName }: DataTableProps<T>) {
  if (loading && !rows) return <Spinner />;
  if (!rows || rows.length === 0) return <EmptyState title={emptyTitle} description={emptyDescription} />;

  return (
    <div className={cn('overflow-x-auto', loading && 'opacity-60 transition-opacity')}>
      <table className="min-w-full divide-y divide-stone-200 text-sm">
        <thead className="bg-stone-50">
          <tr>
            {columns.map((column) => (
              <th
                key={column.header}
                scope="col"
                className={cn('px-4 py-2.5 text-xs font-semibold tracking-wide text-stone-600 uppercase whitespace-nowrap', ALIGN[column.align ?? 'left'], column.className)}
              >
                {column.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-stone-100 bg-white">
          {rows.map((row) => (
            <tr key={rowKey(row)} className={cn('hover:bg-stone-50/70', rowClassName?.(row))}>
              {columns.map((column) => (
                <td key={column.header} className={cn('px-4 py-2.5 align-middle', ALIGN[column.align ?? 'left'], column.align === 'right' && 'tabular', column.className)}>
                  {column.cell(row)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

interface PaginationProps {
  page: number;
  totalPages?: number;
  totalCount: number;
  onPageChange: (page: number) => void;
}

export function Pagination({ page, totalPages = 1, totalCount, onPageChange }: PaginationProps) {
  if (totalCount === 0) return null;

  return (
    <div className="flex items-center justify-between gap-3 border-t border-stone-100 px-4 py-3 text-sm text-stone-600">
      <span>
        {formatNumber(totalCount)} {totalCount === 1 ? 'registro' : 'registros'}
      </span>
      <div className="flex items-center gap-2">
        <Button variant="secondary" size="sm" onClick={() => onPageChange(page - 1)} disabled={page <= 1} aria-label="Página anterior" icon={<ChevronLeft className="size-4" />} />
        <span className="tabular">
          {page} / {Math.max(totalPages, 1)}
        </span>
        <Button variant="secondary" size="sm" onClick={() => onPageChange(page + 1)} disabled={page >= totalPages} aria-label="Página siguiente" icon={<ChevronRight className="size-4" />} />
      </div>
    </div>
  );
}
