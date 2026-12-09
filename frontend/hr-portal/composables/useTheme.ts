export type Theme = 'light' | 'dark'

const STORAGE_KEY = 'hr-portal-theme'

/**
 * Day / night mode. The choice is saved in the browser; without a saved choice the Windows / browser setting is used.
 * The inline script in nuxt.config.ts applies the same rule before the page is drawn, so there is no white flash.
 */
export function useTheme() {
  const theme = useState<Theme>('theme', () => {
    if (import.meta.server) return 'light'
    return document.documentElement.classList.contains('dark') ? 'dark' : 'light'
  })

  function apply(value: Theme) {
    theme.value = value
    document.documentElement.classList.toggle('dark', value === 'dark')
    try {
      localStorage.setItem(STORAGE_KEY, value)
    } catch {
      // storage blocked (private mode): the choice lasts until the tab is closed
    }
  }

  const toggle = () => apply(theme.value === 'dark' ? 'light' : 'dark')

  return { theme, toggle, apply }
}

