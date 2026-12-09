<script setup lang="ts">
const sidebarOpen = ref(false)
const today = new Intl.DateTimeFormat('en-LK', { dateStyle: 'full', timeZone: 'Asia/Colombo' }).format(new Date())
</script>

<template>
  <div class="min-h-screen">
    <AppSidebar :open="sidebarOpen" @close="sidebarOpen = false" />

    <div class="lg:pl-64">
      <header class="sticky top-0 z-20 flex h-16 items-center gap-4 border-b border-slate-200 bg-white/90 px-4 backdrop-blur sm:px-6">
        <button class="btn-secondary lg:hidden" aria-label="Open menu" @click="sidebarOpen = true">☰</button>
        <p class="hidden text-sm text-slate-500 sm:block">{{ today }}</p>
        <div class="ml-auto flex items-center gap-3">
          <span class="rounded-full bg-amber-100 px-2.5 py-1 text-xs font-medium text-amber-800">Sample data</span>
          <ThemeToggle />
        </div>
      </header>

      <main class="mx-auto max-w-7xl px-4 py-6 sm:px-6 lg:px-8">
        <slot />
      </main>
    </div>
  </div>
</template>
