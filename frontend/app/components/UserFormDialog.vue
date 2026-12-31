<script setup lang="ts">
const props = defineProps<{
  /** The user being edited, or null to create one. */
  user: User | null
}>()
const emit = defineEmits<{ close: [] }>()

const auth = useAuthStore()
const users = useUsersStore()
const roles = useRolesStore()

const form = reactive({
  name: props.user?.name ?? '',
  email: props.user?.email ?? '',
  roleId: props.user?.role.id ?? '',
  isActive: props.user?.isActive ?? true,
  password: '',
})
const isSelf = computed(() => props.user?.id === auth.user?.id)
const roleOptions = computed(() => roles.items.filter(role => auth.holdsAll(role.permissions)))
const error = ref<ApiError | null>(null)
const saving = ref(false)
const dialog = useTemplateRef('dialog')

onMounted(() => dialog.value?.showModal())

async function submit() {
  saving.value = true
  error.value = null
  const input: UserInput = { ...form, password: form.password || undefined }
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
    <h2 id="user-form-title" class="text-lg font-semibold">{{ user ? 'Edit user' : 'New user' }}</h2>

    <form class="mt-4 space-y-4" @submit.prevent="submit">
      <p v-if="error" role="alert" class="alert">{{ error.message }}</p>

      <div>
        <label for="user-name" class="label">Name</label>
        <input id="user-name" v-model="form.name" required maxlength="100" class="field">
        <p v-if="error?.fields.name" class="mt-1 text-sm text-red-600">{{ error.fields.name }}</p>
      </div>
      <div>
        <label for="user-email" class="label">Email</label>
        <input id="user-email" v-model="form.email" type="email" required maxlength="254" class="field">
        <p v-if="error?.fields.email" class="mt-1 text-sm text-red-600">{{ error.fields.email }}</p>
      </div>
      <div>
        <label for="user-password" class="label">{{ user ? 'New password (optional)' : 'Password' }}</label>
        <input
          id="user-password"
          v-model="form.password"
          type="password"
          autocomplete="new-password"
          :required="!user"
          minlength="8"
          maxlength="128"
          class="field"
        >
        <p v-if="error?.fields.password" class="mt-1 text-sm text-red-600">{{ error.fields.password }}</p>
        <p v-else class="mt-1 text-xs text-slate-500">
          At least 8 characters.{{ user ? ' Changing it signs the user out everywhere.' : '' }}
        </p>
      </div>
      <div>
        <label for="user-role" class="label">Role</label>
        <select id="user-role" v-model="form.roleId" required :disabled="isSelf" class="field">
          <option value="" disabled>Select a role</option>
          <option v-for="role in roleOptions" :key="role.id" :value="role.id">{{ role.name }}</option>
        </select>
        <p v-if="error?.fields.roleId" class="mt-1 text-sm text-red-600">{{ error.fields.roleId }}</p>
      </div>
      <label class="flex items-center gap-2 text-sm text-slate-700">
        <input v-model="form.isActive" type="checkbox" :disabled="isSelf" class="size-4 accent-indigo-600">
        Active
      </label>
      <p v-if="isSelf" class="text-xs text-slate-500">You cannot change your own role or status.</p>

      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">Cancel</button>
        <button type="submit" class="btn btn-primary" :disabled="saving">{{ saving ? 'Saving…' : 'Save' }}</button>
      </div>
    </form>
  </dialog>
</template>
