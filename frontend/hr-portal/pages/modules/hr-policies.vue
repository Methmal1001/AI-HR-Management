<script setup lang="ts">
import type { PolicyDetail, PolicyListItem } from '~/types/api'

useHead({ title: 'HR Policies · HR Portal' })

const api = useApi()
const toast = useToast()
const search = ref('')
const { data, loading, error, load } = useLoad(() => api.get<PolicyListItem[]>('/policies', { search: search.value.trim() }))

let timer: ReturnType<typeof setTimeout> | undefined
watch(search, () => {
  clearTimeout(timer)
  timer = setTimeout(load, 300)
})

const selected = ref<PolicyDetail | null>(null)
const loadingDetail = ref(false)

async function open(id: number) {
  loadingDetail.value = true
  try {
    selected.value = await api.get<PolicyDetail>(`/policies/${id}`)
  } catch (e) {
    toast.error((e as { message: string }).message)
  } finally {
    loadingDetail.value = false
  }
}

watch(data, (list: PolicyListItem[] | null) => {
  if (list?.length && (!selected.value || !list.some((p) => p.id === selected.value!.id))) open(list[0]!.id)
})
</script>

<template>
  <div>
    <PageHeader title="HR Policies" subtitle="Policy library with version history." />

    <p class="mb-4 rounded-lg border border-amber-200 bg-amber-50 px-4 py-2 text-sm text-amber-800">
      All policies here are <strong>SAMPLE POLICIES</strong> generated for testing. They are not company-approved and are not legal advice.
    </p>

    <ErrorState v-if="error && !data" :message="error" @retry="load" />
    <div v-else class="grid grid-cols-1 gap-6 lg:grid-cols-[22rem_1fr]">
      <div class="card flex max-h-[75vh] flex-col overflow-hidden">
        <div class="border-b border-slate-200 p-3">
          <input v-model="search" type="search" maxlength="100" class="input" placeholder="Search title, code or text…" aria-label="Search policies" />
        </div>
        <LoadingState v-if="loading && !data" />
        <p v-else-if="!data?.length" class="p-6 text-center text-sm text-slate-500">No policies match your search.</p>
        <ul v-else class="flex-1 divide-y divide-slate-100 overflow-y-auto">
          <li v-for="p in data" :key="p.id">
            <button
              class="w-full px-4 py-3 text-left transition hover:bg-slate-50"
              :class="selected?.id === p.id ? 'bg-brand-50' : ''"
              @click="open(p.id)"
            >
              <p class="font-mono text-xs text-slate-400">{{ p.policyCode }} · v{{ p.currentVersion }}</p>
              <p class="text-sm font-medium" :class="selected?.id === p.id ? 'text-brand-700' : 'text-slate-800'">{{ p.title }}</p>
            </button>
          </li>
        </ul>
      </div>

      <div class="card min-h-[20rem] p-6" :class="{ 'opacity-60': loadingDetail }">
        <LoadingState v-if="!selected && loadingDetail" />
        <template v-else-if="selected">
          <div class="flex flex-wrap items-start justify-between gap-3">
            <div>
              <p class="font-mono text-xs text-slate-400">{{ selected.policyCode }} · {{ selected.category }}</p>
              <h2 class="text-xl font-semibold text-slate-900">{{ selected.title }}</h2>
            </div>
            <div class="flex gap-2">
              <StatusBadge :value="selected.approvalStatus" />
              <StatusBadge v-if="selected.isSample" value="Sample" tone="warn" />
            </div>
          </div>
          <dl class="mt-4 grid grid-cols-2 gap-3 text-sm sm:grid-cols-3">
            <div><dt class="text-xs text-slate-500">Version</dt><dd class="font-medium">{{ selected.currentVersion }}</dd></div>
            <div><dt class="text-xs text-slate-500">Effective</dt><dd class="font-medium">{{ fmtDate(selected.effectiveDate) }}</dd></div>
            <div><dt class="text-xs text-slate-500">Source</dt><dd class="text-xs">{{ selected.sourceDocument ?? '—' }}</dd></div>
          </dl>
          <div class="mt-6 whitespace-pre-line rounded-lg border border-slate-100 bg-slate-50 p-4 text-sm leading-relaxed text-slate-700">{{ selected.content }}</div>

          <h3 class="mb-2 mt-6 text-sm font-semibold text-slate-900">Version history</h3>
          <ul class="divide-y divide-slate-100 text-sm">
            <li v-for="v in selected.versions" :key="v.id" class="flex flex-wrap items-center justify-between gap-2 py-2">
              <span><span class="font-medium">v{{ v.versionNumber }}</span> <span class="text-slate-500">— {{ v.changeSummary }}</span></span>
              <span class="flex items-center gap-2 text-xs text-slate-500">effective {{ fmtDate(v.effectiveDate) }} <StatusBadge :value="v.approvalStatus" /></span>
            </li>
          </ul>
        </template>
      </div>
    </div>
  </div>
</template>
