<script setup lang="ts">
definePageMeta({ permission: 'departments.manage' })
const { t } = useI18n()
useHead({ title: () => t('Departments') })

const departments = useDepartmentsStore()
await useAsyncData('departments', () => departments.fetchDepartments().then(() => true))

const editing = ref<Department | null>(null)
const formOpen = ref(false)
const deleting = ref<Department | null>(null)

function openForm(department: Department | null) {
  editing.value = department
  formOpen.value = true
}
</script>

<template>
  <div>
    <div class="flex flex-wrap items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-semibold">{{ $t('Departments') }}</h1>
        <p class="mt-1 text-sm text-slate-500">{{ $t('Assign people to a department from the Users page') }}</p>
      </div>
      <button type="button" class="btn btn-primary" @click="openForm(null)">{{ $t('New department') }}</button>
    </div>

    <p v-if="departments.error" role="alert" class="alert mt-4">{{ $t(departments.error) }}</p>

    <div class="card mt-6 overflow-x-auto" :aria-busy="departments.loading">
      <table class="w-full text-left text-sm">
        <thead class="border-b border-slate-200 text-xs text-slate-500 uppercase">
          <tr>
            <th scope="col" class="px-5 py-3">{{ $t('Department') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Head') }}</th>
            <th scope="col" class="px-5 py-3">{{ $t('Members') }}</th>
            <th scope="col" class="px-5 py-3"><span class="sr-only">{{ $t('Actions') }}</span></th>
          </tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          <tr v-for="department in departments.items" :key="department.id">
            <td class="px-5 py-3 font-medium">{{ department.name }}</td>
            <td class="px-5 py-3">{{ department.headName ?? '—' }}</td>
            <td class="px-5 py-3 text-slate-500">{{ department.memberCount }}</td>
            <td class="px-5 py-3 text-right whitespace-nowrap">
              <button
                type="button"
                class="font-medium text-indigo-600 hover:underline"
                :aria-label="$t('Edit {name}', { name: department.name })"
                @click="openForm(department)"
              >
                {{ $t('Edit') }}
              </button>
              <button
                type="button"
                class="ml-4 font-medium text-red-600 hover:underline"
                :aria-label="$t('Delete {name}', { name: department.name })"
                @click="deleting = department"
              >
                {{ $t('Delete') }}
              </button>
            </td>
          </tr>
          <tr v-if="!departments.items.length && !departments.loading && !departments.error">
            <td colspan="4" class="px-5 py-10 text-center text-slate-500">{{ $t('No departments yet.') }}</td>
          </tr>
        </tbody>
      </table>
    </div>

    <DepartmentFormDialog v-if="formOpen" :department="editing" @close="formOpen = false" />
    <ConfirmDialog
      v-if="deleting"
      title="Delete department"
      :name="deleting.name"
      :action="() => departments.deleteDepartment(deleting!.id)"
      @close="deleting = null"
    />
  </div>
</template>
