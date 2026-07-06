export interface LessonSummary {
  slug: string
  title: string
  minutes: number
  completed: boolean
}

export interface ModuleSummary {
  slug: string
  title: string
  description: string
  quizSlug: string | null
  bestScore: number | null
  lessons: LessonSummary[]
}

export interface PhaseSummary {
  slug: string
  title: string
  description: string
  lessonCount: number
  completedCount: number
  modules: ModuleSummary[]
}

export interface LessonRef {
  slug: string
  title: string
}

export interface LessonDetail {
  slug: string
  title: string
  minutes: number
  objectives: string[]
  markdownBody: string
  module: { slug: string; title: string }
  phase: { slug: string; title: string }
  prev: LessonRef | null
  next: LessonRef | null
  completed: boolean
}

async function request<T>(url: string, init?: RequestInit): Promise<T> {
  const res = await fetch(url, { credentials: 'include', ...init })
  if (!res.ok) throw new Error(`${res.status} ${res.statusText}`)
  return res.json() as Promise<T>
}

export type QuestionType = 'single' | 'multi' | 'freetext'

export interface QuizQuestion {
  slug: string
  type: QuestionType
  prompt: string
  options: string[]
  difficulty: number
}

export interface QuizDetail {
  slug: string
  module: { slug: string; title: string }
  questions: QuizQuestion[]
}

export interface AnswerFeedback {
  graded: boolean
  correct: boolean | null
  feedback: string | null
  explanation: string
  correctOptions: number[] | null
  modelAnswer: string | null
}

export interface QuizResult {
  score: number
  total: number
  graded: number
  correctCount: number
}

function post<T>(url: string, body?: unknown): Promise<T> {
  return request<T>(url, {
    method: 'POST',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
}

export interface TutorMessage {
  role: 'user' | 'assistant'
  content: string
}

export interface TutorHistory {
  enabled: boolean
  messages: TutorMessage[]
  remaining: number | null
}

/**
 * POSTs a tutor message and streams the SSE reply. Calls onText for each chunk;
 * resolves when the server sends [DONE] or the stream ends.
 */
export async function streamTutor(
  lessonSlug: string,
  message: string,
  onText: (text: string) => void,
): Promise<void> {
  const res = await fetch(`/api/tutor/${lessonSlug}`, {
    method: 'POST',
    credentials: 'include',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ message }),
  })
  if (!res.ok || !res.body) {
    const detail = res.status === 429
      ? 'Daily AI tutor budget reached — come back tomorrow!'
      : res.status === 503
        ? 'The AI tutor is not enabled on this server.'
        : `Tutor request failed (${res.status}).`
    throw new Error(detail)
  }

  const reader = res.body.getReader()
  const decoder = new TextDecoder()
  let buffer = ''
  for (;;) {
    const { done, value } = await reader.read()
    if (done) break
    buffer += decoder.decode(value, { stream: true })

    let idx: number
    while ((idx = buffer.indexOf('\n\n')) >= 0) {
      const event = buffer.slice(0, idx)
      buffer = buffer.slice(idx + 2)
      if (!event.startsWith('data: ')) continue
      const payload = event.slice(6)
      if (payload === '[DONE]') return
      let parsed: { text?: string; error?: string }
      try {
        parsed = JSON.parse(payload)
      } catch {
        continue
      }
      if (parsed.error) throw new Error(parsed.error)
      if (parsed.text) onText(parsed.text)
    }
  }
}

export interface AuthState {
  isOwner: boolean
  ownerLoginAvailable: boolean
}

export interface ReloadResult {
  phases: number
  modules: number
  lessons: number
  quizzes: number
  questions: number
}

/** POST that surfaces the server's problem-detail message on failure (for login errors). */
async function postOrThrow<T>(url: string, body?: unknown): Promise<T> {
  const res = await fetch(url, {
    method: 'POST',
    credentials: 'include',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })
  if (!res.ok) {
    let message = `Request failed (${res.status}).`
    try {
      const problem = await res.json()
      if (problem?.detail) message = problem.detail
    } catch { /* keep default */ }
    throw new Error(message)
  }
  return res.json() as Promise<T>
}

export const api = {
  curriculum: () => request<PhaseSummary[]>('/api/curriculum'),
  me: () => request<AuthState>('/api/auth/me'),
  ownerLogin: (password: string) => postOrThrow<{ isOwner: boolean }>('/api/auth/owner', { password }),
  logout: () => post<{ isOwner: boolean }>('/api/auth/logout'),
  reloadContent: () => postOrThrow<ReloadResult>('/api/admin/reload'),
  lesson: (slug: string) => request<LessonDetail>(`/api/lessons/${slug}`),
  completeLesson: (slug: string) =>
    post<{ slug: string; completed: boolean }>(`/api/lessons/${slug}/complete`),
  quiz: (moduleSlug: string) => request<QuizDetail>(`/api/modules/${moduleSlug}/quiz`),
  startAttempt: (quizSlug: string) => post<{ attemptId: number }>(`/api/quiz/${quizSlug}/attempts`),
  answer: (attemptId: number, questionSlug: string, payload: { selected?: number[]; text?: string }) =>
    post<AnswerFeedback>(`/api/quiz/attempts/${attemptId}/answers`, { questionSlug, ...payload }),
  finishAttempt: (attemptId: number) => post<QuizResult>(`/api/quiz/attempts/${attemptId}/finish`),
  tutorHistory: (lessonSlug: string) => request<TutorHistory>(`/api/tutor/${lessonSlug}/history`),
}
