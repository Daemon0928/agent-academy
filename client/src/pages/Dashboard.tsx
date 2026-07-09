import { useQuery } from '@tanstack/react-query'
import { Link } from 'react-router'
import { api, type ModuleSummary, type PhaseSummary } from '../lib/api'

function ArrowIcon() {
  return (
    <svg viewBox="0 0 20 20" aria-hidden="true">
      <path d="M4 10h11M11 6l4 4-4 4" />
    </svg>
  )
}

function BookIcon() {
  return (
    <svg viewBox="0 0 20 20" aria-hidden="true">
      <path d="M4 3.5h8a3 3 0 0 1 3 3v10H7a3 3 0 0 1-3-3v-10Z" />
      <path d="M7 16.5a3 3 0 0 1 3-3h5M7 7h5M7 10h4" />
    </svg>
  )
}

function ModuleCard({ mod, open }: { mod: ModuleSummary; open: boolean }) {
  const completed = mod.lessons.filter((lesson) => lesson.completed).length
  const minutes = mod.lessons.reduce((total, lesson) => total + lesson.minutes, 0)

  return (
    <details className="module-card" open={open}>
      <summary>
        <span className="module-summary-copy">
          <span className="module-kicker">Module</span>
          <strong>{mod.title}</strong>
          <span className="module-meta">
            {completed}/{mod.lessons.length} complete <span aria-hidden="true">·</span> {minutes} min
          </span>
        </span>
        <span className="module-chevron" aria-hidden="true" />
      </summary>

      <div className="module-body">
        <p>{mod.description}</p>
        <ol className="lesson-list">
          {mod.lessons.map((lesson, index) => (
            <li key={lesson.slug} className={lesson.completed ? 'done' : ''}>
              <span className="lesson-status" aria-hidden="true">
                {lesson.completed ? (
                  <svg viewBox="0 0 16 16"><path d="m4 8 2.4 2.4L12 5" /></svg>
                ) : (
                  String(index + 1).padStart(2, '0')
                )}
              </span>
              <Link to={`/lessons/${lesson.slug}`}>
                <span>{lesson.title}</span>
                <span className="lesson-time">{lesson.minutes} min</span>
              </Link>
            </li>
          ))}
        </ol>

        {mod.quizSlug && (
          <Link to={`/quiz/${mod.slug}`} className="quiz-cta">
            <span className="quiz-cta-icon" aria-hidden="true">?</span>
            <span>
              <strong>{mod.bestScore !== null ? `Best score · ${mod.bestScore}%` : 'Check your understanding'}</strong>
              <small>{mod.bestScore !== null ? 'Retake module quiz' : 'Take the module quiz'}</small>
            </span>
            <ArrowIcon />
          </Link>
        )}
      </div>
    </details>
  )
}

function PhaseCard({ phase, index, currentModule }: { phase: PhaseSummary; index: number; currentModule?: string }) {
  const pct = phase.lessonCount === 0 ? 0 : Math.round((phase.completedCount / phase.lessonCount) * 100)
  const minutes = phase.modules.flatMap((mod) => mod.lessons).reduce((total, lesson) => total + lesson.minutes, 0)

  return (
    <section className={`phase-card phase-accent-${index % 4}`}>
      <div className="phase-number" aria-hidden="true">{String(index).padStart(2, '0')}</div>
      <div className="phase-content">
        <header className="phase-head">
          <div>
            <span className="eyebrow">Phase {index}</span>
            <h2>{phase.title.replace(/^Phase \d+\s*[—-]\s*/, '')}</h2>
          </div>
          <div className="phase-progress-copy">
            <strong>{pct}%</strong>
            <span>{phase.completedCount} of {phase.lessonCount} lessons</span>
          </div>
        </header>

        <div className="progress-track" role="progressbar" aria-label={`${phase.title} progress`} aria-valuemin={0} aria-valuemax={100} aria-valuenow={pct}>
          <div className="progress-fill" style={{ width: `${pct}%` }} />
        </div>

        <p className="phase-description">{phase.description}</p>
        <div className="phase-facts" aria-label="Phase details">
          <span>{phase.modules.length} modules</span>
          <span>{phase.lessonCount} lessons</span>
          <span>{Math.round(minutes / 60)}h guided learning</span>
        </div>

        <div className="module-grid">
          {phase.modules.map((mod, moduleIndex) => (
            <ModuleCard key={mod.slug} mod={mod} open={mod.slug === currentModule || (!currentModule && index === 0 && moduleIndex === 0)} />
          ))}
        </div>
      </div>
    </section>
  )
}

