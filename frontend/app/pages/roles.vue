<script setup lang="ts">
definePageMeta({ permission: 'roles.manage' })
const { t } = useI18n()
useHead({ title: () => t('Roles') })

const auth = useAuthStore()
const roles = useRolesStore()

await useAsyncData('roles', () => roles.fetchRoles().then(() => true))

const editing = ref<Role | null>(null)
const formOpen = ref(false)
const deleting = ref<Role | null>(null)

const canEdit = (role: Role) => !role.isSystem && auth.holdsAll(role.permissions)

function openForm(role: Role | null) {
  editing.value = role
  formOpen.value = true
}
</script>

<template>
  <div>
    <div class="flex flex-wrap items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-semibold">{{ $t('Roles') }}</h1>
        <p class="mt-1 text-sm text-slate-500">{{ $t('Choose what each group of users can do') }}</p>
      </div>
      <button type="button" class="btn btn-primary" @click="openForm(null)">{{ $t('New role') }}</button>
    </div>

    <p v-if="roles.error" role="alert" class="alert mt-4">{{ $t(roles.error) }}</p>

    <div class="card mt-6 overflow-x-auto" :aria-busy="roles.loading">
      <table class="w-full text-left text-sm">
        <thead class="border-b border-slate-200 text-xs text-slate-500 uppercase">
          <tr>
            <th scope="col" class="px-5 py-3">{{ $t('Role') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Permissions') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Users') }}</th>
            <th scope="col" class="px-5 py-3"><span class="sr-only">{{ $t('Actions') }}</span></th>
          </tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          <tr v-for="role in roles.items" :key="role.id">
            <td class="px-5 py-3 font-medium">{{ role.name }}</td>
            <td class="px-5 py-3">
              <div class="flex flex-wrap gap-1">
                <AppBadge v-for="permission in role.permissions" :key="permission" tone="indigo">
                  {{ $t(permissionLabels[permission]) }}
                </AppBadge>
                <span v-if="!role.permissions.length" class="text-slate-500">{{ $t('None') }}</span>
              </div>
            </td>
            <td class="px-5 py-3 text-slate-500">{{ role.userCount }}</td>
            <td class="px-5 py-3 text-right whitespace-nowrap">
              <span v-if="role.isSystem" class="text-slate-500">{{ $t('Built in') }}</span>
              <template v-else-if="canEdit(role)">
                <button
                  type="button"
                  class="font-medium text-indigo-600 hover:underline"
                  :aria-label="$t('Edit {name}', { name: role.name })"
                  @click="openForm(role)"
                >
                  {{ $t('Edit') }}
                </button>
                <button
                  type="button"
                  class="ml-4 font-medium text-red-600 hover:underline disabled:text-slate-400 disabled:no-underline"
                  :aria-label="$t('Delete {name}', { name: role.name })"
                  :disabled="role.userCount > 0"
                  :title="role.userCount > 0 ? $t('Move its users to another role first') : undefined"
                  @click="deleting = role"
                >
                  {{ $t('Delete') }}
                </button>
              </template>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <RoleFormDialog v-if="formOpen" :role="editing" @close="formOpen = false" />
    <ConfirmDeleteDialog
      v-if="deleting"
      title="Delete role"
      :name="deleting.name"
      :action="() => roles.deleteRole(deleting!.id)"
      @close="deleting = null"
    />
  </div>
</template>
