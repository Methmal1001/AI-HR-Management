<script setup lang="ts">
defineProps<{ message: string }>()
const emit = defineEmits<{ retry: [] }>()
</script>

<template>
  <div class="card flex flex-col items-center gap-3 p-8 text-center">
    <p class="text-sm font-medium text-rose-700">{{ message }}</p>
    <button class="btn-secondary" @click="emit('retry')">Try again</button>
  </div>
</template>
