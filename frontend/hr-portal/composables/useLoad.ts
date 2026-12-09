import type { Ref } from 'vue'
/** Loads data once on mount (and on demand) with loading / error state. */
export function useLoad<T>(fetcher: () => Promise<T>, options: { immediate?: boolean } = {}) {
  const data = ref<T | null>(null) as Ref<T | null>
  const loading = ref(false)
  const error = ref<string | null>(null)

  async function load() {
    loading.value = true
    error.value = null
    try {
      data.value = await fetcher()
    } catch (e) {
      error.value = (e as { message: string }).message
    } finally {
      loading.value = false
    }
  }

  if (options.immediate !== false) onMounted(load)
  return { data, loading, error, load }
}
