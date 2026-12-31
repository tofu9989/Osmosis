export default defineNuxtPlugin(() => {
  const { t, locale } = useI18n()
  useHead({ htmlAttrs: { lang: locale } })
  return { provide: { t } }
})
