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

## Self-host with Docker (Linux)

The multi-stage `Dockerfile` builds the client, publishes the API, and bakes `/content` and the built client (`wwwroot`) into a single image that serves everything on one port. `docker-compose.yml` runs it in Production with SQLite on a named volume. Intended for a Linux box on your network.

**On the server** (Docker Engine + Compose plugin installed):

```bash
git clone <your-repo-url> agent-academy && cd agent-academy
cp .env.example .env        # then edit: OWNER_PASSWORD, and AI_PROVIDER/AI_API_KEY if using AI
docker compose up -d --build
```

Reach it from the LAN at `http://<server-ip>:5210`. Secrets live in `.env` (gitignored) — never in the image or the repo.

- **Update the app:** `git pull && docker compose up -d --build`
- **Update only content:** `git pull`, then click **Reload content** as owner (no rebuild — content is bind-mounted read-only).
- **Logs / stop:** `docker compose logs -f` · `docker compose down`

> First run in Production has rate limiting on and requires `OWNER_PASSWORD` for owner mode; with `AI_PROVIDER=none` the site runs fully minus the tutor and free-text grading.

## Project status

- [x] M0 — Scaffold: solution, client, CI, Docker, health + curriculum stub
- [x] M1 — Content pipeline (Markdown/frontmatter → SQLite), lesson UI, progress tracking
- [x] M2 — Quiz engine
- [x] M3 — AI tutor + AI-graded free-text answers
- [x] M4 — Full Phase 0–3 content (43 lessons, 141 quiz questions, SVG diagrams)
- [x] M5 — Owner auth, admin reload, rate limiting, About page, Docker self-host

> _Self-host config (`Dockerfile`, `docker-compose.yml`, `.env.example`) is ready; adding screenshots/GIFs to this README is the remaining polish step._

---

Built by [Márk Molnár](https://github.com/Daemon0928) with an AI-assisted (agentic) workflow.
