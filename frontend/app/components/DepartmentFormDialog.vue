<script setup lang="ts">
const props = defineProps<{
  /** The department being edited, or null to create one. */
  department: Department | null
}>()
const emit = defineEmits<{ close: [] }>()

const auth = useAuthStore()
const departments = useDepartmentsStore()
const name = ref(props.department?.name ?? '')
const headId = ref(props.department?.headId ?? '')
const dialog = useTemplateRef('dialog')

const form = useSubmit(async () => {
  await departments.saveDepartment(props.department?.id ?? null, { name: name.value, headId: headId.value || null })
  emit('close')
})

onMounted(() => dialog.value?.showModal())
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="department-form-title" @close="emit('close')">
    <h2 id="department-form-title" class="text-lg font-semibold">{{ $t(department ? 'Edit department' : 'New department') }}</h2>
    <form class="mt-4 space-y-4" @submit.prevent="form.submit">
      <p v-if="form.error" role="alert" class="alert">{{ $t(form.error.fields.headId ?? form.error.fields.name ?? form.error.message) }}</p>
      <div>
        <label for="department-name" class="label">{{ $t('Name') }}</label>
        <input id="department-name" v-model="name" required maxlength="100" class="field">
      </div>
      <div>
        <label for="department-head" class="label">{{ $t('Head') }}</label>
        <PersonSelect v-if="auth.can('approvals.manage')" id="department-head" v-model="headId" empty-label="No head" :current-name="department?.headName" />
        <template v-else>
          <input id="department-head" :value="department?.headName ?? $t('No head')" disabled aria-describedby="department-head-hint" class="field">
          <p id="department-head-hint" class="mt-1 text-sm text-slate-500">{{ $t('Only people who can decide all requests can change the head.') }}</p>
        </template>
      </div>
      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn btn-primary" :disabled="form.saving">{{ $t(form.saving ? 'Saving…' : 'Save') }}</button>
      </div>
    </form>
  </dialog>
</template>
