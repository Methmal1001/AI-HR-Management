/**
 * Runs before every page: requires a signed-in user and hides pages the user's roles cannot use.
 * This is only for a good user experience; the API enforces the same rules (fallback policy + role policies).
 */
export default defineNuxtRouteMiddleware(async (to) => {
  const auth = useAuth()

  if (to.path === '/login') return

  if (!(await auth.ensure())) {
    return navigateTo({ path: '/login', query: to.fullPath !== '/' ? { redirect: to.fullPath } : undefined })
  }

  if (!auth.can(accessFor(to.path))) {
    const home = auth.homePath()
    if (home !== to.path) return navigateTo(home)
  }
})
