<script setup lang="ts">
const { t } = useI18n()
useHead({ title: () => t('Dashboard') })

const auth = useAuthStore()
const api = useApi()

const { data: stats, error } = await useAsyncData(
  'dashboard',
  async () => (auth.can('dashboard.view') ? await api<DashboardStats>('/api/dashboard') : null),
)

const cards = computed(() => stats.value
  ? [
      { label: 'Total users', value: stats.value.totalUsers },
      { label: 'Active users', value: stats.value.activeUsers },
      { label: 'Administrators', value: stats.value.adminUsers },
      { label: 'New in last 30 days', value: stats.value.newUsersLast30Days },
    ]
  : [])
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">{{ $t('Dashboard') }}</h1>
    <p class="mt-1 text-sm text-slate-500">{{ $t('Welcome, {name}', { name: auth.user?.name ?? '' }) }}</p>

    <p v-if="error" role="alert" class="alert mt-6">{{ $t('Could not load the dashboard. Please try again.') }}</p>

    <template v-else-if="stats">
      <dl class="mt-6 grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <div v-for="card in cards" :key="card.label" class="card p-5">
          <dt class="text-sm text-slate-500">{{ $t(card.label) }}</dt>
          <dd class="mt-2 text-3xl font-semibold">{{ card.value }}</dd>
        </div>
      </dl>

      <div class="mt-6 grid gap-4 xl:grid-cols-2">
        <AppBarChart :title="$t('Sign-ins')" :points="stats.daily.map(day => ({ date: day.date, value: day.signIns }))" />
        <AppBarChart :title="$t('New users')" :points="stats.daily.map(day => ({ date: day.date, value: day.newUsers }))" />
      </div>

      <section class="card mt-6">
        <div class="flex items-center justify-between border-b border-slate-200 px-5 py-4">
          <h2 class="font-semibold">{{ $t('Recently added') }}</h2>
          <NuxtLink v-if="auth.can('users.view')" to="/users" class="text-sm font-medium text-indigo-600 hover:underline">{{ $t('Manage users') }}</NuxtLink>
        </div>
        <ul class="divide-y divide-slate-100">
          <li v-for="user in stats.recentUsers" :key="user.id" class="flex items-center justify-between gap-4 px-5 py-3">
            <div class="min-w-0">
              <p class="truncate text-sm font-medium">{{ user.name }}</p>
              <p class="truncate text-sm text-slate-500">{{ user.email }}</p>
            </div>
            <NuxtTime :locale="$t('en-US')" :datetime="user.createdAt" date-style="medium" class="shrink-0 text-sm text-slate-500" />
          </li>
        </ul>
      </section>
    </template>

    <section v-else-if="auth.user" class="card mt-6 max-w-md p-5">
      <h2 class="font-semibold">{{ $t('Your account') }}</h2>
      <p class="mt-3 text-sm text-slate-600">{{ auth.user.email }}</p>
      <div class="mt-3 flex gap-2">
        <AppBadge tone="indigo">{{ auth.user.role.name }}</AppBadge>
        <AppBadge tone="green">{{ $t('Active') }}</AppBadge>
      </div>
      <NuxtLink to="/profile" class="btn btn-secondary mt-4">{{ $t('Edit profile') }}</NuxtLink>
    </section>
  </div>
</template>
