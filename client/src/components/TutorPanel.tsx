import { useEffect, useRef, useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import { api, streamTutor, type TutorMessage } from '../lib/api'

function TutorAvatar() {
  return (
    <span className="tutor-avatar" aria-hidden="true">
      <svg viewBox="0 0 24 24"><path d="M8 9h8M9 14h.01M15 14h.01" /><rect x="4" y="5" width="16" height="14" rx="5" /><path d="M12 2v3M8 19v2M16 19v2" /></svg>
    </span>
  )
}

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
    setOpen(false)
    setInput('')
    setMessages([])
    setError(null)
  }, [lessonSlug])

  useEffect(() => {
    logRef.current?.scrollTo({ top: logRef.current.scrollHeight, behavior: 'smooth' })
  }, [messages])

  if (open && history && !history.enabled) {
    return (
      <aside className="tutor-panel">
        <header className="tutor-header">
          <TutorAvatar />
          <div><strong>AI lesson tutor</strong><span>Currently unavailable</span></div>
          <button type="button" className="icon-btn" onClick={() => setOpen(false)} aria-label="Close tutor">×</button>
        </header>
        <div className="tutor-disabled">
          <strong>The tutor isn’t enabled on this server.</strong>
          <p>You can still complete every lesson and quiz without it.</p>
        </div>
      </aside>
    )
  }

  if (!open) {
    return (
      <button type="button" className="tutor-toggle" onClick={() => setOpen(true)}>
        <TutorAvatar />
        <span className="tutor-toggle-copy"><strong>Need a second explanation?</strong><small>The AI tutor has the context of this lesson.</small></span>
        <span className="tutor-toggle-action">Ask tutor <span aria-hidden="true">→</span></span>
      </button>
    )
  }

  const send = async () => {
    const message = input.trim()
    if (!message || streaming) return
    setInput('')
    setError(null)
    setStreaming(true)
    setMessages((current) => [...current, { role: 'user', content: message }, { role: 'assistant', content: '' }])

    try {
      await streamTutor(lessonSlug, message, (text) => {
        setMessages((current) => {
          const next = [...current]
          const last = next[next.length - 1]
          next[next.length - 1] = { ...last, content: last.content + text }
          return next
        })
      })
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Something went wrong.')
      setMessages((current) => current[current.length - 1]?.content === '' ? current.slice(0, -2) : current)
    } finally {
      setStreaming(false)
      queryClient.invalidateQueries({ queryKey: ['tutor', lessonSlug] })
    }
  }

  return (
    <aside className="tutor-panel">
      <header className="tutor-header">
        <TutorAvatar />
        <div><strong>AI lesson tutor</strong><span><i /> Grounded in this lesson</span></div>
        {history?.remaining != null && <span className="tutor-budget">{history.remaining} left today</span>}
        <button type="button" className="icon-btn" onClick={() => setOpen(false)} aria-label="Close tutor">×</button>
      </header>

      <div className="tutor-log" ref={logRef} aria-live="polite">
        {messages.length === 0 && (
          <div className="tutor-empty">
            <TutorAvatar />
            <strong>What would you like to unpack?</strong>
            <p>Ask for an example, challenge an assumption, or connect this lesson to your own project.</p>
          </div>
        )}
        {messages.map((message, index) => (
          <div key={index} className={`tutor-message-row ${message.role}`}>
            {message.role === 'assistant' && <TutorAvatar />}
            <div className={`tutor-msg ${message.role}`}>
              {message.role === 'assistant' ? (
                message.content ? (
                  <div className="markdown"><ReactMarkdown remarkPlugins={[remarkGfm]}>{message.content}</ReactMarkdown></div>
                ) : (
                  <span className="typing-dots" aria-label="Tutor is responding"><i /><i /><i /></span>
                )
              ) : message.content}
            </div>
          </div>
        ))}
        {error && <p className="error tutor-error" role="alert">{error}</p>}
      </div>

      <form
        className="tutor-input"
        onSubmit={(event) => {
          event.preventDefault()
          void send()
        }}
      >
        <input
          type="text"
          value={input}
          onChange={(event) => setInput(event.target.value)}
          placeholder="Ask a question about this lesson…"
          aria-label="Message to AI tutor"
          maxLength={4000}
          disabled={streaming}
        />
        <button type="submit" className="send-btn" disabled={streaming || !input.trim()} aria-label="Send message">
          <svg viewBox="0 0 20 20" aria-hidden="true"><path d="m3 4 14 6-14 6 2.5-6L3 4Z" /><path d="M5.5 10H17" /></svg>
        </button>
      </form>
    </aside>
  )
}
