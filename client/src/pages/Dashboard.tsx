import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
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
        {phases?.map((phase) => {
          const pct = phase.lessonCount === 0 ? 0 : Math.round((phase.completedCount / phase.lessonCount) * 100)
          return (
            <section key={phase.slug} className="phase-card">
              <div className="phase-head">
                <h2>{phase.title}</h2>
                <span className="muted">
                  {phase.completedCount}/{phase.lessonCount} lessons
                </span>
              </div>
              <div className="progress-track" role="progressbar" aria-valuenow={pct}>
                <div className="progress-fill" style={{ width: `${pct}%` }} />
              </div>
              <p className="muted">{phase.description}</p>
              {phase.modules.map((mod) => (
                <div key={mod.slug} className="module">
                  <h3>
                    {mod.title}
                    {mod.quizSlug && (
                      <Link to={`/quiz/${mod.slug}`} className="quiz-link">
                        {mod.bestScore !== null ? `Quiz · best ${mod.bestScore}%` : 'Take quiz'}
                      </Link>
                    )}
                  </h3>
                  <ul className="lesson-list">
                    {mod.lessons.map((lesson) => (
                      <li key={lesson.slug} className={lesson.completed ? 'done' : ''}>
                        <span className="check">{lesson.completed ? '✓' : '○'}</span>
                        <Link to={`/lessons/${lesson.slug}`}>{lesson.title}</Link>
                        <span className="muted"> · {lesson.minutes} min</span>
                      </li>
                    ))}
                  </ul>
                </div>
              ))}
            </section>
          )
        })}
      </div>
    </>
  )
}
