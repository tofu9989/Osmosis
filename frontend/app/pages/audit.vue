<script setup lang="ts">
definePageMeta({ permission: 'audit.view' })
useHead({ title: 'Audit log' })

const PAGE_SIZE = 20
const actionLabels: Record<string, string> = {
  'auth.login': 'Signed in',
  'auth.login_failed': 'Sign-in failed',
  'profile.updated': 'Profile updated',
  'profile.password_changed': 'Password changed',
  'user.created': 'User created',
  'user.updated': 'User updated',
  'user.deleted': 'User deleted',
  'role.created': 'Role created',
  'role.updated': 'Role updated',
  'role.deleted': 'Role deleted',
}

const api = useApi()
const query = ref({ search: '', action: '', from: '', to: '', page: 1 })

/** Midnight in the viewer's time zone, optionally shifted by whole days. */
function startOfDay(date: string, addDays = 0) {
  if (!date) {
    return undefined
  }
  const day = new Date(`${date}T00:00`)
  day.setDate(day.getDate() + addDays)
  return day.toISOString()
}

const { data, error, status } = await useAsyncData('audit', () => {
  const { search, action, from, to, page } = query.value
  return api<Paged<AuditEntry>>('/api/audit', {
    query: {
      search: search.trim() || undefined,
      action: action || undefined,
      from: startOfDay(from),
      to: startOfDay(to, 1),
      page,
      pageSize: PAGE_SIZE,
    },
  })
}, { watch: [query] })

const pageCount = computed(() => Math.max(1, Math.ceil((data.value?.total ?? 0) / PAGE_SIZE)))

const filter = (change: Partial<typeof query.value>) => {
  query.value = { ...query.value, page: 1, ...change }
}
const valueOf = (event: Event) => (event.target as HTMLInputElement | HTMLSelectElement).value

let searchTimer: ReturnType<typeof setTimeout> | undefined
function onSearch(event: Event) {
  const search = valueOf(event)
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => filter({ search }), 300)
}
onBeforeUnmount(() => clearTimeout(searchTimer))
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">Audit log</h1>
    <p class="mt-1 text-sm text-slate-500">{{ data?.total ?? 0 }} events</p>

    <div class="mt-6 grid items-end gap-3 sm:grid-cols-2 xl:grid-cols-[1fr_auto_auto_auto]">
      <div>
        <label for="audit-search" class="label">Search</label>
        <input id="audit-search" type="search" placeholder="Person or target" class="field" @input="onSearch">
      </div>
      <div>
        <label for="audit-action" class="label">Action</label>
        <select id="audit-action" class="field" @change="filter({ action: valueOf($event) })">
          <option value="">All actions</option>
          <option v-for="(label, action) in actionLabels" :key="action" :value="action">{{ label }}</option>
        </select>
      </div>
      <div>
        <label for="audit-from" class="label">From</label>
        <input id="audit-from" type="date" :max="query.to" class="field" @change="filter({ from: valueOf($event) })">
      </div>
      <div>
        <label for="audit-to" class="label">To</label>
        <input id="audit-to" type="date" :min="query.from" class="field" @change="filter({ to: valueOf($event) })">
      </div>
    </div>

    <p v-if="error" role="alert" class="alert mt-4">{{ parseApiError(error).message }}</p>

    <div class="card mt-4 overflow-x-auto" :aria-busy="status === 'pending'">
      <table class="w-full text-left text-sm" :class="{ 'opacity-60': status === 'pending' }">
        <thead class="border-b border-slate-200 text-xs text-slate-500 uppercase">
          <tr>
            <th scope="col" class="px-5 py-3">Time</th>
            <th scope="col" class="px-5 py-3">Action</th>
            <th scope="col" class="px-5 py-3">By</th>
            <th scope="col" class="px-5 py-3">Target</th>
            <th scope="col" class="px-5 py-3">IP address</th>
          </tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          <tr v-for="entry in data?.items" :key="entry.id">
            <td class="px-5 py-3 whitespace-nowrap text-slate-500">
              <NuxtTime :datetime="entry.at" date-style="medium" time-style="medium" />
            </td>
            <td class="px-5 py-3 whitespace-nowrap">
              <AppBadge tone="slate">{{ actionLabels[entry.action] ?? entry.action }}</AppBadge>
            </td>
            <td class="px-5 py-3">{{ entry.actorEmail ?? '—' }}</td>
            <td class="px-5 py-3">
              <p>{{ entry.target }}</p>
              <p v-if="entry.details" class="text-xs break-words text-slate-500">{{ entry.details }}</p>
            </td>
            <td class="px-5 py-3 text-slate-500">{{ entry.ipAddress ?? '—' }}</td>
          </tr>
          <tr v-if="data && !data.items.length">
            <td colspan="5" class="px-5 py-10 text-center text-slate-500">No events match your filters.</td>
          </tr>
        </tbody>
      </table>
    </div>

    <AppPagination
      :page="query.page"
      :page-count="pageCount"
      :disabled="status === 'pending'"
      @change="page => filter({ page })"
    />
  </div>
</template>
