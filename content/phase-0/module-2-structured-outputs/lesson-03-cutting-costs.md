---
slug: p0-m2-l3
title: "The cost levers: model choice, batching and budgets"
minutes: 13
order: 3
objectives:
  - "Rank the four big cost levers for an LLM feature and know which to pull first"
  - "Decide when a task belongs on a small model instead of the flagship"
  - "Use batch APIs and hard budgets to keep production spend predictable"
---

# The cost levers: model choice, batching and budgets

You now know the pricing mechanics: input and output tokens are billed separately, output costs 3–5× more, caching discounts repeated prefixes. This lesson is about the *engineering decisions* that follow — the levers, in the order they usually pay off.

## Lever 1 — send less (the boring one that wins)

Most LLM bills are dominated by input tokens that didn't need to be there:

- **Whole-file dumping.** Sending a 3,000-line file to answer a question about one function. Send the function and its callers instead.
- **Unbounded history.** A chat that resends 200 turns forever. Cap history, summarize old turns, or key on recency (Phase 3 covers this properly).
- **Verbose serialization.** Pretty-printed JSON with 4-space indentation in tool results costs ~20–30% more tokens than compact JSON for identical information.
- **Redundant instructions.** A 2,000-token system prompt where 400 tokens carry all the signal. Every extra rule also dilutes the model's attention.

Measure before optimizing: log `input_tokens` and `output_tokens` per request, per feature. The distribution is always more skewed than you expect — usually one call site is 80% of spend.

## Lever 2 — right-size the model

Flagship models are for hard reasoning. Enormous amounts of production LLM work — classification, extraction, routing, reformatting, simple summarization — run just as accurately on models that cost 5–10× less per token *and* respond faster.

The professional pattern is **cascading**: try the task on the small model, and only escalate to the big one when needed.

```csharp
var draft = await haiku.GetResponseAsync<Triage>(prompt);
if (draft.Result.Confidence < 0.8)
    draft = await opus.GetResponseAsync<Triage>(prompt);   // escalate the hard 10%
```

The judgment call needs data, not vibes: build a small eval set (even 50 labeled examples), run both models over it, and compare accuracy per forint. You'll often find the small model matches the flagship on your specific task — or fails so clearly that the flagship earns its price.

A related lever is **capping output**. Set `max_tokens` to what the feature actually needs; a classifier that can only ever answer with one enum value shouldn't be allowed 4,000 output tokens on a bad day.

## Lever 3 — batch what isn't interactive

Providers offer **batch APIs**: submit up to thousands of requests as a job, get results within 24 hours (usually much faster), pay **~50% off** both input and output. Anything without a user waiting on it belongs there:

- nightly re-classification or re-embedding of a corpus
- bulk evaluation runs
- backfilling summaries or translations
- report generation

Batch plus a small model plus caching stack multiplicatively — 50% × small-model discount × cache reads is often a 20–30× difference versus naively hammering the flagship synchronously.

## Lever 4 — hard budgets, because averages lie

Cost control isn't only about the mean — it's about the tail. One user pasting a book into your chat, one agent stuck in a retry loop, one scraper hitting your public demo: each turns "≈$2/day" into a surprise invoice. Production features need *enforced* ceilings:

- **Per-request:** cap input size and `max_tokens`; reject oversized inputs with a clear error instead of silently truncating.
- **Per-user per-day:** a counter in your database checked before each call. AgentAcademy does exactly this — the tutor and the answer grader each consume from a daily budget row, and the public demo returns `429` when it's spent.
- **Global:** a kill switch when daily provider spend crosses a threshold, because per-user limits don't protect you from 10,000 users showing up at once.

Budgets are also a product decision: failing with "come back tomorrow" is a fine experience; a silently degraded model swap is not. Decide the failure mode on purpose.

## A worked example

Say a support-ticket triage feature handles 5,000 tickets/day, each ~1,200 input + 150 output tokens, on a flagship priced $5/M input, $25/M output:

- Naive: 5,000 × (1,200 × $5 + 150 × $25) / 1M ≈ **$48.75/day**
- Small model at $1/$5 with equal eval accuracy: ≈ **$9.75/day**
- Batched (non-interactive anyway): ≈ **$4.90/day**
- With the shared 800-token system prompt cached: ≈ **$3.10/day**

Same feature, same quality, ~16× cheaper — and every step was an engineering choice, not a negotiation with the provider.

## Try it in code

1. Add per-feature token logging to any project that calls an LLM; find your top call site by spend.
2. Build a 50-example eval set for that call site and score a small model against the flagship.
3. Implement a per-user daily budget table (user id, day, counter) and return a friendly 429 — you'll reuse this pattern in every product you ship.
