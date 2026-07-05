---
slug: p0-m2-l2
title: "Prompt caching: the prefix rule"
minutes: 14
order: 2
objectives:
  - "Explain what prompt caching stores and why it only works on exact prefixes"
  - "Order a request (system prompt → tools → documents → variable parts) to maximize cache hits"
  - "Identify the classic cache-busting mistakes: timestamps, shuffled context, mid-prompt edits"
---

# Prompt caching: the prefix rule

Chat APIs are stateless: every request resends the whole conversation. In an agent that means the same system prompt, the same 30 tool definitions and the same project documentation travel over the wire on *every single step* — and you pay full price to have the model re-read them each time. Prompt caching fixes this, and it's routinely a **10× cost reduction** on agentic workloads. It is also the feature most often broken by accident.

## What is actually cached

When the model reads your prompt, it builds up internal state (the attention key/value pairs) token by token. Prompt caching stores that computed state on the provider's side, keyed by the exact token sequence. On the next request, if your prompt **starts with exactly the same tokens**, the provider skips recomputing them and bills the cached portion at a fraction of the price — cache reads commonly cost ~10% of normal input tokens.

![How a cache prefix matches across requests](/content/phase-0/module-2-structured-outputs/diagrams/cache-prefix.svg)

The critical word is **prefix**. The cache matches from the first token forward and stops at the first difference. Everything after the first changed token is recomputed at full price — even if it's identical to last time.

```
Request 1:  [system prompt][tools][big document][question A]
                                                 ↑ cached up to here
Request 2:  [system prompt][tools][big document][question B]
            └────────────── cache hit ─────────┘└─ full price ─┘
```

## The ordering rule

Because only prefixes match, one design rule follows: **stable content first, variable content last.**

1. **System prompt** — fixed per feature.
2. **Tool definitions** — fixed per feature.
3. **Large reference context** — documents, schemas, code, RAG results that persist across turns.
4. **Conversation history** — grows by appending, which is prefix-friendly: old turns stay byte-identical.
5. **The new user message** — changes every request, goes last.

A multi-turn conversation is the ideal cache customer: each request equals the previous one plus a few new messages at the end, so nearly the entire prompt is a cache hit.

## How you break it (everyone does, once)

- **A timestamp in the system prompt.** `"Current time: 14:32:07"` as the first line changes every request and invalidates *everything* after it — the single most common caching bug.
- **Shuffling or trimming from the top.** Dropping the oldest messages to save tokens changes the prefix and busts the cache for the whole conversation. (This is a real tension with context management — Phase 3 deals with it.)
- **Dynamic tool lists.** Reordering tools, or enabling/disabling them per request, invalidates everything downstream of the first moved definition.
- **"Improving" the system prompt mid-session.** Any edit, even whitespace, is a new prefix.
- **Non-deterministic serialization.** Dictionary key order that varies between processes produces byte-different JSON in tool definitions. Serialize canonically.

If a change must happen, push it as far toward the *end* of the prompt as possible — a `"Current date: 2026-07-06"` line in the last user message costs you that message's cache, not the whole prompt's.

## Mechanics you need to know

- **Explicit vs automatic.** Some providers cache automatically; Anthropic uses explicit `cache_control` breakpoints — you mark the end of the stable region. Writes cost a premium (~25% extra on the written tokens), reads are ~90% off, so caching pays for itself from the second request.
- **TTL is short.** Typically ~5 minutes, refreshed on every hit. An agent looping every few seconds keeps its cache hot; a user who replies after lunch pays a fresh write.
- **Minimum size.** Prompts below a threshold (e.g. ~1024 tokens) aren't cached at all — don't contort a tiny prompt for caching.
- **Verify with usage fields.** Responses report `cache_read_input_tokens` / `cache_creation_input_tokens`. If cache reads aren't the large majority of input on a multi-turn workload, something upstream is busting your prefix. Log these numbers.

## Try it in code

1. In any chat-loop project, log the usage block of every response and compute the cache-hit ratio.
2. Add a timestamp to the top of your system prompt and watch the ratio collapse to zero; move it to the last user message and watch it recover.
3. Estimate the money: take one day of your agent's requests and reprice them at 100% input cost vs (write premium + 10% reads). The difference is your caching budget argument.
