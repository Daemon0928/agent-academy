import { Link } from 'react-router'

/** Recruiter-facing meta page: what this project is and how it's built. */
export default function About() {
  return (
    <div className="markdown about">
      <h1>About AgentAcademy</h1>
      <p className="lead">
        An interactive course on building <strong>AI-agentic software in .NET</strong> — and,
        at the same time, a working example of exactly that stack. The app teaches the material;
        the codebase demonstrates the skills.
      </p>

      <h2>What it is</h2>
      <p>
        Four phases — LLM fundamentals, the agent loop in C#, retrieval-augmented generation, and
        MCP &amp; context engineering — as lessons, hand-drawn SVG diagrams, and quizzes with
        immediate feedback. An <strong>AI tutor</strong> is scoped to the lesson you're reading, and
        free-text quiz answers are <strong>graded by an LLM</strong>. Progress is tracked per browser,
        with no sign-up.
      </p>

      <h2>How it's built</h2>
      <ul>
        <li>
          <strong>Backend:</strong> ASP.NET Core (.NET 10) minimal APIs, split into Api / Core /
          Infrastructure. EF Core over SQLite; content lives as markdown + JSON in git and is synced
          into the database on startup, so the DB is disposable and content is diffable.
        </li>
        <li>
          <strong>AI:</strong> the <code>Microsoft.Extensions.AI</code> <code>IChatClient</code>
          abstraction — Ollama for local dev, a cloud provider for the public demo — behind one
          interface. Free-text grading uses structured output; the tutor streams over SSE.
        </li>
        <li>
          <strong>Frontend:</strong> React 19 + Vite + TypeScript, TanStack Query, markdown rendering
          with syntax-highlighted C#. Hand-rolled design system, light and dark themes.
        </li>
        <li>
          <strong>Quality:</strong> xUnit unit + integration tests (WebApplicationFactory against real
          SQLite), a fake <code>IChatClient</code> for deterministic AI tests, CI on every push, and a
          multi-stage Docker build that serves the API and the built client from one image.
        </li>
        <li>
          <strong>Demo protection:</strong> per-profile daily AI budgets plus a global rate limiter,
          so the public demo can't be run up as a bill. The owner has an unmetered mode and can
          hot-reload content.
        </li>
      </ul>

      <h2>Why</h2>
      <p>
        The course content is the roadmap I used to move from general .NET work into AI/agentic
        development; the app is the portfolio piece that proves the stack. Every feature here — the
        agent-style tutor, the RAG-ready content pipeline, the context-budget discipline in the
        prompts — is a topic the course itself teaches.
      </p>

      <p className="muted">
        Built by Márk Molnár. <Link to="/">Back to the curriculum →</Link>
      </p>
    </div>
  )
}
