import type { ApiError } from '~/types/api'

/**
 * Typed wrapper around $fetch for the ASP.NET Core API.
 * The base URL comes from runtimeConfig.public.apiBase (NUXT_PUBLIC_API_BASE).
 */
export function useApi() {
  const config = useRuntimeConfig()

  async function get<T>(path: string, query?: Record<string, unknown>): Promise<T> {
    try {
      return await $fetch<T>(path, {
        baseURL: config.public.apiBase as string,
        query: clean(query),
      })
    } catch (err: unknown) {
      throw toApiError(err)
    }
  }

  return { get }
}

function clean(query?: Record<string, unknown>) {
  if (!query) return undefined
  return Object.fromEntries(Object.entries(query).filter(([, v]) => v !== undefined && v !== null && v !== ''))
}

export function toApiError(err: unknown): ApiError {
  const e = err as { statusCode?: number; status?: number; data?: { title?: string; detail?: string }; message?: string }
  const status = e?.statusCode ?? e?.status ?? 0
  if (status === 0) return { status, message: 'Cannot reach the HR API. Check that the backend is running.' }
  if (status === 429) return { status, message: 'Too many requests. Please wait a moment and try again.' }
  return { status, message: e?.data?.detail || e?.data?.title || e?.message || 'Unexpected error.' }
}
