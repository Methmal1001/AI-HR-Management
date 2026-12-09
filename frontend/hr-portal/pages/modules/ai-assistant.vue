<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'
import type {
  AIAction, AIChatResponse, AIConversationSummary, AIHealthResponse, AIReportReference, AIStoredMessage,
  AIStreamEvent, AITable, AIToolResult,
} from '~/types/ai'

useHead({ title: 'AI Assistant · HR Portal' })

interface ChatMessage {
  key: string
  role: 'user' | 'assistant'
  content: string
  timestamp: Date
  toolResults?: AIToolResult[]
  reports?: AIReportReference[]
  table?: AITable | null
  action?: AIAction | null
  elapsedMs?: number
  error?: boolean
  stopped?: boolean
}

const api = useApi()
const auth = useAuth()
const config = useRuntimeConfig()

const messages = ref<ChatMessage[]>([])
const conversations = ref<AIConversationSummary[]>([])
const conversationId = ref<string | null>(null)
const historyLoading = ref(true)
const showHistory = ref(false)
const input = ref('')
const loading = ref(false)
const status = ref('')
/** The answer as the model writes it (shown live, replaced by the saved answer when it finishes). */
const draft = ref('')
const elapsed = ref(0)
const busyAction = ref<string | null>(null)
const health = ref<AIHealthResponse | null>(null)
const chatEnd = ref<HTMLElement | null>(null)
const lastMessage = ref('')
let controller: AbortController | null = null
let timer: ReturnType<typeof setInterval> | undefined
let keySeed = 1
const newKey = () => `m${keySeed++}`

onBeforeUnmount(() => {
  clearInterval(timer)
  controller?.abort()
})

const isStaff = computed(() => auth.can('staff'))

const suggestions = computed(() => {
  const all = [
    { text: 'Hi! Who came in before 9 today?', staff: true },
    { text: 'How was attendance this month?', staff: true },
    { text: 'Who was late in Finance last week?', staff: true },
    { text: 'Add attendance for EMP0012 today, in 08:30 out 17:15', staff: true },
    { text: 'How many leave days do I have left?', staff: false },
    { text: 'What does the annual leave policy say?', staff: false },
  ]
  return all.filter((s) => !s.staff || isStaff.value)
})

// ------------------------------------------------------------------ status + history

async function refreshStatus() {
  try {
    health.value = await api.get<AIHealthResponse>('/ai/health')
  } catch {
    health.value = { ollamaReachable: false, modelAvailable: false, status: 'Unavailable', model: '' }
  }
}

async function loadConversations() {
  try {
    conversations.value = await api.get<AIConversationSummary[]>('/ai/conversations')
  } catch {
    conversations.value = []
  }
}

function fromStored(m: AIStoredMessage): ChatMessage {
  return {
    key: `s${m.id}`,
    role: m.role,
    content: m.content,
    timestamp: new Date(m.timestamp),
    toolResults: m.toolResults,
    table: m.table,
    action: m.action,
    elapsedMs: m.elapsedMs,
    stopped: m.stopped,
  }
}

async function openConversation(id: string) {
  if (loading.value) return
  showHistory.value = false
  conversationId.value = id
  messages.value = []
  historyLoading.value = true
  try {
    const stored = await api.get<AIStoredMessage[]>(`/ai/conversations/${id}/messages`)
    messages.value = stored.map(fromStored)
  } catch {
    messages.value = [{ key: newKey(), role: 'assistant', content: 'This conversation could not be loaded.', timestamp: new Date(), error: true }]
  } finally {
    historyLoading.value = false
    await scrollToLatest(false)
  }
}

function newChat() {
  if (loading.value) return
  showHistory.value = false
  conversationId.value = null
  messages.value = []
  lastMessage.value = ''
}

async function deleteConversation(c: AIConversationSummary) {
  if (!window.confirm(`Delete the conversation "${c.title}"? It will be removed from your history.`)) return
  try {
    await api.del(`/ai/conversations/${c.id}`)
  } catch {
    return
  }
  conversations.value = conversations.value.filter((x) => x.id !== c.id)
  if (conversationId.value === c.id) newChat()
}

onMounted(async () => {
  await Promise.all([refreshStatus(), loadConversations()])
  const latest = conversations.value[0]
  if (latest) await openConversation(latest.id)
  else historyLoading.value = false
})

async function scrollToLatest(smooth = true) {
  await nextTick()
  chatEnd.value?.scrollIntoView({ behavior: smooth ? 'smooth' : 'auto', block: 'end' })
}

