import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { useState, type ComponentType, type ReactNode } from 'react';
import { Toaster } from '@/components/ui/Display';
import { ApiError } from '@/lib/api/client';

function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: false,
        retry: (failureCount, error) => !(error instanceof ApiError && error.status < 500) && failureCount < 2,
      },
      mutations: { retry: false },
    },
  });
}

export function AppProviders({ children }: { children: ReactNode }) {
  const [queryClient] = useState(createQueryClient);

  return (
    <QueryClientProvider client={queryClient}>
      {children}
      <Toaster />
    </QueryClientProvider>
  );
}

/** Cada isla de Astro es una raíz React independiente; este envoltorio le da su propio proveedor de datos. */
export function withProviders<P extends object>(Component: ComponentType<P>) {
  function Island(props: P) {
    return (
      <AppProviders>
        <Component {...props} />
      </AppProviders>
    );
  }

  Island.displayName = `Island(${Component.displayName ?? Component.name})`;
  return Island;
}
