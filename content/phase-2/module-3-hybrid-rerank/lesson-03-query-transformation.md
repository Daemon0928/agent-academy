---
slug: p2-m3-l3
title: "Query transformation and agentic RAG"
minutes: 13
order: 3
objectives:
  - "Rewrite conversational queries into retrievable ones (context resolution, decomposition)"
  - "Apply multi-query expansion and know HyDE as a niche tool"
  - "Recognize when to hand retrieval to an agent loop instead of a fixed pipeline"
---

# Query transformation and agentic RAG

Everything so far assumed the query is worth searching for. Real queries aren't: "what about the second one?", "it still doesn't work", "compare our leave policies for Hungary vs Austria". The final retrieval lever is transforming what the user *typed* into what should be *searched* — and, at the far end, letting an agent own the whole process.

## The conversational-context problem

In a chat UI, embedding the raw last message is a bug you ship on day one: "what about part-time employees?" embeds to a vector about part-time employees in general, not about *the annual-leave policy the user was just asking about*. The standard fix is a cheap, fast rewrite call before retrieval:

```text
[system] Rewrite the user's last message as a self-contained search query,
resolving references from the conversation. Return only the query.
[user]  History: "How many vacation days do we get?" → "20 days per year."
        Last message: "what about part-time employees?"
→ "vacation days entitlement for part-time employees"
```

Small model, temperature 0, ~100ms — and it fixes the single most common RAG-in-chat failure. (Notice the pattern: an LLM call *inside* the retrieval pipeline. That door, once opened, leads everywhere in this lesson.)

## Expansion and decomposition

**Multi-query expansion:** generate 2–3 phrasings of the question ("annual leave part-time", "reduced-hours holiday entitlement", …), retrieve for each, fuse with RRF — you already own the fusion code from lesson 1. It buys recall on vocabulary-mismatch queries for 2–3× retrieval cost (retrieval is the cheap stage; this is usually fine).

**Decomposition:** "compare Hungary vs Austria leave policy" retrieves poorly as one query — the best chunks for each country never co-rank. Split into sub-queries, retrieve per part, inject grouped-and-labeled results. Detection can be as simple as asking the rewrite model to also return `subQueries: []` when the question is composite (structured output, again).

**HyDE** (hypothetical document embeddings) deserves its honest one-liner: have the model *hallucinate a plausible answer*, embed that instead of the question — because a fake answer is shaped more like the real answer-chunk than the question is. Clever, real gains on some corpora, but largely superseded by good rewriting + hybrid + rerank; know it for interviews, reach for it rarely.

## Agentic RAG: the pipeline becomes a tool

The fixed pipeline — rewrite → retrieve → rerank → generate — makes every decision *once*. An **agentic** RAG system hands the Phase 1 loop a `search_docs` tool and lets the model decide: what to search, whether the results suffice, whether to search again with better terms, when to stop.

```csharp
[Description("Search the knowledge base. Returns top passages with sources. Refine terms and call again if results don't answer the question.")]
static async Task<string> SearchDocs(string query, string? section = null)
    => Format(await pipeline.RetrieveAsync(query, section));   // your whole Phase 2 stack, as one tool
```

The loop naturally covers everything this lesson hand-built: it rewrites (it *authors* the queries), decomposes (multiple calls for composite questions), self-corrects ("results are about sick leave, let me search 'annual leave' instead") — all the module-2-of-Phase-1 machinery, pointed at retrieval. Cost: multiple LLM round-trips per question. Fit: high-value questions, chat products where latency tolerance exists, corpora where one-shot retrieval demonstrably fails multi-hop questions.

The pragmatic production shape is **tiered**: fixed pipeline answers everything; when grounding confidence is low (no chunk clears the threshold, or the citation check fails — module 2's alarms), escalate to the agentic path. You've seen this cascade pattern before, in Phase 0's model-choice lesson — it's the same economics.

## Choosing among all of Phase 2's levers

You now own many knobs. When quality disappoints, the *order of investigation* (cheapest diagnosis first) is: is the answer in the corpus at all → chunking/headers (module 2) → hybrid vs vector-only (lesson 1) → query rewriting for conversational context (this lesson) → reranking (lesson 2) → multi-query/decomposition → agentic escalation. Module 4 gives you the measurement harness that turns this list from folklore into an evidence-driven checklist.

## Try it in code

1. Add conversational rewriting in front of your pipeline; test with a 3-turn conversation whose last message is pure anaphora ("and for managers?").
2. Implement multi-query expansion reusing your RRF; measure recall on 5 vocabulary-mismatch questions.
3. Wrap your pipeline as a `search_docs` tool on your Phase 1 CLI agent and give it a genuinely multi-hop question; read the transcript and count its searches. Compare the answer with the fixed pipeline's.
