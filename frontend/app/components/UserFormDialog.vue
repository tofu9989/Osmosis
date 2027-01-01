<script setup lang="ts">
const props = defineProps<{
  /** The user being edited, or null to create one. */
  user: User | null
}>()
const emit = defineEmits<{ close: [] }>()

const auth = useAuthStore()
const users = useUsersStore()
const roles = useRolesStore()
const departments = useDepartmentsStore()

const form = reactive({
  name: props.user?.name ?? '',
  email: props.user?.email ?? '',
  roleId: props.user?.role.id ?? '',
  departmentId: props.user?.department?.id ?? '',
  isActive: props.user?.isActive ?? true,
  password: '',
})
const isSelf = computed(() => props.user?.id === auth.user?.id)
const roleOptions = computed(() => roles.items.filter(role => auth.holdsAll(role.permissions)))
const departmentOptions = computed(() => departments.items.filter(department =>
  department.headId !== auth.user?.id
  || isSelf.value
  || department.id === props.user?.department?.id
  || auth.can('approvals.manage')))
const error = ref<ApiError | null>(null)
const saving = ref(false)
const dialog = useTemplateRef('dialog')

onMounted(() => dialog.value?.showModal())

async function submit() {
  saving.value = true
  error.value = null
  const input: UserInput = { ...form, departmentId: form.departmentId || null, password: form.password || undefined }
  try {
    if (props.user) {
      await users.updateUser(props.user.id, input)
    }
    else {
      await users.createUser(input)
    }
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
  <dialog ref="dialog" class="dialog" aria-labelledby="user-form-title" @close="emit('close')">
    <h2 id="user-form-title" class="text-lg font-semibold">{{ $t(user ? 'Edit user' : 'New user') }}</h2>

    <form class="mt-4 space-y-4" @submit.prevent="submit">
      <p v-if="error" role="alert" class="alert">{{ $t(error.message) }}</p>

      <div>
        <label for="user-name" class="label">{{ $t('Name') }}</label>
        <input id="user-name" v-model="form.name" required maxlength="100" class="field">
        <p v-if="error?.fields.name" class="mt-1 text-sm text-red-600">{{ $t(error.fields.name) }}</p>
      </div>
      <div>
        <label for="user-email" class="label">{{ $t('Email') }}</label>
        <input id="user-email" v-model="form.email" type="email" required maxlength="254" class="field">
        <p v-if="error?.fields.email" class="mt-1 text-sm text-red-600">{{ $t(error.fields.email) }}</p>
      </div>
      <div>
        <label for="user-password" class="label">{{ $t(user ? 'New password (optional)' : 'Password (optional)') }}</label>
        <input
          id="user-password"
          v-model="form.password"
          type="password"
          autocomplete="new-password"
          minlength="8"
          maxlength="128"
          class="field"
        >
        <p v-if="error?.fields.password" class="mt-1 text-sm text-red-600">{{ $t(error.fields.password) }}</p>
        <p v-else class="mt-1 text-xs text-slate-500">
          {{ $t('At least 8 characters.') }} {{ $t(user ? 'Changing it signs the user out everywhere.' : 'Leave blank to email an invite instead.') }}
        </p>
      </div>
      <div>
        <label for="user-role" class="label">{{ $t('Role') }}</label>
        <select id="user-role" v-model="form.roleId" required :disabled="isSelf" class="field">
          <option value="" disabled>{{ $t('Select a role') }}</option>
          <option v-for="role in roleOptions" :key="role.id" :value="role.id">{{ role.name }}</option>
        </select>
        <p v-if="error?.fields.roleId" class="mt-1 text-sm text-red-600">{{ $t(error.fields.roleId) }}</p>
      </div>
      <div>
        <label for="user-department" class="label">{{ $t('Department') }}</label>
        <select id="user-department" v-model="form.departmentId" class="field">
          <option value="">{{ $t('No department') }}</option>
          <option v-for="department in departmentOptions" :key="department.id" :value="department.id">{{ department.name }}</option>
        </select>
        <p v-if="error?.fields.departmentId" class="mt-1 text-sm text-red-600">{{ $t(error.fields.departmentId) }}</p>
      </div>
      <label class="flex items-center gap-2 text-sm text-slate-700">
        <input v-model="form.isActive" type="checkbox" :disabled="isSelf" class="size-4 accent-indigo-600">
        {{ $t('Active') }}
      </label>
      <p v-if="isSelf" class="text-xs text-slate-500">{{ $t('You cannot change your own role or status.') }}</p>

      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn btn-primary" :disabled="saving">{{ $t(saving ? 'Saving…' : 'Save') }}</button>
      </div>
    </form>
  </dialog>
</template>
