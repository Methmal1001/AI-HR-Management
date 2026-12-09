<script setup lang="ts">
import { computed } from 'vue'
import type { Column, Designation } from '~/types/api'

useHead({ title: 'Designations · HR Portal' })

const api = useApi()
const departments = useDepartments()
const departmentId = ref<number | ''>('')
const search = ref('')
const { data, loading, error, load } = useLoad(() => api.get<Designation[]>('/designations', { departmentId: departmentId.value }))
watch(departmentId, load)

const rows = computed<Designation[]>(() => {
  const s = search.value.trim().toLowerCase()
  return (data.value ?? []).filter((d) => !s || d.title.toLowerCase().includes(s) || d.department.toLowerCase().includes(s))
})

const gradeLabel: Record<string, string> = { M1: 'Senior management', M2: 'Management', S1: 'Senior staff', E1: 'Executive', A1: 'Support' }

const columns: Column[] = [
  { key: 'title', label: 'Designation' },
  { key: 'department', label: 'Department' },
  { key: 'grade', label: 'Grade' },
  { key: 'headcount', label: 'Employees', align: 'right' },
  { key: 'isActive', label: 'Status' },
]
</script>

<template>
  <div>
    <PageHeader title="Designations" subtitle="Job titles and grades per department." />

    <div class="card mb-4 flex flex-col gap-3 p-4 sm:flex-row">
      <input v-model="search" type="search" maxlength="100" class="input sm:max-w-sm" placeholder="Search designation…" aria-label="Search" />
      <select v-model="departmentId" class="input sm:max-w-xs" aria-label="Department">
        <option value="">All departments</option>
        <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }}</option>
      </select>
    </div>

    <ErrorState v-if="error" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="rows" :loading="loading">
      <template #cell-title="{ row }"><span class="font-medium text-slate-900">{{ row.title }}</span></template>
      <template #cell-grade="{ row }">
        <span class="font-mono text-xs">{{ row.grade ?? '—' }}</span>
        <span v-if="row.grade" class="ml-1 text-xs text-slate-400">{{ gradeLabel[row.grade] ?? '' }}</span>
      </template>
      <template #cell-headcount="{ row }">
        <NuxtLink :to="{ path: '/employees', query: { departmentId: row.departmentId } }" class="tabular-nums text-brand-700 hover:underline">{{ row.headcount }}</NuxtLink>
      </template>
      <template #cell-isActive="{ row }"><StatusBadge :value="row.isActive ? 'Active' : 'Inactive'" /></template>
    </DataTable>
  </div>
</template>
