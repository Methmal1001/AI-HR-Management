<script setup lang="ts">
import type { Role } from '~/types/api'

useHead({ title: 'Roles & Permissions · HR Portal' })

const api = useApi()
const { data, loading, error, load } = useLoad(() => api.get<Role[]>('/roles'))

/**
 * Planned access matrix, for review. Enforcement (JWT + role/resource policies in the API) arrives in the
 * authentication phase; this table documents the intended rules and is not read from the database.
 */
const modules = ['Employees', 'Attendance', 'Leave approval', 'Payroll', 'HR Policies', 'Disciplinary', 'Reports', 'Users & Roles', 'Audit Logs', 'System Settings']
const access: Record<string, string[]> = {
  'System Administrator': ['view', 'view', '—', '—', 'view', '—', 'view', 'manage', 'view', 'manage'],
  'HR Portal Operating Officer': ['view', 'manage', '—', '—', 'view', '—', 'manage', 'view', 'view', '—'],
  'HR Manager': ['manage', 'manage', 'manage', 'view', 'manage', 'manage', 'manage', '—', 'view', '—'],
  'HR Officer': ['manage', 'manage', 'view', '—', 'view', 'view', 'view', '—', '—', '—'],
  Employee: ['own', 'own', 'own', 'own', 'view', '—', '—', '—', '—', '—'],
}
const cellClass = (v: string) =>
  v === 'manage' ? 'bg-emerald-50 text-emerald-700' : v === 'view' ? 'bg-sky-50 text-sky-700' : v === 'own' ? 'bg-amber-50 text-amber-800' : 'text-slate-300'
</script>

<template>
  <div>
    <PageHeader title="Roles & Permissions" subtitle="Roles and the users assigned to them." />

    <LoadingState v-if="loading && !data" />
    <ErrorState v-else-if="error" :message="error" @retry="load" />
    <template v-else>
      <div class="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
        <div v-for="r in data ?? []" :key="r.id" class="card p-5">
          <div class="flex items-start justify-between gap-2">
            <p class="font-semibold text-slate-900">{{ r.name }}</p>
            <span class="rounded-full bg-brand-50 px-2.5 py-1 text-sm font-medium tabular-nums text-brand-700">{{ r.userCount }}</span>
          </div>
          <p class="mt-1 text-sm text-slate-500">{{ r.description }}</p>
          <div class="mt-3 flex max-h-28 flex-wrap gap-1 overflow-y-auto">
            <span v-for="m in r.members" :key="m" class="rounded bg-slate-100 px-1.5 py-0.5 font-mono text-[11px] text-slate-600">{{ m }}</span>
            <span v-if="r.userCount > r.members.length" class="text-xs text-slate-400">+{{ r.userCount - r.members.length }} more</span>
          </div>
        </div>
      </div>

      <div class="card mt-6 overflow-hidden">
        <div class="border-b border-slate-200 px-5 py-3">
          <h2 class="text-base font-semibold text-slate-900">Planned permission matrix</h2>
          <p class="text-xs text-slate-500">Intended access rules, for review. They are enforced only once authentication is implemented.</p>
        </div>
        <div class="overflow-x-auto">
          <table class="min-w-full text-xs">
            <thead class="bg-slate-50">
              <tr>
                <th class="px-4 py-2 text-left font-medium text-slate-600">Role</th>
                <th v-for="m in modules" :key="m" class="whitespace-nowrap px-3 py-2 text-center font-medium text-slate-600">{{ m }}</th>
              </tr>
            </thead>
            <tbody class="divide-y divide-slate-100">
              <tr v-for="(row, role) in access" :key="role">
                <td class="whitespace-nowrap px-4 py-2 font-medium text-slate-800">{{ role }}</td>
                <td v-for="(v, i) in row" :key="i" class="px-3 py-2 text-center"><span class="rounded px-1.5 py-0.5" :class="cellClass(v)">{{ v }}</span></td>
              </tr>
            </tbody>
          </table>
        </div>
        <p class="border-t border-slate-200 px-5 py-2 text-xs text-slate-500">
          <strong>manage</strong> = view and change · <strong>view</strong> = read only · <strong>own</strong> = only the employee's own records
        </p>
      </div>
    </template>
  </div>
</template>
