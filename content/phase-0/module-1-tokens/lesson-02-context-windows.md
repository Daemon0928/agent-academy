---
slug: p0-m1-l2
title: "Context windows: what fits, what it costs, what gets lost"
minutes: 15
order: 2
objectives:
  - "Distinguish context window, max output tokens, and conversation history"
  - "Explain why the API is stateless and what that implies for multi-turn apps"
  - "Describe the 'lost in the middle' effect and why long context isn't free"
---

# Context windows: what fits, what it costs, what gets lost

The **context window** is the maximum number of tokens the model can attend to in a single request — system prompt, conversation history, tool definitions, documents, *and* the output it's about to generate, all together. Frontier models in 2026 offer windows from 200k up to 1M tokens; small local models often have 8k–128k.

![Context window anatomy](/content/phase-0/module-1-tokens/diagrams/context-window.svg)

## The API is stateless

The single most important thing to internalize: **the model remembers nothing between requests.** When you build a chat feature, *you* store the conversation and send the entire history with every request:

```csharp
var messages = new List<MessageParam>
{
    new() { Role = Role.User, Content = "My name is Márk." },
    new() { Role = Role.Assistant, Content = "Nice to meet you, Márk!" },
    new() { Role = Role.User, Content = "What's my name?" },  // model only "knows" because we resent turn 1
};
```

Consequences:

- A 50-turn conversation resends 50 turns of tokens on turn 51. Input cost grows roughly **quadratically** with conversation length unless you cache or compact.
- "Memory" across sessions is a feature *you* build (a database, a file the model can read) — Phase 3 covers this.
- Two parallel requests know nothing about each other.

## Window ≠ output limit

Two different numbers people constantly confuse:

| Number | Meaning | Typical size |
|---|---|---|
| Context window | Total tokens the request may contain (input + output) | 200k–1M |
| Max output tokens | Cap on tokens generated in *this* response | 8k–128k |

You can send 900k tokens of input to a 1M-window model, but it can still only *write* up to its output cap — and you usually must stream anything above ~16k output tokens to avoid HTTP timeouts.

## Long context isn't free

Three separate costs come with stuffing the window:

**1. Money.** 500k input tokens at $3/Mtok is $1.50 — *per request*. A chat app that naively resends a giant history burns money on every turn.

**2. Latency.** Input processing ("prefill") is fast but not instant; very large prompts add seconds before the first output token.

**3. Attention quality.** Models retrieve information best from the **beginning and end** of the context; facts buried in the middle of 300k tokens are recalled less reliably — the *"lost in the middle"* effect. More context can actively *hurt*: irrelevant documents dilute attention and invite the model to use the wrong ones. Retrieval quality on a needle at 10k tokens is not the same as at 800k, whatever the marketing page implies.

The engineering discipline that deals with this — deciding *what deserves to be in the window at all* — is called **context engineering**, and it's the core skill of Phase 3. For now, remember the rule of thumb: **the window is a scarce, expensive resource; curate it, don't fill it.**

## What happens when you overflow?

If input + requested output exceeds the window, the API rejects the request or stops with a distinct reason (e.g. a `model_context_window_exceeded` stop reason) — your code must handle it. Production systems handle approaching limits with:

- **Truncation** — drop oldest turns (crude, loses information)
- **Summarization / compaction** — replace old history with a summary (what most agent frameworks and the newest APIs do server-side)
- **Retrieval** — store everything externally, fetch only what's relevant per turn (RAG, Phase 2)

## Try it in code

1. Ask a model to recall a fact you placed at the start, middle, and end of a very long prompt (paste a long article as filler). Score its recall by position.
2. Write a helper that keeps a running token estimate of a conversation list and warns at 80% of a configured window.

## Key takeaways

- One window holds *everything*: system prompt, history, tools, documents, and the output.
- The API is stateless — you resend history every turn, and multi-turn cost grows fast.
- Long context costs money, latency, and attention quality. Curate the window; don't treat 1M tokens as a database.
