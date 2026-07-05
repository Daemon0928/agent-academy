---
slug: p0-m3-l2
title: "Extended thinking: paying for reasoning"
minutes: 13
order: 2
objectives:
  - "Explain what extended thinking / reasoning modes do and what they cost"
  - "Decide which tasks benefit from thinking and which just get slower and pricier"
  - "Handle thinking blocks correctly in multi-turn and agentic conversations"
---

# Extended thinking: paying for reasoning

Modern frontier models can "think before answering": they generate an internal chain of reasoning tokens, then the visible reply. Marketing calls it reasoning; mechanically it is the model **writing itself a scratchpad** — and you paying output-token prices for it.

## What actually happens

With thinking enabled, the response contains *thinking blocks* before the answer: the model works through the problem in text ("Let me check the edge case where the list is empty… actually that fails, so…") before committing. This matters because of the sequential-generation fact from Module 1: a model that must answer immediately commits to its first token with no room to reconsider. Thinking tokens are where backtracking, case analysis and self-correction physically happen.

The trade is straightforward:

- **Cost:** thinking tokens bill as output tokens — the expensive kind. A hard problem might burn 5,000 thinking tokens to produce a 200-token answer.
- **Latency:** all of it is generated one token at a time before your user sees anything.
- **Quality:** on genuinely hard tasks — multi-step math, tricky debugging, planning, subtle trade-off analysis — the improvement is large and well-documented. On easy tasks it's ~zero.

## Budgets, effort levels and adaptive thinking

APIs expose control over how much thinking happens. Older interfaces took an explicit token budget for the thinking phase; newer ones take an **effort level** (low / medium / high) or an *adaptive* mode where the model itself decides how hard the problem is and thinks proportionally. The details move fast — the durable engineering rules are:

- **Match effort to task difficulty.** Classification with high effort is money on fire; architecture review with thinking disabled is quality left on the table.
- **Thinking restricts other knobs.** Providers commonly require temperature 1 during thinking and may limit tool-choice forcing. Read the current constraints, don't assume.
- **Interleaved thinking** matters for agents: the model can think *between tool calls* ("the query returned nothing — so my assumption about the schema was wrong, try…"), not just once at the start. This is where reasoning visibly improves multi-step agent behavior.

## The multi-turn rules

Two rules bite everyone who builds a chat or agent loop on a thinking model:

1. **Send thinking blocks back unmodified.** In agentic loops, the previous turn's thinking must be replayed exactly as received — providers reject or silently degrade on *edited* thinking blocks. Treat them as opaque.
2. **Don't parse or display raw thinking as if it were the answer.** Depending on the provider and model, thinking may come back summarized, redacted, or empty. Build UI on the answer blocks; treat thinking as diagnostics.

And a security note you'll meet again in Phase 3: thinking text can leak anything in context. If your prompt contains a customer's document, the thinking may quote it. Log and display thinking with the same care as the source data.

## Do you even need a reasoning mode?

Before reaching for the knob, remember you already own three cheaper tools:

1. **Schema-encoded reasoning** (Module 2): a `reasoning` field before the verdict field in structured output — chain-of-thought at normal effort.
2. **"Think step by step" prompting**: the classic, still effective for mid-difficulty tasks on non-thinking models.
3. **Decomposition**: splitting one hard call into two easy calls (extract facts → then judge) often beats one high-effort call on both cost and debuggability.

A sane default policy for an app: thinking **off** (or low/adaptive) globally, **on** for the specific call sites you've measured to need it — with an eval set, the tool you keep meeting in this course.

## Try it in code

1. Take one genuinely hard prompt (a subtle bug, a scheduling puzzle) and run it with thinking off, low and high; compare quality, latency, and token usage.
2. Run an easy prompt (sentiment classification) the same three ways and confirm the quality is flat while cost isn't.
3. In any agent loop you build later in this course, log thinking token counts per step — you'll be surprised where the model finds things hard.
