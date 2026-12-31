<script setup lang="ts">
const { locale, setLocale } = useI18n()
const colorMode = useColorMode()
</script>

<template>
  <div class="flex gap-2 text-xs">
    <button
      type="button"
      class="rounded-md border border-current/30 px-2 py-1"
      :aria-label="$t('Switch language')"
      @click="setLocale(locale === 'th' ? 'en' : 'th')"
    >
      {{ locale === 'th' ? 'English' : 'ไทย' }}
    </button>
    <button
      type="button"
      class="rounded-md border border-current/30 px-2 py-1"
      :aria-label="$t('Switch between light and dark')"
      @click="colorMode.preference = colorMode.value === 'dark' ? 'light' : 'dark'"
    >
      <span class="dark:hidden">{{ $t('Dark') }}</span>
      <span class="hidden dark:inline">{{ $t('Light') }}</span>
    </button>
  </div>
</template>
