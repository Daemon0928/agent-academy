---
slug: p3-m1-l2
title: "The primitives: tools, resources, prompts"
minutes: 14
order: 2
objectives:
  - "Distinguish MCP's three server primitives by who controls each"
  - "Explain the client-side features (sampling, roots, elicitation) that flow the other direction"
  - "Choose the right primitive for a given capability instead of making everything a tool"
---

# The primitives: tools, resources, prompts

A server's whole job is to expose capabilities. MCP defines exactly three **server primitives**, and the reason there are three — not one — is *control*: each is designed to be driven by a different party in the loop. Getting this mapping right is the difference between an MCP server that feels native and one that dumps everything into the tool list and hopes.

## The control axis

- **Tools — model-controlled.** Functions the *model* decides to invoke, autonomously, inside the agent loop: `search_issues`, `run_query`, `send_email`. These are exactly Phase 1's tools, now discovered over the wire. They can have side effects, so they carry an `annotations` hint (e.g. `readOnlyHint`, `destructiveHint`) and — critically — the **host** gates them behind user approval. The model proposes; the human (via the host) disposes.
- **Resources — application-controlled.** Read-only data the *host application* pulls in to populate context: a file's contents, a database schema, a wiki page, the current git diff. Each has a URI (`file:///repo/README.md`, `postgres://…/schema`). Resources are *not* the model reaching out — they're the app deciding "this belongs in the context window," often surfaced to the user as attachable context (the "@ a file" picker in an IDE is resources under the hood). This is context-loading, and it connects straight to Phase 2: a resource can be the result of a RAG query, and to Phase 3's context-engineering module, where *what* you load is the whole game.
- **Prompts — user-controlled.** Reusable, parameterized templates the *user* invokes deliberately: a `/summarize-pr` slash command, a "plan a refactor" workflow. The server ships the expert prompt so every user doesn't reinvent it. These surface as slash commands or menu items — user picks, not model-triggered.

The one-line test: **who initiates?** Model → tool. App → resource. User → prompt. When you're tempted to make everything a tool (the common beginner move), ask whether the model should really be *deciding* to load that thing, or whether the app or user should. Overloading the tool list is a context-engineering sin you'll pay for in module 3 — every tool description is tokens the model reads on every turn.

## Features that flow the other way

The three primitives flow server → host. MCP also defines **client features** the server can invoke back on the host — the connection is bidirectional:

- **Sampling** — the server asks the *host's* LLM to run a completion. This lets a server stay model-agnostic: instead of embedding its own API key and model, it says "please have your model summarize this," and the host runs it (under user control, with the host choosing the model). A server that needs a little intelligence without becoming an AI app itself uses sampling.
- **Roots** — the host tells the server which filesystem/URI boundaries it may operate within. A filesystem server is *scoped* to the roots the host grants — a security and focus mechanism.
- **Elicitation** — the server requests structured input from the *user* mid-operation ("which environment: staging or prod?"). Added as the protocol matured, it lets servers ask instead of guessing or failing.

You won't wire all of these in module 2 — most servers are just tools plus a resource or two — but knowing they exist stops you from hacking around the protocol. If your server needs the model's help, that's sampling, not a smuggled API key.

## Choosing well — a worked example

Say you're building a server for a documentation site. The instinct is one big `get_docs` tool. Better:

- Expose the pages as **resources** (`docs://guide/auth`) so the host/user can attach the exact page as context — no model round-trip to "fetch" what the user already knows they want.
- Expose **search** as a **tool** (`search_docs`) — that's a genuine model decision during a task.
- Ship a **prompt** `/answer-from-docs` that frames the grounded-generation pattern from Phase 2 so users get faithful answers by default.

Same underlying data, three primitives, each matched to who should drive it. The server feels like a well-designed product instead of a function dump — and it stays token-lean, which module 3 will show is the difference between an agent that stays sharp over a long task and one that drowns in its own tool list.

## Try it in code

1. Take a tool-heavy integration you've built and re-classify each capability: which are genuinely model-controlled, which are app-loaded context (resources), which are user workflows (prompts)?
2. Find a public MCP server's source and list which primitives it exposes — notice how few are tools.
3. Sketch where **sampling** would let a server drop an embedded API key, and where **elicitation** would replace a guessed default with a question.