export default function Dashboard() {
  const { data: phases, isLoading, error } = useQuery({
    queryKey: ['curriculum'],
    queryFn: api.curriculum,
  })

  if (isLoading) {
    return (
      <div className="loading-state" aria-live="polite">
        <span className="loader" aria-hidden="true" />
        <div><strong>Loading your roadmap</strong><span>Assembling lessons and progress…</span></div>
      </div>
    )
  }

  if (error || !phases) {
    return (
      <div className="callout error-callout" role="alert">
        <strong>We couldn’t load the curriculum.</strong>
        <span>Check that the API is running, then refresh this page.</span>
      </div>
    )
  }

  const modules = phases.flatMap((phase) => phase.modules)
  const lessons = modules.flatMap((mod) => mod.lessons)
  const completed = lessons.filter((lesson) => lesson.completed).length
  const totalMinutes = lessons.reduce((total, lesson) => total + lesson.minutes, 0)
  const progress = lessons.length === 0 ? 0 : Math.round((completed / lessons.length) * 100)
  const allComplete = lessons.length > 0 && completed === lessons.length
  const nextLesson = lessons.find((lesson) => !lesson.completed)
  const featuredLesson = nextLesson ?? lessons[0]
  const currentModule = modules.find((mod) => mod.lessons.some((lesson) => lesson.slug === nextLesson?.slug))

  return (
    <div className="dashboard">
      <section className="dashboard-hero">
        <div className="hero-copy">
          <div className="eyebrow hero-eyebrow"><span className="status-pulse" /> Agent engineering, end to end</div>
          <h1>Build AI agents that hold up <span>outside the demo.</span></h1>
          <p>
            A practical .NET curriculum from model fundamentals to reliable tool use, production RAG,
            MCP, security, and long-horizon context.
          </p>
          <div className="hero-actions">
            {featuredLesson && (
              <Link to={`/lessons/${featuredLesson.slug}`} className="btn primary hero-primary">
                {allComplete ? 'Review the curriculum' : completed > 0 ? 'Continue learning' : 'Start the curriculum'} <ArrowIcon />
              </Link>
            )}
            <a href="#roadmap" className="btn secondary">Explore the roadmap</a>
          </div>
        </div>

        <aside className="learning-overview" aria-label="Learning progress">
          <div className="overview-orbit" style={{ '--progress': `${progress * 3.6}deg` } as React.CSSProperties}>
            <div><strong>{progress}%</strong><span>complete</span></div>
          </div>
          <div className="overview-copy">
            <span className="eyebrow">Your journey</span>
            <h2>{allComplete ? 'Curriculum complete.' : completed === 0 ? 'Ready when you are.' : `${completed} lessons down.`}</h2>
            <p>{allComplete ? 'You built the full mental model. Revisit any module whenever you need it.' : completed === 0 ? 'Start with the physics of language models, then build upward.' : `Next up: ${nextLesson?.title}`}</p>
          </div>
          <div className="overview-stats">
            <div><strong>{phases.length}</strong><span>phases</span></div>
            <div><strong>{modules.length}</strong><span>modules</span></div>
            <div><strong>{lessons.length}</strong><span>lessons</span></div>
            <div><strong>{Math.round(totalMinutes / 60)}h</strong><span>material</span></div>
          </div>
        </aside>
      </section>

      <section className="roadmap-section" id="roadmap">
        <header className="section-heading">
          <div>
            <span className="eyebrow">The curriculum</span>
            <h2>A connected path, not a topic dump.</h2>
          </div>
          <p>Each phase builds one layer of the same production system. Open a module to see its lessons and assessment.</p>
        </header>

        <div className="roadmap">
          {phases.map((phase, index) => (
            <PhaseCard key={phase.slug} phase={phase} index={index} currentModule={currentModule?.slug} />
          ))}
        </div>
      </section>

      <section className="learning-promise">
        <div className="promise-icon"><BookIcon /></div>
        <div>
          <span className="eyebrow">Designed for builders</span>
          <h2>Learn by tracing the whole system.</h2>
        </div>
        <p>Short lessons, working C# examples, architecture diagrams, practical exercises, and quizzes that test engineering judgment—not trivia.</p>
      </section>
    </div>
  )
}
