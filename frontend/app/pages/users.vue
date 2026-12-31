<script setup lang="ts">
definePageMeta({ adminOnly: true })
useHead({ title: 'Users' })

const auth = useAuthStore()
const users = useUsersStore()

await useAsyncData('users', () => users.fetchUsers().then(() => true))

const editing = ref<User | null>(null)
const formOpen = ref(false)
const deleting = ref<User | null>(null)

function openForm(user: User | null) {
  editing.value = user
  formOpen.value = true
}

let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(() => users.search, () => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => users.fetchUsers(1), 300)
})
watch([() => users.role, () => users.status], () => users.fetchUsers(1))
onBeforeUnmount(() => clearTimeout(searchTimer))
</script>

<template>
  <div>
    <div class="flex flex-wrap items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-semibold">Users</h1>
        <p class="mt-1 text-sm text-slate-500">{{ users.total }} found</p>
      </div>
      <button type="button" class="btn btn-primary" @click="openForm(null)">New user</button>
    </div>

    <div class="mt-6 grid gap-3 sm:grid-cols-[1fr_auto_auto]">
      <input v-model="users.search" type="search" aria-label="Search" placeholder="Search name or email" class="field">
      <select v-model="users.role" aria-label="Role" class="field">
        <option value="">All roles</option>
        <option value="Admin">Admin</option>
        <option value="User">User</option>
      </select>
      <select v-model="users.status" aria-label="Status" class="field">
        <option value="">All statuses</option>
        <option value="active">Active</option>
        <option value="inactive">Inactive</option>
      </select>
    </div>

    <p v-if="users.error" role="alert" class="alert mt-4">{{ users.error }}</p>

    <div class="card mt-4 overflow-x-auto" :aria-busy="users.loading">
      <table class="w-full text-left text-sm" :class="{ 'opacity-60': users.loading }">
        <thead class="border-b border-slate-200 text-xs text-slate-500 uppercase">
          <tr>
            <th scope="col" class="px-5 py-3">User</th>
            <th scope="col" class="px-5 py-3">Role</th>
            <th scope="col" class="px-5 py-3">Status</th>
            <th scope="col" class="px-5 py-3">Last login</th>
            <th scope="col" class="px-5 py-3"><span class="sr-only">Actions</span></th>
          </tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          <tr v-for="user in users.items" :key="user.id">
            <td class="px-5 py-3">
              <p class="font-medium">{{ user.name }}</p>
              <p class="text-slate-500">{{ user.email }}</p>
            </td>
            <td class="px-5 py-3">
              <AppBadge :tone="user.role === 'Admin' ? 'indigo' : 'slate'">{{ user.role }}</AppBadge>
            </td>
            <td class="px-5 py-3">
              <AppBadge :tone="user.isActive ? 'green' : 'slate'">{{ user.isActive ? 'Active' : 'Inactive' }}</AppBadge>
            </td>
            <td class="px-5 py-3 whitespace-nowrap text-slate-500">
              <NuxtTime v-if="user.lastLoginAt" :datetime="user.lastLoginAt" date-style="medium" time-style="short" />
              <template v-else>Never</template>
            </td>
            <td class="px-5 py-3 text-right whitespace-nowrap">
              <button
                type="button"
                class="font-medium text-indigo-600 hover:underline"
                :aria-label="`Edit ${user.name}`"
                @click="openForm(user)"
              >
                Edit
              </button>
              <button
                v-if="user.id !== auth.user?.id"
                type="button"
                class="ml-4 font-medium text-red-600 hover:underline"
                :aria-label="`Delete ${user.name}`"
                @click="deleting = user"
              >
                Delete
              </button>
            </td>
          </tr>
          <tr v-if="!users.items.length && !users.loading && !users.error">
            <td colspan="5" class="px-5 py-10 text-center text-slate-500">No users match your filters.</td>
          </tr>
        </tbody>
      </table>
    </div>

    <nav aria-label="Pagination" class="mt-4 flex items-center justify-between text-sm text-slate-600">
      <button
        type="button"
        class="btn btn-secondary"
        :disabled="users.loading || users.page <= 1"
        @click="users.fetchUsers(users.page - 1)"
      >
        Previous
      </button>
      <span>Page {{ users.page }} of {{ users.pageCount }}</span>
      <button
        type="button"
        class="btn btn-secondary"
        :disabled="users.loading || users.page >= users.pageCount"
        @click="users.fetchUsers(users.page + 1)"
      >
        Next
      </button>
    </nav>

    <UserFormDialog v-if="formOpen" :user="editing" @close="formOpen = false" />
    <UserDeleteDialog v-if="deleting" :user="deleting" @close="deleting = null" />
  </div>
</template>
