<script setup lang="ts">
defineProps<{ open: boolean }>()
const emit = defineEmits<{ close: [] }>()
const { navigation } = useNavigation()
const route = useRoute()

function isActive(to: string) {
  return to === '/' ? route.path === '/' : route.path.startsWith(to)
}
</script>

<template>
  <!-- Mobile backdrop -->
  <div v-if="open" class="fixed inset-0 z-30 bg-slate-900/40 lg:hidden" @click="emit('close')" />

  <aside
    class="fixed inset-y-0 left-0 z-40 flex w-64 flex-col border-r border-slate-200 bg-white transition-transform lg:translate-x-0"
    :class="open ? 'translate-x-0' : '-translate-x-full'"
  >
    <div class="flex h-16 items-center gap-3 border-b border-slate-200 px-5">
      <div class="flex h-9 w-9 items-center justify-center rounded-lg bg-brand-600 text-sm font-bold text-white">HR</div>
      <div>
        <p class="text-sm font-semibold text-slate-900">HR Portal</p>
        <p class="text-xs text-slate-500">AI-Powered HR Management</p>
      </div>
    </div>

    <nav class="flex-1 overflow-y-auto px-3 py-4" aria-label="Main navigation">
      <div v-for="group in navigation" :key="group.title" class="mb-5">
        <p class="px-3 pb-1 text-[11px] font-semibold uppercase tracking-wider text-slate-400">{{ group.title }}</p>
        <NuxtLink
          v-for="item in group.items"
          :key="item.to"
          :to="item.to"
          class="flex items-center justify-between rounded-lg px-3 py-2 text-sm transition"
          :class="isActive(item.to) ? 'bg-brand-50 font-medium text-brand-700' : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'"
          @click="emit('close')"
        >
          <span>{{ item.label }}</span>
          <span v-if="!item.ready" class="rounded bg-slate-100 px-1.5 py-0.5 text-[10px] text-slate-400">soon</span>
        </NuxtLink>
      </div>
    </nav>

    <div class="border-t border-slate-200 px-5 py-3 text-xs text-slate-400">Development build · sample data</div>
  </aside>
</template>
