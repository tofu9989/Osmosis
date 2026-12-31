export const useAuthStore = defineStore('auth', () => {
  const request = useRequestFetch() as <T>(url: string, options?: object) => Promise<T>

  const user = ref<User | null>(null)
  const ready = ref(false)

  const can = (permission: Permission) => user.value?.role.permissions.includes(permission) ?? false

  /** The API rejects managing users or roles that hold permissions the current user lacks. */
  const holdsAll = (permissions: Permission[]) => permissions.every(can)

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

  async function login(email: string, password: string, code?: string) {
    user.value = await request<User>('/api/auth/login', { method: 'POST', body: { email, password, code } })
    ready.value = true
  }

  async function logout() {
    await request('/api/auth/logout', { method: 'POST' })
    user.value = null
  }

  return { user, ready, can, holdsAll, load, login, logout }
})
