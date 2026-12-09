<script setup lang="ts">
const props = defineProps<{ value: string | null | undefined; tone?: 'good' | 'warn' | 'bad' | 'info' | 'neutral' }>()

const GOOD = ['present', 'approved', 'completed', 'active', 'closed', 'acknowledged', 'login_success', 'public', 'paid', 'yes']
const WARN = ['late', 'pending', 'half day', 'scheduled', 'under review', 'in progress', 'draft', 'missing in-time', 'missing out-time', 'verbal warning', 'counselling', 'poya', 'weekend work']
const BAD = ['absent', 'rejected', 'cancelled', 'inactive', 'open', 'locked', 'login_failed', 'account_locked', 'written warning', 'final written warning', 'suspension', 'suspicious']
const INFO = ['on leave', 'holiday', 'submitted', 'probation', 'contract']

const classes: Record<string, string> = {
  good: 'bg-emerald-50 text-emerald-700 ring-emerald-600/20',
  warn: 'bg-amber-50 text-amber-800 ring-amber-600/20',
  bad: 'bg-rose-50 text-rose-700 ring-rose-600/20',
  info: 'bg-sky-50 text-sky-700 ring-sky-600/20',
  neutral: 'bg-slate-100 text-slate-700 ring-slate-500/20',
}

const tone = computed(() => {
  if (props.tone) return props.tone
  const v = (props.value ?? '').toLowerCase()
  if (GOOD.includes(v)) return 'good'
  if (WARN.includes(v)) return 'warn'
  if (BAD.includes(v)) return 'bad'
  if (INFO.includes(v)) return 'info'
  return 'neutral'
})
</script>

<template>
  <span class="inline-flex items-center whitespace-nowrap rounded-full px-2 py-0.5 text-xs font-medium ring-1 ring-inset" :class="classes[tone]">
    {{ value ?? '—' }}
  </span>
</template>
