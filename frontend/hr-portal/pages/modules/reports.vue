<script setup lang="ts">
import { computed } from 'vue'
import type { Column, HeadcountRow, LateArrivalRow, LeaveUsageRow, MonthlyAttendanceReport, ReportPeriods } from '~/types/api'

useHead({ title: 'HR Reports · HR Portal' })

const api = useApi()
type Tab = 'attendance' | 'late' | 'leave' | 'headcount'
const tabs: { k: Tab; l: string }[] = [
  { k: 'attendance', l: 'Monthly attendance' },
  { k: 'late', l: 'Late arrivals' },
  { k: 'leave', l: 'Leave usage' },
  { k: 'headcount', l: 'Headcount' },
]
const tab = ref<Tab>('attendance')
const periods = ref<ReportPeriods | null>(null)
const month = ref('') // "2026-11"
const lateFrom = ref('')
const lateTo = ref('')
const leaveYear = ref(new Date().getFullYear())

const attendance = useLoad(() => {
  const [y, m] = month.value.split('-').map(Number)
  return api.get<MonthlyAttendanceReport>('/reports/attendance-monthly', { year: y, month: m })
}, { immediate: false })
const late = useLoad(() => api.get<LateArrivalRow[]>('/reports/late-arrivals', { from: lateFrom.value, to: lateTo.value, top: 20 }), { immediate: false })
const leave = useLoad(() => api.get<LeaveUsageRow[]>('/reports/leave-usage', { year: leaveYear.value }), { immediate: false })
const headcount = useLoad(() => api.get<HeadcountRow[]>('/reports/headcount'), { immediate: false })

watch(month, () => month.value && attendance.load())
watch([lateFrom, lateTo], () => lateFrom.value && lateTo.value && late.load())
watch(leaveYear, () => leave.load())
watch(tab, (t: Tab) => {
  if (t === 'leave' && !leave.data.value) leave.load()
  if (t === 'headcount' && !headcount.data.value) headcount.load()
})

onMounted(async () => {
  try {
    periods.value = await api.get<ReportPeriods>('/reports/periods')
  } catch (e) {
    attendance.error.value = (e as { message: string }).message
    return
  }
  // Default to the latest complete month (the current month is usually partial).
  const months = periods.value.attendanceMonths
  const pick = months.length > 1 ? months[1]! : months[0]
  if (pick) month.value = `${pick.year}-${pick.month}`
  if (periods.value.lastDate) {
    lateTo.value = periods.value.lastDate
    lateFrom.value = addDays(periods.value.lastDate, -29)
  }
})

const attendanceTotals = computed(() => {
  const rows = attendance.data.value?.rows ?? []
  const sum = (k: keyof (typeof rows)[number]) => rows.reduce((a, r) => a + (r[k] as number), 0)
  const present = sum('present')
  const lateCount = sum('late')
  return {
    employees: sum('employees'), present, late: lateCount, absent: sum('absent'), onLeave: sum('onLeave'), halfDay: sum('halfDay'),
    missingPunch: sum('missingPunch'), suspicious: sum('suspicious'),
    punctuality: present + lateCount ? Math.round((present * 1000) / (present + lateCount)) / 10 : 0,
  }
})

const leaveTypes = computed(() => [...new Set((leave.data.value ?? []).map((r) => r.leaveType))].sort())
const leaveMatrix = computed<[string, Record<string, number>][]>(() => {
  const m = new Map<string, Record<string, number>>()
  for (const r of leave.data.value ?? []) m.set(r.department, { ...(m.get(r.department) ?? {}), [r.leaveType]: r.days })
  return [...m.entries()]
})

const headcountByDept = computed<[string, { total: number; types: Record<string, number>; locations: Set<string> }][]>(() => {
  const m = new Map<string, { total: number; types: Record<string, number>; locations: Set<string> }>()
  for (const r of headcount.data.value ?? []) {
    const e = m.get(r.department) ?? { total: 0, types: {}, locations: new Set<string>() }
    e.total += r.employees
    e.types[r.employmentType] = (e.types[r.employmentType] ?? 0) + r.employees
    e.locations.add(r.workLocation)
    m.set(r.department, e)
  }
  return [...m.entries()]
})
const employmentTypes = computed(() => [...new Set((headcount.data.value ?? []).map((r) => r.employmentType))].sort())

const lateColumns: Column[] = [
  { key: 'rank', label: '#' },
  { key: 'employee', label: 'Employee' },
  { key: 'lateDays', label: 'Late days', align: 'right' },
  { key: 'workedDays', label: 'Days worked', align: 'right' },
  { key: 'latePercent', label: 'Late %', align: 'right' },
  { key: 'averageMinutesLate', label: 'Avg. minutes late', align: 'right' },
]
</script>