// ------------------------------------------------------------------ asking

function sendText(text?: string) {
  const value = (text ?? input.value).trim()
  if (!value || loading.value) return
  lastMessage.value = value
  input.value = ''
  messages.value.push({ key: newKey(), role: 'user', content: value, timestamp: new Date() })
  void submit(value)
  void scrollToLatest()
}

/**
 * POST /api/ai/chat/stream: newline-delimited JSON. Status lines update the progress text; the last line is the answer.
 * The AbortController lets the Stop button cancel the request (the API then cancels the Ollama call).
 */
async function askStream(value: string, signal: AbortSignal): Promise<AIChatResponse> {
  const response = await fetch(`${config.public.apiBase as string}/ai/chat/stream`, {
    method: 'POST',
    credentials: 'include',
    headers: { 'Content-Type': 'application/json', Accept: 'application/x-ndjson' },
    body: JSON.stringify({ message: value, conversationId: conversationId.value }),
    signal,
  })
  if (response.status === 401) {
    auth.clear()
    await navigateTo({ path: '/login', query: { redirect: '/modules/ai-assistant' } })
  }
  if (!response.ok || !response.body) throw toApiError({ status: response.status })

  const reader = response.body.getReader()
  const decoder = new TextDecoder()
  let buffer = ''
  for (;;) {
    const { value: chunk, done } = await reader.read()
    if (chunk) buffer += decoder.decode(chunk, { stream: true })
    let newline: number
    while ((newline = buffer.indexOf('\n')) >= 0) {
      const line = buffer.slice(0, newline).trim()
      buffer = buffer.slice(newline + 1)
      if (!line) continue
      const event = JSON.parse(line) as AIStreamEvent
      if (event.type === 'status') status.value = event.text
      else if (event.type === 'delta') { draft.value += event.text; void scrollToLatest() }
      else if (event.type === 'reset') draft.value = ''
      else if (event.type === 'error') throw new Error(event.text)
      else return event.data
    }
    if (done) throw new Error('The AI Assistant stopped before answering. Please try again.')
  }
}

async function submit(value: string) {
  loading.value = true
  status.value = 'Sending your question...'
  draft.value = ''
  controller = new AbortController()
  const started = Date.now()
  elapsed.value = 0
  timer = setInterval(() => { elapsed.value = Math.floor((Date.now() - started) / 1000) }, 1000)
  try {
    const response = await askStream(value, controller.signal)
    const isNew = conversationId.value !== response.conversationId
    conversationId.value = response.conversationId
    messages.value.push({
      key: newKey(),
      role: 'assistant',
      content: response.answer,
      timestamp: new Date(),
      toolResults: response.toolResults,
      reports: response.reports,
      table: response.table,
      action: response.action,
      elapsedMs: response.elapsedMs,
    })
    if (isNew || conversations.value[0]?.id !== response.conversationId) void loadConversations()
  } catch (err: unknown) {
    if (controller?.signal.aborted) {
      const partial = draft.value.trim()
      messages.value.push({
        key: newKey(),
        role: 'assistant',
        content: partial ? `${partial} …\n\nYou stopped this response.` : 'You stopped this response.',
        timestamp: new Date(),
        stopped: true,
      })
    } else {
      messages.value.push({
        key: newKey(),
        role: 'assistant',
        content: (err as { message?: string }).message || 'The AI Assistant could not complete the request.',
        timestamp: new Date(),
        error: true,
      })
    }
  } finally {
    clearInterval(timer)
    controller = null
    loading.value = false
    status.value = ''
    draft.value = ''
    await scrollToLatest()
  }
}

function stop() {
  controller?.abort()
}

function handleEnter(event: KeyboardEvent) {
  if (!event.shiftKey) {
    event.preventDefault()
    sendText()
  }
}

async function retry() {
  if (!lastMessage.value) return
  if (messages.value.at(-1)?.error) messages.value.pop()
  await submit(lastMessage.value)
}

// ------------------------------------------------------------------ confirmations

async function decide(message: ChatMessage, confirm: boolean) {
  const action = message.action
  if (!action || busyAction.value) return
  busyAction.value = action.id
  try {
    const result = await api.post<AIChatResponse>(`/ai/actions/${action.id}/${confirm ? 'confirm' : 'cancel'}`)
    message.action = result.action ?? { ...action, status: 'Expired' }
    messages.value.push({
      key: newKey(),
      role: 'assistant',
      content: result.answer,
      timestamp: new Date(),
      table: result.table,
      elapsedMs: result.elapsedMs,
    })
    void loadConversations()
  } catch (err: unknown) {
    messages.value.push({ key: newKey(), role: 'assistant', content: (err as { message?: string }).message || 'That did not work.', timestamp: new Date(), error: true })
  } finally {
    busyAction.value = null
    await scrollToLatest()
  }
}

