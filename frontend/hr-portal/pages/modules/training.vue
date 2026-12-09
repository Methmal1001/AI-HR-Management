<script setup lang="ts">
import type { Column, TrainingRecord } from '~/types/api'

useHead({ title: 'Training · HR Portal' })

const departments = useDepartments()
const filters = reactive({ search: '', status: '', departmentId: '' as number | '' })
const { result, loading, error, sortBy, sortDir, load, sort, goTo } = usePagedList<TrainingRecord>('/training', filters, { sortBy: 'start', sortDir: 'desc' })

const columns: Column[] = [
  { key: 'employee', label: 'Employee', sort: 'employee' },
  { key: 'trainingTitle', label: 'Training', sort: 'title' },
  { key: 'provider', label: 'Provider' },
  { key: 'dates', label: 'Dates', sort: 'start' },
  { key: 'status', label: 'Status' },
  { key: 'score', label: 'Score', align: 'right' },
  { key: 'certificateIssued', label: 'Certificate', align: 'center' },
]
</script>

<template>
  <div>
    <PageHeader title="Training" subtitle="Training programmes attended and scheduled." />

    <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-3">
      <input v-model="filters.search" type="search" maxlength="100" class="input" placeholder="Employee or training title" aria-label="Search" />
      <select v-model="filters.status" class="input" aria-label="Status">
        <option value="">All statuses</option>
        <option>Scheduled</option><option>InProgress</option><option>Completed</option><option>Cancelled</option>
      </select>
      <select v-model="filters.departmentId" class="input" aria-label="Department">
        <option value="">All departments</option>
        <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }}</option>
      </select>
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="result?.items" :paged="result" :loading="loading" :sort-by="sortBy" :sort-dir="sortDir" @sort="sort" @page="goTo">
      <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
      <template #cell-trainingTitle="{ row }"><span class="font-medium text-slate-900">{{ row.trainingTitle }}</span></template>
      <template #cell-provider="{ row }"><span class="text-xs">{{ row.provider }}</span></template>
      <template #cell-dates="{ row }">
        <span class="whitespace-nowrap text-xs">{{ fmtDate(row.startDate) }}<template v-if="row.endDate !== row.startDate"> – {{ fmtDate(row.endDate) }}</template></span>
      </template>
      <template #cell-status="{ row }"><StatusBadge :value="row.status" /></template>
      <template #cell-score="{ row }"><span class="tabular-nums">{{ row.score ?? '—' }}</span></template>
      <template #cell-certificateIssued="{ row }"><span :class="row.certificateIssued ? 'text-emerald-600' : 'text-slate-300'">{{ row.certificateIssued ? '✔' : '—' }}</span></template>
    </DataTable>
  </div>
</template>
