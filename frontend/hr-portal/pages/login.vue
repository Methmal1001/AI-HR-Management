<script setup lang="ts">
definePageMeta({ layout: false })
useHead({ title: 'Sign in · HR Portal' })

const auth = useAuth()
const form = reactive({ username: '', password: '' })
const error = ref('')
const loading = ref(false)

const route = useRoute()

/** Only same-site relative paths, so the redirect parameter cannot send users to another site. */
function target() {
  const r = route.query.redirect
  return typeof r === 'string' && r.startsWith('/') && !r.startsWith('//') && !r.startsWith('/login') ? r : auth.homePath()
}

onMounted(async () => {
  if (await auth.ensure()) await navigateTo(target(), { replace: true })
})

async function submit() {
  loading.value = true
  error.value = ''
  try {
    await auth.login({ username: form.username.trim(), password: form.password })
    form.password = ''
    await navigateTo(target(), { replace: true })
  } catch (err: unknown) {
    const apiError = toApiError(err)
    error.value = apiError.status === 401 ? 'Invalid username or password.' : apiError.message
    form.password = ''
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <main class="relative flex min-h-screen items-center justify-center bg-slate-50 px-4">
    <div class="absolute right-4 top-4"><ThemeToggle /></div>
    <form class="card w-full max-w-md p-6 sm:p-8" @submit.prevent="submit">
      <div class="mb-6 flex items-center gap-3">
        <div class="flex h-11 w-11 items-center justify-center rounded-lg bg-brand-600 text-sm font-bold text-white">HR</div>
        <div>
          <h1 class="text-lg font-semibold text-slate-900">HR Portal</h1>
          <p class="text-sm text-slate-500">Sign in to continue</p>
        </div>
      </div>

      <label class="mb-4 block text-sm text-slate-700">
        Username
        <input v-model="form.username" class="input mt-1" autocomplete="username" required />
      </label>
      <label class="mb-5 block text-sm text-slate-700">
        Password
        <input v-model="form.password" type="password" class="input mt-1" autocomplete="current-password" required />
      </label>

      <p v-if="error" role="alert" class="mb-4 rounded-lg border border-rose-200 bg-rose-50 px-3 py-2 text-sm text-rose-700">{{ error }}</p>
      <button class="btn-primary w-full" type="submit" :disabled="loading">
        {{ loading ? 'Signing in...' : 'Sign in' }}
      </button>
      <p class="mt-4 text-xs text-slate-400">Development build: sign in with a seeded sample account (see backend/scripts/README.md).</p>
    </form>
  </main>
</template>
