export const useDepartmentsStore = defineStore('departments', () => {
  const api = useApi()

  const items = ref<Department[]>([])
  const loading = ref(false)
  const error = ref('')

  async function fetchDepartments() {
    loading.value = true
    error.value = ''
    try {
      items.value = await api<Department[]>('/api/departments')
    }
    catch (cause) {
      error.value = parseApiError(cause).message
    }
    finally {
      loading.value = false
    }
  }

  async function saveDepartment(id: string | null, input: DepartmentInput) {
    await api(id ? `/api/departments/${id}` : '/api/departments', { method: id ? 'PUT' : 'POST', body: input })
    await fetchDepartments()
  }

  async function deleteDepartment(id: string) {
    await api(`/api/departments/${id}`, { method: 'DELETE' })
    await fetchDepartments()
  }

  return { items, loading, error, fetchDepartments, saveDepartment, deleteDepartment }
})
