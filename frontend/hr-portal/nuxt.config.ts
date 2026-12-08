// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2026-12-01',
  devtools: { enabled: true },

  // Internal HR portal: render in the browser (SPA). All data comes from the authenticated .NET API.
  ssr: false,

  modules: ['@nuxtjs/tailwindcss'],

  tailwindcss: {
    cssPath: '~/assets/css/main.css',
  },

  typescript: {
    strict: true,
  },

  runtimeConfig: {
    public: {
      // Override with NUXT_PUBLIC_API_BASE (see .env.example). The browser only ever talks to the .NET API.
      apiBase: 'https://localhost:7180/api',
    },
  },

  app: {
    head: {
      title: 'HR Portal',
      htmlAttrs: { lang: 'en' },
      meta: [
        { name: 'viewport', content: 'width=device-width, initial-scale=1' },
        { name: 'description', content: 'AI-Powered HR Management System' },
      ],
    },
  },
})
