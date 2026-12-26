import { QueryClient } from '@tanstack/react-query'
import { ApiError } from './api'

/**
 * A 401 already tears the session down (see `UNAUTHORIZED_EVENT`), so retrying it would redirect again. Any 4xx is a
 * statement about the request, not a transient failure; only 5xx and network errors are worth another attempt.
 */
export function shouldRetry(failureCount: number, error: unknown): boolean {
  if (error instanceof ApiError && error.status >= 400 && error.status < 500) return false
  return failureCount < 2
}

export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: shouldRetry,
        staleTime: 15_000,
        gcTime: 5 * 60_000,
        refetchOnWindowFocus: false,
      },
      mutations: { retry: false },
    },
  })
}
