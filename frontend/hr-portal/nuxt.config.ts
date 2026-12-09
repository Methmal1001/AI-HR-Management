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
      // The browser calls /api on the portal's own origin, so the HttpOnly sign-in cookie is first-party
      // (no third-party-cookie blocking, SameSite=Lax works). In development the Nuxt dev server forwards
      // /api to the .NET API (nitro.devProxy below); in production a reverse proxy (IIS / nginx) does the same.
      // Override with NUXT_PUBLIC_API_BASE only if the API is served from the same site.
      apiBase: '/api',
    },
  },

  nitro: {
    devProxy: {
      '/api': {
        // The .NET API (https launch profile). Change here if the API runs elsewhere.
        target: 'https://localhost:7180/api',
        changeOrigin: true,
        // Development only: the ASP.NET Core dev certificate is self-signed for Node.js.
        secure: false,
      },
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
      // Day / night mode before the first paint (no white flash). Same rule as composables/useTheme.ts:
      // saved choice ('hr-portal-theme'), otherwise the system setting.
      script: [
        {
          innerHTML:
            "(function(){try{var t=localStorage.getItem('hr-portal-theme');" +
            "if(t!=='light'&&t!=='dark'){t=window.matchMedia('(prefers-color-scheme: dark)').matches?'dark':'light'}" +
            "if(t==='dark')document.documentElement.classList.add('dark')}catch(e){}})()",
          tagPosition: 'head',
        },
      ],
    },
  },
})
