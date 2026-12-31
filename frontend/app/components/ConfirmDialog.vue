<script setup lang="ts">
/** Asks before working `name`, or before another action when `message` and `confirmLabel` are given. */
const props = defineProps<{
  title: string
  name: string
  action: () => Promise<void>
  message?: string
  confirmLabel?: string
}>()
const emit = defineEmits<{ close: [] }>()

const error = ref('')
const working = ref(false)
const dialog = useTemplateRef('dialog')

onMounted(() => dialog.value?.showModal())

async function confirm() {
  working.value = true
  error.value = ''
  try {
    await props.action()
    emit('close')
  }
  catch (cause) {
    error.value = parseApiError(cause).message
  }
  finally {
    working.value = false
  }
}
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="confirm-title" @close="emit('close')">
    <h2 id="confirm-title" class="text-lg font-semibold">{{ $t(title) }}</h2>
    <p class="mt-2 text-sm break-words text-slate-600">
      <template v-if="message">{{ name }}: {{ $t(message) }}</template>
      <template v-else>{{ $t('Permanently delete {name}? This cannot be undone.', { name }) }}</template>
    </p>
    <p v-if="error" role="alert" class="alert mt-4">{{ $t(error) }}</p>
    <div class="mt-6 flex justify-end gap-2">
      <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
      <button type="button" class="btn btn-danger" :disabled="working" @click="confirm">
        {{ confirmLabel ? $t(confirmLabel) : $t(working ? 'Deleting…' : 'Delete') }}
      </button>
    </div>
  </dialog>
</template>
