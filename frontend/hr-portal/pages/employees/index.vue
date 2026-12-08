<script setup lang="ts">
import type { Department, EmployeeListItem, PagedResult } from '~/types/api'

useHead({ title: 'Employees · HR Portal' })

const api = useApi()
const toast = useToast()
const route = useRoute()

const initialDept = Number(route.query.departmentId)
const search = ref('')
const departmentId = ref<number | ''>(Number.isInteger(initialDept) && initialDept > 0 ? initialDept : '')
const sortBy = ref('code')
const sortDir = ref<'asc' | 'desc'>('asc')
const page = ref(1)
const pageSize = 15

const result = ref<PagedResult<EmployeeListItem> | null>(null)
const departments = ref<Department[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

async function load() {
  loading.value = true
  error.value = null
  try {
    result.value = await api.get<PagedResult<EmployeeListItem>>('/employees', {
      search: search.value.trim(),
      departmentId: departmentId.value,
      sortBy: sortBy.value,
      sortDir: sortDir.value,
      page: page.value,
      pageSize,
    })
  } catch (e) {
    error.value = (e as { message: string }).message
    toast.error(error.value)
  } finally {
    loading.value = false
  }
}

function sort(column: string) {
  if (sortBy.value === column) sortDir.value = sortDir.value === 'asc' ? 'desc' : 'asc'
  else {
    sortBy.value = column
    sortDir.value = 'asc'
  }
  page.value = 1
  load()
}

let searchTimer: ReturnType<typeof setTimeout> | undefined
watch(search, () => {
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    page.value = 1
    load()
  }, 300)
})
watch(departmentId, () => {
  page.value = 1
  load()
})

function goTo(p: number) {
  page.value = p
  load()
}

onMounted(async () => {
  load()
  try {
    departments.value = await api.get<Department[]>('/departments')
  } catch {
    /* department filter is optional */
  }
})

const columns = [
  { key: 'code', label: 'Employee ID' },
  { key: 'name', label: 'Name' },
  { key: 'department', label: 'Department' },
  { key: 'designation', label: 'Designation' },
]
</script>

<template>
  <div>
    <div class="mb-6">
      <h1 class="text-2xl font-semibold text-slate-900">Employees</h1>
      <p class="text-sm text-slate-500">Search, filter and browse employee records.</p>
    </div>

    <div class="card mb-4 flex flex-col gap-3 p-4 sm:flex-row">
      <input v-model="search" type="search" maxlength="100" class="input sm:max-w-sm" placeholder="Search by ID, name, email, designation…" aria-label="Search employees" />
      <select v-model="departmentId" class="input sm:max-w-xs" aria-label="Filter by department">
        <option value="">All departments</option>
        <option v-for="d in departments" :key="d.id" :value="d.id">{{ d.name }} ({{ d.headcount }})</option>
      </select>
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />

    <div v-else class="card overflow-hidden">
      <div class="overflow-x-auto">
        <table class="min-w-full divide-y divide-slate-200 text-sm">
          <thead class="bg-slate-50">
            <tr>
              <th v-for="c in columns" :key="c.key" scope="col" class="px-4 py-3 text-left font-medium text-slate-600">
                <button class="inline-flex items-center gap-1 hover:text-slate-900" @click="sort(c.key)">
                  {{ c.label }}
                  <span v-if="sortBy === c.key" aria-hidden="true">{{ sortDir === 'asc' ? '▲' : '▼' }}</span>
                </button>
              </th>
              <th scope="col" class="px-4 py-3 text-left font-medium text-slate-600">Type</th>
              <th scope="col" class="px-4 py-3 text-left font-medium text-slate-600">Location</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-slate-100 bg-white">
            <tr v-if="loading && !result">
              <td colspan="6"><LoadingState label="Loading employees…" /></td>
            </tr>
            <tr v-else-if="result && result.items.length === 0">
              <td colspan="6" class="px-4 py-10 text-center text-slate-500">No employees match your filters.</td>
            </tr>
            <tr v-for="e in result?.items ?? []" :key="e.id" class="hover:bg-slate-50" :class="{ 'opacity-60': loading }">
              <td class="whitespace-nowrap px-4 py-3 font-mono text-xs text-slate-600">{{ e.employeeCode }}</td>
              <td class="whitespace-nowrap px-4 py-3">
                <NuxtLink :to="`/employees/${e.id}`" class="font-medium text-brand-700 hover:underline">{{ e.fullName }}</NuxtLink>
                <p class="text-xs text-slate-500">{{ e.email }}</p>
              </td>
              <td class="whitespace-nowrap px-4 py-3 text-slate-700">{{ e.department }}</td>
              <td class="whitespace-nowrap px-4 py-3 text-slate-700">{{ e.designation }}</td>
              <td class="whitespace-nowrap px-4 py-3">
                <span class="rounded-full bg-slate-100 px-2 py-0.5 text-xs text-slate-700">{{ e.employmentType }}</span>
              </td>
              <td class="whitespace-nowrap px-4 py-3 text-slate-600">{{ e.workLocation }}</td>
            </tr>
          </tbody>
        </table>
      </div>

      <div v-if="result" class="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 px-4 py-3 text-sm">
        <p class="text-slate-500">
          {{ result.totalCount === 0 ? 0 : (result.page - 1) * result.pageSize + 1 }}–{{ Math.min(result.page * result.pageSize, result.totalCount) }}
          of {{ result.totalCount }}
        </p>
        <div class="flex gap-2">
          <button class="btn-secondary" :disabled="loading || result.page <= 1" @click="goTo(result.page - 1)">Previous</button>
          <button class="btn-secondary" :disabled="loading || result.page >= result.totalPages" @click="goTo(result.page + 1)">Next</button>
        </div>
      </div>
    </div>
  </div>
</template>
