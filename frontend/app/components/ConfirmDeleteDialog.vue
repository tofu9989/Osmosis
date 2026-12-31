<script setup lang="ts">
const props = defineProps<{ title: string, name: string, action: () => Promise<void> }>()
const emit = defineEmits<{ close: [] }>()

const error = ref('')
const deleting = ref(false)
const dialog = useTemplateRef('dialog')

onMounted(() => dialog.value?.showModal())

async function confirm() {
  deleting.value = true
  error.value = ''
  try {
    await props.action()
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
  <dialog ref="dialog" class="dialog" aria-labelledby="confirm-delete-title" @close="emit('close')">
    <h2 id="confirm-delete-title" class="text-lg font-semibold">{{ title }}</h2>
    <p class="mt-2 text-sm break-words text-slate-600">
      Permanently delete <strong>{{ name }}</strong>? This cannot be undone.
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
