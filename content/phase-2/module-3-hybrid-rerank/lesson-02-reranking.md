---
slug: p2-m3-l2
title: "Reranking: a second, smarter opinion"
minutes: 12
order: 2
objectives:
  - "Explain why cross-encoders outrank bi-encoder retrieval — and why they can't replace it"
  - "Place reranking correctly in the pipeline: wide retrieval in, few chunks out"
  - "Weigh hosted rerankers vs LLM-as-reranker vs skipping it"
---

# Reranking: a second, smarter opinion

Hybrid search gives you 50 candidates. You'll inject 5 (grounding lesson: k is a budget). Which 5? Retrieval ranked by *geometric proximity of precomputed vectors* — good enough to find candidates, too crude to pick winners. **Reranking** brings a stronger judge to the shortlist.

## Why a reranker sees more

Your embedding search is a **bi-encoder**: query and document were embedded *separately* — the document's vector was computed months before the query existed, so nothing about their interaction was ever examined. It's fast precisely because of that independence (vectors precomputed, comparison is a dot product).

A **cross-encoder** reranker takes the query and a candidate *together* as one input and scores their relevance with full attention across both texts. It catches what independent vectors structurally cannot: negation ("not compatible with" vs the query "is X compatible?"), which entity plays which role ("A depends on B" vs "B depends on A"), whether the chunk *answers* the question or merely *mentions* its words.

The price: nothing is precomputable. Scoring means one model inference **per query-document pair** — unusable across a million documents, perfect across 50 candidates. Hence the funnel, and it's the same funnel every serious search system (including web search) uses:

```text
millions of chunks → [cheap: hybrid retrieval] → 50–100 → [expensive: rerank] → 3–8 → prompt
```

Each stage exists to let the next, smarter, slower stage afford to run.

## Options in practice

- **Hosted reranker APIs** (Cohere Rerank, Voyage, Jina): one HTTP call with query + candidate texts, scores back, ~50–300ms for 50 candidates, cheap per query. The default choice — quality is excellent and integration is an afternoon.
- **Local cross-encoder models** (bge-reranker family via ONNX Runtime in .NET): no per-query cost, data stays home; you host and tune it. Right when volume is high or data can't leave.
- **LLM-as-reranker**: prompt a small chat model — "here are 20 snippets, return IDs of the ones that answer the question" (structured output, Phase 0). Slower and pricier per query than purpose-built rerankers, but zero new vendors, and surprisingly strong. A batch variant (all candidates in one prompt) is often good enough and one call.
- **None.** If evaluation says top-5 hybrid results already answer well, a reranker is complexity without payoff. Small corpora and precise query streams often live here happily.

That last bullet is the module's recurring theme sharpened: **reranking is the first pipeline stage you should feel free to omit** — add it when module 4's numbers say the shortlist quality is the bottleneck, and keep the improvement only if the numbers move.

## Integration notes

- **Rerank before dedup/threshold, cut after.** Give the reranker the full wide set; apply your score floor to *its* scores (they're typically calibrated relevance probabilities — a rare case of scores you can threshold meaningfully).
- **Latency budget:** the reranker adds a serial hop between retrieval and generation. 100–300ms is normally invisible next to LLM generation time, but if you're streaming-first, retrieve-rerank must finish before first token — measure the end-to-end, not the stage.
- **Keep the contextual headers on** (module 2) when sending candidates to the reranker — provenance helps its judgment too.
- **Sort order into the prompt** still follows the grounding lesson: best chunk first or last, never buried middle.

## Try it in code

1. Add an LLM-as-reranker (one structured-output call over your top-20 hybrid candidates) to the pipeline you've built across this phase; compare final answers on 10 hard questions with reranking on/off.
2. Find one query where retrieval's #7 result is the true answer and watch the reranker promote it into the top 3 — then find one where reranking changed nothing. Both exist; knowing which regime you're in is the skill.
3. Time the full pipeline (retrieve → rerank → generate) and attribute latency per stage.
