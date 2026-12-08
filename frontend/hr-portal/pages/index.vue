<script setup lang="ts">
import type { DashboardSummary } from '~/types/api'

useHead({ title: 'Dashboard · HR Portal' })

const api = useApi()
const toast = useToast()
const summary = ref<DashboardSummary | null>(null)
const loading = ref(true)
const error = ref<string | null>(null)

async function load() {
  loading.value = true
  error.value = null
  try {
    summary.value = await api.get<DashboardSummary>('/dashboard/summary')
  } catch (e) {
    error.value = (e as { message: string }).message
    toast.error(error.value)
  } finally {
    loading.value = false
  }
}

onMounted(load)

const attendanceDateLabel = computed(() =>
  summary.value?.attendanceDate
    ? new Intl.DateTimeFormat('en-LK', { dateStyle: 'medium' }).format(new Date(summary.value.attendanceDate))
    : '—',
)
const cutoffLabel = computed(() => summary.value?.attendance?.cutoff?.slice(0, 5) ?? '09:00')
const maxHeadcount = computed(() => Math.max(1, ...(summary.value?.departmentHeadcount.map((d: { headcount: number }) => d.headcount) ?? [1])))
</script>

<template>
  <div>
    <div class="mb-6 flex flex-wrap items-end justify-between gap-3">
      <div>
        <h1 class="text-2xl font-semibold text-slate-900">HR Dashboard</h1>
        <p class="text-sm text-slate-500">Workforce overview and latest attendance.</p>
      </div>
      <button class="btn-secondary" :disabled="loading" @click="load">Refresh</button>
    </div>

    <LoadingState v-if="loading && !summary" label="Loading dashboard…" />
    <ErrorState v-else-if="error && !summary" :message="error" @retry="load" />

    <template v-else-if="summary">
      <section class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <StatCard label="Active employees" :value="summary.totalEmployees" />
        <StatCard label="Departments" :value="summary.totalDepartments" />
        <StatCard label="Pending leave applications" :value="summary.pendingLeaveApplications" tone="warn" />
        <StatCard
          :label="`Arrived before ${cutoffLabel}`"
          :value="summary.attendance?.arrivedBeforeCutoff ?? 0"
          :hint="`On ${attendanceDateLabel}`"
          tone="good"
        />
      </section>

      <section class="mt-6 grid grid-cols-1 gap-6 lg:grid-cols-3">
        <div class="card p-5 lg:col-span-1">
          <h2 class="text-base font-semibold text-slate-900">Attendance</h2>
          <p class="mb-4 text-xs text-slate-500">Latest working day with data: {{ attendanceDateLabel }}</p>
          <dl v-if="summary.attendance" class="divide-y divide-slate-100 text-sm">
            <div class="flex justify-between py-2"><dt class="text-slate-600">Present (on time)</dt><dd class="font-medium tabular-nums text-emerald-600">{{ summary.attendance.present }}</dd></div>
            <div class="flex justify-between py-2"><dt class="text-slate-600">Late</dt><dd class="font-medium tabular-nums text-amber-600">{{ summary.attendance.late }}</dd></div>
            <div class="flex justify-between py-2"><dt class="text-slate-600">Half day</dt><dd class="font-medium tabular-nums">{{ summary.attendance.halfDay }}</dd></div>
            <div class="flex justify-between py-2"><dt class="text-slate-600">On leave</dt><dd class="font-medium tabular-nums">{{ summary.attendance.onLeave }}</dd></div>
            <div class="flex justify-between py-2"><dt class="text-slate-600">Absent</dt><dd class="font-medium tabular-nums text-rose-600">{{ summary.attendance.absent }}</dd></div>
            <div class="flex justify-between py-2"><dt class="text-slate-600">Missing punch</dt><dd class="font-medium tabular-nums text-rose-600">{{ summary.attendance.missingPunch }}</dd></div>
          </dl>
          <p v-else class="text-sm text-slate-500">No attendance data yet.</p>
        </div>

        <div class="card p-5 lg:col-span-2">
          <h2 class="mb-4 text-base font-semibold text-slate-900">Headcount by department</h2>
          <ul class="space-y-3">
            <li v-for="d in summary.departmentHeadcount" :key="d.department" class="grid grid-cols-[10rem_1fr_2.5rem] items-center gap-3 text-sm">
              <span class="truncate text-slate-600">{{ d.department }}</span>
              <span class="h-2.5 rounded-full bg-slate-100">
                <span class="block h-2.5 rounded-full bg-brand-500" :style="{ width: `${(d.headcount / maxHeadcount) * 100}%` }" />
              </span>
              <span class="text-right font-medium tabular-nums text-slate-900">{{ d.headcount }}</span>
            </li>
          </ul>
        </div>
      </section>
    </template>
  </div>
</template>
