<script setup lang="ts">
import type { SystemSetting } from '~/types/api'

useHead({ title: 'System Settings · HR Portal' })

const api = useApi()
const { data, loading, error, load } = useLoad(() => api.get<SystemSetting[]>('/settings'))

const groups = computed(() => {
  const map = new Map<string, SystemSetting[]>()
  for (const s of data.value ?? []) map.set(s.category, [...(map.get(s.category) ?? []), s])
  return [...map.entries()]
})
</script>

<template>
  <div>
    <PageHeader title="System Settings" subtitle="Application configuration stored in the database. Read-only until administrator sign-in exists." />

    <LoadingState v-if="loading && !data" />
    <ErrorState v-else-if="error" :message="error" @retry="load" />
    <div v-else class="grid grid-cols-1 gap-6 lg:grid-cols-2">
      <section v-for="[category, items] in groups" :key="category" class="card overflow-hidden">
        <h2 class="border-b border-slate-200 bg-slate-50 px-5 py-3 text-sm font-semibold text-slate-900">{{ category }}</h2>
        <dl class="divide-y divide-slate-100">
          <div v-for="s in items" :key="s.id" class="grid grid-cols-[1fr_auto] gap-x-4 px-5 py-3">
            <dt class="text-sm text-slate-800">{{ s.description ?? s.key }}</dt>
            <dd class="text-right font-mono text-sm font-medium text-brand-700">{{ s.value }}</dd>
            <dd class="col-span-2 font-mono text-[11px] text-slate-400">{{ s.key }}</dd>
          </div>
        </dl>
      </section>
    </div>
  </div>
</template>
