<script setup lang="ts">
definePageMeta({ layout: 'auth' })
const { t } = useI18n()
useHead({ title: () => t('Forgot password') })

const api = useApi()
const email = ref('')
const form = useSubmit(() => api('/api/auth/forgot-password', { method: 'POST', body: { email: email.value } }))
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">{{ $t('Forgot password') }}</h1>
    <p v-if="form.saved" role="status" class="mt-4 text-sm text-slate-700">
      {{ $t('If that address has an account, a link to set a new password is on its way. It works for 1 hour.') }}
    </p>
    <form v-else method="post" class="mt-6 space-y-4" @submit.prevent="form.submit">
      <p v-if="form.error" role="alert" class="alert">{{ $t(form.error.message) }}</p>
      <div>
        <label for="email" class="label">{{ $t('Email') }}</label>
        <input id="email" v-model="email" type="email" autocomplete="username" required maxlength="254" class="field">
      </div>
      <button type="submit" class="btn btn-primary w-full" :disabled="form.saving">{{ $t('Send link') }}</button>
    </form>
    <NuxtLink to="/login" class="mt-6 block text-center text-sm text-indigo-600 hover:underline">{{ $t('Back to sign in') }}</NuxtLink>
  </div>
</template>
