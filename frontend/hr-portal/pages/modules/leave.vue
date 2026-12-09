<script setup lang="ts">
import type { Column, LeaveApplication, LeaveBalance, LeaveSummary } from '~/types/api'

useHead({ title: 'Leave · HR Portal' })

const api = useApi()
const departments = useDepartments()
const summary = ref<LeaveSummary | null>(null)
const tab = ref<'applications' | 'balances'>('applications')

const appFilters = reactive({ status: '', leaveTypeId: '' as number | '', departmentId: '' as number | '', search: '' })
const apps = usePagedList<LeaveApplication>('/leave/applications', appFilters)

const balFilters = reactive({ year: new Date().getFullYear(), leaveTypeId: '' as number | '', departmentId: '' as number | '', search: '' })
const bals = usePagedList<LeaveBalance>('/leave/balances', balFilters, { manual: true })
watch(tab, (t: 'applications' | 'balances') => {
  if (t === 'balances' && !bals.result.value) bals.load()
})

onMounted(async () => {
  try {
    summary.value = await api.get<LeaveSummary>('/leave/summary')
  } catch {
    /* tiles are optional */
  }
})

const appColumns: Column[] = [
  { key: 'employee', label: 'Employee', sort: 'employee' },
  { key: 'leaveType', label: 'Type' },
  { key: 'period', label: 'Period', sort: 'start' },
  { key: 'totalDays', label: 'Days', align: 'right' },
  { key: 'status', label: 'Status', sort: 'status' },
  { key: 'approvedBy', label: 'Decided by' },
  { key: 'appliedAt', label: 'Applied', sort: 'applied' },
]

const balColumns: Column[] = [
  { key: 'employee', label: 'Employee', sort: 'employee' },
  { key: 'leaveType', label: 'Type' },
  { key: 'entitledDays', label: 'Entitled', align: 'right' },
  { key: 'usedDays', label: 'Used', align: 'right', sort: 'used' },
  { key: 'remainingDays', label: 'Remaining', align: 'right', sort: 'remaining' },
  { key: 'usage', label: 'Usage', class: 'w-40' },
]
</script>

