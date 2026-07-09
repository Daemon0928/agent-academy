import { Link } from 'react-router'

const stack = [
  ['Backend', 'ASP.NET Core minimal APIs, EF Core, SQLite, and a clean Api / Core / Infrastructure split.'],
  ['AI layer', 'Microsoft.Extensions.AI with provider-independent chat, structured grading, and a streaming lesson tutor.'],
  ['Frontend', 'React, TypeScript, TanStack Query, responsive course surfaces, and richly rendered technical lessons.'],
  ['Content', 'Versioned Markdown, YAML, JSON quizzes, and SVG diagrams synchronized into a disposable database.'],
]

export default function About() {
  return (
    <div className="about-page">
      <section className="about-hero">
        <span className="eyebrow">About the academy</span>
        <h1>The course is the product.<br /><span>The product proves the course.</span></h1>
        <p>
          AgentAcademy is an interactive path through the engineering behind dependable AI agents in .NET—and a working example of that architecture.
        </p>
        <Link to="/" className="btn primary">Explore the curriculum <span aria-hidden="true">→</span></Link>
      </section>

      <section className="about-story">
        <div>
          <span className="eyebrow">What you’ll learn</span>
          <h2>From model physics to long-horizon systems.</h2>
        </div>
        <div className="about-prose">
          <p>
            Four connected phases cover LLM behavior and reliability, the agent loop in C#, retrieval-augmented generation in production, and MCP with secure context and memory design.
          </p>
          <p>
            Lessons pair first-principles explanations with C# examples, design trade-offs, hands-on exercises, architecture diagrams, and immediate-feedback assessments. The AI tutor stays scoped to the lesson you’re reading, while progress is stored per browser—no account required.
          </p>
        </div>
      </section>

      <section className="stack-section">
        <header>
          <span className="eyebrow">Under the hood</span>
          <h2>A real full-stack agentic application.</h2>
          <p>The implementation deliberately demonstrates the same practices taught in the material.</p>
        </header>
        <div className="stack-grid">
          {stack.map(([title, description], index) => (
            <article key={title}>
              <span>{String(index + 1).padStart(2, '0')}</span>
              <h3>{title}</h3>
              <p>{description}</p>
            </article>
          ))}
        </div>
      </section>

      <section className="about-principle">
        <blockquote>“Every feature should teach twice: once in the lesson, and once in the code.”</blockquote>
        <p>
          The content pipeline demonstrates retrieval-ready knowledge. The tutor demonstrates scoped context. Structured quiz grading demonstrates reliable model output. Usage budgets and deterministic AI tests demonstrate the operational discipline that separates a portfolio demo from a system you can trust.
        </p>
      </section>

      <p className="about-signoff">Built by Márk Molnár with an AI-assisted, agentic workflow.</p>
    </div>
  )
}
