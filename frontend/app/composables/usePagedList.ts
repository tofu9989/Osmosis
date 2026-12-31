/** A filtered, paged list from the API. Changing a filter reloads from page 1; typing waits for a pause first. */
export async function usePagedList<T, F extends Record<string, unknown>>(url: string, initialFilters: F, pageSize = 20) {
  const api = useApi()
  const filters = reactive({ ...initialFilters }) as F
  const page = ref(1)

  const { data, error, status, refresh } = await useAsyncData(url, () => api<Paged<T>>(url, {
    query: {
      ...Object.fromEntries(Object.entries(filters).filter(([, value]) => value !== '' && value !== false)),
      page: page.value,
      pageSize,
    },
  }))

  let timer: ReturnType<typeof setTimeout> | undefined
  watch(filters, () => {
    clearTimeout(timer)
    timer = setTimeout(() => goTo(1), 250)
  })
  onScopeDispose(() => clearTimeout(timer))

  function goTo(target: number) {
    page.value = target
    return refresh()
  }

  /** Reloads after a change, stepping back when the current page no longer exists. */
  async function reload() {
    await refresh()
    if (page.value > pageCount.value) {
      await goTo(pageCount.value)
    }
  }

  const items = computed(() => data.value?.items ?? [])
  const total = computed(() => data.value?.total ?? 0)
  const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize)))
  const loading = computed(() => status.value === 'pending')
  const errorMessage = computed(() => error.value ? parseApiError(error.value).message : '')

  return { filters, page, items, total, pageCount, loading, errorMessage, goTo, reload }
}
