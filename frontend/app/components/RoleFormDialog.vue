<script setup lang="ts">
const props = defineProps<{
  /** The role being edited, or null to create one. */
  role: Role | null
}>()
const emit = defineEmits<{ close: [] }>()

const auth = useAuthStore()
const roles = useRolesStore()

const name = ref(props.role?.name ?? '')
const selected = ref<Permission[]>([...(props.role?.permissions ?? [])])
const error = ref<ApiError | null>(null)
const saving = ref(false)
const dialog = useTemplateRef('dialog')

onMounted(() => dialog.value?.showModal())

// Managing something is useless without seeing it; the API enforces the same rule.
const impliedBy: Partial<Record<Permission, Permission>> = {
  'users.view': 'users.manage',
  'inventory.view': 'inventory.manage',
}
const isImplied = (permission: Permission) => {
  const source = impliedBy[permission]
  return !!source && selected.value.includes(source)
}
watch(selected, (permissions) => {
  const missing = (Object.keys(impliedBy) as Permission[]).filter(p => isImplied(p) && !permissions.includes(p))
  if (missing.length) {
    selected.value = [...permissions, ...missing]
  }
})
const isLocked = (permission: Permission) => !auth.can(permission) || isImplied(permission)

async function submit() {
  saving.value = true
  error.value = null
  try {
    await roles.saveRole(props.role?.id ?? null, { name: name.value, permissions: selected.value })
    emit('close')
  }
  catch (cause) {
    error.value = parseApiError(cause)
  }
  finally {
    saving.value = false
  }
}
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="role-form-title" @close="emit('close')">
    <h2 id="role-form-title" class="text-lg font-semibold">{{ $t(role ? 'Edit role' : 'New role') }}</h2>

    <form class="mt-4 space-y-4" @submit.prevent="submit">
      <p v-if="error" role="alert" class="alert">{{ $t(error.message) }}</p>

      <div>
        <label for="role-name" class="label">{{ $t('Name') }}</label>
        <input id="role-name" v-model="name" required maxlength="50" class="field">
        <p v-if="error?.fields.name" class="mt-1 text-sm text-red-600">{{ $t(error.fields.name) }}</p>
      </div>
      <fieldset class="space-y-2">
        <legend class="label">{{ $t('Permissions') }}</legend>
        <label
          v-for="(label, permission) in permissionLabels"
          :key="permission"
          class="flex items-center gap-2 text-sm text-slate-700"
        >
          <input
            v-model="selected"
            type="checkbox"
            :value="permission"
            :disabled="isLocked(permission)"
            class="size-4 accent-indigo-600"
          >
          {{ $t(label) }}
        </label>
        <p v-if="error?.fields.permissions" class="text-sm text-red-600">{{ $t(error.fields.permissions) }}</p>
      </fieldset>
      <p v-if="role" class="text-xs text-slate-500">{{ $t('Changes apply immediately to everyone with this role.') }}</p>

      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn btn-primary" :disabled="saving">{{ $t(saving ? 'Saving…' : 'Save') }}</button>
      </div>
    </form>
  </dialog>
</template>
