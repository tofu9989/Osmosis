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
    <h2 id="confirm-delete-title" class="text-lg font-semibold">{{ $t(title) }}</h2>
    <p class="mt-2 text-sm break-words text-slate-600">
      {{ $t('Permanently delete {name}? This cannot be undone.', { name }) }}
    </p>
    <p v-if="error" role="alert" class="alert mt-4">{{ $t(error) }}</p>
    <div class="mt-6 flex justify-end gap-2">
      <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
      <button type="button" class="btn btn-danger" :disabled="deleting" @click="confirm">
        {{ $t(deleting ? 'Deleting…' : 'Delete') }}
      </button>
    </div>
  </dialog>
</template>
