---
slug: p2-m3-l1
title: "Hybrid search: BM25 meets vectors"
minutes: 13
order: 1
objectives:
  - "Explain what BM25 keyword search catches that embeddings miss (and vice versa)"
  - "Fuse rankings with Reciprocal Rank Fusion and say why rank beats score for fusion"
  - "Know where hybrid runs in practice: pgvector + tsvector, or a dedicated engine"
---

# Hybrid search: BM25 meets vectors

Module 1 left a wound open: embeddings fumble exact identifiers — `ORD-2941`, `NullReferenceException`, `UseFunctionInvocation`. Meanwhile the technology that handles those perfectly has existed for decades: keyword search. Production retrieval uses **both**, and this lesson is the how.

## BM25 in one honest paragraph

BM25 is the industry-standard keyword ranking function (Elasticsearch's default, Postgres full-text's cousin). It scores a document for a query from three ingredients: **term frequency** (more mentions → higher, with diminishing returns), **inverse document frequency** (rare terms count more — `HNSW` beats `the`), and **length normalization** (mentions in short docs beat mentions in long ones). No training, no vectors, exact matching with statistical weighting — 50 years of information retrieval in one formula that runs in microseconds.

Its blind spot is the mirror of embeddings': zero notion of meaning. "vacation days" won't find "annual leave". One system per failure mode:

| Query looks like | Wins |
|---|---|
| "E-4429 error", "OrderService.Cancel", exact names | BM25 |
| "how do I take time off?", paraphrases, concepts | Embeddings |
| "error E-4429 when cancelling an order" (both!) | Hybrid |

Real query streams are full of that third row — a specific identifier wrapped in natural language. That's *why* hybrid, not "because more is better".

![Hybrid search: two retrievers fused with RRF](/content/phase-2/module-3-hybrid-rerank/diagrams/hybrid-search.svg)

## Fusing two rankings: RRF

You now have two ranked lists per query. BM25 scores live on an unbounded scale; cosine lives in [-1, 1] — averaging them is meaningless. **Reciprocal Rank Fusion** sidesteps scores entirely and fuses on *positions*:

```csharp
// score(doc) = Σ over each list containing doc:  1 / (k + rank)
const int k = 60;                                  // standard damping constant
var fused = new Dictionary<string, double>();
foreach (var list in new[] { bm25Results, vectorResults })
    foreach (var (docId, rank) in list.Select((d, i) => (d, i + 1)))
        fused[docId] = fused.GetValueOrDefault(docId) + 1.0 / (k + rank);

var top = fused.OrderByDescending(kv => kv.Value).Take(20);
```

A document ranked #1 by both lists dominates; #3 in one and absent in the other still surfaces. RRF is embarrassingly simple, needs no tuning beyond `k`(≈60 is fine), no score calibration, and is what most engines implement natively. Weighted score fusion can eke out a bit more *after* you have evaluation (module 4) to prove it — RRF is the default until then.

Practical detail: fetch generously from each side before fusing (top 50–100 each, not top 5), then cut the fused list. The candidates the fusion rescues are, by definition, the ones that weren't in either top-5.

## Where this runs

- **Postgres:** you already have both halves — `tsvector`/`tsquery` with `ts_rank` for BM25-ish keyword search, pgvector for ANN. Two queries, RRF in C# (the snippet above), done. This plus last module's advice means one boring database does your whole retrieval stack.
- **Dedicated engines:** Qdrant, Weaviate, Azure AI Search, Elasticsearch all offer hybrid + fusion server-side — one API call. Worth it when you're at the scale where those engines earned their place anyway.
- **Language note for Hungarian corpora:** keyword search needs language-aware stemming (`fizetés/fizetést/fizetésről`); Postgres ships a `hungarian` configuration — set it, or the BM25 half underperforms silently on agglutinative text. (Embeddings, note, handle morphology natively — another reason the two halves complement.)

One more habit: **metadata filters apply to both sides** (last module's tenant rule doesn't get an exception because the query went through BM25).

## Try it in code

1. Add `tsvector` keyword search next to your pgvector index; run 20 queries through both and diff the top-10s — see with your own eyes which query types each side wins.
2. Implement the 10-line RRF and verify a query like "E-4429 cancellation error" retrieves the chunk that vector-only search missed.
3. Feed both retrievers a query in Hungarian with inflected forms; check whether your text-search config stems correctly.
