<script setup lang="ts">
const { t } = useI18n()
useHead({ title: () => t('Requests') })

const statuses: Record<ApprovalStatus, { label: string, tone: 'green' | 'indigo' | 'red' | 'slate' }> = {
  pending: { label: 'Pending', tone: 'indigo' },
  approved: { label: 'Approved', tone: 'green' },
  rejected: { label: 'Rejected', tone: 'red' },
  cancelled: { label: 'Cancelled', tone: 'slate' },
}

const api = useApi()
const { data: summary, refresh: refreshSummary } = await useAsyncData('approval-summary', () => api<ApprovalSummary>('/api/approvals/summary'))
const { filters, page, items, total, pageCount, loading, errorMessage, goTo, reload } = await usePagedList<Approval, { box: 'mine' | 'team', status: string }>(
  '/api/approvals', { box: 'mine', status: '' })

const boxes = computed(() => [
  { value: 'mine' as const, label: 'My requests', count: 0 },
  { value: 'team' as const, label: 'Team requests', count: summary.value?.pending ?? 0 },
])

const formOpen = ref(false)
const cancelling = ref<Approval | null>(null)
const deciding = ref<{ approval: Approval, approve: boolean } | null>(null)

const baht = computed(() => new Intl.NumberFormat(t('en-US'), { style: 'currency', currency: 'THB' }))

const reloadAll = () => Promise.all([reload(), refreshSummary()])
</script>

<template>
  <div>
    <div class="flex flex-wrap items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-semibold">{{ $t('Requests') }}</h1>
        <p class="mt-1 text-sm text-slate-500">{{ $t('{count} found', { count: total }) }}</p>
      </div>
      <button type="button" class="btn btn-primary" @click="formOpen = true">{{ $t('New request') }}</button>
    </div>

    <div class="mt-6 flex flex-wrap items-center justify-between gap-3">
      <div v-if="summary?.canReview" class="flex gap-2">
        <button
          v-for="box in boxes"
          :key="box.value"
          type="button"
          class="btn"
          :class="filters.box === box.value ? 'btn-primary' : 'btn-secondary'"
          :aria-pressed="filters.box === box.value"
          @click="filters.box = box.value"
        >
          {{ $t(box.label) }}<template v-if="box.count"> ({{ box.count }})</template>
        </button>
      </div>
      <select v-model="filters.status" :aria-label="$t('Status')" class="field w-auto">
        <option value="">{{ $t('All statuses') }}</option>
        <option v-for="(status, value) in statuses" :key="value" :value="value">{{ $t(status.label) }}</option>
      </select>
    </div>

    <p v-if="errorMessage" role="alert" class="alert mt-4">{{ $t(errorMessage) }}</p>

    <ul class="card mt-4 divide-y divide-slate-100" :class="{ 'opacity-60': loading }" :aria-busy="loading">
      <li v-for="approval in items" :key="approval.id" class="flex flex-wrap items-start justify-between gap-3 px-5 py-4">
        <div class="min-w-0 flex-1 basis-64 text-sm">
          <p class="flex flex-wrap items-center gap-2 font-medium">
            <span v-if="approval.type === 'leave'">
              {{ $t('Leave') }}:
              <NuxtTime :locale="$t('en-US')" :datetime="approval.startDate!" date-style="medium" time-zone="UTC" />
              <template v-if="approval.endDate !== approval.startDate">
                – <NuxtTime :locale="$t('en-US')" :datetime="approval.endDate!" date-style="medium" time-zone="UTC" />
              </template>
            </span>
            <span v-else>{{ $t('Expense') }}: {{ baht.format(approval.amount!) }}</span>
            <AppBadge :tone="statuses[approval.status].tone">{{ $t(statuses[approval.status].label) }}</AppBadge>
          </p>
          <p class="mt-1 break-words whitespace-pre-line text-slate-600">{{ approval.reason }}</p>
          <p class="mt-1 text-xs text-slate-500">
            {{ approval.requesterName }} ·
            <NuxtTime :locale="$t('en-US')" :datetime="approval.createdAt" date-style="medium" time-style="short" />
          </p>
          <p v-if="approval.deciderName" class="mt-1 text-xs break-words text-slate-500">
            {{ $t('Decided by {name}', { name: approval.deciderName }) }}<template v-if="approval.decisionNote">: {{ approval.decisionNote }}</template>
          </p>
        </div>
        <div v-if="approval.status === 'pending'" class="flex gap-2">
          <template v-if="filters.box === 'team'">
            <button type="button" class="btn btn-primary" @click="deciding = { approval, approve: true }">{{ $t('Approve') }}</button>
            <button type="button" class="btn btn-secondary" @click="deciding = { approval, approve: false }">{{ $t('Reject') }}</button>
          </template>
          <button v-else type="button" class="btn btn-secondary" @click="cancelling = approval">{{ $t('Cancel request') }}</button>
        </div>
      </li>
      <li v-if="!items.length && !loading && !errorMessage" class="px-5 py-10 text-center text-sm text-slate-500">{{ $t('No requests to show.') }}</li>
    </ul>

    <AppPagination :page="page" :page-count="pageCount" :disabled="loading" @change="goTo" />

    <ApprovalFormDialog v-if="formOpen" @saved="reloadAll" @close="formOpen = false" />
    <ApprovalDecisionDialog v-if="deciding" v-bind="deciding" @saved="reloadAll" @close="deciding = null" />
    <ConfirmDialog
      v-if="cancelling"
      title="Cancel request"
      :name="cancelling.reason"
      message="Nobody will be asked to decide this request any more."
      confirm-label="Cancel request"
      :action="async () => { await api(`/api/approvals/${cancelling!.id}/cancel`, { method: 'POST' }); await reloadAll() }"
      @close="cancelling = null"
    />
  </div>
</template>
