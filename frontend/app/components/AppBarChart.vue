<script setup lang="ts">
const props = defineProps<{ title: string, points: { date: string, value: number }[] }>()

const max = computed(() => Math.max(1, ...props.points.map(point => point.value)))
const total = computed(() => props.points.reduce((sum, point) => sum + point.value, 0))
</script>

<template>
  <figure class="card p-5">
    <figcaption class="flex items-baseline justify-between gap-3">
      <span class="font-semibold">{{ title }}</span>
      <span class="text-sm text-slate-500">{{ $t('{count} in 30 days', { count: total }) }}</span>
    </figcaption>
    <div class="mt-4 flex h-32 items-end gap-0.5 border-b border-slate-200" aria-hidden="true">
      <div v-for="point in points" :key="point.date" class="flex h-full flex-1 items-end" :title="`${point.date}: ${point.value}`">
        <div
          class="w-full rounded-t-sm bg-indigo-500 hover:bg-indigo-400"
          :style="{ height: `${(point.value / max) * 100}%`, minHeight: point.value ? '3px' : '0' }"
        />
      </div>
    </div>
    <div class="mt-2 flex justify-between text-xs text-slate-500" aria-hidden="true">
      <span>{{ points[0]?.date }}</span>
      <span>{{ points.at(-1)?.date }}</span>
    </div>
    <table class="sr-only">
      <tbody>
        <tr v-for="point in points" :key="point.date">
          <th scope="row">{{ point.date }}</th>
          <td>{{ point.value }}</td>
        </tr>
      </tbody>
    </table>
  </figure>
</template>
