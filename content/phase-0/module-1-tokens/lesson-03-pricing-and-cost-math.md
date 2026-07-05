---
slug: p0-m1-l3
title: "Pricing mental math: estimate before you build"
minutes: 12
order: 3
objectives:
  - "Read a provider price sheet (input / output / cached rates) and do feature-cost math"
  - "Explain why output tokens dominate latency and often cost"
  - "Pick the right model tier for a workload instead of defaulting to the biggest"
---

# Pricing mental math: estimate before you build

The interview question behind this lesson: *"We want AI summaries on every support ticket. What will it cost?"* Engineers who can answer in 60 seconds with defensible numbers are rare — and it's pure arithmetic.

## Reading a price sheet

Providers publish prices **per million tokens (Mtok)**, split by direction, roughly like this (illustrative 2026 magnitudes — always check the current sheet):

| Tier | Input $/Mtok | Output $/Mtok |
|---|---|---|
| Frontier (best reasoning) | $5–10 | $25–50 |
| Mid ("workhorse") | $2–3 | $10–15 |
| Small/fast | $0.5–1 | $2.5–5 |
| Local (your GPU) | ~electricity | ~electricity |

Three patterns worth memorizing:

- **Output is 3–5× the input price.** Verbose responses are the silent budget killer; instructing the model to be concise is a cost optimization.
- **Cached input is ~10× cheaper than fresh input** (cache *writes* cost slightly more than normal input). We dedicate a whole lesson to caching next module.
- **Batch/async APIs are typically 50% off** for anything that doesn't need an immediate answer.

## The estimation recipe

For any feature: `cost = requests/day × (input_tokens × input_price + output_tokens × output_price)`.

Worked example — ticket summarizer:

- 2,000 tickets/day; average ticket + system prompt ≈ 1,500 input tokens; summary capped at 150 output tokens; mid-tier model at $3/$15 per Mtok.

```
input:  2,000 × 1,500 = 3.0 Mtok/day → 3.0 × $3  = $9.00
output: 2,000 ×   150 = 0.3 Mtok/day → 0.3 × $15 = $4.50
                                        ≈ $13.50/day ≈ $405/month
```

Now the two follow-ups that make you look senior:

1. **"Can we make it cheaper?"** The 200-token system prompt is identical on every request → prompt caching cuts most of its cost. Tickets don't need frontier reasoning → the small tier at $1/$5 drops the bill to ~$4.50/day. Summaries aren't urgent → the batch API halves it again.
2. **"What's the failure cost?"** If the model writes 500-token summaries because nobody set `max_tokens` or prompted for brevity, output cost triples. *Always cap output.*

## Choosing a tier

Default advice that survives contact with production:

- **Start with a mid-tier model, measure, then move.** Upgrade to frontier only for the steps that measurably fail (complex reasoning, multi-step agent decisions). Downgrade to small/fast for classification, extraction, routing, and formatting.
- **Route, don't standardize.** Mature systems send each *step* to the cheapest model that does it reliably — a pattern you already run at home if you delegate grunt work to a local Ollama model while a frontier model orchestrates.
- **Local models change the math, not the logic.** A 3060 Ti running a 20B model costs pennies in electricity but has lower quality and no SLA; it shines for high-volume, low-stakes steps (summarize, classify, draft).

## Latency is priced in tokens too

Time-to-first-token is dominated by input size; total time by output length (tokens generate sequentially, typically 30–150 tok/s). A 1,000-token answer takes ~7–30 seconds. UX implications:

- Stream everything user-facing.
- Cap output tokens for interactive paths.
- Push long generations to async/background jobs.

## Try it in code

Estimate — on paper, then verify with a real token counter:

1. Your CV-to-job-posting matcher: 1 CV (2 pages) + 1 posting (1 page) + scoring prompt, returning a 200-token verdict, run against 300 postings/day. Price it on two tiers.
2. Find the crossover: at what daily volume does a $0.30/hour local GPU beat the small cloud tier for that workload?

## Key takeaways

- Price sheet + 4-chars-per-token + the recipe = defensible cost estimates in a minute.
- Output tokens dominate cost per token *and* latency — cap and stream them.
- Tier routing (frontier → mid → small → local, per step) is the single biggest cost lever in agentic systems.
