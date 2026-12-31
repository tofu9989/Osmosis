<script setup lang="ts">
const emit = defineEmits<{ close: [], saved: [] }>()

const api = useApi()
const form = reactive({ type: 'leave' as ApprovalType, startDate: '', endDate: '', amount: '', reason: '' })
const dialog = useTemplateRef('dialog')

const send = useSubmit(async () => {
  const { type, reason } = form
  await api('/api/approvals', {
    method: 'POST',
    body: type === 'leave'
      ? { type, reason, startDate: form.startDate, endDate: form.endDate }
      : { type, reason, amount: Number(form.amount) },
  })
  emit('saved')
  emit('close')
})

onMounted(() => dialog.value?.showModal())
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="approval-form-title" @close="emit('close')">
    <h2 id="approval-form-title" class="text-lg font-semibold">{{ $t('New request') }}</h2>
    <form class="mt-4 space-y-4" @submit.prevent="send.submit">
      <p v-if="send.error" role="alert" class="alert">{{ $t(Object.values(send.error.fields)[0] ?? send.error.message) }}</p>
      <div>
        <label for="approval-type" class="label">{{ $t('Type') }}</label>
        <select id="approval-type" v-model="form.type" class="field">
          <option value="leave">{{ $t('Leave') }}</option>
          <option value="expense">{{ $t('Expense') }}</option>
        </select>
      </div>
      <div v-if="form.type === 'leave'" class="grid gap-4 sm:grid-cols-2">
        <div>
          <label for="approval-start" class="label">{{ $t('First day') }}</label>
          <input id="approval-start" v-model="form.startDate" type="date" required class="field">
        </div>
        <div>
          <label for="approval-end" class="label">{{ $t('Last day') }}</label>
          <input id="approval-end" v-model="form.endDate" type="date" required :min="form.startDate" class="field">
        </div>
      </div>
      <div v-else>
        <label for="approval-amount" class="label">{{ $t('Amount (THB)') }}</label>
        <input id="approval-amount" v-model="form.amount" type="number" required min="0.01" step="0.01" max="100000000" class="field">
      </div>
      <div>
        <label for="approval-reason" class="label">{{ $t('Reason') }}</label>
        <textarea id="approval-reason" v-model="form.reason" rows="3" required maxlength="1000" class="field" />
      </div>
      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn btn-primary" :disabled="send.saving">{{ $t(send.saving ? 'Sending…' : 'Send request') }}</button>
      </div>
    </form>
  </dialog>
</template>
