export const useRolesStore = defineStore('roles', () => {
  const api = useApi()
  const auth = useAuthStore()

  const items = ref<Role[]>([])
  const loading = ref(false)
  const error = ref('')

  async function fetchRoles() {
    loading.value = true
    error.value = ''
    try {
      items.value = await api<Role[]>('/api/roles')
    }
    catch (cause) {
      error.value = parseApiError(cause).message
    }
    finally {
      loading.value = false
    }
  }

  async function saveRole(id: string | null, input: RoleInput) {
    await api<Role>(id ? `/api/roles/${id}` : '/api/roles', { method: id ? 'PUT' : 'POST', body: input })
    if (id && id === auth.user?.role.id) {
      await auth.load()
    }
    await fetchRoles()
  }

  async function deleteRole(id: string) {
    await api(`/api/roles/${id}`, { method: 'DELETE' })
    await fetchRoles()
  }

  return { items, loading, error, fetchRoles, saveRole, deleteRole }
})
