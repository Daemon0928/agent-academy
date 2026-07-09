---
slug: p3-m3-l3
title: "Long horizons: compaction, editing, memory"
minutes: 14
order: 3
objectives:
  - "Name the three strategies for a task that outgrows the context window"
  - "Apply compaction: summarize and reinitialize without losing the thread"
  - "Distinguish context editing from external memory, and know when each fits"
---

# Long horizons: compaction, editing, memory

Some tasks don't fit any window — a coding session spanning hours, an agent working a problem across hundreds of tool calls. Lesson 1 said keep context lean; lesson 2 gave retrieval and sub-agents. This lesson handles the hardest case: **the task itself is longer than the window can hold**, and you need a strategy for what happens as it fills. There are three, and mature agents combine them.

![Three strategies for a filling context window: compaction summarizes and restarts, editing prunes stale content in place, memory persists state to external files](/content/phase-3/module-3-context-engineering/diagrams/compaction-vs-editing-vs-memory.svg)

## 1. Compaction — summarize and reinitialize

When the window approaches full, **compaction** summarizes the conversation so far into a compact form and restarts the agent with that summary as the new starting context. The transcript's *content* is preserved as meaning; its *token bulk* is discarded. A coding agent nearing the limit compacts — writing down what it's built, the current plan, unresolved bugs, key decisions — then continues from the summary with a nearly empty window, as if it had a tidy handoff note to itself.

The craft is entirely in **what survives the summary**. Preserve: architectural decisions, unresolved problems, the current plan, critical facts learned. Discard: raw tool outputs already acted on, superseded intermediate steps, redundant exchanges. A good compaction prompt is tuned like any other — over-compact and you drop a detail the task needed; under-compact and you've just recreated the bloat. (You've been on the receiving end of this: the note at the top of *this* very session — "continued from a previous conversation that ran out of context" — is compaction, applied to me.)

## 2. Context editing — prune in place

**Editing** doesn't restart; it surgically removes stale content from the *live* window as the agent runs. The clearest target is the spent tool results from lesson 2: once a file's contents or a search's hits have been used, clear them in place, leaving a short stub, and reclaim the budget without disturbing the rest of the thread. Compaction is a periodic *reset*; editing is *continuous hygiene*. They compose — edit continuously to delay the moment you must compact.

## 3. External memory — persist outside the window

The deepest fix: stop trying to hold everything in context at all. **Memory** persists state to a store *outside* the context window — most simply, files the agent reads and writes — and pulls pieces back in on demand (just-in-time, lesson 2). An agent keeping a `NOTES.md` or a to-do list it updates as it works has a scratchpad that survives *any* amount of compaction, because it never lived in the window in the first place. Persist a fact to memory and it's immune to every reset that follows.

This is the natural bridge to module 5, which develops memory in depth after module 4 secures the tool and resource boundaries around it. The one-line contrast to hold now: **compaction and editing manage the context you have; memory escapes the context entirely.** And memory differs from Phase 2's RAG in *authorship* — RAG retrieves from a corpus someone else wrote; memory is state the *agent itself* authored and curated as it worked. Same retrieval machinery, opposite direction of writing.

## They compose — the real architecture

No production long-horizon agent picks one. The stack:

1. **Editing** runs continuously — prune spent tool results every turn (cheapest, always on).
2. **Memory** holds the durable thread — the agent writes decisions and progress to files as it goes.
3. **Compaction** fires when the window still fills despite 1 and 2 — summarize, reinitialize, and because the important state is already in memory, the summary can be aggressive without loss.

That layering is why a coding agent can work a codebase for hours: it prunes as it goes, keeps a plan file, and compacts when needed — the important state living in memory means each compaction is safe. Underneath all three sits lesson 1's single principle: **a finite attention budget, curated turn by turn.** Everything in this module has been one idea — treat context as the scarce resource it is — applied at three time-scales: per turn (editing), per phase (compaction), and across the whole task (memory).

## Try it in code

1. Add compaction to an agent: at a token threshold, summarize the history (preserve decisions/plan/open problems, drop raw tool output) and restart from the summary. Test it survives a task longer than the window.
2. Combine editing + compaction: prune spent tool results each turn, and measure how much later compaction has to fire.
3. Give the agent a `notes` file tool it writes progress to; force a compaction and confirm the agent recovers its place from the file, not the summary — memory outliving the reset.
