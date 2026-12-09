<script setup lang="ts">
import type { Column, Holiday } from '~/types/api'

useHead({ title: 'Holidays · HR Portal' })

const api = useApi()
const year = ref(new Date().getFullYear())
const { data, loading, error, load } = useLoad(() => api.get<Holiday[]>('/holidays', { year: year.value }))
watch(year, load)

const weekday = (d: string) => new Intl.DateTimeFormat('en-GB', { weekday: 'long', timeZone: 'UTC' }).format(new Date(`${d}T00:00:00Z`))

const columns: Column[] = [
  { key: 'holidayDate', label: 'Date' },
  { key: 'day', label: 'Day' },
  { key: 'name', label: 'Holiday' },
  { key: 'holidayType', label: 'Type' },
  { key: 'description', label: 'Note' },
]
</script>

<template>
  <div>
    <PageHeader title="Holidays" subtitle="Public, bank, mercantile and Poya holidays used by attendance.">
      <button class="btn-secondary" @click="year--">◀</button>
      <span class="w-14 text-center font-medium tabular-nums">{{ year }}</span>
      <button class="btn-secondary" @click="year++">▶</button>
    </PageHeader>

    <p class="mb-4 rounded-lg border border-amber-200 bg-amber-50 px-4 py-2 text-sm text-amber-800">
      Sample holiday dates for testing. Verify against the official Sri Lanka government holiday calendar.
    </p>

    <ErrorState v-if="error" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="data ?? []" :loading="loading" :empty-text="`No holidays recorded for ${year}.`">
      <template #cell-holidayDate="{ row }"><span class="whitespace-nowrap font-medium">{{ fmtDate(row.holidayDate) }}</span></template>
      <template #cell-day="{ row }">{{ weekday(row.holidayDate) }}</template>
      <template #cell-holidayType="{ row }"><StatusBadge :value="row.holidayType" /></template>
      <template #cell-description="{ row }"><span class="text-xs text-slate-500">{{ row.description }}</span></template>
    </DataTable>
  </div>
</template>
