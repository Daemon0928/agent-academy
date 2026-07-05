---
slug: p1-m2-l3
title: "System prompts for agents"
minutes: 13
order: 3
objectives:
  - "Structure an agentic system prompt: role, tools guidance, process, stop rules, output contract"
  - "Steer parallelism, persistence and scope with specific prompt lines that work"
  - "Iterate on a system prompt against a transcript, not against vibes"
---

# System prompts for agents

A chat assistant's system prompt sets tone. An **agent's** system prompt is closer to a standard operating procedure: it decides whether the model plans before acting, batches its tool calls, respects scope, and stops honestly. Since the loop code is trivial (lesson 1), the system prompt is where much of your agent's actual behavior is programmed.

## A working structure

Battle-tested section order for agentic prompts:

```text
1. ROLE & GOAL      — one paragraph: what this agent is, what "done" means
2. ENVIRONMENT      — what it's operating on (repo layout, DB schema, business context)
3. TOOL GUIDANCE    — cross-tool rules the per-tool descriptions can't carry
4. PROCESS          — how to work: plan first, verify after, when to give up
5. HARD RULES       — scope limits, forbidden actions, safety constraints
6. OUTPUT CONTRACT  — exact shape of the final answer (last, per Phase 0)
```

Keep per-tool detail in the tool descriptions (module 1); the system prompt carries what spans tools: "prefer read-only investigation before any write", "never call apply_migration without running validate_migration first".

## Lines that actually steer behavior

Specific phrasings with reliably measurable effects:

- **Parallelism:** "When multiple independent lookups are needed, call all relevant tools in a single turn." Cuts step counts substantially on research-style tasks (module 1's under-parallelization fix).
- **Persistence:** "If a step fails, diagnose the cause using available tools before retrying. Never retry the identical call more than twice." The prompt-side complement to your code-side spiral detector.
- **Planning:** "Before the first tool call, state a brief plan (2–4 steps)." The plan lands in the transcript, where the model rereads it every iteration — cheap self-alignment for long runs. (With a thinking-enabled model, much of this happens in thinking blocks on its own; the instruction still helps keep the plan visible to *you*.)
- **Scope:** "Fix the failing test. Do not modify other tests, refactor unrelated code, or update dependencies." Name the *specific* temptations — generic "stay focused" does nothing; naming actions works.
- **Honest failure:** "If you cannot complete the task, call task_complete with status=blocked and explain the blocker. A wrong answer is worse than a reported failure." Pairs with lesson 2's terminal tool.
- **Grounding:** "Only state facts you obtained from tool results in this conversation. If information is missing, get it with a tool or say it's unavailable." The agent version of the anti-hallucination rule from Phase 0.

## Environment beats cleverness

The single highest-leverage section is usually **ENVIRONMENT**. An agent told "orders live in PostgreSQL table `orders`, statuses are enum `pending|shipped|delivered`, amounts are HUF integers" skips three exploratory tool calls and a wrong assumption *per run*. Whatever's stable and load-bearing about your domain, say it up front — it's cacheable (Phase 0!), and it converts exploration steps into direct action. This idea scales all the way up: real coding agents read a project file like `CLAUDE.md` or `AGENTS.md` into context for exactly this reason.

## Iterating like an engineer

You cannot write a good agentic prompt in one sitting, but you can converge fast with a loop:

1. **Run a fixed task set** (5–10 representative tasks — your mini eval).
2. **Read the transcripts** — the message list is the whole state (lesson 1). Find the first step where behavior diverged from what you'd want.
3. **Fix the cause at the right layer.** Wrong tool chosen → tool description. Bad process (no verification, scope creep) → system prompt. Missing information → ENVIRONMENT section or a new tool. Uninformative error → tool result design.
4. Re-run, compare step counts and outcomes. Keep the prompt in git; each change is a commit with a reason.

The discipline that separates prompt *engineering* from prompt fiddling is step 3: locating which layer owns the failure instead of appending another rule to the prompt. Prompts accrete rules the way legacy code accretes flags — prune as often as you add, and re-run the task set after pruning too.

## Try it in code

1. Rewrite your CLI agent's system prompt into the six-section structure; diff behavior on 5 fixed tasks against your old prompt.
2. Add the parallelism and honest-failure lines; measure step-count and outcome changes on the same tasks.
3. Delete your ENVIRONMENT section, run again, and count the extra exploratory tool calls per task — that's the section's ROI in tokens.
