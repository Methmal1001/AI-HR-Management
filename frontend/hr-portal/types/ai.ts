export interface AIUser {
  userId: number
  username: string
  email: string
  employeeId: number | null
  roles: string[]
}

export interface LoginRequest {
  username: string
  password: string
}

export interface AIToolResult {
  toolName: string
  success: boolean
  data: unknown
  error: string | null
}

export interface AIReportReference {
  reportId: string
  fileName: string
  downloadUrl: string
}

/** Display-ready table built by the API (values already formatted). */
export interface AITable {
  title: string
  columns: string[]
  rows: string[][]
  note: string | null
}

export type AIActionStatus = 'Pending' | 'Confirmed' | 'Cancelled' | 'Expired' | 'Failed'

/** A change the assistant prepared; saved only after the user confirms it. */
export interface AIAction {
  id: string
  title: string
  fields: { label: string; value: string }[]
  status: AIActionStatus
  expiresAt: string
}

export interface AIChatResponse {
  answer: string
  toolResults: AIToolResult[]
  reports: AIReportReference[]
  correlationId: string
  usedTools: boolean
  table: AITable | null
  elapsedMs: number
  conversationId: string | null
  action: AIAction | null
}

export interface AIConversationSummary {
  id: string
  title: string
  updatedAt: string
  messageCount: number
}

export interface AIStoredMessage {
  id: number
  role: 'user' | 'assistant'
  content: string
  timestamp: string
  table: AITable | null
  action: AIAction | null
  toolResults: AIToolResult[]
  elapsedMs: number
  stopped: boolean
}

/** One line of the POST /api/ai/chat/stream response (newline-delimited JSON). */
export type AIStreamEvent =
  | { type: 'status'; text: string }
  /** The next few words of the answer while the model is still writing it. */
  | { type: 'delta'; text: string }
  /** The live text failed the server's checks: clear it (the checked answer follows in the result). */
  | { type: 'reset' }
  | { type: 'result'; data: AIChatResponse }
  | { type: 'error'; text: string }

export interface AIHealthResponse {
  ollamaReachable: boolean
  modelAvailable: boolean
  status: string
  model: string
}

export interface AICapabilitiesResponse {
  roles: string[]
  capabilities: string[]
}
