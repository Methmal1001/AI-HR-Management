import type { Config } from 'tailwindcss'

export default <Partial<Config>>{
  // Night mode: the 'dark' class on <html> (set by composables/useTheme.ts) switches the colours in assets/css/main.css.
  darkMode: 'class',
  theme: {
    extend: {
      colors: {
        brand: {
          50: '#eef6ff',
          100: '#d9eaff',
          200: '#bcdbff',
          300: '#8ec4ff',
          400: '#59a2ff',
          500: '#337dfc',
          600: '#1d5ef1',
          700: '#1549dd',
          800: '#183cb3',
          900: '#19378d',
          950: '#142356',
        },
      },
      fontFamily: {
        sans: ['Inter', 'Segoe UI', 'system-ui', 'sans-serif'],
      },
    },
  },
}
