<script setup lang="ts">
import type { NuxtError } from '#app'

const props = defineProps<{ error: NuxtError }>()

const { t } = useI18n()
useHead({ title: () => t('Error') })

const message = computed(() => props.error.statusCode === 404
  ? 'This page does not exist.'
  : 'The service is unavailable right now. Please try again shortly.')
</script>

<template>
  <main class="grid min-h-screen place-items-center bg-slate-50 p-6 text-center">
    <div>
      <p class="text-5xl font-bold text-indigo-600">{{ error.statusCode }}</p>
      <h1 class="mt-4 text-lg text-slate-700">{{ $t(message) }}</h1>
      <a href="/" class="btn btn-primary mt-6">{{ $t('Back to dashboard') }}</a>
    </div>
  </main>
</template>