function actionTone(status: AIAction['status']) {
  return {
    Pending: 'bg-amber-100 text-amber-800',
    Confirmed: 'bg-emerald-100 text-emerald-800',
    Cancelled: 'bg-slate-100 text-slate-600',
    Expired: 'bg-slate-100 text-slate-600',
    Failed: 'bg-rose-100 text-rose-700',
  }[status]
}

function isOpen(action: AIAction) {
  return action.status === 'Pending' && new Date(action.expiresAt).getTime() > Date.now()
}

// ------------------------------------------------------------------ display helpers

function downloadReport(reportId: string) {
  window.open(`${config.public.apiBase as string}/ai/reports/${encodeURIComponent(reportId)}`, '_blank', 'noopener,noreferrer')
}

function textLines(value: string) {
  return value.split(/\r?\n/).filter((line) => line.trim())
}

function clock(date: Date) {
  return new Intl.DateTimeFormat('en-LK', { hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Colombo' }).format(date)
}

function when(iso: string) {
  const date = new Date(iso)
  const today = new Date()
  const sameDay = date.toDateString() === today.toDateString()
  return new Intl.DateTimeFormat('en-LK', sameDay
    ? { hour: '2-digit', minute: '2-digit', timeZone: 'Asia/Colombo' }
    : { day: 'numeric', month: 'short', timeZone: 'Asia/Colombo' }).format(date)
}

function toolLabel(result: AIToolResult) {
  const labels: Record<string, string> = {
    GetAttendanceSummary: 'Checked attendance summary',
    GetEmployeesWithEarlyArrival: 'Checked early arrivals',
    GetLateArrivalEmployees: 'Checked late arrivals',
    GetMissingAttendanceRecords: 'Checked missing attendance records',
    GetMyLeaveBalance: 'Checked your leave balance',
    GetLeaveApplicationStatus: 'Checked leave applications',
    SearchHRPolicies: 'Searched HR policies',
    GenerateAttendanceExcelReport: 'Generated the attendance report',
    GetDepartmentSummary: 'Checked department attendance',
  }
  return labels[result.toolName] ?? 'Completed an authorized HR check'
}
</script>

<template>
  <div>
    <PageHeader title="AI Assistant" subtitle="Chat about attendance, leave and HR policies, or ask it to add an attendance record." />

    <div class="mb-4 flex flex-wrap items-center justify-between gap-3">
      <button class="flex items-center gap-2 text-sm" :disabled="health?.status === 'Ready'" @click="refreshStatus">
        <span class="h-2.5 w-2.5 rounded-full" :class="health?.status === 'Ready' ? 'bg-emerald-500' : 'bg-rose-500'" />
        <span class="text-slate-600">
          {{ health === null ? 'Checking AI service...' : health.status === 'Ready' ? 'AI service connected' : 'AI service unavailable' }}
        </span>
      </button>
      <div class="flex gap-2">
        <button class="btn-secondary lg:hidden" @click="showHistory = !showHistory">History</button>
        <button class="btn-secondary" :disabled="loading" @click="newChat">New chat</button>
      </div>
    </div>

    <div class="flex h-[calc(100vh-13.5rem)] min-h-[480px] gap-4">
      <!-- Chat history -->
      <aside
        class="card w-full flex-col overflow-hidden lg:flex lg:w-64 lg:shrink-0"
        :class="showHistory ? 'flex' : 'hidden'"
        aria-label="Chat history"
      >
        <div class="border-b border-slate-200 px-4 py-3">
          <p class="text-sm font-semibold text-slate-800">Chat history</p>
          <p class="text-xs text-slate-400">Kept until you delete it</p>
        </div>
        <div class="flex-1 overflow-y-auto p-2">
          <p v-if="!historyLoading && conversations.length === 0" class="px-2 py-4 text-xs text-slate-400">No conversations yet.</p>
          <div
            v-for="c in conversations"
            :key="c.id"
            class="group mb-1 flex items-start gap-1 rounded-lg px-2 py-2 text-sm transition"
            :class="c.id === conversationId ? 'bg-brand-50 text-brand-800' : 'text-slate-700 hover:bg-slate-100'"
          >
            <button class="min-w-0 flex-1 text-left" :disabled="loading" @click="openConversation(c.id)">
              <span class="block truncate">{{ c.title }}</span>
              <span class="text-[11px] text-slate-400">{{ when(c.updatedAt) }} · {{ c.messageCount }} messages</span>
            </button>
            <button
              class="rounded px-1.5 py-0.5 text-xs text-slate-400 hover:bg-rose-50 hover:text-rose-600 lg:opacity-0 lg:group-hover:opacity-100"
              :aria-label="`Delete conversation ${c.title}`"
              :disabled="loading"
              @click="deleteConversation(c)"
            >
              ✕
            </button>
          </div>
        </div>
      </aside>

      <!-- Chat -->
      <div class="card min-w-0 flex-1 flex-col overflow-hidden" :class="showHistory ? 'hidden lg:flex' : 'flex'">
        <div class="flex-1 overflow-y-auto px-4 py-5 sm:px-6">
          <p v-if="historyLoading" class="py-10 text-center text-sm text-slate-400">Loading your conversation...</p>

          <div v-else-if="messages.length === 0" class="mx-auto max-w-3xl py-6 sm:py-10">
            <div class="mb-6 text-center">
              <div class="mx-auto mb-4 flex h-12 w-12 items-center justify-center rounded-full bg-brand-600 text-lg font-bold text-white">AI</div>
              <h2 class="text-xl font-semibold text-slate-900">Hello! I'm your AI HR Assistant.</h2>
              <p class="mx-auto mt-2 max-w-2xl text-sm leading-6 text-slate-500">
                Say hi, ask a question in your own words, or ask me to add an attendance record. I always ask before I change anything.
              </p>
            </div>
            <div class="grid grid-cols-1 gap-2 sm:grid-cols-2">
              <button
                v-for="s in suggestions"
                :key="s.text"
                class="rounded-lg border border-slate-200 px-4 py-3 text-left text-sm text-slate-700 transition hover:border-brand-300 hover:bg-brand-50"
                :disabled="loading"
                @click="sendText(s.text)"
              >
                {{ s.text }}
              </button>
            </div>
          </div>

          <div v-for="message in messages" :key="message.key" class="mb-5">
            <div class="flex" :class="message.role === 'user' ? 'justify-end' : 'justify-start'">
              <div
                class="max-w-[88%] rounded-2xl px-4 py-3 text-sm sm:max-w-[78%]"
                :class="message.role === 'user'
                  ? 'rounded-br-md bg-brand-600 text-white'
                  : message.error
                    ? 'border border-rose-200 bg-rose-50 text-rose-800'
                    : message.stopped
                      ? 'border border-dashed border-slate-300 bg-slate-50 text-slate-500 italic'
                      : 'border border-slate-200 bg-white text-slate-800'"
              >
                <template v-if="message.role === 'assistant'">
                  <p v-for="(line, index) in textLines(message.content)" :key="`${message.key}-${index}`" class="mb-1.5 leading-6 last:mb-0">{{ line }}</p>
                </template>
                <span v-else class="whitespace-pre-wrap">{{ message.content }}</span>
                <p class="mt-2 text-[10px]" :class="message.role === 'user' ? 'text-brand-100' : 'text-slate-400'">
                  {{ clock(message.timestamp) }}
                  <template v-if="message.elapsedMs"> · answered in {{ (message.elapsedMs / 1000).toFixed(1) }} s</template>
                </p>
              </div>
            </div>

            <!-- Confirmation card for a prepared change -->
            <div v-if="message.action" class="ml-0 mt-2 max-w-md rounded-xl border border-slate-200 bg-white p-4 shadow-sm sm:ml-2">
              <div class="mb-3 flex items-center justify-between gap-2">
                <p class="text-sm font-semibold text-slate-800">{{ message.action.title }}</p>
                <span class="rounded-full px-2 py-0.5 text-[11px] font-medium" :class="actionTone(isOpen(message.action) || message.action.status !== 'Pending' ? message.action.status : 'Expired')">
                  {{ isOpen(message.action) || message.action.status !== 'Pending' ? message.action.status : 'Expired' }}
                </span>
              </div>
              <dl class="grid grid-cols-[auto,1fr] gap-x-4 gap-y-1 text-xs">
                <template v-for="field in message.action.fields" :key="field.label">
                  <dt class="text-slate-500">{{ field.label }}</dt>
                  <dd class="font-medium text-slate-800">{{ field.value }}</dd>
                </template>
              </dl>
              <div v-if="isOpen(message.action)" class="mt-4 flex gap-2">
                <button class="btn-primary" :disabled="busyAction !== null" @click="decide(message, true)">
                  {{ busyAction === message.action.id ? 'Saving...' : 'Confirm' }}
                </button>
                <button class="btn-secondary" :disabled="busyAction !== null" @click="decide(message, false)">Cancel</button>
              </div>
              <p v-else-if="message.action.status === 'Pending'" class="mt-3 text-xs text-slate-400">This request expired. Ask again to add the record.</p>
            </div>

            <div v-if="message.toolResults?.length" class="ml-0 mt-2 max-w-[88%] space-y-2 sm:ml-2 sm:max-w-[78%]">
              <div v-for="(result, index) in message.toolResults" :key="`${message.key}-tool-${index}`" class="rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-xs text-slate-600">
                <span class="mr-2" :class="result.success ? 'text-emerald-600' : 'text-rose-600'">{{ result.success ? '✓' : '!' }}</span>
                {{ toolLabel(result) }}
              </div>
            </div>

            <div v-if="message.table" class="ml-0 mt-2 max-w-full sm:ml-2">
              <p class="mb-1 text-xs font-medium text-slate-500">{{ message.table.title }} · {{ message.table.rows.length }} row{{ message.table.rows.length === 1 ? '' : 's' }}</p>
              <div class="max-h-96 overflow-auto rounded-lg border border-slate-200 bg-white">
                <table class="w-full text-left text-xs">
                  <thead class="sticky top-0 bg-slate-50 text-slate-500">
                    <tr>
                      <th v-for="column in message.table.columns" :key="column" class="whitespace-nowrap px-3 py-2 font-medium">{{ column }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="(row, rowIndex) in message.table.rows" :key="rowIndex" class="border-t border-slate-100">
                      <td v-for="(cell, cellIndex) in row" :key="cellIndex" class="whitespace-nowrap px-3 py-2 text-slate-700">{{ cell }}</td>
                    </tr>
                  </tbody>
                </table>
              </div>
              <p v-if="message.table.note" class="mt-1 text-xs text-slate-400">{{ message.table.note }}</p>
            </div>

            <div v-if="message.reports?.length" class="ml-0 mt-2 sm:ml-2">
              <button v-for="report in message.reports" :key="report.reportId" class="btn-primary" @click="downloadReport(report.reportId)">
                Download {{ report.fileName }}
              </button>
            </div>

            <button v-if="message.error" class="btn-secondary ml-0 mt-2 sm:ml-2" @click="retry">Retry</button>
          </div>

          <div v-if="loading" class="flex flex-col items-start gap-2">
            <div v-if="draft" class="max-w-[85%] whitespace-pre-wrap rounded-2xl border border-slate-200 bg-white px-4 py-3 text-sm leading-relaxed text-slate-800">{{ draft }}<span class="ml-0.5 inline-block h-4 w-1.5 animate-pulse bg-brand-500 align-text-bottom" /></div>
            <div class="flex items-center gap-2 rounded-2xl border border-slate-200 bg-white px-4 py-3 text-sm text-slate-500">
              <span class="flex gap-1">
                <span class="h-1.5 w-1.5 animate-bounce rounded-full bg-brand-500" />
                <span class="h-1.5 w-1.5 animate-bounce rounded-full bg-brand-500 [animation-delay:150ms]" />
                <span class="h-1.5 w-1.5 animate-bounce rounded-full bg-brand-500 [animation-delay:300ms]" />
              </span>
              {{ status || 'Checking authorized HR data...' }}
              <span class="tabular-nums text-xs text-slate-400">{{ elapsed }} s</span>
            </div>
          </div>
          <div ref="chatEnd" />
        </div>

        <div class="border-t border-slate-200 bg-white p-3 sm:p-4">
          <div class="flex items-end gap-2">
            <textarea
              v-model="input"
              rows="1"
              maxlength="2000"
              class="input min-h-[42px] resize-none"
              placeholder="Say hi or ask an HR question..."
              :disabled="loading"
              @keydown.enter="handleEnter"
            />
            <button
              v-if="loading"
              class="h-[42px] rounded-lg bg-rose-600 px-4 text-sm font-medium text-white transition hover:bg-rose-700"
              aria-label="Stop the current response"
              @click="stop"
            >
              ■ Stop
            </button>
            <button v-else class="btn-primary h-[42px]" :disabled="!input.trim()" @click="sendText()">Send</button>
          </div>
          <p class="mt-2 text-[11px] text-slate-400">Processed by the local Ollama model with your permissions. Changes are only saved after you confirm them.</p>
        </div>
      </div>
    </div>
  </div>
</template>
