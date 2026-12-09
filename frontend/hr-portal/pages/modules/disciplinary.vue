<script setup lang="ts">
import type { Column, DisciplinaryRecord } from '~/types/api'

useHead({ title: 'Disciplinary Records · HR Portal' })

const filters = reactive({ search: '', status: '', category: '' })
const { result, loading, error, sortBy, sortDir, load, sort, goTo } = usePagedList<DisciplinaryRecord>('/disciplinary', filters, { sortBy: 'date', sortDir: 'desc' })

const columns: Column[] = [
  { key: 'caseNumber', label: 'Case' },
  { key: 'employee', label: 'Employee' },
  { key: 'incidentDate', label: 'Incident date', sort: 'date' },
  { key: 'category', label: 'Category' },
  { key: 'description', label: 'Description', class: 'min-w-[16rem]' },
  { key: 'actionTaken', label: 'Action' },
  { key: 'status', label: 'Status' },
  { key: 'issuedBy', label: 'Issued by' },
]
</script>

<template>
  <div>
    <PageHeader title="Disciplinary Records" subtitle="Cases handled under the Disciplinary Procedures policy. Confidential." />

    <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-3">
      <input v-model="filters.search" type="search" maxlength="100" class="input" placeholder="Case number, employee ID or name" aria-label="Search" />
      <select v-model="filters.status" class="input" aria-label="Status">
        <option value="">All statuses</option>
        <option>Open</option><option>Under Review</option><option>Closed</option>
      </select>
      <select v-model="filters.category" class="input" aria-label="Category">
        <option value="">All categories</option>
        <option>Attendance</option><option>Conduct</option><option>Policy Breach</option><option>Performance</option><option>Safety</option>
      </select>
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="result?.items" :paged="result" :loading="loading" :sort-by="sortBy" :sort-dir="sortDir" @sort="sort" @page="goTo">
      <template #cell-caseNumber="{ row }"><span class="whitespace-nowrap font-mono text-xs">{{ row.caseNumber }}</span></template>
      <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
      <template #cell-incidentDate="{ row }"><span class="whitespace-nowrap">{{ fmtDate(row.incidentDate) }}</span></template>
      <template #cell-description="{ row }"><span class="text-xs text-slate-600">{{ row.description }}</span></template>
      <template #cell-actionTaken="{ row }"><StatusBadge :value="row.actionTaken" /></template>
      <template #cell-status="{ row }">
        <StatusBadge :value="row.status" />
        <p v-if="row.closedDate" class="mt-1 whitespace-nowrap text-xs text-slate-400">{{ fmtDate(row.closedDate) }}</p>
      </template>
      <template #cell-issuedBy="{ row }"><span class="text-xs">{{ row.issuedBy ?? '—' }}</span></template>
    </DataTable>
  </div>
</template>
