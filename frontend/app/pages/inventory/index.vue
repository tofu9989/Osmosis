<script setup lang="ts">
definePageMeta({ permission: 'inventory.view' })
const { t } = useI18n()
useHead({ title: () => t('Inventory') })

const auth = useAuthStore()
const api = useApi()
const { filters, page, items, total, pageCount, loading, errorMessage, goTo, reload } = await usePagedList<Product, { search: string, low: boolean }>(
  '/api/products', { search: '', low: false })

const editing = ref<Product | null>(null)
const formOpen = ref(false)
const deleting = ref<Product | null>(null)

function openForm(product: Product | null) {
  editing.value = product
  formOpen.value = true
}
</script>

<template>
  <div>
    <div class="flex flex-wrap items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-semibold">{{ $t('Inventory') }}</h1>
        <p class="mt-1 text-sm text-slate-500">{{ $t('{count} found', { count: total }) }}</p>
      </div>
      <button v-if="auth.can('inventory.manage')" type="button" class="btn btn-primary" @click="openForm(null)">{{ $t('New product') }}</button>
    </div>

    <div class="mt-6 grid items-center gap-3 sm:grid-cols-[1fr_auto]">
      <input v-model="filters.search" type="search" :aria-label="$t('Search')" :placeholder="$t('Search name or SKU')" class="field">
      <label class="flex items-center gap-2 text-sm text-slate-700">
        <input v-model="filters.low" type="checkbox" class="size-4 accent-indigo-600">
        {{ $t('Low stock only') }}
      </label>
    </div>

    <p v-if="errorMessage" role="alert" class="alert mt-4">{{ $t(errorMessage) }}</p>

    <div class="card mt-4 overflow-x-auto" :class="{ 'opacity-60': loading }" :aria-busy="loading">
      <table class="w-full text-left text-sm">
        <thead class="border-b border-slate-200 text-xs text-slate-500 uppercase">
          <tr>
            <th scope="col" class="px-5 py-3">{{ $t('Product') }}</th>
            <th scope="col" class="px-5 py-3 text-right">{{ $t('In stock') }}</th>
            <th scope="col" class="px-5 py-3"><span class="sr-only">{{ $t('Actions') }}</span></th>
          </tr>
        </thead>
        <tbody class="divide-y divide-slate-100">
          <tr v-for="product in items" :key="product.id">
            <td class="px-5 py-3">
              <NuxtLink :to="`/inventory/${product.id}`" class="font-medium text-indigo-600 hover:underline">{{ product.name }}</NuxtLink>
              <p class="text-xs text-slate-500">{{ product.sku }}</p>
            </td>
            <td class="px-5 py-3 text-right whitespace-nowrap">
              <AppBadge v-if="product.isLow" tone="red" class="mr-2">{{ $t('Low stock') }}</AppBadge>
              {{ formatNumber(product.quantity) }} {{ product.unit }}
            </td>
            <td class="px-5 py-3 text-right whitespace-nowrap">
              <template v-if="auth.can('inventory.manage')">
                <button type="button" class="font-medium text-indigo-600 hover:underline" :aria-label="$t('Edit {name}', { name: product.name })" @click="openForm(product)">
                  {{ $t('Edit') }}
                </button>
                <button type="button" class="ml-4 font-medium text-red-600 hover:underline" :aria-label="$t('Delete {name}', { name: product.name })" @click="deleting = product">
                  {{ $t('Delete') }}
                </button>
              </template>
            </td>
          </tr>
          <tr v-if="!items.length && !loading && !errorMessage">
            <td colspan="3" class="px-5 py-10 text-center text-slate-500">{{ $t('No products to show.') }}</td>
          </tr>
        </tbody>
      </table>
    </div>

    <AppPagination :page="page" :page-count="pageCount" :disabled="loading" @change="goTo" />

    <ProductFormDialog v-if="formOpen" :product="editing" @saved="reload" @close="formOpen = false" />
    <ConfirmDialog
      v-if="deleting"
      title="Delete product"
      :name="deleting.name"
      :action="async () => { await api(`/api/products/${deleting!.id}`, { method: 'DELETE' }); await reload() }"
      @close="deleting = null"
    />
  </div>
</template>
