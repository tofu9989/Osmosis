<script setup lang="ts">
const auth = useAuthStore()

const links = computed(() => [
  { to: '/', label: 'Dashboard', visible: true },
  { to: '/users', label: 'Users', visible: auth.can('users.view') },
  { to: '/roles', label: 'Roles', visible: auth.can('roles.manage') },
  { to: '/audit', label: 'Audit log', visible: auth.can('audit.view') },
].filter(link => link.visible))

async function logout() {
  await auth.logout()
  await navigateTo('/login')
}
</script>

<template>
  <div class="min-h-screen bg-slate-50 text-slate-900 md:flex">
    <aside class="flex flex-col bg-slate-900 text-slate-300 md:sticky md:top-0 md:h-screen md:w-60">
      <p class="px-6 pt-5 text-lg font-semibold text-white">Osmosis</p>
      <nav aria-label="Main" class="flex flex-wrap gap-1 p-3 md:flex-1 md:flex-col">
        <NuxtLink
          v-for="link in links"
          :key="link.to"
          :to="link.to"
          class="rounded-lg px-3 py-2 text-sm font-medium hover:bg-slate-800 hover:text-white"
          active-class="bg-slate-800 text-white"
        >
          {{ link.label }}
        </NuxtLink>
      </nav>
      <div class="flex items-center justify-between gap-3 border-t border-slate-800 px-6 py-4">
        <NuxtLink to="/profile" class="min-w-0 text-sm hover:underline" aria-label="My profile">
          <p class="truncate font-medium text-white">{{ auth.user?.name }}</p>
          <p class="truncate text-xs text-slate-400">{{ auth.user?.email }}</p>
        </NuxtLink>
        <button type="button" class="shrink-0 text-sm hover:text-white" @click="logout">Log out</button>
      </div>
    </aside>
    <main class="min-w-0 flex-1 p-4 md:p-8">
      <slot />
    </main>
  </div>
</template>
