<script setup lang="ts">
definePageMeta({ permission: 'users.view' })
const { t } = useI18n()
useHead({ title: () => t('Users') })

const auth = useAuthStore()
const users = useUsersStore()
const roles = useRolesStore()
const departments = useDepartmentsStore()

await useAsyncData('users', () => Promise.all([users.fetchUsers(), roles.fetchRoles(), departments.fetchDepartments()]).then(() => true))

/** Department heads decide approvals, so the API only lets people who can do that too manage them. */
const canEdit = (user: User) => auth.can('users.manage')
  && auth.holdsAll(user.role.permissions)
  && (user.id === auth.user?.id || auth.can('approvals.manage') || !departments.items.some(d => d.headId === user.id))

const editing = ref<User | null>(null)
const formOpen = ref(false)
const importOpen = ref(false)
const deleting = ref<User | null>(null)
const resetting = ref<User | null>(null)

function openForm(user: User | null) {
  editing.value = user
  formOpen.value = true
}

const invited = ref<string | null>(null)
const invite = useSubmit(async () => {
  await users.inviteUser(invited.value!)
})
function sendInvite(user: User) {
  invited.value = user.id
  return invite.submit()
}

let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(() => users.search, () => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => users.fetchUsers(1), 300)
})
watch([() => users.roleId, () => users.departmentId, () => users.status], () => users.fetchUsers(1))
onBeforeUnmount(() => clearTimeout(searchTimer))
</script>

<template>
  <div>
    <div class="flex flex-wrap items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-semibold">{{ $t('Users') }}</h1>
        <p class="mt-1 text-sm text-slate-500">{{ $t('{count} found', { count: users.total }) }}</p>
      </div>
      <div class="flex flex-wrap gap-2">
        <a :href="users.exportUrl" download class="btn btn-secondary">{{ $t('Export CSV') }}</a>
        <template v-if="auth.can('users.manage')">
          <button type="button" class="btn btn-secondary" @click="importOpen = true">{{ $t('Import CSV') }}</button>
          <button type="button" class="btn btn-primary" @click="openForm(null)">{{ $t('New user') }}</button>
        </template>
      </div>
    </div>

    <div class="mt-6 grid gap-3 sm:grid-cols-[1fr_auto_auto_auto]">
      <input v-model="users.search" type="search" :aria-label="$t('Search')" :placeholder="$t('Search name or email')" class="field">
      <select v-model="users.roleId" :aria-label="$t('Role')" class="field">
        <option value="">{{ $t('All roles') }}</option>
        <option v-for="role in roles.items" :key="role.id" :value="role.id">{{ role.name }}</option>
      </select>
      <select v-model="users.departmentId" :aria-label="$t('Department')" class="field">
        <option value="">{{ $t('All departments') }}</option>
        <option v-for="department in departments.items" :key="department.id" :value="department.id">{{ department.name }}</option>
      </select>
      <select v-model="users.status" :aria-label="$t('Status')" class="field">
        <option value="">{{ $t('All statuses') }}</option>
        <option value="active">{{ $t('Active') }}</option>
        <option value="inactive">{{ $t('Inactive') }}</option>
      </select>
    </div>

    <p v-if="users.error || roles.error || departments.error" role="alert" class="alert mt-4">{{ $t(users.error || roles.error || departments.error) }}</p>

    <p v-if="invite.error" role="alert" class="alert mt-4">{{ $t(invite.error.message) }}</p>

    <div class="card mt-4 overflow-x-auto" :aria-busy="users.loading">
      <table class="w-full text-left text-sm" :class="{ 'opacity-60': users.loading }">
        <thead class="border-b border-slate-200 text-xs text-slate-500 uppercase">
          <tr>
            <th scope="col" class="px-5 py-3">{{ $t('User') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Role') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Department') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Status') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Last login') }}</th>
            <th scope="col" class="px-5 py-3"><span class="sr-only">{{ $t('Actions') }}</span></th>
          </tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          <tr v-for="user in users.items" :key="user.id">
            <td class="px-5 py-3">
              <p class="font-medium">{{ user.name }}</p>
              <p class="text-slate-500">{{ user.email }}</p>
            </td>
            <td class="px-5 py-3">
              <AppBadge tone="indigo">{{ user.role.name }}</AppBadge>
            </td>
            <td class="px-5 py-3">{{ user.department?.name ?? '—' }}</td>
            <td class="px-5 py-3">
              <AppBadge :tone="user.isActive ? 'green' : 'slate'">{{ $t(user.isActive ? 'Active' : 'Inactive') }}</AppBadge>
              <AppBadge v-if="!user.hasPassword" tone="slate" class="ml-1">{{ $t('Invited') }}</AppBadge>
              <AppBadge v-if="user.twoFactorEnabled" tone="indigo" class="ml-1">2FA</AppBadge>
            </td>
            <td class="px-5 py-3 whitespace-nowrap text-slate-500">
              <NuxtTime v-if="user.lastLoginAt" :locale="$t('en-US')" :datetime="user.lastLoginAt" date-style="medium" time-style="short" />
              <template v-else>{{ $t('Never') }}</template>
            </td>
            <td class="px-5 py-3 text-right whitespace-nowrap">
              <button
                v-if="canEdit(user) && user.isActive && !user.hasPassword"
                type="button"
                class="mr-4 font-medium text-indigo-600 hover:underline"
                :disabled="invite.saving"
                @click="sendInvite(user)"
              >
                {{ $t(invite.saved && invited === user.id ? 'Invite sent' : 'Resend invite') }}
              </button>
              <button
                v-if="canEdit(user) && user.twoFactorEnabled && user.id !== auth.user?.id"
                type="button"
                class="mr-4 font-medium text-indigo-600 hover:underline"
                @click="resetting = user"
              >
                {{ $t('Reset two-factor') }}
              </button>
              <button
                v-if="canEdit(user)"
                type="button"
                class="font-medium text-indigo-600 hover:underline"
                :aria-label="$t('Edit {name}', { name: user.name })"
                @click="openForm(user)"
              >
                {{ $t('Edit') }}
              </button>
              <button
                v-if="canEdit(user) && user.id !== auth.user?.id"
                type="button"
                class="ml-4 font-medium text-red-600 hover:underline"
                :aria-label="$t('Delete {name}', { name: user.name })"
                @click="deleting = user"
              >
                {{ $t('Delete') }}
              </button>
            </td>
          </tr>
          <tr v-if="!users.items.length && !users.loading && !users.error">
            <td colspan="6" class="px-5 py-10 text-center text-slate-500">{{ $t('No users match your filters.') }}</td>
          </tr>
        </tbody>
      </table>
    </div>

    <AppPagination :page="users.page" :page-count="users.pageCount" :disabled="users.loading" @change="users.fetchUsers" />

    <UserFormDialog v-if="formOpen" :user="editing" @close="formOpen = false" />
    <ConfirmDialog
      v-if="resetting"
      title="Reset two-factor"
      :name="resetting.name"
      message="This turns off their code and signs them out, so they can sign in with just their password."
      confirm-label="Reset two-factor"
      :action="() => users.resetTwoFactor(resetting!.id)"
      @close="resetting = null"
    />
    <UserImportDialog v-if="importOpen" @close="importOpen = false" />
    <ConfirmDialog
      v-if="deleting"
      title="Delete user"
      :name="`${deleting.name} (${deleting.email})`"
      :action="() => users.deleteUser(deleting!.id)"
      @close="deleting = null"
    />
  </div>
</template>
