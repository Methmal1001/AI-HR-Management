<script setup lang="ts" generic="T">
import type { Column, PagedResult } from '~/types/api'

const props = withDefaults(
  defineProps<{
    columns: Column[]
    rows: T[] | undefined
    loading?: boolean
    rowKey?: string
    emptyText?: string
    /** Paged result: shows the pager footer. */
    paged?: PagedResult<T> | null
    sortBy?: string
    sortDir?: 'asc' | 'desc'
    rowClass?: (row: T) => string | undefined
  }>(),
  { loading: false, rowKey: 'id', emptyText: 'No records match your filters.', paged: null, sortBy: '', sortDir: 'asc', rowClass: undefined },
)

const emit = defineEmits<{ sort: [column: string]; page: [page: number] }>()

defineSlots<{ [name: `cell-${string}`]: (props: { row: T }) => unknown }>()

const alignClass = (a?: string) => (a === 'right' ? 'text-right' : a === 'center' ? 'text-center' : 'text-left')
const value = (row: T, key: string) => (row as Record<string, unknown>)[key] as string | number | null | undefined
const keyOf = (row: T, i: number) => ((row as Record<string, unknown>)[props.rowKey] as string | number | undefined) ?? i
</script>

<template>
  <div class="card overflow-hidden">
    <div class="overflow-x-auto">
      <table class="min-w-full divide-y divide-slate-200 text-sm">
        <thead class="bg-slate-50">
          <tr>
            <th v-for="c in columns" :key="c.key" scope="col" class="whitespace-nowrap px-4 py-3 font-medium text-slate-600" :class="[alignClass(c.align), c.class]">
              <button v-if="c.sort" class="inline-flex items-center gap-1 hover:text-slate-900" @click="emit('sort', c.sort)">
                {{ c.label }}
                <span v-if="sortBy === c.sort" aria-hidden="true">{{ sortDir === 'asc' ? '▲' : '▼' }}</span>
              </button>
              <template v-else>{{ c.label }}</template>
            </th>
          </tr>
        </thead>
        <tbody class="divide-y divide-slate-100 bg-white">
          <tr v-if="loading && !rows?.length">
            <td :colspan="columns.length"><LoadingState /></td>
          </tr>
          <tr v-else-if="!rows?.length">
            <td :colspan="columns.length" class="px-4 py-10 text-center text-slate-500">{{ emptyText }}</td>
          </tr>
          <tr
            v-for="(row, i) in rows ?? []"
            :key="keyOf(row, i)"
            class="align-top hover:bg-slate-50"
            :class="[{ 'opacity-60': loading }, rowClass?.(row)]"
          >
            <td v-for="c in columns" :key="c.key" class="px-4 py-3 text-slate-700" :class="[alignClass(c.align), c.class]">
              <slot :name="`cell-${c.key}`" :row="row">{{ value(row, c.key) ?? '—' }}</slot>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="paged" class="flex flex-wrap items-center justify-between gap-3 border-t border-slate-200 px-4 py-3 text-sm">
      <p class="text-slate-500">
        {{ paged.totalCount === 0 ? 0 : (paged.page - 1) * paged.pageSize + 1 }}–{{ Math.min(paged.page * paged.pageSize, paged.totalCount) }}
        of {{ paged.totalCount.toLocaleString() }}
      </p>
      <div class="flex items-center gap-2">
        <span class="text-slate-500">Page {{ paged.page }} / {{ Math.max(1, paged.totalPages) }}</span>
        <button class="btn-secondary" :disabled="loading || paged.page <= 1" @click="emit('page', paged.page - 1)">Previous</button>
        <button class="btn-secondary" :disabled="loading || paged.page >= paged.totalPages" @click="emit('page', paged.page + 1)">Next</button>
      </div>
    </div>
  </div>
</template>
