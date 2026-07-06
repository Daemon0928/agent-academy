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

### Enabling the AI features

The AI tutor and free-text grading are off by default (`Ai:Provider = "none"`). Configure a provider:

```jsonc
// appsettings.Development.json — local Ollama
"Ai": { "Provider": "ollama", "Model": "gpt-oss:20b", "Endpoint": "http://localhost:11434" }
```

For the hosted demo use Gemini: set `Ai__Provider=gemini`, `Ai__Model=gemini-2.5-flash` and supply the key via the `Ai__ApiKey` **environment variable** (never in config files). Non-owner profiles get a daily budget (default 20 tutor messages + 20 gradings) tracked in SQLite.

## Project status

- [x] M0 — Scaffold: solution, client, CI, Docker, health + curriculum stub
- [x] M1 — Content pipeline (Markdown/frontmatter → SQLite), lesson UI, progress tracking
- [x] M2 — Quiz engine
- [x] M3 — AI tutor + AI-graded free-text answers
- [x] M4 — Full Phase 0–3 content (43 lessons, ~140 quiz questions, SVG diagrams)
- [ ] M5 — Owner auth, polish, public deploy

---

Built by [Márk Molnár](https://github.com/Daemon0928) with an AI-assisted (agentic) workflow.
