export const useAuthStore = defineStore('auth', () => {
  const request = useRequestFetch() as <T>(url: string, options?: object) => Promise<T>

  const user = ref<User | null>(null)
  const ready = ref(false)
  const isAdmin = computed(() => user.value?.role === 'Admin')

  /** Restores the session from the HttpOnly cookie. */
  async function load() {
    try {
      user.value = await request<User>('/api/auth/me')
    }
    catch (error) {
      if (getErrorStatus(error) !== 401) {
        throw error
      }
      user.value = null
    }
    ready.value = true
  }

  async function login(email: string, password: string) {
    user.value = await request<User>('/api/auth/login', { method: 'POST', body: { email, password } })
    ready.value = true
  }

  async function logout() {
    await request('/api/auth/logout', { method: 'POST' })
    user.value = null
  }

  return { user, ready, isAdmin, load, login, logout }
})
