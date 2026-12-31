<script setup lang="ts">
definePageMeta({ layout: false })
const { t } = useI18n()
useHead({ title: () => t('Sign in') })

const auth = useAuthStore()
const route = useRoute()

const email = ref('')
const password = ref('')
const error = ref('')
const submitting = ref(false)

async function submit() {
  submitting.value = true
  error.value = ''
  try {
    await auth.login(email.value, password.value)
    await navigateTo(safeRedirect(route.query.redirect))
  }
  catch (cause) {
    error.value = parseApiError(cause).message
  }
  finally {
    submitting.value = false
  }
}
</script>

<template>
  <main class="grid min-h-screen place-items-center bg-slate-50 p-4">
    <div class="w-full max-w-sm">
      <AppPreferences class="mb-3 justify-end text-slate-600" />
      <div class="card p-8">
      <h1 class="text-2xl font-semibold text-slate-900">{{ $t('Sign in') }}</h1>
      <p class="mt-1 text-sm text-slate-500">{{ $t('Welcome back to Osmosis') }}</p>

      <form method="post" class="mt-6 space-y-4" @submit.prevent="submit">
        <p v-if="error" role="alert" class="alert">{{ $t(error) }}</p>
        <div>
          <label for="email" class="label">{{ $t('Email') }}</label>
          <input id="email" v-model="email" type="email" autocomplete="username" required class="field">
        </div>
        <div>
          <label for="password" class="label">{{ $t('Password') }}</label>
          <input id="password" v-model="password" type="password" autocomplete="current-password" required class="field">
        </div>
        <button type="submit" class="btn btn-primary w-full" :disabled="submitting">
          {{ $t(submitting ? 'Signing in…' : 'Sign in') }}
        </button>
      </form>
      </div>
    </div>
  </main>
</template>
