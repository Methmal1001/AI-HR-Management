<script setup lang="ts">
import type { Shift } from '~/types/api'

useHead({ title: 'Shifts · HR Portal' })

const api = useApi()
const { data, loading, error, load } = useLoad(() => api.get<Shift[]>('/shifts'))

function hours(s: Shift) {
  const [sh, sm] = s.startTime.split(':').map(Number)
  const [eh, em] = s.endTime.split(':').map(Number)
  return fmtMinutes(eh! * 60 + em! - (sh! * 60 + sm!) - s.breakMinutes)
}
</script>

<template>
  <div>
    <PageHeader title="Shifts" subtitle="Working-hour schedules. Arrivals after shift start plus grace are reported as late." />

    <LoadingState v-if="loading && !data" />
    <ErrorState v-else-if="error" :message="error" @retry="load" />
    <div v-else class="grid grid-cols-1 gap-4 md:grid-cols-2">
      <div v-for="s in data ?? []" :key="s.id" class="card p-5">
        <div class="flex items-start justify-between">
          <div>
            <p class="text-lg font-semibold text-slate-900">{{ s.name }}</p>
            <p class="font-mono text-2xl text-brand-700">{{ s.startTime.slice(0, 5) }} – {{ s.endTime.slice(0, 5) }}</p>
          </div>
          <StatusBadge :value="s.isActive ? 'Active' : 'Inactive'" />
        </div>
        <dl class="mt-4 grid grid-cols-2 gap-3 text-sm sm:grid-cols-4">
          <div><dt class="text-xs text-slate-500">Break</dt><dd class="font-medium">{{ s.breakMinutes }} min</dd></div>
          <div><dt class="text-xs text-slate-500">Grace</dt><dd class="font-medium">{{ s.graceMinutes }} min</dd></div>
          <div><dt class="text-xs text-slate-500">Net hours</dt><dd class="font-medium">{{ hours(s) }}</dd></div>
          <div><dt class="text-xs text-slate-500">Employees</dt><dd class="font-medium tabular-nums">{{ s.headcount }}</dd></div>
        </dl>
      </div>
    </div>
  </div>
</template>
