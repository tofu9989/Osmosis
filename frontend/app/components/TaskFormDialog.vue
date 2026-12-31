<script setup lang="ts">
const props = defineProps<{
  /** The task being edited, or null to create one. */
  task: Task | null
}>()
const emit = defineEmits<{ close: [], saved: [] }>()

const auth = useAuthStore()
const api = useApi()
const me = auth.user!.id
const form = reactive({
  title: props.task?.title ?? '',
  description: props.task?.description ?? '',
  dueDate: props.task?.dueDate ?? '',
  // A manager picks a new person when the previous one was deleted; anyone else can only take the task over.
  assigneeId: props.task?.assigneeId ?? (props.task && auth.can('tasks.manage') ? '' : me),
})
const dialog = useTemplateRef('dialog')

const save = useSubmit(async () => {
  await api(props.task ? `/api/tasks/${props.task.id}` : '/api/tasks', {
    method: props.task ? 'PUT' : 'POST',
    body: { ...form, dueDate: form.dueDate || null },
  })
  emit('saved')
  emit('close')
})

onMounted(() => dialog.value?.showModal())
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="task-form-title" @close="emit('close')">
    <h2 id="task-form-title" class="text-lg font-semibold">{{ $t(task ? 'Edit task' : 'New task') }}</h2>
    <form class="mt-4 space-y-4" @submit.prevent="save.submit">
      <p v-if="save.error" role="alert" class="alert">{{ $t(Object.values(save.error.fields)[0] ?? save.error.message) }}</p>
      <div>
        <label for="task-title" class="label">{{ $t('Title') }}</label>
        <input id="task-title" v-model="form.title" required maxlength="200" class="field">
      </div>
      <div>
        <label for="task-description" class="label">{{ $t('Description') }}</label>
        <textarea id="task-description" v-model="form.description" rows="3" maxlength="2000" class="field" />
      </div>
      <div v-if="auth.can('tasks.manage')">
        <label for="task-assignee" class="label">{{ $t('Assigned to') }}</label>
        <PersonSelect id="task-assignee" v-model="form.assigneeId" :current-name="task?.assigneeName" />
      </div>
      <div>
        <label for="task-due" class="label">{{ $t('Due date (optional)') }}</label>
        <input id="task-due" v-model="form.dueDate" type="date" class="field">
      </div>
      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn btn-primary" :disabled="save.saving">{{ $t(save.saving ? 'Saving…' : 'Save') }}</button>
      </div>
    </form>
  </dialog>
</template>
