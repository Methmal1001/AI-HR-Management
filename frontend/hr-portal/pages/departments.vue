<script setup lang="ts">
import type { Department } from '~/types/api'

useHead({ title: 'Departments · HR Portal' })

const api = useApi()
const departments = ref<Department[]>([])
const loading = ref(true)
const error = ref<string | null>(null)

async function load() {
  loading.value = true
  error.value = null
  try {
    departments.value = await api.get<Department[]>('/departments')
  } catch (e) {
    error.value = (e as { message: string }).message
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<template>
  <div>
    <div class="mb-6">
      <h1 class="text-2xl font-semibold text-slate-900">Departments</h1>
      <p class="text-sm text-slate-500">Organisation structure and headcount.</p>
    </div>

    <LoadingState v-if="loading" label="Loading departments…" />
    <ErrorState v-else-if="error" :message="error" @retry="load" />

    <div v-else class="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
      <NuxtLink
        v-for="d in departments"
        :key="d.id"
        :to="{ path: '/employees', query: { departmentId: d.id } }"
        class="card p-5 transition hover:border-brand-300 hover:shadow"
      >
        <div class="flex items-start justify-between">
          <div>
            <p class="font-mono text-xs text-slate-400">{{ d.code }}</p>
            <p class="mt-1 font-semibold text-slate-900">{{ d.name }}</p>
          </div>
          <span class="rounded-full bg-brand-50 px-2.5 py-1 text-sm font-medium tabular-nums text-brand-700">{{ d.headcount }}</span>
        </div>
        <p v-if="d.description" class="mt-2 text-sm text-slate-500">{{ d.description }}</p>
      </NuxtLink>
    </div>
  </div>
</template>
