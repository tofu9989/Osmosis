<script setup lang="ts">
definePageMeta({ layout: false })
useHead({ title: 'Sign in' })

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
    <div class="card w-full max-w-sm p-8">
      <h1 class="text-2xl font-semibold text-slate-900">Sign in</h1>
      <p class="mt-1 text-sm text-slate-500">Welcome back to Osmosis</p>

      <form method="post" class="mt-6 space-y-4" @submit.prevent="submit">
        <p v-if="error" role="alert" class="alert">{{ error }}</p>
        <div>
          <label for="email" class="label">Email</label>
          <input id="email" v-model="email" type="email" autocomplete="username" required class="field">
        </div>
        <div>
          <label for="password" class="label">Password</label>
          <input id="password" v-model="password" type="password" autocomplete="current-password" required class="field">
        </div>
        <button type="submit" class="btn btn-primary w-full" :disabled="submitting">
          {{ submitting ? 'Signing in…' : 'Sign in' }}
        </button>
      </form>
    </div>
  </main>
</template>
