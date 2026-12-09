<script setup lang="ts">
import type { Column, Role, User } from '~/types/api'

useHead({ title: 'Users · HR Portal' })

const api = useApi()
const { data: roles } = useLoad(() => api.get<Role[]>('/roles'))
const filters = reactive({ search: '', roleId: '' as number | '', isActive: '' as boolean | '' })
const { result, loading, error, sortBy, sortDir, load, sort, goTo } = usePagedList<User>('/users', filters, { sortBy: 'username' })

const now = Date.now()
const isLocked = (u: User) => !!u.lockoutEnd && new Date(u.lockoutEnd).getTime() > now

const columns: Column[] = [
  { key: 'username', label: 'Username', sort: 'username' },
  { key: 'employee', label: 'Employee' },
  { key: 'roles', label: 'Roles' },
  { key: 'status', label: 'Status' },
  { key: 'failedLoginCount', label: 'Failed logins', align: 'right' },
  { key: 'lastLoginAt', label: 'Last login', sort: 'lastlogin' },
]
</script>

<template>
  <div>
    <PageHeader title="Users" subtitle="Portal user accounts and their roles. Passwords are stored as hashes and never shown." />

    <div class="card mb-4 grid grid-cols-1 gap-3 p-4 sm:grid-cols-3">
      <input v-model="filters.search" type="search" maxlength="100" class="input" placeholder="Username, email or name" aria-label="Search" />
      <select v-model="filters.roleId" class="input" aria-label="Role">
        <option value="">All roles</option>
        <option v-for="r in roles ?? []" :key="r.id" :value="r.id">{{ r.name }} ({{ r.userCount }})</option>
      </select>
      <select v-model="filters.isActive" class="input" aria-label="Account status">
        <option value="">Active and disabled</option>
        <option :value="true">Active only</option>
        <option :value="false">Disabled only</option>
      </select>
    </div>

    <ErrorState v-if="error && !result" :message="error" @retry="load" />
    <DataTable v-else :columns="columns" :rows="result?.items" :paged="result" :loading="loading" :sort-by="sortBy" :sort-dir="sortDir" @sort="sort" @page="goTo">
      <template #cell-username="{ row }">
        <p class="font-mono text-sm font-medium text-slate-900">{{ row.username }}</p>
        <p class="text-xs text-slate-500">{{ row.email }}</p>
      </template>
      <template #cell-employee="{ row }">
        <span v-if="row.employeeName">{{ row.employeeName }} <span class="font-mono text-xs text-slate-400">{{ row.employeeCode }}</span></span>
        <span v-else class="text-xs text-slate-400">No employee (service account)</span>
      </template>
      <template #cell-roles="{ row }">
        <div class="flex flex-wrap gap-1">
          <StatusBadge v-for="r in row.roles" :key="r" :value="r" :tone="r === 'Employee' ? 'neutral' : 'info'" />
        </div>
      </template>
      <template #cell-status="{ row }">
        <StatusBadge v-if="!row.isActive" value="Inactive" />
        <StatusBadge v-else-if="isLocked(row)" value="Locked" />
        <StatusBadge v-else value="Active" />
        <p v-if="row.lockoutEnd" class="mt-1 whitespace-nowrap text-xs text-slate-400">Lockout until {{ fmtDateTime(row.lockoutEnd) }}</p>
      </template>
      <template #cell-failedLoginCount="{ row }">
        <span class="tabular-nums" :class="row.failedLoginCount ? 'font-semibold text-rose-600' : 'text-slate-400'">{{ row.failedLoginCount }}</span>
      </template>
      <template #cell-lastLoginAt="{ row }"><span class="whitespace-nowrap text-xs">{{ row.lastLoginAt ? fmtDateTime(row.lastLoginAt) : 'Never' }}</span></template>
    </DataTable>
  </div>
</template>
