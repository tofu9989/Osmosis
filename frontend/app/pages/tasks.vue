<script setup lang="ts">
const { t } = useI18n()
useHead({ title: () => t('Tasks') })

const statusLabels: Record<TaskStatus, string> = { todo: 'To do', inProgress: 'In progress', done: 'Done' }

const auth = useAuthStore()
const api = useApi()
const { filters, page, items, total, pageCount, loading, errorMessage, goTo, reload } = await usePagedList<Task, { search: string, status: string, mine: boolean }>(
  '/api/tasks', { search: '', status: '', mine: false })

const editing = ref<Task | null>(null)
const formOpen = ref(false)
const deleting = ref<Task | null>(null)

function openForm(task: Task | null) {
  editing.value = task
  formOpen.value = true
}

const statusError = ref('')
async function changeStatus(task: Task, event: Event) {
  statusError.value = ''
  const select = event.target as HTMLSelectElement
  try {
    await api(`/api/tasks/${task.id}/status`, { method: 'PUT', body: { status: select.value } })
    await reload()
  }
  catch (cause) {
    select.value = task.status
    statusError.value = parseApiError(cause).message
  }
}
</script>

<template>
  <div>
    <div class="flex flex-wrap items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-semibold">{{ $t('Tasks') }}</h1>
        <p class="mt-1 text-sm text-slate-500">{{ $t('{count} found', { count: total }) }}</p>
      </div>
      <button type="button" class="btn btn-primary" @click="openForm(null)">{{ $t('New task') }}</button>
    </div>

    <div class="mt-6 grid items-center gap-3 sm:grid-cols-[1fr_auto_auto]">
      <input v-model="filters.search" type="search" :aria-label="$t('Search')" :placeholder="$t('Search tasks')" class="field">
      <select v-model="filters.status" :aria-label="$t('Status')" class="field">
        <option value="">{{ $t('All statuses') }}</option>
        <option v-for="(label, value) in statusLabels" :key="value" :value="value">{{ $t(label) }}</option>
      </select>
      <label v-if="auth.can('tasks.manage')" class="flex items-center gap-2 text-sm text-slate-700">
        <input v-model="filters.mine" type="checkbox" class="size-4 accent-indigo-600">
        {{ $t('Assigned to me') }}
      </label>
    </div>

    <p v-if="errorMessage || statusError" role="alert" class="alert mt-4">{{ $t(errorMessage || statusError) }}</p>

    <ul class="card mt-4 divide-y divide-slate-100" :class="{ 'opacity-60': loading }" :aria-busy="loading">
      <li v-for="task in items" :key="task.id" class="flex flex-wrap items-start justify-between gap-3 px-5 py-4">
        <div class="min-w-0 flex-1 basis-64">
          <p class="font-medium break-words" :class="{ 'text-slate-500 line-through': task.status === 'done' }">{{ task.title }}</p>
          <p v-if="task.description" class="mt-1 text-sm break-words whitespace-pre-line text-slate-600">{{ task.description }}</p>
          <p class="mt-1 text-xs text-slate-500">
            {{ task.assigneeName ?? $t('Nobody') }}
            <template v-if="task.dueDate">
              · <span :class="{ 'font-medium text-red-600': task.isOverdue }">
                {{ $t(task.isOverdue ? 'Overdue:' : 'Due:') }}
                <NuxtTime :locale="$t('en-US')" :datetime="task.dueDate" date-style="medium" time-zone="UTC" />
              </span>
            </template>
            <template v-if="task.creatorName && task.creatorName !== task.assigneeName"> · {{ $t('Created by {name}', { name: task.creatorName }) }}</template>
          </p>
        </div>
        <div class="flex items-center gap-4 text-sm">
          <select :value="task.status" :aria-label="$t('Status of {name}', { name: task.title })" class="field w-auto" @change="changeStatus(task, $event)">
            <option v-for="(label, value) in statusLabels" :key="value" :value="value">{{ $t(label) }}</option>
          </select>
          <template v-if="task.canEdit">
            <button type="button" class="font-medium text-indigo-600 hover:underline" :aria-label="$t('Edit {name}', { name: task.title })" @click="openForm(task)">
              {{ $t('Edit') }}
            </button>
            <button type="button" class="font-medium text-red-600 hover:underline" :aria-label="$t('Delete {name}', { name: task.title })" @click="deleting = task">
              {{ $t('Delete') }}
            </button>
          </template>
        </div>
      </li>
      <li v-if="!items.length && !loading && !errorMessage" class="px-5 py-10 text-center text-sm text-slate-500">{{ $t('No tasks to show.') }}</li>
    </ul>

    <AppPagination :page="page" :page-count="pageCount" :disabled="loading" @change="goTo" />

    <TaskFormDialog v-if="formOpen" :task="editing" @saved="reload" @close="formOpen = false" />
    <ConfirmDialog
      v-if="deleting"
      title="Delete task"
      :name="deleting.title"
      :action="async () => { await api(`/api/tasks/${deleting!.id}`, { method: 'DELETE' }); await reload() }"
      @close="deleting = null"
    />
  </div>
</template>
