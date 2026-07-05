export interface LessonSummary {
  slug: string
  title: string
  minutes: number
}

export interface ModuleSummary {
  slug: string
  title: string
  lessons: LessonSummary[]
}

export interface PhaseSummary {
  slug: string
  title: string
  description: string
  modules: ModuleSummary[]
}

async function get<T>(url: string): Promise<T> {
  const res = await fetch(url, { credentials: 'include' })
  if (!res.ok) throw new Error(`${res.status} ${res.statusText}`)
  return res.json() as Promise<T>
}

export const api = {
  curriculum: () => get<PhaseSummary[]>('/api/curriculum'),
}
