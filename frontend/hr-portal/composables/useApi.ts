import type { ApiError } from '~/types/api'

/**
 * Typed wrapper around $fetch for the ASP.NET Core API.
 * The base URL comes from runtimeConfig.public.apiBase (NUXT_PUBLIC_API_BASE).
 */
export function useApi() {
  const config = useRuntimeConfig()
  const auth = useAuth()

  /** Session expired or signed out in another tab: back to the sign-in page. */
  async function handle(err: unknown): Promise<never> {
    const apiError = toApiError(err)
    if (apiError.status === 401) {
      auth.clear()
      const route = useRoute()
      if (route.path !== '/login') await navigateTo({ path: '/login', query: { redirect: route.fullPath } })
    }
    throw apiError
  }

  async function get<T>(path: string, query?: Record<string, unknown>): Promise<T> {
    try {
      return await $fetch<T>(path, {
        baseURL: config.public.apiBase as string,
        query: clean(query),
        credentials: 'include',
      })
    } catch (err: unknown) {
      return handle(err)
    }
  }

  async function post<T>(path: string, body?: object | null): Promise<T> {
    try {
      return await $fetch<T>(path, {
        baseURL: config.public.apiBase as string,
        method: 'POST',
        body,
        credentials: 'include',
      })
    } catch (err: unknown) {
      return handle(err)
    }
  }

  async function del(path: string): Promise<void> {
    try {
      await $fetch(path, {
        baseURL: config.public.apiBase as string,
        method: 'DELETE',
        credentials: 'include',
      })
    } catch (err: unknown) {
      return handle(err)
    }
  }

  return { get, post, del }
}

function clean(query?: Record<string, unknown>) {
  if (!query) return undefined
  return Object.fromEntries(Object.entries(query).filter(([, v]) => v !== undefined && v !== null && v !== ''))
}

export function toApiError(err: unknown): ApiError {
  const e = err as { statusCode?: number; status?: number; data?: { title?: string; detail?: string }; message?: string }
  const status = e?.statusCode ?? e?.status ?? 0
  if (status === 0 || status === 502 || status === 503 || status === 504) return { status, message: 'Cannot reach the HR API. Check that the backend is running.' }
  if (status === 401) return { status, message: 'Your session has ended. Please sign in again.' }
  if (status === 403) return { status, message: 'You do not have permission to view this information.' }
  if (status === 423) return { status, message: e?.data?.title || 'The account is temporarily locked. Try again later.' }
  if (status === 429) return { status, message: 'Too many requests. Please wait a moment and try again.' }
  return { status, message: e?.data?.detail || e?.data?.title || e?.message || 'Unexpected error.' }
}
