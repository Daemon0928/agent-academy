import { useEffect, useRef, useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { api, streamTutor, type TutorMessage } from '../lib/api'

export default function TutorPanel({ lessonSlug }: { lessonSlug: string }) {
  const [open, setOpen] = useState(false)
  const [input, setInput] = useState('')
  const [messages, setMessages] = useState<TutorMessage[]>([])
  const [streaming, setStreaming] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const logRef = useRef<HTMLDivElement>(null)
  const queryClient = useQueryClient()

  const { data: history } = useQuery({
    queryKey: ['tutor', lessonSlug],
    queryFn: () => api.tutorHistory(lessonSlug),
    enabled: open,
  })

  useEffect(() => {
    if (history) setMessages(history.messages)
  }, [history])

  useEffect(() => {
    logRef.current?.scrollTo({ top: logRef.current.scrollHeight })
  }, [messages])

  if (open && history && !history.enabled) {
    return (
      <aside className="tutor-panel">
        <header className="tutor-header">
          <span>🤖 AI Tutor</span>
          <button type="button" className="btn small" onClick={() => setOpen(false)}>✕</button>
        </header>
        <p className="muted tutor-disabled">The AI tutor is not enabled on this server.</p>
      </aside>
    )
  }

  if (!open) {
    return (
      <button type="button" className="btn tutor-toggle" onClick={() => setOpen(true)}>
        🤖 Ask the AI Tutor
      </button>
    )
  }

  const send = async () => {
    const message = input.trim()
    if (!message || streaming) return
    setInput('')
    setError(null)
    setStreaming(true)
    setMessages((m) => [...m, { role: 'user', content: message }, { role: 'assistant', content: '' }])

    try {
      await streamTutor(lessonSlug, message, (text) => {
        setMessages((m) => {
          const next = [...m]
          const last = next[next.length - 1]
          next[next.length - 1] = { ...last, content: last.content + text }
          return next
        })
      })
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Something went wrong.')
      // Drop the empty assistant placeholder if nothing arrived
      setMessages((m) => (m[m.length - 1]?.content === '' ? m.slice(0, -2) : m))
    } finally {
      setStreaming(false)
      queryClient.invalidateQueries({ queryKey: ['tutor', lessonSlug] })
    }
  }

  return (
    <aside className="tutor-panel">
      <header className="tutor-header">
        <span>🤖 AI Tutor</span>
        <span className="muted tutor-budget">
          {history?.remaining != null && `${history.remaining} messages left today`}
        </span>
        <button type="button" className="btn small" onClick={() => setOpen(false)}>✕</button>
      </header>

      <div className="tutor-log" ref={logRef}>
        {messages.length === 0 && (
          <p className="muted">Ask anything about this lesson — the tutor has read it too.</p>
        )}
        {messages.map((m, i) => (
          <div key={i} className={`tutor-msg ${m.role}`}>
            {m.role === 'assistant' ? (
              <div className="markdown">
                <ReactMarkdown remarkPlugins={[remarkGfm]}>{m.content || '…'}</ReactMarkdown>
              </div>
            ) : (
              m.content
            )}
          </div>
        ))}
        {error && <p className="error">{error}</p>}
      </div>

      <form
        className="tutor-input"
        onSubmit={(e) => {
          e.preventDefault()
          void send()
        }}
      >
        <input
          type="text"
          value={input}
          onChange={(e) => setInput(e.target.value)}
          placeholder="Ask about this lesson…"
          maxLength={4000}
          disabled={streaming}
        />
        <button type="submit" className="btn primary" disabled={streaming || !input.trim()}>
          {streaming ? '…' : 'Send'}
        </button>
      </form>
    </aside>
  )
}
