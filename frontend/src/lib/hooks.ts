import { useQuery } from '@tanstack/react-query';
import { useCallback, useEffect, useState } from 'react';
import { api, type BusinessSettings } from '@/lib/api';
import { formatDateTime, formatMoney } from '@/lib/format';

const FALLBACK_SETTINGS: BusinessSettings = {
  businessName: 'Gimnasio',
  taxId: null,
  address: null,
  phone: null,
  currencyCode: 'COP',
  currencyDecimals: 0,
  timeZoneId: 'America/Bogota',
  ticketFooter: null,
  updatedAt: null,
};

export function useSettings() {
  const query = useQuery({ queryKey: ['settings'], queryFn: api.settings.get, staleTime: Infinity });
  const settings = query.data ?? FALLBACK_SETTINGS;

  const money = useCallback((value: number) => formatMoney(value, settings), [settings]);
  const dateTime = useCallback((iso: string) => formatDateTime(iso, settings.timeZoneId), [settings]);

  return { settings, money, dateTime, isLoading: query.isLoading };
}

export function useDebouncedValue<T>(value: T, delayMs = 300): T {
  const [debounced, setDebounced] = useState(value);

  useEffect(() => {
    const timeout = window.setTimeout(() => setDebounced(value), delayMs);
    return () => window.clearTimeout(timeout);
  }, [value, delayMs]);

  return debounced;
}
