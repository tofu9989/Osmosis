<script setup lang="ts">
const { t } = useI18n()
useHead({ title: () => t('My profile') })

const auth = useAuthStore()
const api = useApi()

const name = ref(auth.user?.name ?? '')
const passwords = reactive({ current: '', next: '', confirm: '' })
const profile = useSubmit(async () => {
  auth.user = await api<User>('/api/auth/me', { method: 'PUT', body: { name: name.value } })
  name.value = auth.user.name
})
const password = useSubmit(async () => {
  auth.user = await api<User>('/api/auth/change-password', {
    method: 'POST',
    body: { currentPassword: passwords.current, newPassword: passwords.next },
  })
  Object.assign(passwords, { current: '', next: '', confirm: '' })
})
const mismatch = computed(() => passwords.confirm !== '' && passwords.confirm !== passwords.next)

function useSubmit(action: () => Promise<void>) {
  const state = reactive({ saving: false, saved: false, error: null as ApiError | null, submit })
  async function submit() {
    Object.assign(state, { saving: true, saved: false, error: null })
    try {
      await action()
      state.saved = true
    }
    catch (cause) {
      state.error = parseApiError(cause)
    }
    finally {
      state.saving = false
    }
  }
  return state
}
</script>

<template>
  <div class="max-w-xl">
    <h1 class="text-2xl font-semibold">{{ $t('My profile') }}</h1>

    <form id="profile-form" class="card mt-6 space-y-4 p-5" @submit.prevent="profile.submit">
      <h2 class="font-semibold">{{ $t('Account') }}</h2>
      <p v-if="profile.error" role="alert" class="alert">{{ $t(profile.error.message) }}</p>
      <dl class="grid grid-cols-[auto_1fr] items-center gap-x-6 gap-y-2 text-sm">
        <dt class="text-slate-500">{{ $t('Email') }}</dt>
        <dd class="break-all">{{ auth.user?.email }}</dd>
        <dt class="text-slate-500">{{ $t('Role') }}</dt>
        <dd><AppBadge tone="indigo">{{ auth.user?.role.name }}</AppBadge></dd>
      </dl>
      <div>
        <label for="profile-name" class="label">{{ $t('Name') }}</label>
        <input id="profile-name" v-model="name" required maxlength="100" autocomplete="name" class="field">
        <p v-if="profile.error?.fields.name" class="mt-1 text-sm text-red-600">{{ $t(profile.error.fields.name) }}</p>
      </div>
      <div class="flex items-center gap-3">
        <button type="submit" class="btn btn-primary" :disabled="profile.saving">{{ $t('Save') }}</button>
        <span role="status" class="text-sm text-green-700">{{ profile.saved ? $t('Profile saved.') : '' }}</span>
      </div>
    </form>

    <form id="password-form" class="card mt-6 space-y-4 p-5" @submit.prevent="mismatch || password.submit()">
      <h2 class="font-semibold">{{ $t('Change password') }}</h2>
      <p v-if="password.error" role="alert" class="alert">{{ $t(password.error.message) }}</p>
      <div>
        <label for="current-password" class="label">{{ $t('Current password') }}</label>
        <input
          id="current-password"
          v-model="passwords.current"
          type="password"
          required
          maxlength="128"
          autocomplete="current-password"
          class="field"
        >
        <p v-if="password.error?.fields.currentPassword" class="mt-1 text-sm text-red-600">
          {{ $t(password.error.fields.currentPassword) }}
        </p>
      </div>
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
        <p v-if="password.error?.fields.newPassword" class="mt-1 text-sm text-red-600">
          {{ $t(password.error.fields.newPassword) }}
        </p>
        <p v-else class="mt-1 text-xs text-slate-500">{{ $t('At least 8 characters. Your other sessions will be signed out.') }}</p>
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
      <div class="flex items-center gap-3">
        <button type="submit" class="btn btn-primary" :disabled="password.saving">{{ $t('Change password') }}</button>
        <span role="status" class="text-sm text-green-700">{{ password.saved ? $t('Password changed.') : '' }}</span>
      </div>
    </form>
  </div>
</template>
