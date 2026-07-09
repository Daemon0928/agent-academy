---
slug: p3-m4-l2
title: "Putting it together: the long-horizon agent"
minutes: 15
order: 2
objectives:
  - "Assemble tokens, tools, retrieval, context engineering, and memory into one coherent agent"
  - "Trace a realistic long-running task through the full stack you've learned"
  - "See how every phase of the course composes — and where to go next"
---

# Putting it together: the long-horizon agent

This is the last lesson of the last module. Everything from "what is a token" to "persistent memory" now assembles into a single picture: **an agent that stays coherent over a long, real task.** If you can build and reason about this agent, you've internalized the whole course — because it uses every layer of it.

## The full stack, bottom to top

Read this as the strata you've climbed:

- **Phase 0 — tokens, context window, cost, structured output.** The physics. Every layer above spends tokens against a finite window; structured output makes tool calls and judgments reliable. Nothing here is optional; it's the ground.
- **Phase 1 — tool calling and the agent loop.** The engine. A model plus tools plus a loop is an agent; `IChatClient` and function invocation are how it runs in .NET.
- **Phase 2 — RAG.** External *knowledge*: retrieve from a corpus to ground answers, and *evaluate* that retrieval so you know it works.
- **Phase 3, modules 1–2 — MCP.** The *standard cable*: tools that arrive from anywhere, cross-process and cross-vendor, dropping into the same loop.
- **Phase 3, module 3 — context engineering.** The *discipline*: curate the finite window turn by turn; retrieve just in time; compact, edit, and offload as the task runs long.
- **Phase 3, module 4 — security.** The guardrails: scoped capabilities, explicit trust boundaries, injection resistance, approvals, and evidence.
- **Phase 3, module 5 — memory.** The agent's own *experience*: state it authored, outliving every reset.

Each layer needed the one below it. Context engineering is meaningless without Phase 0's token budget; memory is just a special case of Phase 1's tools pointed at a persistent store; MCP is Phase 1's tool calling with a wire protocol. The course was never a list of topics — it was one system, built up.

## A task through the whole stack

Watch a concrete long-horizon job — *"add OAuth login to this codebase and document it"* — flow through every layer:

1. **Start (Phase 0, context eng.):** a right-altitude system prompt — role, a few heuristics, the constraints that matter. Lean by design; the window is a budget.
2. **Tools arrive (MCP, Phase 1):** the host connects a filesystem MCP server and a GitHub one (modules 1–2). Their tools become `AIFunction`s in the loop — indistinguishable from local ones.
3. **Constrain authority (module 4):** the filesystem server is rooted to this repository and starts read-only; GitHub receives a repository-scoped credential, secrets stay outside model-visible roots, and retrieved issues/docs remain labelled untrusted. Before writing files or posting externally, the host previews the exact diff or message, binds one-shot approval to it, and correlates the approved call with an audit event.
4. **Orient via memory (module 5):** the agent reads `NOTES.md` from a prior session — "auth lives in `Auth/`, we chose cookie sessions" — recovering context it never had to hold.
5. **Just-in-time context (module 3):** rather than ingesting the repo, it `grep`s and opens only the files its plan touches, keeping paths not full contents in the window.
6. **Ground with RAG (Phase 2):** it retrieves the OAuth library's docs from an indexed corpus and grounds its implementation in them — cited, faithful, not hallucinated.
7. **Tool-result hygiene (module 3):** after reading a large file and extracting what it needs, it prunes that result in place — the spent 6 KB doesn't ride along for the rest of the run.
8. **Persist decisions (module 5):** "chose library X, wired the callback in `AuthController`" goes to memory — safe against any later reset.
9. **Compact (module 3):** two hours in, the window fills; it summarizes (decisions + plan + open bugs, dropping raw tool output) and restarts — losslessly, because the durable state is already in memory.
10. **Verify (Phase 2's instinct):** it writes and runs tests, treating "does it work?" as a measured question, not a vibe — the evaluation discipline generalized.

No single layer does this. The *composition* does — and that composition is exactly what "senior AI engineer" means in practice, and precisely the story to tell in an interview asked "how would you build an agent that does real work?".

## Where this leaves you — and where to go

You can now reason about any agentic system from first principles: name what's in its context and why, whether its knowledge is retrieved or remembered, how its tools are wired, where identity and authority cross trust boundaries, and how it survives a task longer than its window. That transfers to every model and framework, because it's built on how these systems *work*, not on one vendor's SDK surface.

The roadmap's later phases (4–6) build outward from here — multi-agent orchestration, production hardening and observability, evaluation at scale — but each is a *deepening* of a principle already in your hands: agents (Phase 1), knowledge (Phase 2), and the disciplined use of context (Phase 3). The best next step isn't another lesson; it's the "try it in code" you've been deferring. Build the CLI agent from Phase 1, give it an MCP tool from this phase, add a memory file, and watch it work a task across a compaction. That's not a tutorial exercise — it's the portfolio project, and it's the job.

## Try it in code

1. Take your Phase 1 CLI agent and add, one at a time: an MCP tool (this phase, module 2), a RAG tool over a small corpus (Phase 2), and four memory tools (last lesson). Keep the system prompt lean.
2. Define its security envelope before enabling writes: one filesystem root, read-only by default, no model-visible secrets, and one exact approval plus correlated audit record for each write or external post. Put an injected instruction in a retrieved document and confirm these controls still block an unapproved effect.
3. Give it a task genuinely longer than its window; add compaction + tool-result pruning and confirm it finishes coherently, recovering state from its memory file after the reset.
4. Write the README as if for a recruiter: which layer solves which problem, how the trust boundary is enforced, and one screenshot of the agent surviving a compaction. You just built the flagship — now it's the course, applied to itself.
