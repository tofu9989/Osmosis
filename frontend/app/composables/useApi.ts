type ApiOptions = {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE'
  query?: Record<string, unknown>
  body?: object
  headers?: Record<string, string>
}

/** Calls the API with the session cookie (also during SSR) and returns to login once the session ends. */
export function useApi() {
  const request = useRequestFetch() as <T>(url: string, options?: ApiOptions) => Promise<T>
  const auth = useAuthStore()
  const nuxtApp = useNuxtApp()

  return async <T>(url: string, options?: ApiOptions): Promise<T> => {
    try {
      return await request<T>(url, options)
    }
    catch (error) {
      const status = getErrorStatus(error)
      if (status === 401) {
        auth.user = null
        await nuxtApp.runWithContext(() => navigateTo('/login'))
      }
      else if (status === 403) {
        // Permissions may have changed since sign-in; refresh them so the UI matches.
        await auth.load().catch(() => {})
      }
      throw error
    }
  }
}
