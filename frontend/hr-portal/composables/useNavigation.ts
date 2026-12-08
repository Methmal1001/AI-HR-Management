export interface NavItem {
  label: string
  to: string
  ready?: boolean
}

export interface NavGroup {
  title: string
  items: NavItem[]
}

/** All 20 HR modules. Items without `ready` link to a "planned module" page until implemented. */
export const navigation: NavGroup[] = [
  {
    title: 'Overview',
    items: [
      { label: 'HR Dashboard', to: '/', ready: true },
      { label: 'AI HR Assistant', to: '/modules/ai-assistant' },
    ],
  },
  {
    title: 'People',
    items: [
      { label: 'Employees', to: '/employees', ready: true },
      { label: 'Departments', to: '/departments', ready: true },
      { label: 'Designations', to: '/modules/designations' },
      { label: 'Employee Documents', to: '/modules/employee-documents' },
    ],
  },
  {
    title: 'Time & Attendance',
    items: [
      { label: 'Attendance', to: '/modules/attendance' },
      { label: 'Leave', to: '/modules/leave' },
      { label: 'Holidays', to: '/modules/holidays' },
      { label: 'Shifts', to: '/modules/shifts' },
    ],
  },
  {
    title: 'HR Operations',
    items: [
      { label: 'Payroll Information', to: '/modules/payroll' },
      { label: 'HR Policies', to: '/modules/hr-policies' },
      { label: 'Performance', to: '/modules/performance' },
      { label: 'Training', to: '/modules/training' },
      { label: 'Disciplinary Records', to: '/modules/disciplinary' },
      { label: 'HR Reports', to: '/modules/reports' },
    ],
  },
  {
    title: 'Administration',
    items: [
      { label: 'Users', to: '/modules/users' },
      { label: 'Roles & Permissions', to: '/modules/roles' },
      { label: 'Audit Logs', to: '/modules/audit-logs' },
      { label: 'System Settings', to: '/modules/settings' },
    ],
  },
]

export function useNavigation() {
  const all = navigation.flatMap((g) => g.items)
  const findBySlug = (slug: string) => all.find((i) => i.to === `/modules/${slug}`)
  return { navigation, findBySlug }
}
