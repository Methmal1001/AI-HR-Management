<script setup lang="ts">
import type { EmployeeRef } from '~/types/api'

withDefaults(defineProps<{ employee: EmployeeRef; showDepartment?: boolean }>(), { showDepartment: true })
</script>

<template>
  <div class="min-w-0">
    <NuxtLink :to="`/employees/${employee.id}`" class="font-medium text-brand-700 hover:underline">{{ employee.name }}</NuxtLink>
    <p class="text-xs text-slate-500">
      <span class="font-mono">{{ employee.code }}</span><template v-if="showDepartment"> · {{ employee.department }}</template>
    </p>
  </div>
</template>
