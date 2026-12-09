<script setup lang="ts">
import type { AttendanceRecord, AttendanceSummary, Column } from '~/types/api'

useHead({ title: 'Attendance · HR Portal' })

const api = useApi()
const departments = useDepartments()
const summary = ref<AttendanceSummary | null>(null)

const filters = reactive({
  from: '',
  to: '',
  departmentId: '' as number | '',
  status: '',
  search: '',
  suspiciousOnly: false as boolean | '',
})

const list = usePagedList<AttendanceRecord>('/attendance', filters, { pageSize: 20, manual: true })

async function loadSummary() {
  try {
    const { status: _status, ...rest } = toRaw(filters)
    summary.value = await api.get<AttendanceSummary>('/attendance/summary', rest)
  } catch {
    /* table shows the error */
  }
}

// Summary ignores the status filter so the status tiles always show the full breakdown.
watch(() => [filters.from, filters.to, filters.departmentId, filters.search, filters.suspiciousOnly], loadSummary)

onMounted(async () => {
  // The API defaults to the last 7 days that have data; adopt that range in the date inputs.
  await loadSummary()
  if (summary.value?.from && summary.value?.to) {
    filters.from = summary.value.from
    filters.to = summary.value.to
  } else {
    list.load()
  }
})

function setStatus(code: string) {
  filters.status = filters.status === code ? '' : code
}

const tone: Record<string, string> = {
  PRESENT: 'text-emerald-600',
  LATE: 'text-amber-600',
  ABSENT: 'text-rose-600',
  MISSING_IN: 'text-rose-600',
  MISSING_OUT: 'text-rose-600',
}

const columns: Column[] = [
  { key: 'attendanceDate', label: 'Date', sort: 'date' },
  { key: 'employee', label: 'Employee', sort: 'employee' },
  { key: 'inTime', label: 'In', sort: 'intime' },
  { key: 'outTime', label: 'Out' },
  { key: 'workMinutes', label: 'Worked', align: 'right' },
  { key: 'status', label: 'Status', sort: 'status' },
  { key: 'source', label: 'Source' },
  { key: 'remarks', label: 'Remarks', class: 'min-w-[14rem]' },
]
</script>

<template>
  <div>
    <PageHeader title="Attendance" subtitle="Daily clock-in / clock-out records (Asia/Colombo time).">
      <button class="btn-secondary" :disabled="list.loading.value" @click="list.load(); loadSummary()">Refresh</button>
    </PageHeader>

    <section v-if="summary" class="mb-4 grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5">
      <button
        v-for="s in summary.byStatus"
        :key="s.code"
        class="card p-3 text-left transition hover:border-brand-300"
        :class="filters.status === s.code ? 'border-brand-500 ring-1 ring-brand-500' : ''"
        @click="setStatus(s.code)"
      >
        <p class="text-xs text-slate-500">{{ s.name }}</p>
        <p class="mt-1 text-xl font-semibold tabular-nums" :class="tone[s.code] ?? 'text-slate-900'">{{ s.count }}</p>
      </button>
    </section>

    <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-2 lg:grid-cols-6">
      <label class="text-xs text-slate-500">From
        <input v-model="filters.from" type="date" class="input mt-1" :min="summary?.firstAvailable ?? undefined" :max="filters.to || undefined" />
      </label>
      <label class="text-xs text-slate-500">To
        <input v-model="filters.to" type="date" class="input mt-1" :min="filters.from || undefined" :max="summary?.lastAvailable ?? undefined" />
      </label>
      <label class="text-xs text-slate-500">Department
        <select v-model="filters.departmentId" class="input mt-1">
          <option value="">All departments</option>
          <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }}</option>
        </select>
      </label>
      <label class="text-xs text-slate-500">Status
        <select v-model="filters.status" class="input mt-1">
          <option value="">All statuses</option>
          <option v-for="s in summary?.byStatus ?? []" :key="s.code" :value="s.code">{{ s.name }}</option>
        </select>
      </label>
      <label class="text-xs text-slate-500">Employee
        <input v-model="filters.search" type="search" maxlength="100" class="input mt-1" placeholder="ID or name" />
      </label>
      <label class="flex items-end gap-2 pb-2 text-sm text-slate-700">
        <input v-model="filters.suspiciousOnly" type="checkbox" class="h-4 w-4 rounded border-slate-300" />
        Suspicious only <span v-if="summary" class="text-xs text-slate-400">({{ summary.suspiciousRecords }})</span>
      </label>
    </div>

    <ErrorState v-if="list.error.value && !list.result.value" :message="list.error.value" @retry="list.load" />
    <DataTable
      v-else
      :columns="columns"
      :rows="list.result.value?.items"
      :paged="list.result.value"
      :loading="list.loading.value"
      :sort-by="list.sortBy.value"
      :sort-dir="list.sortDir.value"
      :row-class="(r: AttendanceRecord) => (r.isSuspicious ? 'bg-rose-50/50' : undefined)"
      @sort="list.sort"
      @page="list.goTo"
    >
      <template #cell-attendanceDate="{ row }"><span class="whitespace-nowrap">{{ fmtDate(row.attendanceDate) }}</span></template>
      <template #cell-employee="{ row }"><EmployeeCell :employee="row.employee" /></template>
      <template #cell-inTime="{ row }"><span class="font-mono text-xs">{{ fmtTime(row.inTime) }}</span></template>
      <template #cell-outTime="{ row }"><span class="font-mono text-xs">{{ fmtTime(row.outTime) }}</span></template>
      <template #cell-workMinutes="{ row }"><span class="tabular-nums">{{ fmtMinutes(row.workMinutes) }}</span></template>
      <template #cell-status="{ row }">
        <div class="flex flex-wrap gap-1">
          <StatusBadge :value="row.status" />
          <StatusBadge v-if="row.isSuspicious" value="Suspicious" />
        </div>
      </template>
      <template #cell-source="{ row }"><span class="text-xs">{{ row.source }}</span></template>
      <template #cell-remarks="{ row }"><span class="text-xs text-slate-500">{{ row.remarks ?? '' }}</span></template>
    </DataTable>
  </div>
</template>
