<script setup lang="ts">
const props = defineProps<{
  /** The product being edited, or null to create one. */
  product: Product | null
}>()
const emit = defineEmits<{ close: [], saved: [] }>()

const api = useApi()
const form = reactive({
  sku: props.product?.sku ?? '',
  name: props.product?.name ?? '',
  unit: props.product?.unit ?? '',
  minimumQuantity: props.product?.minimumQuantity ?? 0,
})
const dialog = useTemplateRef('dialog')

const save = useSubmit(async () => {
  await api(props.product ? `/api/products/${props.product.id}` : '/api/products', {
    method: props.product ? 'PUT' : 'POST',
    body: { ...form },
  })
  emit('saved')
  emit('close')
})

onMounted(() => dialog.value?.showModal())
</script>

<template>
  <dialog ref="dialog" class="dialog" aria-labelledby="product-form-title" @close="emit('close')">
    <h2 id="product-form-title" class="text-lg font-semibold">{{ $t(product ? 'Edit product' : 'New product') }}</h2>
    <form class="mt-4 space-y-4" @submit.prevent="save.submit">
      <p v-if="save.error" role="alert" class="alert">{{ $t(Object.values(save.error.fields)[0] ?? save.error.message) }}</p>
      <div>
        <label for="product-sku" class="label">{{ $t('SKU') }}</label>
        <input id="product-sku" v-model="form.sku" required maxlength="50" class="field">
      </div>
      <div>
        <label for="product-name" class="label">{{ $t('Name') }}</label>
        <input id="product-name" v-model="form.name" required maxlength="200" class="field">
      </div>
      <div class="grid gap-4 sm:grid-cols-2">
        <div>
          <label for="product-unit" class="label">{{ $t('Unit') }}</label>
          <input id="product-unit" v-model="form.unit" required maxlength="20" :placeholder="$t('e.g. box')" class="field">
        </div>
        <div>
          <label for="product-minimum" class="label">{{ $t('Low stock at') }}</label>
          <input id="product-minimum" v-model.number="form.minimumQuantity" type="number" required min="0" max="1000000000" step="1" class="field">
        </div>
      </div>
      <div class="flex justify-end gap-2 pt-2">
        <button type="button" class="btn btn-secondary" @click="emit('close')">{{ $t('Cancel') }}</button>
        <button type="submit" class="btn btn-primary" :disabled="save.saving">{{ $t(save.saving ? 'Saving…' : 'Save') }}</button>
      </div>
    </form>
  </dialog>
</template>
