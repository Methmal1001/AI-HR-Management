import type { Access } from '~/composables/useAuth'

export interface NavItem {
  label: string
  to: string
  /** Who sees the item; must match the API policy of the data it shows. Default 'staff'. */
  access?: Access
}

export interface NavGroup {
  title: string
  items: NavItem[]
}

/** All HR modules. */
export const navigation: NavGroup[] = [
  {
    title: 'Overview',
    items: [
      { label: 'HR Dashboard', to: '/' },
      { label: 'AI HR Assistant', to: '/modules/ai-assistant', access: 'any' },
    ],
  },
  {
    title: 'People',
    items: [
      { label: 'Employees', to: '/employees' },
      { label: 'Departments', to: '/departments' },
      { label: 'Designations', to: '/modules/designations' },
      { label: 'Employee Documents', to: '/modules/employee-documents' },
    ],
  },
  {
    title: 'Time & Attendance',
    items: [
      { label: 'Attendance', to: '/modules/attendance' },
      { label: 'Leave', to: '/modules/leave' },
      { label: 'Holidays', to: '/modules/holidays', access: 'any' },
      { label: 'Shifts', to: '/modules/shifts' },
    ],
  },
  {
    title: 'HR Operations',
    items: [
      { label: 'Payroll Information', to: '/modules/payroll' },
      { label: 'HR Policies', to: '/modules/hr-policies', access: 'any' },
      { label: 'Performance', to: '/modules/performance' },
      { label: 'Training', to: '/modules/training' },
      { label: 'Disciplinary Records', to: '/modules/disciplinary' },
      { label: 'HR Reports', to: '/modules/reports' },
    ],
  },
  {
    title: 'Administration',
    items: [
      { label: 'Users', to: '/modules/users', access: 'admin' },
      { label: 'Roles & Permissions', to: '/modules/roles', access: 'admin' },
      { label: 'Audit Logs', to: '/modules/audit-logs', access: 'admin' },
      { label: 'System Settings', to: '/modules/settings', access: 'admin' },
    ],
  },
]

const allItems = navigation.flatMap((g) => g.items)

/** Access needed for a route path (most specific nav item wins; unknown pages need HR staff). */
export function accessFor(path: string): Access {
  const match = allItems
    .filter((i) => (i.to === '/' ? path === '/' : path === i.to || path.startsWith(`${i.to}/`)))
    .sort((a, b) => b.to.length - a.to.length)[0]
  return match?.access ?? 'staff'
}

export function useNavigation() {
  const auth = useAuth()
  const visible = computed<NavGroup[]>(() =>
    navigation
      .map((g) => ({ ...g, items: g.items.filter((i) => auth.can(i.access ?? 'staff')) }))
      .filter((g) => g.items.length > 0),
  )
  const findBySlug = (slug: string) => allItems.find((i) => i.to === `/modules/${slug}`)
  return { navigation: visible, findBySlug }
}
