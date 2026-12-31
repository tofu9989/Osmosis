<script setup lang="ts">
definePageMeta({ layout: 'auth' })
const { t } = useI18n()
useHead({ title: () => t('Sign in') })

const auth = useAuthStore()
const route = useRoute()

const email = ref('')
const password = ref('')
const code = ref('')
const codeRequired = ref(false)
const error = ref('')
const submitting = ref(false)

const focusCode = ({ el }: { el: unknown }) => (el as HTMLInputElement).focus()

async function submit() {
  submitting.value = true
  error.value = ''
  try {
    await auth.login(email.value, password.value, code.value || undefined)
    await navigateTo(safeRedirect(route.query.redirect))
  }
  catch (cause) {
    const firstAsked = !codeRequired.value
    codeRequired.value = (cause as { data?: { twoFactorRequired?: boolean } }).data?.twoFactorRequired ?? false
    error.value = codeRequired.value && firstAsked ? '' : parseApiError(cause).message
    code.value = ''
  }
  finally {
    submitting.value = false
  }
}
</script>

<template>
  <div>
    <h1 class="text-2xl font-semibold">{{ $t('Sign in') }}</h1>
    <p class="mt-1 text-sm text-slate-500">{{ $t('Welcome back to Osmosis') }}</p>

    <form method="post" class="mt-6 space-y-4" @submit.prevent="submit">
      <p v-if="error" role="alert" class="alert">{{ $t(error) }}</p>
      <div v-if="codeRequired">
        <label for="code" class="label">{{ $t('Two-factor code') }}</label>
        <input id="code" v-model="code" required maxlength="30" autocomplete="one-time-code" class="field" @vue:mounted="focusCode">
        <p class="mt-1 text-xs text-slate-500">{{ $t('Enter the code from your authenticator app, or a recovery code.') }}</p>
      </div>
      <div v-show="!codeRequired">
        <label for="email" class="label">{{ $t('Email') }}</label>
        <input id="email" v-model="email" type="email" autocomplete="username" required class="field">
      </div>
      <div v-show="!codeRequired">
        <label for="password" class="label">{{ $t('Password') }}</label>
        <input id="password" v-model="password" type="password" autocomplete="current-password" required class="field">
      </div>
      <button type="submit" class="btn btn-primary w-full" :disabled="submitting">
        {{ $t(submitting ? 'Signing in…' : 'Sign in') }}
      </button>
    </form>
    <NuxtLink to="/forgot-password" class="mt-6 block text-center text-sm text-indigo-600 hover:underline">{{ $t('Forgot password?') }}</NuxtLink>
  </div>
</template>
