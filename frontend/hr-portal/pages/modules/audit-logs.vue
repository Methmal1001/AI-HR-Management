<script setup lang="ts">
import type { AuditLog, Column } from '~/types/api'

useHead({ title: 'Audit Logs · HR Portal' })

const api = useApi()
const { data: actions } = useLoad(() => api.get<string[]>('/audit-logs/actions'))
const filters = reactive({ action: '', from: '', to: '', search: '' })
const { result, loading, error, sortBy, sortDir, load, sort, goTo } = usePagedList<AuditLog>('/audit-logs', filters, { pageSize: 25, sortBy: 'time', sortDir: 'desc' })

/** Details are stored as JSON; show them as "Key: value" pairs. */
function details(raw: string | null): string {
  if (!raw) return ''
  try {
    return Object.entries(JSON.parse(raw) as Record<string, unknown>)
      .map(([k, v]) => `${k}: ${Array.isArray(v) ? v.join(', ') : String(v)}`)
      .join(' · ')
  } catch {
    return raw
  }
}

const columns: Column[] = [
  { key: 'timestamp', label: 'Time', sort: 'time' },
  { key: 'username', label: 'User' },
  { key: 'action', label: 'Action' },
  { key: 'entity', label: 'Record' },
  { key: 'details', label: 'Details', class: 'min-w-[18rem]' },
  { key: 'ipAddress', label: 'IP address' },
]
</script>

<template>
  <div>
    <PageHeader title="Audit Logs" subtitle="Who did what and when. Entries are read-only." />

    <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-2 lg:grid-cols-4">
      <label class="text-xs text-slate-500">Action
        <select v-model="filters.action" class="input mt-1">
          <option value="">All actions</option>
          <option v-for="a in actions ?? []" :key="a" :value="a">{{ a }}</option>
        </select>
      </label>
      <label class="text-xs text-slate-500">From<input v-model="filters.from" type="date" class="input mt-1" :max="filters.to || undefined" /></label>
      <label class="text-xs text-slate-500">To<input v-model="filters.to" type="date" class="input mt-1" :min="filters.from || undefined" /></label>
      <label class="text-xs text-slate-500">Search
        <input v-model="filters.search" type="search" maxlength="100" class="input mt-1" placeholder="Username, record, record id, IP" />
      </label>
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="result?.items" :paged="result" :loading="loading" :sort-by="sortBy" :sort-dir="sortDir" @sort="sort" @page="goTo">
      <template #cell-timestamp="{ row }"><span class="whitespace-nowrap text-xs">{{ fmtDateTime(row.timestamp) }}</span></template>
      <template #cell-username="{ row }"><span class="font-mono text-xs">{{ row.username ?? '(unknown)' }}</span></template>
      <template #cell-action="{ row }"><StatusBadge :value="row.action" /></template>
      <template #cell-entity="{ row }">
        <span v-if="row.entityName" class="whitespace-nowrap text-xs">{{ row.entityName }} <span class="font-mono text-slate-400">#{{ row.entityId }}</span></span>
        <span v-else class="text-slate-300">—</span>
      </template>
      <template #cell-details="{ row }"><span class="text-xs text-slate-600">{{ details(row.details) }}</span></template>
      <template #cell-ipAddress="{ row }"><span class="font-mono text-xs text-slate-500">{{ row.ipAddress }}</span></template>
    </DataTable>
  </div>
</template>
