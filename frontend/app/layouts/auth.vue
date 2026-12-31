<template>
  <main class="grid min-h-screen place-items-center bg-slate-50 p-4 text-slate-900">
    <div class="w-full max-w-sm">
      <AppPreferences class="mb-3 justify-end text-slate-600" />
      <div class="card p-8">
        <slot />
      </div>
    </div>
  </main>
</template>
