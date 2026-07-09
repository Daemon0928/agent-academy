import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import rehypeHighlight from 'rehype-highlight'
import 'highlight.js/styles/github-dark.css'
import { api } from '../lib/api'
import TutorPanel from '../components/TutorPanel'

function ArrowIcon({ direction = 'right' }: { direction?: 'left' | 'right' }) {
  return (
    <svg className={direction === 'left' ? 'flip' : ''} viewBox="0 0 20 20" aria-hidden="true">
      <path d="M4 10h11M11 6l4 4-4 4" />
    </svg>
  )
}

export default function LessonPage() {
  const { slug } = useParams<{ slug: string }>()
  const queryClient = useQueryClient()
  const [readingProgress, setReadingProgress] = useState(0)

  const { data: lesson, isLoading, error } = useQuery({
    queryKey: ['lesson', slug],
    queryFn: () => api.lesson(slug!),
    enabled: !!slug,
  })

  const complete = useMutation({
    mutationFn: () => api.completeLesson(slug!),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['lesson', slug] })
      queryClient.invalidateQueries({ queryKey: ['curriculum'] })
    },
  })

  useEffect(() => {
    window.scrollTo({ top: 0 })
    const updateProgress = () => {
      const scrollable = document.documentElement.scrollHeight - window.innerHeight
      setReadingProgress(scrollable <= 0 ? 100 : Math.min(100, Math.max(0, (window.scrollY / scrollable) * 100)))
    }
    updateProgress()
    window.addEventListener('scroll', updateProgress, { passive: true })
    window.addEventListener('resize', updateProgress)
    return () => {
      window.removeEventListener('scroll', updateProgress)
      window.removeEventListener('resize', updateProgress)
    }
  }, [slug])

  if (isLoading) {
    return (
      <div className="loading-state" aria-live="polite">
        <span className="loader" aria-hidden="true" />
        <div><strong>Opening lesson</strong><span>Preparing the material…</span></div>
      </div>
    )
  }

  if (error || !lesson) {
    return (
      <div className="callout error-callout" role="alert">
        <strong>Lesson not found.</strong>
        <Link to="/">Return to the curriculum</Link>
      </div>
    )
  }

  return (
    <article className="lesson-page">
      <div className="reading-progress" aria-hidden="true">
        <span style={{ width: `${readingProgress}%` }} />
      </div>

      <header className="lesson-hero">
        <nav className="breadcrumb" aria-label="Breadcrumb">
          <Link to="/">Curriculum</Link>
          <span aria-hidden="true">/</span>
          <span>{lesson.phase.title.replace(/^Phase \d+\s*[—-]\s*/, '')}</span>
          <span aria-hidden="true">/</span>
          <span>{lesson.module.title}</span>
        </nav>
        <span className="eyebrow">Guided lesson</span>
        <h1>{lesson.title}</h1>
        <div className="lesson-meta">
          <span>
            <svg viewBox="0 0 20 20" aria-hidden="true"><circle cx="10" cy="10" r="7" /><path d="M10 6v4l2.5 1.5" /></svg>
            {lesson.minutes} min read
          </span>
          <span>
            <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M4 4.5h8a3 3 0 0 1 3 3v8H7a3 3 0 0 1-3-3v-8Z" /><path d="M7 15.5a3 3 0 0 1 3-3h5" /></svg>
            {lesson.module.title}
          </span>
          {lesson.completed && <span className="completed-pill">Completed</span>}
        </div>
      </header>

      <div className="lesson-layout">
        <aside className="lesson-sidebar">
          {lesson.objectives.length > 0 && (
            <div className="objectives">
              <span className="eyebrow">Learning outcomes</span>
              <h2>By the end, you can…</h2>
              <ul>
                {lesson.objectives.map((objective) => (
                  <li key={objective}>
                    <span aria-hidden="true"><svg viewBox="0 0 16 16"><path d="m4 8 2.4 2.4L12 5" /></svg></span>
                    {objective}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </aside>

        <div className="lesson-main">
          <div className="markdown lesson-article">
            <ReactMarkdown remarkPlugins={[remarkGfm]} rehypePlugins={[rehypeHighlight]}>
              {lesson.markdownBody}
            </ReactMarkdown>
          </div>

          <section className="completion-card">
            <div>
              <span className="eyebrow">Lesson complete?</span>
              <h2>{lesson.completed ? 'Nice work. Keep the momentum.' : 'Lock in what you learned.'}</h2>
              <p>{lesson.completed ? 'This lesson is recorded in your progress.' : 'Mark this lesson complete, then move to the next concept.'}</p>
            </div>
            <button
              type="button"
              className={lesson.completed ? 'btn done' : 'btn primary'}
              disabled={lesson.completed || complete.isPending}
              onClick={() => complete.mutate()}
            >
              {lesson.completed ? '✓ Completed' : complete.isPending ? 'Saving…' : 'Mark as completed'}
            </button>
          </section>

          <nav className="lesson-nav" aria-label="Lesson navigation">
            {lesson.prev ? (
              <Link to={`/lessons/${lesson.prev.slug}`} className="lesson-nav-card previous">
                <ArrowIcon direction="left" />
                <span><small>Previous lesson</small><strong>{lesson.prev.title}</strong></span>
              </Link>
            ) : <span />}
            {lesson.next ? (
              <Link to={`/lessons/${lesson.next.slug}`} className="lesson-nav-card next">
                <span><small>Next lesson</small><strong>{lesson.next.title}</strong></span>
                <ArrowIcon />
              </Link>
            ) : <Link to="/" className="lesson-nav-card next"><span><small>Course complete</small><strong>Back to the roadmap</strong></span><ArrowIcon /></Link>}
          </nav>

          <TutorPanel lessonSlug={lesson.slug} />
        </div>
      </div>
    </article>
  )
}
