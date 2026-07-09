---
slug: p3-m4-l1
title: "Persistent memory for agents"
minutes: 14
order: 1
objectives:
  - "Explain memory as agent-authored state outside the context window, and how the memory tool works"
  - "Decide what belongs in memory and how to structure it so it stays useful"
  - "Draw the line between memory and RAG, and avoid memory's failure modes"
---

# Persistent memory for agents

Module 3 introduced memory as the escape hatch from a finite window, and module 4 established the trust boundaries that keep persistent state from becoming a durable attack. This module makes memory concrete. **Memory** is persistent, agent-authored state that lives *outside* the context window and is pulled back in on demand. It's what lets an agent accumulate knowledge across a long task — or across entirely separate sessions — instead of starting cold every time and forgetting everything the moment the window resets.

## How memory actually works

Strip away the mystique: agent memory, in its most effective form, is **the model reading and writing files through tools.** You give the agent a small toolset — write a note, read it back, list what's stored, update it, delete it — over a persistent store (a directory, a database, a key-value store; files are the canonical case). The model calls these tools like any other (Phase 1), but the store *survives* — across compactions (module 3), across process restarts, across sessions weeks apart.

Anthropic ships this as a **memory tool**: a client-side, file-based store the model operates through a defined interface, so it can maintain a knowledge base over time entirely on its own initiative. The mechanism is deliberately unglamorous — the power is in *where* the state lives (outside the window) and *who* writes it (the agent), not in any exotic storage.

The loop in practice:

1. The agent works, and when it learns something durable — a decision, a user preference, a hard-won fact, its current plan — it **writes it to memory**.
2. Context gets compacted or the session ends; the window is wiped. **The memory files are untouched** — they were never in the window.
3. Later, facing a relevant task, the agent **reads the relevant memory back** just in time (module 3, lesson 2) and continues as if it never forgot.

That's the whole trick, and it's why the `NOTES.md`-style pattern from module 3 is memory in miniature: state that outlives every reset because it never depended on the window.

## Memory vs. RAG — the authorship line

These use the same retrieval machinery and are constantly confused. The clean distinction is **authorship and direction**:

- **RAG (Phase 2)** retrieves from a corpus *someone else authored* — your docs, a knowledge base, the web. Read-only, external knowledge, pulled in to ground an answer.
- **Memory** is state the *agent itself wrote* as it worked — its own notes, decisions, learned preferences, progress. Read *and write*, internal experience, accumulated over time.

RAG is the library the agent consults; memory is the agent's own notebook. A serious system uses both: RAG to know *the domain*, memory to remember *this user, this task, what I already tried, what worked*. (AgentAcademy itself is quietly on the RAG-adjacent side — lesson content it reads — while a coding agent leans hard on memory to track a multi-hour job. Different needs, different tool.)

## What to store — and what not to

Memory is only an asset if it's curated; an unbounded log rots exactly like an unbounded context window (module 3's whole warning applies to the store too). Store the durable and high-signal:

- **Decisions and their rationale** ("chose SQLite over Postgres — free-tier ops"), so they survive compaction.
- **User/task preferences and stable facts** learned along the way.
- **Progress and open threads** — the plan, the to-do list, what's done, what's blocked.

Keep *out*: transient tool output, anything re-derivable cheaply, and secrets (memory is persisted state — treat it with the same server-side-secrets discipline as everywhere else in this course). And **structure it** so retrieval stays cheap: clear filenames, one topic per note, short and skimmable — the same metadata-guides-retrieval idea from module 3. A memory the agent can't find or trust is worse than none, because it spends tokens loading noise.

## Failure modes to respect

- **Stale memory:** a fact written once and never revised becomes a confident lie. Let the agent update and delete, not just append.
- **Memory bloat:** loading the whole store every turn re-creates context rot. Load *relevant* pieces just in time, not everything.
- **Poisoned memory:** if untrusted content can reach the write path, an attacker can plant instructions the agent later reads as its own (prompt injection with persistence — the nastiest version). Gate what gets written, exactly like the tool-safety posture from Phase 1 and MCP module 2.

## Try it in code

1. Give an agent four memory tools (write / read / list / delete) over a directory; have it record a decision, then in a *fresh* process read it back — persistence across sessions, demonstrated.
2. Build one feature that uses both RAG (ground answers in a doc corpus) and memory (remember this user's preferences); notice you reached for different tools for different jobs.
3. Add an "update or delete stale notes" step and test that a corrected fact overwrites the old one — curbing the stale-memory failure before it bites.
