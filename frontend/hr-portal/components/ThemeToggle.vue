<script setup lang="ts">
const { theme, toggle } = useTheme()
</script>

<template>
  <button
    type="button"
    class="btn-secondary h-9 w-9 !px-0"
    :aria-label="theme === 'dark' ? 'Switch to day mode' : 'Switch to night mode'"
    :title="theme === 'dark' ? 'Day mode' : 'Night mode'"
    @click="toggle"
  >
    <span aria-hidden="true">{{ theme === 'dark' ? '☀️' : '🌙' }}</span>
  </button>
</template>
