export type ToastKind = 'success' | 'error' | 'info'

export interface Toast {
  id: number
  kind: ToastKind
  message: string
}

let nextId = 1

export function useToast() {
  const toasts = useState<Toast[]>('toasts', () => [])

  function show(message: string, kind: ToastKind = 'info', timeoutMs = 4000) {
    const id = nextId++
    toasts.value.push({ id, kind, message })
    if (import.meta.client) setTimeout(() => dismiss(id), timeoutMs)
  }

  function dismiss(id: number) {
    toasts.value = toasts.value.filter((t) => t.id !== id)
  }

  return {
    toasts,
    dismiss,
    success: (m: string) => show(m, 'success'),
    error: (m: string) => show(m, 'error', 6000),
    info: (m: string) => show(m, 'info'),
  }
}
