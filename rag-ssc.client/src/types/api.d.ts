// The JSON the backend takes and sends. Keep in step with the C# records behind /api.

export interface ChatTurn {
  question: string
  answer: string
}

export interface ChatRequest {
  question: string
  history?: ChatTurn[]
}

export interface ChatSource {
  documentTitle: string
  excerpt: string
  similarityScore: number
}

export type GuardrailStatus = 'answered' | 'abstained' | 'no_context'

export interface ChatAnswer {
  answer: string
  sources: ChatSource[]
  latencyMs: number
  guardrailStatus: GuardrailStatus
  searchQuery: string
}

export interface UploadResult {
  status: 'Created' | 'Updated' | 'Unchanged'
  documentId: number
  chunkCount: number
}
