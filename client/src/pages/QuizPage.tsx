import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { api } from '../lib/api'
import type { AnswerFeedback, QuizResult } from '../lib/api'

export default function QuizPage() {
  const { moduleSlug } = useParams<{ moduleSlug: string }>()
  const queryClient = useQueryClient()

  const { data: quiz, isLoading, error } = useQuery({
    queryKey: ['quiz', moduleSlug],
    queryFn: () => api.quiz(moduleSlug!),
    enabled: !!moduleSlug,
  })

  const [attemptId, setAttemptId] = useState<number | null>(null)
  const [index, setIndex] = useState(0)
  const [selected, setSelected] = useState<number[]>([])
  const [text, setText] = useState('')
  const [feedback, setFeedback] = useState<AnswerFeedback | null>(null)
  const [feedbackLog, setFeedbackLog] = useState<AnswerFeedback[]>([])
  const [result, setResult] = useState<QuizResult | null>(null)

  const start = useMutation({
    mutationFn: () => api.startAttempt(quiz!.slug),
    onSuccess: (r) => {
      setAttemptId(r.attemptId)
      setIndex(0)
      setSelected([])
      setText('')
      setFeedback(null)
      setFeedbackLog([])
      setResult(null)
    },
  })

  const submit = useMutation({
    mutationFn: () => {
      const q = quiz!.questions[index]
      return api.answer(attemptId!, q.slug, q.type === 'freetext' ? { text } : { selected })
    },
    onSuccess: (f) => {
      setFeedback(f)
      setFeedbackLog((log) => [...log, f])
    },
  })

  const finish = useMutation({
    mutationFn: () => api.finishAttempt(attemptId!),
    onSuccess: (r) => {
      setResult(r)
      queryClient.invalidateQueries({ queryKey: ['curriculum'] })
    },
  })

  if (isLoading) return <p className="muted">Loading quiz…</p>
  if (error || !quiz) return <p className="error">Quiz not found.</p>

  // Results screen
  if (result) {
    return (
      <div className="quiz">
        <h1>Quiz results — {quiz.module.title}</h1>
        <p className="score-line">
          Score: <strong>{result.score}%</strong> ({result.correctCount}/{result.graded} graded questions correct
          {result.graded < result.total && `, ${result.total - result.graded} free-text answers pending AI grading`})
        </p>
        <button type="button" className="btn primary" onClick={() => start.mutate()}>
          Retry quiz
        </button>{' '}
        <Link to="/" className="btn-link">Back to curriculum</Link>
      </div>
    )
  }

  // Start screen
  if (attemptId === null) {
    return (
      <div className="quiz">
        <h1>Quiz — {quiz.module.title}</h1>
        <p className="muted">
          {quiz.questions.length} questions · immediate feedback after each answer.
        </p>
        <button type="button" className="btn primary" onClick={() => start.mutate()} disabled={start.isPending}>
          Start quiz
        </button>
      </div>
    )
  }

  const q = quiz.questions[index]
  const answered = feedback !== null
  const isLast = index === quiz.questions.length - 1

  const toggleOption = (i: number) => {
    if (answered) return
    if (q.type === 'single') setSelected([i])
    else setSelected((sel) => (sel.includes(i) ? sel.filter((x) => x !== i) : [...sel, i]))
  }

  const next = () => {
    setFeedback(null)
    setSelected([])
    setText('')
    if (isLast) finish.mutate()
    else setIndex((i) => i + 1)
  }

  return (
    <div className="quiz">
      <p className="muted">
        Question {index + 1} / {quiz.questions.length} · {quiz.module.title}
      </p>
      <h2 className="quiz-prompt">{q.prompt}</h2>

      {q.type === 'freetext' ? (
        <textarea
          className="freetext"
          rows={5}
          value={text}
          disabled={answered}
          placeholder="Write your answer…"
          onChange={(e) => setText(e.target.value)}
        />
      ) : (
        <ul className="options">
          {q.options.map((opt, i) => {
            let cls = 'option'
            if (selected.includes(i)) cls += ' selected'
            if (answered && feedback?.correctOptions?.includes(i)) cls += ' correct'
            if (answered && selected.includes(i) && !feedback?.correctOptions?.includes(i)) cls += ' wrong'
            return (
              <li key={opt}>
                <button type="button" className={cls} onClick={() => toggleOption(i)}>
                  {q.type === 'multi' ? (selected.includes(i) ? '☑' : '☐') : selected.includes(i) ? '◉' : '○'} {opt}
                </button>
              </li>
            )
          })}
        </ul>
      )}

      {!answered ? (
        <button
          type="button"
          className="btn primary"
          disabled={submit.isPending || (q.type === 'freetext' ? text.trim() === '' : selected.length === 0)}
          onClick={() => submit.mutate()}
        >
          {submit.isPending ? 'Checking…' : 'Submit answer'}
        </button>
      ) : (
        <div className="feedback">
          {feedback!.graded ? (
            <p className={feedback!.correct ? 'verdict ok' : 'verdict bad'}>
              {feedback!.correct ? '✓ Correct' : '✗ Not quite'}
            </p>
          ) : (
            <p className="verdict muted">Recorded — AI grading not enabled yet.</p>
          )}
          {feedback!.feedback && <p>{feedback!.feedback}</p>}
          {feedback!.modelAnswer && (
            <p>
              <strong>Model answer:</strong> {feedback!.modelAnswer}
            </p>
          )}
          {feedback!.explanation && <p className="muted">{feedback!.explanation}</p>}
          <button type="button" className="btn primary" onClick={next} disabled={finish.isPending}>
            {isLast ? 'Finish quiz' : 'Next question'}
          </button>
        </div>
      )}

      <p className="muted quiz-progress">
        {feedbackLog.filter((f) => f.graded && f.correct).length} correct so far
      </p>
    </div>
  )
}
