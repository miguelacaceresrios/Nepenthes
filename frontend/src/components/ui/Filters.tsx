import { Search } from 'lucide-react';
import type { KeyboardEvent, ReactNode, Ref } from 'react';
import { cn } from '@/lib/cn';
import { addDays, startOfMonth } from '@/lib/format';
import { Input } from './Form';

export function Toolbar({ children, className }: { children: ReactNode; className?: string }) {
  return <div className={cn('flex flex-wrap items-end gap-3 border-b border-stone-100 p-4', className)}>{children}</div>;
}

export function FilterField({ label, children, className }: { label: string; children: ReactNode; className?: string }) {
  return (
    <label className={cn('flex min-w-36 flex-col gap-1 text-xs font-medium text-stone-600', className)}>
      {label}
      {children}
    </label>
  );
}

interface SearchInputProps {
  value: string;
  onChange: (value: string) => void;
  placeholder: string;
  className?: string;
  inputRef?: Ref<HTMLInputElement>;
  onKeyDown?: (event: KeyboardEvent<HTMLInputElement>) => void;
  autoFocus?: boolean;
}

export function SearchInput({ value, onChange, placeholder, className, inputRef, onKeyDown, autoFocus }: SearchInputProps) {
  return (
    <div className={cn('relative min-w-56 flex-1', className)}>
      <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-stone-400" aria-hidden />
      <Input
        ref={inputRef}
        type="search"
        value={value}
        onChange={(event) => onChange(event.target.value)}
        onKeyDown={onKeyDown}
        autoFocus={autoFocus}
        placeholder={placeholder}
        className="pl-9"
        aria-label={placeholder}
      />
    </div>
  );
}

export interface DateRange {
  from: string;
  to: string;
}

const PRESETS: Array<{ label: string; range: (today: string) => DateRange }> = [
  { label: 'Hoy', range: (today) => ({ from: today, to: today }) },
  { label: '7 días', range: (today) => ({ from: addDays(today, -6), to: today }) },
  { label: '30 días', range: (today) => ({ from: addDays(today, -29), to: today }) },
  { label: 'Este mes', range: (today) => ({ from: startOfMonth(today), to: today }) },
  { label: '90 días', range: (today) => ({ from: addDays(today, -89), to: today }) },
];

interface DateRangeFilterProps {
  value: DateRange;
  today: string;
  onChange: (range: DateRange) => void;
}

export function DateRangeFilter({ value, today, onChange }: DateRangeFilterProps) {
  return (
    <div className="flex flex-wrap items-end gap-3">
      <div className="flex flex-wrap gap-1 rounded-lg bg-stone-100 p-1" role="group" aria-label="Periodo">
        {PRESETS.map((preset) => {
          const range = preset.range(today);
          const selected = range.from === value.from && range.to === value.to;
          return (
            <button
              key={preset.label}
              type="button"
              onClick={() => onChange(range)}
              aria-pressed={selected}
              className={cn(
                'rounded-md px-3 py-1.5 text-sm font-medium transition-colors',
                selected ? 'bg-white text-stone-900 shadow-xs' : 'text-stone-600 hover:text-stone-900',
              )}
            >
              {preset.label}
            </button>
          );
        })}
      </div>
      <FilterField label="Desde" className="min-w-0">
        <Input type="date" value={value.from} max={value.to} onChange={(event) => event.target.value && onChange({ ...value, from: event.target.value })} />
      </FilterField>
      <FilterField label="Hasta" className="min-w-0">
        <Input type="date" value={value.to} min={value.from} max={today} onChange={(event) => event.target.value && onChange({ ...value, to: event.target.value })} />
      </FilterField>
    </div>
  );
}

interface TabsProps<T extends string> {
  tabs: Array<{ id: T; label: string }>;
  value: T;
  onChange: (value: T) => void;
}

export function Tabs<T extends string>({ tabs, value, onChange }: TabsProps<T>) {
  return (
    <div className="-mb-px flex gap-1 overflow-x-auto border-b border-stone-200" role="tablist">
      {tabs.map((tab) => (
        <button
          key={tab.id}
          type="button"
          role="tab"
          aria-selected={tab.id === value}
          onClick={() => onChange(tab.id)}
          className={cn(
            'border-b-2 px-4 py-2.5 text-sm font-medium whitespace-nowrap transition-colors',
            tab.id === value ? 'border-brand-600 text-brand-700' : 'border-transparent text-stone-600 hover:border-stone-300 hover:text-stone-900',
          )}
        >
          {tab.label}
        </button>
      ))}
    </div>
  );
}
