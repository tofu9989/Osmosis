<script setup lang="ts">
defineProps<{ page: number, pageCount: number, disabled: boolean }>()
const emit = defineEmits<{ change: [page: number] }>()
</script>

<template>
  <nav :aria-label="$t('Pagination')" class="mt-4 flex items-center justify-between text-sm text-slate-600">
    <button type="button" class="btn btn-secondary" :disabled="disabled || page <= 1" @click="emit('change', page - 1)">
      {{ $t('Previous') }}
    </button>
    <span>{{ $t('Page {page} of {total}', { page, total: pageCount }) }}</span>
    <button type="button" class="btn btn-secondary" :disabled="disabled || page >= pageCount" @click="emit('change', page + 1)">
      {{ $t('Next') }}
    </button>
  </nav>
</template>
