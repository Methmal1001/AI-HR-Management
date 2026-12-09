<script setup lang="ts">
import type { Column, Payroll, PayrollSummary } from '~/types/api'

useHead({ title: 'Payroll Information · HR Portal' })

const api = useApi()
const departments = useDepartments()
const summary = ref<PayrollSummary | null>(null)
const period = ref('') // "2026-11"
const filters = reactive({ year: '' as number | '', month: '' as number | '', departmentId: '' as number | '', search: '' })
const { result, loading, error, sortBy, sortDir, load, sort, goTo } = usePagedList<Payroll>('/payroll', filters, { manual: true, sortBy: 'employee' })

async function loadSummary() {
  try {
    summary.value = await api.get<PayrollSummary>('/payroll/summary', { year: filters.year, month: filters.month, departmentId: filters.departmentId })
  } catch {
    /* table shows the error */
  }
}

watch(period, (p: string) => {
  const [y, m] = p ? p.split('-').map(Number) : []
  filters.year = y ?? ''
  filters.month = m ?? ''
})
watch(() => [filters.year, filters.month, filters.departmentId], loadSummary)

onMounted(async () => {
  await loadSummary()
  const latest = summary.value?.periods[0]
  if (latest) period.value = `${latest.year}-${latest.month}` // triggers the list load via the filter watcher
  else load()
})

const columns: Column[] = [
  { key: 'employee', label: 'Employee', sort: 'employee' },
  { key: 'period', label: 'Period', sort: 'period' },
  { key: 'basicSalary', label: 'Basic', align: 'right' },
  { key: 'allowances', label: 'Allowances', align: 'right' },
  { key: 'overtimePay', label: 'Overtime', align: 'right' },
  { key: 'grossSalary', label: 'Gross', align: 'right', sort: 'gross' },
  { key: 'epfEmployee', label: 'EPF 8%', align: 'right' },
  { key: 'otherDeductions', label: 'Other ded.', align: 'right' },
  { key: 'netSalary', label: 'Net', align: 'right', sort: 'net' },
  { key: 'employer', label: 'EPF 12% / ETF 3%', align: 'right' },
]
</script>

<template>
  <div>
    <PageHeader title="Payroll Information" subtitle="Monthly salary summaries (LKR). Confidential — HR and Finance only." />

    <section v-if="summary" class="mb-6 grid grid-cols-2 gap-4 lg:grid-cols-4">
      <StatCard label="Employees paid" :value="summary.employees" :hint="summary.month ? fmtPeriod(summary.year!, summary.month) : 'All periods'" />
      <StatCard label="Total gross (LKR)" :value="fmtMoney(summary.totalGross)" />
      <StatCard label="Total net (LKR)" :value="fmtMoney(summary.totalNet)" tone="good" />
      <StatCard label="EPF + ETF employer (LKR)" :value="fmtMoney(summary.totalEpfEmployer + summary.totalEtf)" :hint="`Employee EPF ${fmtMoney(summary.totalEpfEmployee)}`" />
    </section>

    <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-3">
      <select v-model="period" class="input" aria-label="Pay period">
        <option value="">All periods</option>
        <option v-for="p in summary?.periods ?? []" :key="`${p.year}-${p.month}`" :value="`${p.year}-${p.month}`">{{ fmtPeriod(p.year, p.month) }}</option>
      </select>
      <select v-model="filters.departmentId" class="input" aria-label="Department">
        <option value="">All departments</option>
        <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }}</option>
      </select>
      <input v-model="filters.search" type="search" maxlength="100" class="input" placeholder="Employee ID or name" aria-label="Search" />
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="result?.items" :paged="result" :loading="loading" :sort-by="sortBy" :sort-dir="sortDir" @sort="sort" @page="goTo">
      <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
      <template #cell-period="{ row }"><span class="whitespace-nowrap">{{ fmtPeriod(row.payYear, row.payMonth) }}</span></template>
      <template v-for="k in ['basicSalary', 'allowances', 'overtimePay', 'epfEmployee', 'otherDeductions']" :key="k" #[`cell-${k}`]="{ row }">
        <span class="whitespace-nowrap tabular-nums">{{ fmtMoney(row[k as keyof Payroll] as number) }}</span>
      </template>
      <template #cell-grossSalary="{ row }"><span class="whitespace-nowrap font-medium tabular-nums">{{ fmtMoney(row.grossSalary) }}</span></template>
      <template #cell-netSalary="{ row }"><span class="whitespace-nowrap font-semibold tabular-nums text-emerald-700">{{ fmtMoney(row.netSalary) }}</span></template>
      <template #cell-employer="{ row }"><span class="whitespace-nowrap text-xs tabular-nums text-slate-500">{{ fmtMoney(row.epfEmployer) }} / {{ fmtMoney(row.etf) }}</span></template>
    </DataTable>
  </div>
</template>