<template>
  <div>
    <PageHeader title="Leave" subtitle="Leave applications, approvals and balances." />

    <section v-if="summary" class="mb-6 grid grid-cols-2 gap-4 lg:grid-cols-4">
      <StatCard label="Pending applications" :value="summary.pending" tone="warn" />
      <StatCard label="Approved" :value="summary.approved" tone="good" />
      <StatCard label="Rejected" :value="summary.rejected" tone="bad" />
      <StatCard label="Approved days this year" :value="fmtNumber(summary.approvedDaysThisYear, 1)" />
    </section>

    <div class="mb-4 flex gap-1 border-b border-slate-200">
      <button
        v-for="t in [{ k: 'applications', l: 'Applications' }, { k: 'balances', l: 'Balances' }] as const"
        :key="t.k"
        class="-mb-px border-b-2 px-4 py-2 text-sm font-medium"
        :class="tab === t.k ? 'border-brand-600 text-brand-700' : 'border-transparent text-slate-500 hover:text-slate-800'"
        @click="tab = t.k"
      >
        {{ t.l }}
      </button>
    </div>

    <template v-if="tab === 'applications'">
      <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-2 lg:grid-cols-4">
        <input v-model="appFilters.search" type="search" maxlength="100" class="input" placeholder="Employee ID or name" aria-label="Search" />
        <select v-model="appFilters.status" class="input" aria-label="Status">
          <option value="">All statuses</option>
          <option>Pending</option><option>Approved</option><option>Rejected</option><option>Cancelled</option>
        </select>
        <select v-model="appFilters.leaveTypeId" class="input" aria-label="Leave type">
          <option value="">All leave types</option>
          <option v-for="t in summary?.leaveTypes ?? []" :key="t.id" :value="t.id">{{ t.name }}</option>
        </select>
        <select v-model="appFilters.departmentId" class="input" aria-label="Department">
          <option value="">All departments</option>
          <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }}</option>
        </select>
      </div>
      <ErrorState v-if="apps.error.value && !apps.result.value" :message="apps.error.value" @retry="apps.load" />
      <DataTable
        v-else
        :columns="appColumns"
        :rows="apps.result.value?.items"
        :paged="apps.result.value"
        :loading="apps.loading.value"
        :sort-by="apps.sortBy.value"
        :sort-dir="apps.sortDir.value"
        @sort="apps.sort"
        @page="apps.goTo"
      >
        <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
        <template #cell-period="{ row }">
          <span class="whitespace-nowrap">{{ fmtDate(row.startDate) }}<template v-if="row.endDate !== row.startDate"> – {{ fmtDate(row.endDate) }}</template></span>
        </template>
        <template #cell-totalDays="{ row }"><span class="tabular-nums">{{ fmtNumber(row.totalDays, 1) }}</span></template>
        <template #cell-status="{ row }"><StatusBadge :value="row.status" /></template>
        <template #cell-approvedBy="{ row }">
          <span v-if="row.approvedBy">{{ row.approvedBy }}<span class="block text-xs text-slate-400">{{ fmtDateTime(row.decidedAt) }}</span></span>
          <span v-else class="text-slate-400">—</span>
        </template>
        <template #cell-appliedAt="{ row }"><span class="whitespace-nowrap text-xs">{{ fmtDateTime(row.appliedAt) }}</span></template>
      </DataTable>
    </template>

    <template v-else>
      <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-2 lg:grid-cols-4">
        <input v-model="balFilters.search" type="search" maxlength="100" class="input" placeholder="Employee ID or name" aria-label="Search" />
        <input v-model.number="balFilters.year" type="number" min="2000" max="2100" class="input" aria-label="Year" />
        <select v-model="balFilters.leaveTypeId" class="input" aria-label="Leave type">
          <option value="">All leave types</option>
          <option v-for="t in summary?.leaveTypes ?? []" :key="t.id" :value="t.id">{{ t.name }}</option>
        </select>
        <select v-model="balFilters.departmentId" class="input" aria-label="Department">
          <option value="">All departments</option>
          <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }}</option>
        </select>
      </div>
      <ErrorState v-if="bals.error.value && !bals.result.value" :message="bals.error.value" @retry="bals.load" />
      <DataTable
        v-else
        :columns="balColumns"
        :rows="bals.result.value?.items"
        :paged="bals.result.value"
        :loading="bals.loading.value"
        :sort-by="bals.sortBy.value"
        :sort-dir="bals.sortDir.value"
        @sort="bals.sort"
        @page="bals.goTo"
      >
        <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
        <template #cell-entitledDays="{ row }"><span class="tabular-nums">{{ fmtNumber(row.entitledDays, 1) }}</span></template>
        <template #cell-usedDays="{ row }"><span class="tabular-nums">{{ fmtNumber(row.usedDays, 1) }}</span></template>
        <template #cell-remainingDays="{ row }"><span class="font-medium tabular-nums">{{ fmtNumber(row.remainingDays, 1) }}</span></template>
        <template #cell-usage="{ row }">
          <span class="mt-1.5 block h-2 rounded-full bg-slate-100">
            <span class="block h-2 rounded-full bg-brand-500" :style="{ width: `${row.entitledDays ? Math.min(100, (row.usedDays / row.entitledDays) * 100) : 0}%` }" />
          </span>
        </template>
      </DataTable>

      <div v-if="summary" class="card mt-6 p-5">
        <h2 class="mb-3 text-base font-semibold text-slate-900">Leave types</h2>
        <ul class="grid grid-cols-1 gap-2 text-sm sm:grid-cols-2 lg:grid-cols-3">
          <li v-for="t in summary.leaveTypes" :key="t.id" class="flex items-center justify-between rounded-lg border border-slate-100 px-3 py-2">
            <span>{{ t.name }} <span class="font-mono text-xs text-slate-400">{{ t.code }}</span></span>
            <span class="text-xs text-slate-500">
              {{ t.annualEntitlementDays }} days · {{ t.isPaid ? 'paid' : 'unpaid' }}<template v-if="t.requiresDocument"> · document</template>
            </span>
          </li>
        </ul>
      </div>
    </template>
  </div>
</template>
