import tailwindcss from '@tailwindcss/vite'

export default defineNuxtConfig({
  compatibilityDate: '2026-12-01',
  devtools: { enabled: true },
  modules: ['@pinia/nuxt', '@nuxtjs/color-mode'],
  colorMode: { classSuffix: '' },
  css: ['~/assets/css/main.css'],
  vite: {
    plugins: [tailwindcss()],
  },
  runtimeConfig: {
    // Server-only; override with NUXT_API_BASE.
    apiBase: 'http://localhost:5214',
  },
  $production: {
    routeRules: {
      '/**': {
        headers: {
          // Browsers ignore this over plain HTTP, so trying the production build on localhost still works.
          'strict-transport-security': 'max-age=31536000',
          'x-content-type-options': 'nosniff',
        },
      },
    },
  },
  app: {
    head: {
      titleTemplate: '%s · Osmosis',
    },
  },
})
