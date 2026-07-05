import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import rehypeHighlight from 'rehype-highlight'
import 'highlight.js/styles/github-dark.css'
import { api } from '../lib/api'
import TutorPanel from '../components/TutorPanel'

export default function LessonPage() {
  const { slug } = useParams<{ slug: string }>()
  const queryClient = useQueryClient()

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

  if (isLoading) return <p className="muted">Loading lesson…</p>
  if (error || !lesson) return <p className="error">Lesson not found.</p>

  return (
    <article className="lesson">
      <nav className="breadcrumb muted">
        <Link to="/">{lesson.phase.title}</Link> · {lesson.module.title} · {lesson.minutes} min
      </nav>

      {lesson.objectives.length > 0 && (
        <aside className="objectives">
          <strong>You'll learn to:</strong>
          <ul>
            {lesson.objectives.map((o) => (
              <li key={o}>{o}</li>
            ))}
          </ul>
        </aside>
      )}

      <div className="markdown">
        <ReactMarkdown remarkPlugins={[remarkGfm]} rehypePlugins={[rehypeHighlight]}>
          {lesson.markdownBody}
        </ReactMarkdown>
      </div>

      <div className="lesson-footer">
        <div className="lesson-nav">
          {lesson.prev ? <Link to={`/lessons/${lesson.prev.slug}`}>← {lesson.prev.title}</Link> : <span />}
          {lesson.next ? <Link to={`/lessons/${lesson.next.slug}`}>{lesson.next.title} →</Link> : <span />}
        </div>
        <button
          type="button"
          className={lesson.completed ? 'btn done' : 'btn primary'}
          disabled={lesson.completed || complete.isPending}
          onClick={() => complete.mutate()}
        >
          {lesson.completed ? '✓ Completed' : 'Mark as completed'}
        </button>
      </div>

      <TutorPanel lessonSlug={lesson.slug} />
    </article>
  )
}
