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

export const api = {
  curriculum: () => request<PhaseSummary[]>('/api/curriculum'),
  lesson: (slug: string) => request<LessonDetail>(`/api/lessons/${slug}`),
  completeLesson: (slug: string) =>
    request<{ slug: string; completed: boolean }>(`/api/lessons/${slug}/complete`, { method: 'POST' }),
}
