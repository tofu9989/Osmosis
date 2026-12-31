export const useUsersStore = defineStore('users', () => {
  const api = useApi()
  const auth = useAuthStore()

  const items = ref<User[]>([])
  const total = ref(0)
  const page = ref(1)
  const pageSize = ref(10)
  const search = ref('')
  const roleId = ref('')
  const departmentId = ref('')
  const status = ref<'' | 'active' | 'inactive'>('')
  const loading = ref(false)
  const error = ref('')
  const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))

  const filters = computed(() => ({
    search: search.value.trim() || undefined,
    roleId: roleId.value || undefined,
    departmentId: departmentId.value || undefined,
    isActive: status.value ? status.value === 'active' : undefined,
  }))
  const exportUrl = computed(() => {
    const query = Object.entries(filters.value).filter(([, value]) => value !== undefined).map(([key, value]) => [key, String(value)])
    return `/api/users/export?${new URLSearchParams(query)}`
  })

  let latestRequest = 0

  async function fetchUsers(targetPage = page.value) {
    const requestId = ++latestRequest
    loading.value = true
    error.value = ''
    try {
      const result = await api<Paged<User>>('/api/users', {
        query: { page: targetPage, pageSize: pageSize.value, ...filters.value },
      })
      // A slower response to an older search must not overwrite newer results.
      if (requestId !== latestRequest) {
        return
      }
      items.value = result.items
      total.value = result.total
      page.value = result.page
    }
    catch (cause) {
      if (requestId === latestRequest) {
        error.value = parseApiError(cause).message
      }
    }
    finally {
      if (requestId === latestRequest) {
        loading.value = false
      }
    }
  }

  async function createUser(input: UserInput) {
    await api<User>('/api/users', { method: 'POST', body: input })
    await fetchUsers(1)
  }

  async function updateUser(id: string, input: UserInput) {
    const updated = await api<User>(`/api/users/${id}`, { method: 'PUT', body: input })
    if (auth.user?.id === id) {
      auth.user = updated
    }
    await fetchUsers()
  }

  async function deleteUser(id: string) {
    await api(`/api/users/${id}`, { method: 'DELETE' })
    const wasLastOnPage = items.value.length === 1 && page.value > 1
    await fetchUsers(wasLastOnPage ? page.value - 1 : page.value)
  }

  const inviteUser = (id: string) => api(`/api/users/${id}/invite`, { method: 'POST' })

  async function resetTwoFactor(id: string) {
    await api(`/api/users/${id}/reset-two-factor`, { method: 'POST' })
    await fetchUsers()
  }

  async function importUsers(file: File) {
    const result = await api<{ imported: number }>('/api/users/import', {
      method: 'POST',
      body: file,
      headers: { 'content-type': 'text/csv' },
    })
    await fetchUsers(1)
    return result
  }

  return {
    items, total, page, pageSize, pageCount, search, roleId, departmentId, status, loading, error,
    fetchUsers, createUser, updateUser, deleteUser, inviteUser, resetTwoFactor, importUsers, exportUrl,
  }
})
