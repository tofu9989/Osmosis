<script setup lang="ts">
definePageMeta({ layout: 'auth' })
const { t } = useI18n()
useHead({ title: () => t('Set a new password') })

const api = useApi()
const auth = useAuthStore()
const passwords = reactive({ next: '', confirm: '' })
const mismatch = computed(() => passwords.confirm !== '' && passwords.confirm !== passwords.next)
const form = useSubmit(async () => {
  // The token is in the URL fragment, which only the browser can see.
  const token = window.location.hash.slice(1)
  await api('/api/auth/reset-password', { method: 'POST', body: { token, newPassword: passwords.next } })
  // Resetting ended any session this browser had.
  await auth.load().catch(() => {})
})
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">{{ $t('Set a new password') }}</h1>
    <template v-if="form.saved">
      <p role="status" class="mt-4 text-sm text-slate-700">{{ $t('Your password is set. You can sign in now.') }}</p>
      <NuxtLink to="/login" class="btn btn-primary mt-6 w-full">{{ $t('Sign in') }}</NuxtLink>
    </template>
    <form v-else method="post" class="mt-6 space-y-4" @submit.prevent="mismatch || form.submit()">
      <p v-if="form.error" role="alert" class="alert">
        {{ $t(form.error.fields.token ? 'This link is invalid or has expired.' : form.error.message) }}
      </p>
      <div>
        <label for="new-password" class="label">{{ $t('New password') }}</label>
        <input
          id="new-password"
          v-model="passwords.next"
          type="password"
          required
          minlength="8"
          maxlength="128"
          autocomplete="new-password"
          class="field"
        >
        <p class="mt-1 text-xs text-slate-500">{{ $t('At least 8 characters.') }}</p>
      </div>
      <div>
        <label for="confirm-password" class="label">{{ $t('Confirm new password') }}</label>
        <input
          id="confirm-password"
          v-model="passwords.confirm"
          type="password"
          required
          maxlength="128"
          autocomplete="new-password"
          class="field"
        >
        <p v-if="mismatch" class="mt-1 text-sm text-red-600">{{ $t('Passwords do not match.') }}</p>
      </div>
      <button type="submit" class="btn btn-primary w-full" :disabled="form.saving">{{ $t('Save') }}</button>
    </form>
    <NuxtLink v-if="!form.saved" to="/forgot-password" class="mt-6 block text-center text-sm text-indigo-600 hover:underline">
      {{ $t('Request a new link') }}
    </NuxtLink>
  </div>
</template>
