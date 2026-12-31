<script setup lang="ts">
const emit = defineEmits<{ close: [] }>()

const MAX_BYTES = 1_000_000

const users = useUsersStore()
const file = ref<File | null>(null)
const imported = ref(0)
const rowErrors = ref<ImportRowError[]>([])
const tooLarge = computed(() => (file.value?.size ?? 0) > MAX_BYTES)
const dialog = useTemplateRef('dialog')

const form = useSubmit(async () => {
  rowErrors.value = []
  try {
    imported.value = (await users.importUsers(file.value!)).imported
  }
  catch (cause) {
    rowErrors.value = (cause as { data?: { rows?: ImportRowError[] } }).data?.rows ?? []
    throw cause
  }
})

function choose(event: Event) {
  file.value = (event.target as HTMLInputElement).files?.[0] ?? null
  form.error = null
  rowErrors.value = []
}

onMounted(() => dialog.value?.showModal())
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="user-import-title" @close="emit('close')">
    <h2 id="user-import-title" class="text-lg font-semibold">{{ $t('Import users') }}</h2>

    <div v-if="form.saved" class="mt-4">
      <p role="status">{{ $t('{count} users were created and invited by email.', { count: imported }) }}</p>
      <div class="mt-6 flex justify-end">
        <button type="button" class="btn btn-primary" @click="emit('close')">{{ $t('Close') }}</button>
      </div>
    </div>

    <form v-else class="mt-4 space-y-4" @submit.prevent="form.submit">
      <p class="text-sm text-slate-500">{{ $t('Each person is emailed a link to choose their password.') }}</p>
      <div>
        <label for="user-import-file" class="label">{{ $t('CSV file') }}</label>
        <input id="user-import-file" type="file" accept=".csv,text/csv" required class="field" @change="choose">
        <p v-if="tooLarge" class="mt-1 text-sm text-red-600">{{ $t('The file must be smaller than 1 MB.') }}</p>
      </div>
      <div class="text-xs text-slate-500">
        <p>{{ $t('Example (up to 500 users):') }}</p>
        <pre class="mt-1 overflow-x-auto rounded-lg bg-slate-100 p-3">email,name,role,department
jane@example.com,Jane Doe,User,Sales</pre>
      </div>

      <div v-if="form.error" role="alert" class="alert">
        <p>{{ $t(form.error.message) }}</p>
        <ul v-if="rowErrors.length" class="mt-2 max-h-40 overflow-y-auto">
          <li v-for="row in rowErrors" :key="row.line">{{ $t('Line {line}', { line: row.line }) }}: {{ $t(row.message) }}</li>
        </ul>
      </div>

      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn btn-primary" :disabled="form.saving || !file || tooLarge">{{ $t(form.saving ? 'Importing…' : 'Import') }}</button>
      </div>
    </form>
  </dialog>
</template>
