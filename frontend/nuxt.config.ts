import tailwindcss from '@tailwindcss/vite'

export default defineNuxtConfig({
  compatibilityDate: '2026-12-01',
  devtools: { enabled: true },
  modules: ['@pinia/nuxt'],
  css: ['~/assets/css/main.css'],
  vite: {
    plugins: [tailwindcss()],
  },
  runtimeConfig: {
    // Server-only; override with NUXT_API_BASE.
    apiBase: 'http://localhost:5214',
  },
  app: {
    head: {
      titleTemplate: '%s · Osmosis',
      htmlAttrs: { lang: 'en' },
    },
  },
})
