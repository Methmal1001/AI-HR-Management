import type { AIUser, LoginRequest } from '~/types/ai'

/** Who may open a page. Mirrors the API policies in backend Authorization/Policies.cs. */
export type Access = 'any' | 'staff' | 'admin'

const STAFF_ROLES = ['System Administrator', 'HR Manager', 'HR Officer', 'HR Portal Operating Officer']

export function useAuth() {
  const user = useState<AIUser | null>('auth-user', () => null)
  const checked = useState<boolean>('auth-checked', () => false)
  const loading = useState<boolean>('auth-loading', () => false)
  const config = useRuntimeConfig()
  const baseURL = config.public.apiBase as string

  /** Loads the signed-in user from the session cookie. */
  async function me() {
    loading.value = true
    try {
      user.value = await $fetch<AIUser>('/auth/me', { baseURL, credentials: 'include' })
      return true
    } catch {
      user.value = null
      return false
    } finally {
      checked.value = true
      loading.value = false
    }
  }

  /** Asks the API once per page load; afterwards uses the cached user. */
  async function ensure() {
    if (user.value) return true
    if (checked.value) return false
    return me()
  }

  async function login(request: LoginRequest) {
    const result = await $fetch<AIUser>('/auth/login', {
      baseURL,
      method: 'POST',
      body: request,
      credentials: 'include',
    })
    user.value = result
    checked.value = true
    return result
  }

  async function logout() {
    try {
      await $fetch('/auth/logout', { baseURL, method: 'POST', credentials: 'include' })
    } finally {
      clear()
    }
  }

  /** Forget the user locally (session expired or signed out). */
  function clear() {
    user.value = null
    checked.value = true
  }

  function can(access: Access = 'any') {
    const roles = user.value?.roles ?? []
    if (access === 'admin') return roles.includes('System Administrator')
    if (access === 'staff') return roles.some((r) => STAFF_ROLES.includes(r))
    return user.value !== null
  }

  /** Landing page: the dashboard for HR staff, the AI assistant (self-service) for everyone else. */
  function homePath() {
    return can('staff') ? '/' : '/modules/ai-assistant'
  }

  return { user, loading, me, ensure, login, logout, clear, can, homePath }
}