<template>
  <div>
    <PageHeader title="HR Reports" subtitle="Reports calculated live from attendance, leave and employee records." />

    <div class="mb-4 flex flex-wrap gap-1 border-b border-slate-200">
      <button
        v-for="t in tabs"
        :key="t.k"
        class="-mb-px border-b-2 px-4 py-2 text-sm font-medium"
        :class="tab === t.k ? 'border-brand-600 text-brand-700' : 'border-transparent text-slate-500 hover:text-slate-800'"
        @click="tab = t.k"
      >
        {{ t.l }}
      </button>
    </div>

    <!-- Monthly attendance -->
    <section v-if="tab === 'attendance'">
      <div class="card mb-4 flex flex-wrap items-center gap-3 p-4">
        <select v-model="month" class="input max-w-xs" aria-label="Month">
          <option v-for="p in periods?.attendanceMonths ?? []" :key="`${p.year}-${p.month}`" :value="`${p.year}-${p.month}`">{{ fmtPeriod(p.year, p.month) }}</option>
        </select>
        <p v-if="attendance.data.value" class="text-sm text-slate-500">
          {{ attendance.data.value.workingDays }} working days with data · punctuality = on-time ÷ (on-time + late)
        </p>
      </div>
      <LoadingState v-if="attendance.loading.value && !attendance.data.value" />
      <ErrorState v-else-if="attendance.error.value" :message="attendance.error.value" @retry="attendance.load" />
      <div v-else-if="attendance.data.value" class="card overflow-x-auto" :class="{ 'opacity-60': attendance.loading.value }">
        <table class="min-w-full divide-y divide-slate-200 text-sm">
          <thead class="bg-slate-50 text-slate-600">
            <tr>
              <th class="px-4 py-3 text-left font-medium">Department</th>
              <th v-for="h in ['Employees', 'On time', 'Late', 'Absent', 'On leave', 'Half day', 'Missing punch', 'Suspicious', 'Punctuality']" :key="h" class="whitespace-nowrap px-3 py-3 text-right font-medium">{{ h }}</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-slate-100 tabular-nums">
            <tr v-for="r in attendance.data.value.rows" :key="r.department" class="hover:bg-slate-50">
              <td class="px-4 py-2 font-medium text-slate-800">{{ r.department }}</td>
              <td class="px-3 py-2 text-right">{{ r.employees }}</td>
              <td class="px-3 py-2 text-right text-emerald-700">{{ r.present }}</td>
              <td class="px-3 py-2 text-right text-amber-700">{{ r.late }}</td>
              <td class="px-3 py-2 text-right text-rose-700">{{ r.absent }}</td>
              <td class="px-3 py-2 text-right">{{ r.onLeave }}</td>
              <td class="px-3 py-2 text-right">{{ r.halfDay }}</td>
              <td class="px-3 py-2 text-right">{{ r.missingPunch }}</td>
              <td class="px-3 py-2 text-right">{{ r.suspicious }}</td>
              <td class="px-3 py-2 text-right">
                <span class="font-semibold" :class="r.punctualityPercent >= 80 ? 'text-emerald-700' : r.punctualityPercent >= 65 ? 'text-amber-700' : 'text-rose-700'">{{ r.punctualityPercent }}%</span>
              </td>
            </tr>
          </tbody>
          <tfoot class="bg-slate-50 font-semibold tabular-nums text-slate-900">
            <tr>
              <td class="px-4 py-2">Total</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.employees }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.present }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.late }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.absent }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.onLeave }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.halfDay }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.missingPunch }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.suspicious }}</td>
              <td class="px-3 py-2 text-right">{{ attendanceTotals.punctuality }}%</td>
            </tr>
          </tfoot>
        </table>
      </div>
    </section>

    <!-- Late arrivals -->
    <section v-else-if="tab === 'late'">
      <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-3">
        <label class="text-xs text-slate-500">From<input v-model="lateFrom" type="date" class="input mt-1" :min="periods?.firstDate ?? undefined" :max="lateTo || undefined" /></label>
        <label class="text-xs text-slate-500">To<input v-model="lateTo" type="date" class="input mt-1" :min="lateFrom || undefined" :max="periods?.lastDate ?? undefined" /></label>
        <p class="self-end pb-2 text-xs text-slate-500">Top 20 employees by number of late arrivals.</p>
      </div>
      <ErrorState v-if="late.error.value" :message="late.error.value" @retry="late.load" />
      <DataTable v-else :columns="lateColumns" :rows="late.data.value ?? undefined" :loading="late.loading.value" row-key="rank" empty-text="No late arrivals in this period.">
        <template #cell-rank="{ row }"><span class="text-slate-400">{{ (late.data.value ?? []).indexOf(row) + 1 }}</span></template>
        <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
        <template #cell-lateDays="{ row }"><span class="font-semibold tabular-nums text-amber-700">{{ row.lateDays }}</span></template>
        <template #cell-workedDays="{ row }"><span class="tabular-nums">{{ row.workedDays }}</span></template>
        <template #cell-latePercent="{ row }"><span class="tabular-nums">{{ row.latePercent }}%</span></template>
        <template #cell-averageMinutesLate="{ row }"><span class="tabular-nums">{{ row.averageMinutesLate }} min</span></template>
      </DataTable>
    </section>

    <!-- Leave usage -->
    <section v-else-if="tab === 'leave'">
      <div class="card mb-4 flex items-center gap-3 p-4">
        <button class="btn-secondary" @click="leaveYear--">◀</button>
        <span class="w-14 text-center font-medium tabular-nums">{{ leaveYear }}</span>
        <button class="btn-secondary" @click="leaveYear++">▶</button>
        <p class="text-sm text-slate-500">Approved leave days by department and leave type.</p>
      </div>
      <LoadingState v-if="leave.loading.value && !leave.data.value" />
      <ErrorState v-else-if="leave.error.value" :message="leave.error.value" @retry="leave.load" />
      <p v-else-if="!leaveMatrix.length" class="card p-10 text-center text-sm text-slate-500">No approved leave in {{ leaveYear }}.</p>
      <div v-else class="card overflow-x-auto">
        <table class="min-w-full divide-y divide-slate-200 text-sm">
          <thead class="bg-slate-50 text-slate-600">
            <tr>
              <th class="px-4 py-3 text-left font-medium">Department</th>
              <th v-for="t in leaveTypes" :key="t" class="whitespace-nowrap px-3 py-3 text-right font-medium">{{ t }}</th>
              <th class="px-3 py-3 text-right font-medium">Total days</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-slate-100 tabular-nums">
            <tr v-for="[dept, days] in leaveMatrix" :key="dept" class="hover:bg-slate-50">
              <td class="px-4 py-2 font-medium text-slate-800">{{ dept }}</td>
              <td v-for="t in leaveTypes" :key="t" class="px-3 py-2 text-right">{{ days[t] ?? '—' }}</td>
              <td class="px-3 py-2 text-right font-semibold">{{ Object.values(days).reduce((a, b) => a + b, 0) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <!-- Headcount -->
    <section v-else>
      <LoadingState v-if="headcount.loading.value && !headcount.data.value" />
      <ErrorState v-else-if="headcount.error.value" :message="headcount.error.value" @retry="headcount.load" />
      <div v-else class="card overflow-x-auto">
        <table class="min-w-full divide-y divide-slate-200 text-sm">
          <thead class="bg-slate-50 text-slate-600">
            <tr>
              <th class="px-4 py-3 text-left font-medium">Department</th>
              <th v-for="t in employmentTypes" :key="t" class="px-3 py-3 text-right font-medium">{{ t }}</th>
              <th class="px-3 py-3 text-right font-medium">Total</th>
              <th class="px-4 py-3 text-left font-medium">Locations</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-slate-100 tabular-nums">
            <tr v-for="[dept, e] in headcountByDept" :key="dept" class="hover:bg-slate-50">
              <td class="px-4 py-2 font-medium text-slate-800">{{ dept }}</td>
              <td v-for="t in employmentTypes" :key="t" class="px-3 py-2 text-right">{{ e.types[t] ?? '—' }}</td>
              <td class="px-3 py-2 text-right font-semibold">{{ e.total }}</td>
              <td class="px-4 py-2 text-xs text-slate-500">{{ [...e.locations].join(', ') }}</td>
            </tr>
          </tbody>
          <tfoot class="bg-slate-50 font-semibold tabular-nums">
            <tr>
              <td class="px-4 py-2">Total</td>
              <td v-for="t in employmentTypes" :key="t" class="px-3 py-2 text-right">{{ headcountByDept.reduce((a, [, e]) => a + (e.types[t] ?? 0), 0) }}</td>
              <td class="px-3 py-2 text-right">{{ headcountByDept.reduce((a, [, e]) => a + e.total, 0) }}</td>
              <td />
            </tr>
          </tfoot>
        </table>
      </div>
    </section>
  </div>
</template>
