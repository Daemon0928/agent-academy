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

## Owner mode & demo protection

The app has a single owner and an anonymous public-demo mode — no registration. A visitor gets a `Profile` cookie on first load; progress is tracked per browser.

- **Owner login:** set the `Owner__Password` environment variable, then use the **Owner** control in the top bar. This promotes the current browser profile: unmetered AI, plus a **Reload content** button (`POST /api/admin/reload`) that re-syncs `/content` from disk without a restart. If `Owner__Password` is empty, owner login is disabled entirely.
- **Demo protection:** per-profile daily AI budgets *and* a global per-IP rate limiter (120 req/min by default, `RateLimit__PermitLimitPerMinute`). Rate limiting is on in Production and off in Development/tests.

Progress and quiz attempts are keyed by content **slug**, so a content reload never orphans user data.

## Deploy (Fly.io)

The multi-stage `Dockerfile` builds the client, publishes the API, and bakes `/content` and the built client (`wwwroot`) into one image. SQLite lives on a persistent volume. Config lives in `fly.toml`; secrets are set separately.

```bash
fly launch --no-deploy                     # once — reads fly.toml (edit the app name first)
fly volumes create aa_data --size 1 --region waw
fly secrets set OWNER__PASSWORD=... Ai__ApiKey=...   # never in the repo
fly deploy
```

Azure App Service (free tier) works too: same image, mount a volume for the SQLite path (`Database__Path`).

## Project status

- [x] M0 — Scaffold: solution, client, CI, Docker, health + curriculum stub
- [x] M1 — Content pipeline (Markdown/frontmatter → SQLite), lesson UI, progress tracking
- [x] M2 — Quiz engine
- [x] M3 — AI tutor + AI-graded free-text answers
- [x] M4 — Full Phase 0–3 content (43 lessons, 141 quiz questions, SVG diagrams)
- [x] M5 — Owner auth, admin reload, rate limiting, About page, deploy config

> _Deploy config (`fly.toml`, Dockerfile) is ready; running `fly deploy` and adding screenshots/GIFs to this README are the remaining hands-on steps._

---

Built by [Márk Molnár](https://github.com/Daemon0928) with an AI-assisted (agentic) workflow.
