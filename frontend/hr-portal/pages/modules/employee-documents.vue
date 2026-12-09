<script setup lang="ts">
import type { Column, EmployeeDocument } from '~/types/api'

useHead({ title: 'Employee Documents · HR Portal' })

const filters = reactive({ search: '', documentType: '' })
const { result, loading, error, sortBy, sortDir, load, sort, goTo } = usePagedList<EmployeeDocument>('/employee-documents', filters, { sortBy: 'employee' })

const size = (b: number) => (b <= 0 ? '—' : b < 1024 * 1024 ? `${(b / 1024).toFixed(1)} KB` : `${(b / 1024 / 1024).toFixed(1)} MB`)

const columns: Column[] = [
  { key: 'employee', label: 'Employee', sort: 'employee' },
  { key: 'documentType', label: 'Document type', sort: 'type' },
  { key: 'fileName', label: 'File name' },
  { key: 'size', label: 'Size', align: 'right' },
  { key: 'createdAt', label: 'Uploaded', sort: 'uploaded' },
]
</script>

<template>
  <div>
    <PageHeader title="Employee Documents" subtitle="Document records per employee (appointment letters, certificates, …)." />

    <p class="mb-4 rounded-lg border border-slate-200 bg-slate-50 px-4 py-2 text-sm text-slate-600">
      Sample data holds document metadata only. No files are stored, so downloads are not available.
    </p>

    <div class="card mb-4 flex flex-col gap-3 p-4 sm:flex-row">
      <input v-model="filters.search" type="search" maxlength="100" class="input sm:max-w-sm" placeholder="Employee ID, name or file name" aria-label="Search" />
      <select v-model="filters.documentType" class="input sm:max-w-xs" aria-label="Document type">
        <option value="">All document types</option>
        <option>Appointment Letter</option>
      </select>
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="result?.items" :paged="result" :loading="loading" :sort-by="sortBy" :sort-dir="sortDir" @sort="sort" @page="goTo">
      <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
      <template #cell-fileName="{ row }"><span class="font-mono text-xs">{{ row.fileName }}</span></template>
      <template #cell-size="{ row }"><span class="tabular-nums text-slate-500">{{ size(row.fileSizeBytes) }}</span></template>
      <template #cell-createdAt="{ row }"><span class="whitespace-nowrap text-xs">{{ fmtDateTime(row.createdAt) }}</span></template>
    </DataTable>
  </div>
</template>
