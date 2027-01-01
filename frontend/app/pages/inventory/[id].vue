<script setup lang="ts">
definePageMeta({ permission: 'inventory.view' })
const { t } = useI18n()

const auth = useAuthStore()
const api = useApi()
const url = `/api/products/${useRoute().params.id}`

const { data: product, error: productError, refresh: refreshProduct } = await useAsyncData(url, () => api<Product>(url))
if (productError.value) {
  throw createError({ status: productError.value.status ?? 500, statusText: 'Product not found', fatal: true })
}
useHead({ title: () => product.value?.name ?? t('Inventory') })

const { page, items, pageCount, loading, errorMessage, goTo } = await usePagedList<StockMovement, Record<string, never>>(`${url}/movements`, {})

const form = reactive({ direction: 'in' as 'in' | 'out', quantity: '' as number | '', note: '' })
const move = useSubmit(async () => {
  await api(`${url}/movements`, {
    method: 'POST',
    body: { change: form.direction === 'in' ? Number(form.quantity) : -Number(form.quantity), note: form.note },
  })
  Object.assign(form, { quantity: '', note: '' })
  await Promise.all([refreshProduct(), goTo(1)])
})
</script>

<template>
  <div v-if="product">
    <NuxtLink to="/inventory" class="text-sm font-medium text-indigo-600 hover:underline">← {{ $t('Inventory') }}</NuxtLink>
    <h1 class="mt-2 text-2xl font-semibold break-words">{{ product.name }}</h1>
    <p class="mt-1 text-sm text-slate-500">{{ product.sku }}</p>

    <p class="mt-4 flex items-center gap-3">
      <span class="text-3xl font-semibold" data-testid="quantity">{{ formatNumber(product.quantity) }} {{ product.unit }}</span>
      <AppBadge v-if="product.isLow" tone="red">{{ $t('Low stock') }}</AppBadge>
    </p>
    <p class="mt-1 text-sm text-slate-500">{{ $t('Low stock at') }} {{ formatNumber(product.minimumQuantity) }}</p>

    <form v-if="auth.can('inventory.manage')" class="card mt-6 p-5" @submit.prevent="move.submit">
      <h2 class="font-semibold">{{ $t('Record stock') }}</h2>
      <p v-if="move.error" role="alert" class="alert mt-3">{{ $t(Object.values(move.error.fields)[0] ?? move.error.message) }}</p>
      <div class="mt-3 grid items-end gap-3 sm:grid-cols-[auto_8rem_1fr_auto]">
        <div>
          <label for="move-direction" class="label">{{ $t('Type') }}</label>
          <select id="move-direction" v-model="form.direction" class="field">
            <option value="in">{{ $t('Receive') }}</option>
            <option value="out">{{ $t('Issue') }}</option>
          </select>
        </div>
        <div>
          <label for="move-quantity" class="label">{{ $t('Quantity') }}</label>
          <input id="move-quantity" v-model="form.quantity" type="number" required min="1" max="1000000000" step="1" class="field">
        </div>
        <div>
          <label for="move-note" class="label">{{ $t('Note (optional)') }}</label>
          <input id="move-note" v-model="form.note" maxlength="500" class="field">
        </div>
        <button type="submit" class="btn btn-primary" :disabled="move.saving">{{ $t(move.saving ? 'Saving…' : 'Save') }}</button>
      </div>
    </form>

    <h2 class="mt-8 font-semibold">{{ $t('Stock history') }}</h2>
    <p v-if="errorMessage" role="alert" class="alert mt-3">{{ $t(errorMessage) }}</p>
    <ul class="card mt-3 divide-y divide-slate-100" :class="{ 'opacity-60': loading }" :aria-busy="loading">
      <li v-for="movement in items" :key="movement.id" class="flex items-start justify-between gap-4 px-5 py-3 text-sm">
        <div class="min-w-0">
          <p class="break-words">{{ movement.note ?? $t(movement.change > 0 ? 'Receive' : 'Issue') }}</p>
          <p class="text-xs text-slate-500">
            {{ movement.userName }}<template v-if="movement.userEmail"> ({{ movement.userEmail }})</template> ·
            <NuxtTime :locale="$t('en-US')" :datetime="movement.at" date-style="medium" time-style="short" />
          </p>
        </div>
        <div class="shrink-0 text-right">
          <p class="font-medium" :class="movement.change > 0 ? 'text-green-700' : 'text-red-600'">{{ movement.change > 0 ? '+' : '' }}{{ formatNumber(movement.change) }}</p>
          <p class="text-xs text-slate-500">{{ $t('Balance {count}', { count: formatNumber(movement.balanceAfter) }) }}</p>
        </div>
      </li>
      <li v-if="!items.length && !loading && !errorMessage" class="px-5 py-10 text-center text-sm text-slate-500">{{ $t('No stock recorded yet.') }}</li>
    </ul>

    <AppPagination :page="page" :page-count="pageCount" :disabled="loading" @change="goTo" />
  </div>
</template>
