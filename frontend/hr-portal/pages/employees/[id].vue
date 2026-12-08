<script setup lang="ts">
import type { EmployeeDetail } from '~/types/api'

const route = useRoute()
const api = useApi()
const employee = ref<EmployeeDetail | null>(null)
const loading = ref(true)
const error = ref<string | null>(null)

const id = computed(() => Number(route.params.id))
useHead(() => ({ title: `${employee.value ? `${employee.value.firstName} ${employee.value.lastName}` : 'Employee'} · HR Portal` }))

async function load() {
  if (!Number.isInteger(id.value) || id.value <= 0) {
    error.value = 'Invalid employee id.'
    loading.value = false
    return
  }
  loading.value = true
  error.value = null
  try {
    employee.value = await api.get<EmployeeDetail>(`/employees/${id.value}`)
  } catch (e) {
    const err = e as { status: number; message: string }
    error.value = err.status === 404 ? 'Employee not found.' : err.message
  } finally {
    loading.value = false
  }
}

onMounted(load)

const fmtDate = (d: string) => new Intl.DateTimeFormat('en-LK', { dateStyle: 'medium' }).format(new Date(d))

const fields = computed(() => {
  const e = employee.value
  if (!e) return []
  return [
    ['Employee ID', e.employeeCode],
    ['Email', e.email],
    ['Phone', e.phoneNumber],
    ['Address', e.address],
    ['Date of birth', fmtDate(e.dateOfBirth)],
    ['Date of joining', fmtDate(e.dateOfJoining)],
    ['Department', e.department],
    ['Designation', e.designation],
    ['Employment type', e.employmentType],
    ['Employment status', e.employmentStatus],
    ['Reporting manager', e.reportingManager ?? '—'],
    ['Work location', e.workLocation],
    ['Shift', e.shift],
  ]
})
</script>

<template>
  <div>
    <NuxtLink to="/employees" class="text-sm text-brand-700 hover:underline">← Back to employees</NuxtLink>

    <LoadingState v-if="loading" label="Loading employee…" />
    <ErrorState v-else-if="error" :message="error" class="mt-4" @retry="load" />

    <div v-else-if="employee" class="mt-4">
      <div class="mb-6 flex items-center gap-4">
        <div class="flex h-14 w-14 items-center justify-center rounded-full bg-brand-100 text-lg font-semibold text-brand-700">
          {{ employee.firstName[0] }}{{ employee.lastName[0] }}
        </div>
        <div>
          <h1 class="text-2xl font-semibold text-slate-900">{{ employee.firstName }} {{ employee.lastName }}</h1>
          <p class="text-sm text-slate-500">{{ employee.designation }} · {{ employee.department }}</p>
        </div>
      </div>

      <div class="card">
        <dl class="grid grid-cols-1 divide-y divide-slate-100 sm:grid-cols-2 sm:divide-y-0">
          <div v-for="[label, value] in fields" :key="label" class="border-slate-100 px-5 py-3 sm:border-b">
            <dt class="text-xs font-medium uppercase tracking-wide text-slate-400">{{ label }}</dt>
            <dd class="mt-1 text-sm text-slate-800">{{ value }}</dd>
          </div>
        </dl>
      </div>
    </div>
  </div>
</template>
