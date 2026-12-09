<script setup lang="ts">
import type { Column, PerformanceReview } from '~/types/api'

useHead({ title: 'Performance · HR Portal' })

const departments = useDepartments()
const filters = reactive({ search: '', departmentId: '' as number | '', status: '' })
const { result, loading, error, sortBy, sortDir, load, sort, goTo } = usePagedList<PerformanceReview>('/performance-reviews', filters, { sortBy: 'employee' })

const ratingTone = (r: number) => (r >= 4 ? 'text-emerald-600' : r >= 3 ? 'text-slate-900' : 'text-amber-600')

const columns: Column[] = [
  { key: 'employee', label: 'Employee', sort: 'employee' },
  { key: 'period', label: 'Review period' },
  { key: 'rating', label: 'Rating', sort: 'rating' },
  { key: 'reviewer', label: 'Reviewer' },
  { key: 'comments', label: 'Comments', class: 'min-w-[16rem]' },
  { key: 'status', label: 'Status' },
]
</script>

<template>
  <div>
    <PageHeader title="Performance" subtitle="Performance reviews, rated 1 (low) to 5 (outstanding)." />

    <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-3">
      <input v-model="filters.search" type="search" maxlength="100" class="input" placeholder="Employee ID or name" aria-label="Search" />
      <select v-model="filters.departmentId" class="input" aria-label="Department">
        <option value="">All departments</option>
        <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }}</option>
      </select>
      <select v-model="filters.status" class="input" aria-label="Status">
        <option value="">All statuses</option>
        <option>Draft</option><option>Submitted</option><option>Acknowledged</option>
      </select>
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="result?.items" :paged="result" :loading="loading" :sort-by="sortBy" :sort-dir="sortDir" @sort="sort" @page="goTo">
      <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
      <template #cell-period="{ row }"><span class="whitespace-nowrap text-xs">{{ fmtDate(row.reviewPeriodStart) }} – {{ fmtDate(row.reviewPeriodEnd) }}</span></template>
      <template #cell-rating="{ row }">
        <span class="whitespace-nowrap">
          <span class="text-base font-semibold tabular-nums" :class="ratingTone(row.rating)">{{ row.rating.toFixed(1) }}</span>
          <span class="ml-1 text-amber-400" aria-hidden="true">{{ '★'.repeat(Math.round(row.rating)) }}</span><span class="text-slate-200" aria-hidden="true">{{ '★'.repeat(5 - Math.round(row.rating)) }}</span>
        </span>
      </template>
      <template #cell-comments="{ row }"><span class="text-xs text-slate-600">{{ row.comments }}</span></template>
      <template #cell-status="{ row }"><StatusBadge :value="row.status" /></template>
    </DataTable>
  </div>
</template>
