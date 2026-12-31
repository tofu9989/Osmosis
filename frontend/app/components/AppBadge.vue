<script setup lang="ts">
defineProps<{ tone: 'green' | 'indigo' | 'slate' }>()

const tones = {
  green: 'bg-green-100 text-green-800',
  indigo: 'bg-indigo-100 text-indigo-800',
  slate: 'bg-slate-100 text-slate-700',
}
</script>

<template>
  <span class="inline-block rounded-full px-2.5 py-0.5 text-xs font-medium" :class="tones[tone]"><slot /></span>
</template>
