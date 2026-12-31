<script setup lang="ts">
const props = defineProps<{ user: User }>()
const emit = defineEmits<{ close: [] }>()

const users = useUsersStore()
const error = ref('')
const deleting = ref(false)
const dialog = useTemplateRef('dialog')

onMounted(() => dialog.value?.showModal())

async function confirm() {
  deleting.value = true
  error.value = ''
  try {
    await users.deleteUser(props.user.id)
    emit('close')
  }
  catch (cause) {
    error.value = parseApiError(cause).message
  }
  finally {
    deleting.value = false
  }
}
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="user-delete-title" @close="emit('close')">
    <h2 id="user-delete-title" class="text-lg font-semibold">Delete user</h2>
    <p class="mt-2 text-sm text-slate-600">
      Permanently delete <strong>{{ user.name }}</strong> ({{ user.email }})? This cannot be undone.
    </p>
    <p v-if="error" role="alert" class="alert mt-4">{{ error }}</p>
    <div class="mt-6 flex justify-end gap-2">
      <button type="button" class="btn btn-secondary" @click="emit('close')">Cancel</button>
      <button type="button" class="btn btn-danger" :disabled="deleting" @click="confirm">
        {{ deleting ? 'Deleting…' : 'Delete' }}
      </button>
    </div>
  </dialog>
</template>
