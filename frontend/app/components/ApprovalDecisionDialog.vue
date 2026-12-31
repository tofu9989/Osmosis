<script setup lang="ts">
const props = defineProps<{ approval: Approval, approve: boolean }>()
const emit = defineEmits<{ close: [], saved: [] }>()

const api = useApi()
const note = ref('')
const dialog = useTemplateRef('dialog')

const decide = useSubmit(async () => {
  await api(`/api/approvals/${props.approval.id}/decision`, {
    method: 'POST',
    body: { approve: props.approve, note: note.value },
  })
  emit('saved')
  emit('close')
})

onMounted(() => dialog.value?.showModal())
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="decision-title" @close="emit('close')">
    <h2 id="decision-title" class="text-lg font-semibold">{{ $t(approve ? 'Approve request' : 'Reject request') }}</h2>
    <p class="mt-2 text-sm break-words text-slate-600">{{ approval.requesterName }}: {{ approval.reason }}</p>
    <form class="mt-4 space-y-4" @submit.prevent="decide.submit">
      <p v-if="decide.error" role="alert" class="alert">{{ $t(Object.values(decide.error.fields)[0] ?? decide.error.message) }}</p>
      <div>
        <label for="decision-note" class="label">{{ $t(approve ? 'Note (optional)' : 'Reason for rejecting') }}</label>
        <textarea id="decision-note" v-model="note" rows="3" :required="!approve" maxlength="1000" class="field" />
      </div>
      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn" :class="approve ? 'btn-primary' : 'btn-danger'" :disabled="decide.saving">
          {{ $t(approve ? 'Approve' : 'Reject') }}
        </button>
      </div>
    </form>
  </dialog>
</template>
