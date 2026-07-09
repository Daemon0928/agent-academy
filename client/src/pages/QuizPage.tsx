import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useParams } from 'react-router'
import { api } from '../lib/api'
import type { AnswerFeedback, QuizResult } from '../lib/api'

const optionLetters = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ'
const difficultyLabel = (difficulty: number) => ['Foundational', 'Applied', 'Advanced'][Math.min(2, Math.max(0, difficulty - 1))]

function ArrowIcon() {
  return <svg viewBox="0 0 20 20" aria-hidden="true"><path d="M4 10h11M11 6l4 4-4 4" /></svg>
}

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
    onSuccess: (response) => {
      setAttemptId(response.attemptId)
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
      const question = quiz!.questions[index]
      return api.answer(attemptId!, question.slug, question.type === 'freetext' ? { text } : { selected })
    },
    onSuccess: (response) => {
      setFeedback(response)
      setFeedbackLog((log) => [...log, response])
    },
  })

  const finish = useMutation({
    mutationFn: () => api.finishAttempt(attemptId!),
    onSuccess: (response) => {
      setResult(response)
      queryClient.invalidateQueries({ queryKey: ['curriculum'] })
    },
  })

  if (isLoading) {
    return <div className="loading-state"><span className="loader" /><div><strong>Loading assessment</strong><span>Preparing your questions…</span></div></div>
  }

  if (error || !quiz) {
    return <div className="callout error-callout" role="alert"><strong>Quiz not found.</strong><Link to="/">Return to the curriculum</Link></div>
  }

  if (result) {
    const scoreTone = result.score >= 80 ? 'great' : result.score >= 60 ? 'good' : 'retry'
    return (
      <div className="quiz-shell">
        <section className="quiz-result-card">
          <span className="eyebrow">Assessment complete</span>
          <div className={`score-ring ${scoreTone}`} style={{ '--score': `${result.score * 3.6}deg` } as React.CSSProperties}>
            <div><strong>{result.score}%</strong><span>score</span></div>
          </div>
          <h1>{result.score >= 80 ? 'Strong work.' : result.score >= 60 ? 'Good foundation.' : 'One more pass will help.'}</h1>
          <p>
            You answered <strong>{result.correctCount} of {result.graded}</strong> graded questions correctly in {quiz.module.title}.
            {result.graded < result.total && ` ${result.total - result.graded} free-text answer${result.total - result.graded === 1 ? ' is' : 's are'} pending AI grading.`}
          </p>
          <div className="quiz-actions">
            <button type="button" className="btn primary" onClick={() => start.mutate()} disabled={start.isPending}>Retry quiz</button>
            <Link to="/" className="btn secondary">Back to roadmap</Link>
          </div>
        </section>
      </div>
    )
  }

  if (attemptId === null) {
    return (
      <div className="quiz-shell">
        <Link to="/" className="back-link">← Back to roadmap</Link>
        <section className="quiz-start-card">
          <div className="quiz-start-icon" aria-hidden="true">?</div>
          <span className="eyebrow">Module assessment</span>
          <h1>{quiz.module.title}</h1>
          <p>Test the concepts and engineering judgment from this module. You’ll get useful feedback after every answer.</p>
          <div className="quiz-facts">
            <span><strong>{quiz.questions.length}</strong> questions</span>
            <span><strong>Instant</strong> feedback</span>
            <span><strong>Mixed</strong> difficulty</span>
          </div>
          <button type="button" className="btn primary" onClick={() => start.mutate()} disabled={start.isPending}>
            {start.isPending ? 'Starting…' : 'Start assessment'} <ArrowIcon />
          </button>
        </section>
      </div>
    )
  }

  const question = quiz.questions[index]
  const answered = feedback !== null
  const isLast = index === quiz.questions.length - 1
  const questionProgress = ((index + (answered ? 1 : 0)) / quiz.questions.length) * 100

  const toggleOption = (optionIndex: number) => {
    if (answered) return
    if (question.type === 'single') setSelected([optionIndex])
    else setSelected((current) => current.includes(optionIndex) ? current.filter((value) => value !== optionIndex) : [...current, optionIndex])
  }

  const next = () => {
    setFeedback(null)
    setSelected([])
    setText('')
    if (isLast) finish.mutate()
    else setIndex((current) => current + 1)
  }

  return (
    <div className="quiz-shell">
      <header className="quiz-topline">
        <div>
          <span className="eyebrow">{quiz.module.title}</span>
          <strong>Question {index + 1} of {quiz.questions.length}</strong>
        </div>
        <span className={`difficulty difficulty-${question.difficulty}`}>{difficultyLabel(question.difficulty)}</span>
      </header>

      <div className="quiz-progress-track" role="progressbar" aria-label="Quiz progress" aria-valuemin={0} aria-valuemax={100} aria-valuenow={Math.round(questionProgress)}>
        <span style={{ width: `${questionProgress}%` }} />
      </div>

      <section className="question-card">
        <span className="question-type">{question.type === 'multi' ? 'Select all that apply' : question.type === 'freetext' ? 'Written response' : 'Choose one answer'}</span>
        <h1>{question.prompt}</h1>

        {question.type === 'freetext' ? (
          <textarea
            className="freetext"
            rows={7}
            value={text}
            disabled={answered}
            placeholder="Explain your reasoning…"
            onChange={(event) => setText(event.target.value)}
          />
        ) : (
          <ul className={question.type === 'multi' ? 'options multi-options' : 'options'}>
            {question.options.map((option, optionIndex) => {
              let className = 'option'
              if (selected.includes(optionIndex)) className += ' selected'
              if (answered && feedback?.correctOptions?.includes(optionIndex)) className += ' correct'
              if (answered && selected.includes(optionIndex) && !feedback?.correctOptions?.includes(optionIndex)) className += ' wrong'
              return (
                <li key={option}>
                  <button type="button" className={className} onClick={() => toggleOption(optionIndex)} disabled={answered}>
                    <span className="option-letter">{optionLetters[optionIndex]}</span>
                    <span>{option}</span>
                    <span className="option-indicator" aria-hidden="true" />
                  </button>
                </li>
              )
            })}
          </ul>
        )}

        {!answered ? (
          <div className="question-actions">
            <span>{feedbackLog.filter((item) => item.graded && item.correct).length} correct so far</span>
            <button
              type="button"
              className="btn primary"
              disabled={submit.isPending || (question.type === 'freetext' ? text.trim() === '' : selected.length === 0)}
              onClick={() => submit.mutate()}
            >
              {submit.isPending ? 'Checking…' : 'Check answer'} <ArrowIcon />
            </button>
          </div>
        ) : (
          <div className={`feedback ${feedback.graded ? feedback.correct ? 'correct-feedback' : 'wrong-feedback' : 'neutral-feedback'}`}>
            <div className="feedback-head">
              <span className="feedback-icon" aria-hidden="true">{feedback.graded ? feedback.correct ? '✓' : '!' : '·'}</span>
              <div>
                <span className="eyebrow">{feedback.graded ? feedback.correct ? 'Correct' : 'Not quite' : 'Answer recorded'}</span>
                <strong>{feedback.feedback || feedback.explanation}</strong>
              </div>
            </div>
            {feedback.modelAnswer && <p><strong>Model answer:</strong> {feedback.modelAnswer}</p>}
            {feedback.feedback && feedback.explanation && <p>{feedback.explanation}</p>}
            <button type="button" className="btn primary" onClick={next} disabled={finish.isPending}>
              {finish.isPending ? 'Finishing…' : isLast ? 'See results' : 'Next question'} <ArrowIcon />
            </button>
          </div>
        )}
      </section>
    </div>
  )
}
