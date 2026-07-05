# AgentAcademy

An interactive learning platform for **AI agentic development in .NET** — lessons, quizzes, diagrams, progress tracking and an AI tutor, built as a full-stack portfolio project.

> Curriculum based on a 7-phase agentic-AI learning roadmap: LLM fundamentals → the agent loop in C# → RAG → MCP & context engineering (v1 covers Phases 0–3).

## Stack

- **Backend:** ASP.NET Core (.NET 10) minimal APIs, EF Core + SQLite, content-as-code pipeline (Markdown + YAML frontmatter → DB)
- **Frontend:** React 19, Vite, TypeScript, TanStack Query, react-router
- **AI:** `Microsoft.Extensions.AI` `IChatClient` abstraction — Gemini (hosted demo) / Ollama (local) for the AI tutor and free-text answer grading
- **Tests:** xUnit unit + integration tests (`WebApplicationFactory`)

## Run it

```bash
# Backend (http://localhost:5210)
dotnet run --project src/AgentAcademy.Api

# Frontend dev server (http://localhost:5173, proxies /api)
cd client && npm install && npm run dev
```

Or with Docker:

```bash
docker compose up --build
```

## Project status

- [x] M0 — Scaffold: solution, client, CI, Docker, health + curriculum stub
- [ ] M1 — Content pipeline (Markdown/frontmatter → SQLite), lesson UI, progress tracking
- [ ] M2 — Quiz engine
- [ ] M3 — AI tutor + AI-graded free-text answers
- [ ] M4 — Full Phase 0–3 content
- [ ] M5 — Owner auth, polish, public deploy

---

Built by [Márk Molnár](https://github.com/Daemon0928) with an AI-assisted (agentic) workflow.
