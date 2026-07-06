---
slug: p3-m3-l2
title: "Just-in-time context and tool-result hygiene"
minutes: 14
order: 2
objectives:
  - "Contrast pre-loading (RAG-style) with just-in-time context retrieval by the agent"
  - "Keep tool results from poisoning the window, and use sub-agents to isolate context"
  - "Decide which strategy fits, rather than defaulting to stuffing everything up front"
---

# Just-in-time context and tool-result hygiene

Lesson 1 set the goal: the smallest high-signal context. This lesson is about *how* the right tokens get into the window at the right moment — and how to stop the wrong ones from piling up as an agent works.

## Pre-loading vs. just-in-time

There are two philosophies for getting knowledge into context:

- **Pre-load (retrieve up front).** Before the model runs, fetch what it will likely need and inject it. This is classic **RAG** — Phase 2, end to end. It's fast (one retrieval, no extra model turns) and predictable, and for many tasks it's exactly right.
- **Just-in-time (let the agent fetch).** Give the model *tools* to load context itself, and let it pull data as the task reveals what it needs — read this file, search that index, open that page — mid-loop. This is how a coding agent works: it doesn't ingest your whole repo up front; it `grep`s and opens files as its plan unfolds, keeping references (paths, queries) instead of full contents in the window and hydrating them on demand — exactly how a human works with a codebase they can't hold in their head.

The trade is real. Pre-loading front-loads everything (fast, but risks stuffing the window with what turns out irrelevant — context rot from lesson 1). Just-in-time keeps the window lean and lets the agent follow the actual shape of the problem, at the cost of extra tool round-trips and reasoning. This is the same fixed-pipeline-vs-agentic tension you met in Phase 2's module 3 (query transformation / agentic RAG) — and the mature answer is the same: **hybrid.** Pre-load the stable, always-relevant core (the system prompt, a few key facts); let the agent fetch the long tail just in time. Metadata guides it — a filename like `2024-q3-report.md`, a folder layout, a tool named well — lets the model decide *what* to hydrate without reading everything first.

## Tool results are the sneakiest context leak

Here's the trap that catches every first agent. The agent calls a tool, the tool returns 8 KB of JSON, and that 8 KB now sits in the message history **for the rest of the run** — re-sent, re-attended, every subsequent turn. Ten tool calls later the window is mostly stale tool output the model waded through once and never needs again. This is context rot, self-inflicted.

Defenses, in order of reach:

- **Return less at the source.** The lesson from module 2: design tools to return what the model needs (a slug, a title, a count), not your whole domain object. The cheapest token to manage is the one you never emitted.
- **Prune stale results (context editing).** Once a tool result has served its purpose, it can be cleared from the window — replaced with a short stub ("[earlier search results removed]") — freeing the budget while preserving the thread. This is one of the three long-horizon strategies lesson 3 formalizes.
- **Isolate with sub-agents.** For a big chunk of work — "research everything about X" — spawn a **sub-agent** with its *own clean context window*. It burns thousands of tokens exploring, then returns a **condensed summary** to the main agent, whose window only ever sees the distilled result, not the exploration. It's the divide-and-conquer of context: specialized agents with focused windows, a coordinator that stays lean. (This is exactly how the deep-research and multi-file coding agents you've used stay coherent over huge tasks.)

## Choosing, not defaulting

The failure mode is picking one philosophy by habit. The discipline is matching the strategy to the task:

- Stable, small, always-needed knowledge → **pre-load** it (don't make the agent fetch what it always needs).
- Large, task-dependent, or fast-changing knowledge → **just-in-time** tools.
- A sprawling sub-investigation → **sub-agent** with its own window.
- Verbose tool output → **return less**, then **prune** what's spent.

Every one of these serves lesson 1's single goal: keep the working memory small, fresh, and high-signal. Notice the whole course converging here — Phase 2's retrieval is one tool in this kit, Phase 1's tools are how just-in-time works, Phase 0's token budget is why any of it matters.

## Try it in code

1. Take a RAG feature and add a just-in-time path: instead of pre-injecting the top chunks, give the model a `search` tool and let it pull. Compare window size and answer quality on a hard multi-hop question.
2. Instrument an agent to log total context tokens per turn; watch tool results accumulate, then add pruning of spent results and watch the curve flatten.
3. Refactor a long single-agent task into a coordinator plus one sub-agent that returns a summary; compare the coordinator's peak window size before and after.
