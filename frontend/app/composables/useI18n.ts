import th from '~/locales/th'

export type Locale = 'en' | 'th'
type Params = Record<string, string | number>

/** English text is the key, so API messages translate the same way and anything untranslated stays readable. */
export function translate(locale: Locale, text: string, params: Params = {}) {
  const message = (locale === 'th' && (th as Record<string, string>)[text]) || text
  return message.replace(/\{(\w+)\}/g, (placeholder, name: string) => String(params[name] ?? placeholder))
}

export function useI18n() {
  const cookie = useCookie<Locale | undefined>('locale', { maxAge: 60 * 60 * 24 * 365, sameSite: 'lax' })
  const language = useRequestHeader('accept-language')
  const locale = useState<Locale>('locale', () => {
    if (cookie.value === 'en' || cookie.value === 'th') {
      return cookie.value
    }
    return language?.toLowerCase().startsWith('th') ? 'th' : 'en'
  })

  function setLocale(value: Locale) {
    cookie.value = value
    locale.value = value
  }

  return { locale, setLocale, t: (text: string, params?: Params) => translate(locale.value, text, params) }
}
