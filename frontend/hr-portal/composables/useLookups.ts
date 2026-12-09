import type { Department } from '~/types/api'

/** Departments for filter drop-downs, loaded once per session. */
export function useDepartments() {
  const departments = useState<Department[]>('lookup-departments', () => [])
  const api = useApi()
  onMounted(async () => {
    if (departments.value.length) return
    try {
      departments.value = await api.get<Department[]>('/departments')
    } catch {
      /* filters are optional */
    }
  })
  return departments
}
