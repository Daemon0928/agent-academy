---
slug: p2-m4-l1
title: "Golden sets and retrieval metrics"
minutes: 14
order: 1
objectives:
  - "Build a golden evaluation set: questions mapped to the chunks that answer them"
  - "Compute and interpret recall@k, MRR, and precision@k"
  - "Evaluate the retrieval stage separately from generation — and know why"
---

# Golden sets and retrieval metrics

Every module so far ended with "measure it" — chunk sizes, hybrid weights, whether reranking earns its latency. This module is the how. The uncomfortable truth of RAG engineering: **without an evaluation set, every tuning decision is a guess**, and most teams guess for months before conceding this. Skip the months.

## The golden set

A golden set is 50–200 rows of:

```json
{
  "question": "How many workers can a pool have?",
  "relevantChunkIds": ["deploy/scaling.md#worker-pools-2"],
  "referenceAnswer": "Up to 50, configurable via MaxWorkers.",
  "tags": ["config", "single-hop"]
}
```

How to build one without hating your life:

- **Mine real queries** (support tickets, search logs, your own questions while building) — invented questions skew easy and vocabulary-matched to the docs, i.e. they flatter your system.
- **LLM-assist the drafting, human-verify the pairs.** Have a model generate candidate questions per document (batch API, Phase 0), then *you* confirm which chunks truly answer each — the labeling is the part that must be human, and at 100 questions it's an afternoon, not a project.
- **Include the nasty rows:** identifier lookups (hybrid's reason to exist), paraphrases, composite questions, and — critically — **questions the corpus can't answer**, expecting refusal. A set of easy single-hop questions measures nothing you'll be judged on.
- **Version it in git** next to the code. It evolves; its history explains your quality graph.

## The metrics that matter

For each question, run retrieval, look where the relevant chunk(s) landed:

- **Recall@k** — fraction of questions where a relevant chunk appears in the top k. *The* headline metric: if the chunk isn't in the top k, nothing downstream can save the answer. Track recall@5 (what you inject) and recall@20 (what reranking could rescue — lesson 2 of module 3).
- **MRR (mean reciprocal rank)** — average of 1/rank-of-first-relevant-hit. Distinguishes "always #1" (MRR→1.0) from "always #5" (MRR→0.2) when both have identical recall@5; matters because position in the prompt matters (lost-in-the-middle).
- **Precision@k** — fraction of the top k that is relevant. Your context-budget efficiency: low precision means you're paying tokens to inject noise, and noise invites fabrication.

The interpretation discipline: **recall@20 high but recall@5 low → ranking problem** (add/tune reranking). **Recall@20 low → candidate-generation problem** (chunking, embeddings, hybrid — reranking can't rescue what was never fetched). This single split tells you which half of Phase 2 to revisit; it's the bisection from module 2's grounding lesson, quantified.

## Why retrieval gets evaluated alone

End-to-end "was the final answer good?" conflates retrieval and generation: a wrong answer might be a retrieval miss *or* the model mangling a perfectly retrieved chunk — and a *right* answer might be the model papering over a retrieval miss from its own training data, which is worse than it sounds (it will fail silently the moment the question leaves the model's prior knowledge). Stage metrics decompose the pipeline exactly like unit tests vs integration tests: cheap, fast, and they point at the broken component. Next lesson adds the end-to-end layer *on top* — never instead.

The mechanics are pleasantly boring — a console runner, xUnit, or a script:

```csharp
foreach (var row in goldenSet)
{
    var hits = await pipeline.RetrieveAsync(row.Question, k: 20);
    results.Add(new(row,
        rankOfFirstRelevant: hits.FindIndex(h => row.RelevantChunkIds.Contains(h.Id)) + 1));
}
Report(results);   // recall@5, recall@20, MRR — one table, per tag
```

Report **per tag**, not just overall: "recall@5 = 0.91 overall, 0.42 on identifier queries" is an action item (fix hybrid); the blended 0.84 is a warm feeling hiding it.

## The workflow this enables

Every change — chunk size, contextual headers on/off, RRF vs vector-only, a new embedding model — becomes: run the harness, read the diff. Minutes, not vibes. It's also your **regression net**: the model-swap that helps paraphrase queries and silently wrecks identifier queries gets caught in CI, not by a user. This is the same discipline as Phase 1's fixed task set for prompts, and it's what "prompt/pipeline engineering" means when done professionally.

## Try it in code

1. Build a 50-question golden set for the corpus you've used all phase (LLM-drafted, human-verified, tagged, in git).
2. Write the harness; get your baseline recall@5 / recall@20 / MRR per tag.
3. Re-run every experiment this phase told you to try (fixed vs structural chunking, hybrid on/off, reranking on/off) and rank them by measured lift. Keep the table — it's the most senior-engineer artifact in your portfolio.
