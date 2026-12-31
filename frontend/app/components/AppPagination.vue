<script setup lang="ts">
defineProps<{ page: number, pageCount: number, disabled: boolean }>()
const emit = defineEmits<{ change: [page: number] }>()
</script>

<template>
  <nav aria-label="Pagination" class="mt-4 flex items-center justify-between text-sm text-slate-600">
    <button type="button" class="btn btn-secondary" :disabled="disabled || page <= 1" @click="emit('change', page - 1)">
      Previous
    </button>
    <span>Page {{ page }} of {{ pageCount }}</span>
    <button type="button" class="btn btn-secondary" :disabled="disabled || page >= pageCount" @click="emit('change', page + 1)">
      Next
    </button>
  </nav>
</template>
