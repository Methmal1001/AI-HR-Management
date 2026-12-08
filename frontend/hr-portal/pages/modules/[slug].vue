<script setup lang="ts">
const route = useRoute()
const { findBySlug } = useNavigation()
const item = computed(() => findBySlug(String(route.params.slug)))

if (!item.value) {
  throw createError({ statusCode: 404, statusMessage: 'Module not found' })
}

useHead(() => ({ title: `${item.value?.label ?? 'Module'} · HR Portal` }))
</script>

<template>
  <div>
    <h1 class="mb-6 text-2xl font-semibold text-slate-900">{{ item?.label }}</h1>
    <div class="card flex flex-col items-center gap-2 p-12 text-center">
      <p class="text-base font-medium text-slate-800">This module is planned.</p>
      <p class="max-w-md text-sm text-slate-500">
        The database tables and sample data are ready. The screens for this module will be built in an upcoming phase.
      </p>
    </div>
  </div>
</template>
