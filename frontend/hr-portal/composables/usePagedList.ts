import type { Ref } from 'vue'
import type { PagedResult } from '~/types/api'

interface Options {
  pageSize?: number
  sortBy?: string
  sortDir?: 'asc' | 'desc'
  /** Skip the automatic first load (call load() yourself, e.g. after reading defaults). */
  manual?: boolean
}

/**
 * Loads one page of a paged API list and reloads when filters, sorting or the page change.
 * `filters` is a reactive object; every non-empty value is sent as a query parameter.
 */
export function usePagedList<T>(path: string | (() => string), filters: Record<string, unknown>, options: Options = {}) {
  const api = useApi()
  const toast = useToast()

  const page = ref(1)
  const pageSize = options.pageSize ?? 15
  const sortBy = ref(options.sortBy ?? '')
  const sortDir = ref<'asc' | 'desc'>(options.sortDir ?? 'asc')
  const result = ref<PagedResult<T> | null>(null) as Ref<PagedResult<T> | null>
  const loading = ref(false)
  const error = ref<string | null>(null)
  let requestId = 0

  async function load() {
    const id = ++requestId
    loading.value = true
    error.value = null
    try {
      const data = await api.get<PagedResult<T>>(typeof path === 'function' ? path() : path, {
        ...toRaw(filters),
        page: page.value,
        pageSize,
        sortBy: sortBy.value,
        sortDir: sortDir.value,
      })
      if (id === requestId) result.value = data // ignore responses that arrive out of order
    } catch (e) {
      if (id !== requestId) return
      error.value = (e as { message: string }).message
      toast.error(error.value)
    } finally {
      if (id === requestId) loading.value = false
    }
  }

  function sort(column: string) {
    if (sortBy.value === column) sortDir.value = sortDir.value === 'asc' ? 'desc' : 'asc'
    else {
      sortBy.value = column
      sortDir.value = 'asc'
    }
    page.value = 1
    load()
  }

  function goTo(p: number) {
    page.value = p
    load()
  }

  let timer: ReturnType<typeof setTimeout> | undefined
  watch(
    () => ({ ...filters }),
    () => {
      clearTimeout(timer)
      timer = setTimeout(() => {
        page.value = 1
        load()
      }, 250)
    },
  )

  if (!options.manual) onMounted(load)
  onBeforeUnmount(() => clearTimeout(timer))

  return { result, loading, error, page, sortBy, sortDir, load, sort, goTo }
}
