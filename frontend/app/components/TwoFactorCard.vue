<script setup lang="ts">
import { renderSVG } from 'uqr'

const auth = useAuthStore()
const api = useApi()

const password = ref('')
const code = ref('')
const setup = ref<{ secret: string, uri: string } | null>(null)
const recoveryCodes = ref<string[]>([])
const enabled = computed(() => auth.user?.twoFactorEnabled ?? false)
const qrCode = computed(() => setup.value ? `data:image/svg+xml,${encodeURIComponent(renderSVG(setup.value.uri))}` : '')

const confirm = useSubmit(async () => {
  if (enabled.value) {
    await api('/api/auth/two-factor/disable', { method: 'POST', body: { password: password.value, code: code.value } })
    auth.user!.twoFactorEnabled = false
    code.value = ''
    recoveryCodes.value = []
  }
  else {
    setup.value = await api('/api/auth/two-factor/setup', { method: 'POST', body: { password: password.value } })
  }
  password.value = ''
})
const enable = useSubmit(async () => {
  const result = await api<{ codes: string[] }>('/api/auth/two-factor/enable', { method: 'POST', body: { code: code.value } })
  recoveryCodes.value = result.codes
  auth.user!.twoFactorEnabled = true
  setup.value = null
  code.value = ''
})
</script>

<template>
  <section class="card mt-6 space-y-4 p-5" aria-labelledby="two-factor-title">
    <div class="flex items-center justify-between gap-3">
      <h2 id="two-factor-title" class="font-semibold">{{ $t('Two-factor sign-in') }}</h2>
      <AppBadge :tone="enabled ? 'green' : 'slate'">{{ $t(enabled ? 'On' : 'Off') }}</AppBadge>
    </div>

    <div v-if="recoveryCodes.length" role="status" class="space-y-3">
      <p class="text-sm">{{ $t('Save these recovery codes somewhere safe. Each one signs you in once if you lose your phone. They will not be shown again.') }}</p>
      <ul class="grid grid-cols-1 gap-2 rounded-lg bg-slate-100 p-4 font-mono text-sm sm:grid-cols-2">
        <li v-for="item in recoveryCodes" :key="item">{{ item }}</li>
      </ul>
      <button type="button" class="btn btn-primary" @click="recoveryCodes = []">{{ $t('I have saved them') }}</button>
    </div>

    <form v-else-if="setup" id="two-factor-enable" class="space-y-4" @submit.prevent="enable.submit">
      <p class="text-sm text-slate-500">{{ $t('Scan this with an authenticator app, then enter the 6-digit code it shows.') }}</p>
      <img :src="qrCode" :alt="$t('QR code')" class="size-48 rounded-lg bg-white">
      <p class="text-xs text-slate-500">{{ $t('Cannot scan it? Enter this key:') }} <code class="break-all">{{ setup.secret }}</code></p>
      <div>
        <label for="two-factor-code" class="label">{{ $t('Code') }}</label>
        <input id="two-factor-code" v-model="code" required maxlength="7" inputmode="numeric" autocomplete="one-time-code" class="field">
      </div>
      <p v-if="enable.error" role="alert" class="alert">{{ $t(enable.error.fields.code ?? enable.error.message) }}</p>
      <div class="flex gap-2">
        <button type="submit" class="btn btn-primary" :disabled="enable.saving">{{ $t('Turn on') }}</button>
        <button type="button" class="btn btn-secondary" @click="setup = null">{{ $t('Cancel') }}</button>
      </div>
    </form>

    <form v-else id="two-factor-confirm" class="space-y-4" @submit.prevent="confirm.submit">
      <p class="text-sm text-slate-500">{{ $t('Asks for a code from your phone as well as your password when you sign in.') }}</p>
      <div>
        <label for="two-factor-password" class="label">{{ $t('Current password') }}</label>
        <input id="two-factor-password" v-model="password" type="password" required maxlength="128" autocomplete="current-password" class="field">
      </div>
      <div v-if="enabled">
        <label for="two-factor-code" class="label">{{ $t('Two-factor code') }}</label>
        <input id="two-factor-code" v-model="code" required maxlength="30" autocomplete="one-time-code" aria-describedby="two-factor-code-hint" class="field">
        <p id="two-factor-code-hint" class="mt-1 text-xs text-slate-500">{{ $t('Enter the code from your authenticator app, or a recovery code.') }}</p>
      </div>
      <p v-if="confirm.error" role="alert" class="alert">{{ $t(confirm.error.fields.password ?? confirm.error.fields.code ?? confirm.error.message) }}</p>
      <button type="submit" class="btn" :class="enabled ? 'btn-secondary' : 'btn-primary'" :disabled="confirm.saving">
        {{ $t(enabled ? 'Turn off' : 'Set up') }}
      </button>
    </form>
  </section>
</template>
