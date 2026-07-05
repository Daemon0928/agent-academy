import { useQuery } from '@tanstack/react-query'
import { api } from '../lib/api'

export default function Dashboard() {
  const { data: phases, isLoading, error } = useQuery({
    queryKey: ['curriculum'],
    queryFn: api.curriculum,
  })

  if (isLoading) return <p className="muted">Loading curriculum…</p>
  if (error) return <p className="error">Could not reach the API: {String(error)}</p>

  return (
    <>
      <h1>Curriculum</h1>
      <div className="phase-grid">
        {phases?.map((phase) => (
          <section key={phase.slug} className="phase-card">
            <h2>{phase.title}</h2>
            <p className="muted">{phase.description}</p>
            {phase.modules.map((mod) => (
              <div key={mod.slug} className="module">
                <h3>{mod.title}</h3>
                <ul>
                  {mod.lessons.map((lesson) => (
                    <li key={lesson.slug}>
                      {lesson.title} <span className="muted">· {lesson.minutes} min</span>
                    </li>
                  ))}
                </ul>
              </div>
            ))}
          </section>
        ))}
      </div>
    </>
  )
}
