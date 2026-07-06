---
slug: p2-m1-l3
title: "When RAG — and when not"
minutes: 12
order: 3
objectives:
  - "Sketch the full RAG pipeline and name each stage's failure mode"
  - "Choose between RAG, long context, agentic search, and fine-tuning for a given problem"
  - "Explain why 'just put it all in context' is a real option more often than it used to be"
---

# When RAG — and when not

You can embed, measure similarity, and run the naive search. Before investing in the full pipeline, step back: RAG is *one* of four ways to get knowledge into a model, and choosing wrong costs months. This lesson is the decision, and the map of what's ahead.

## The pipeline you're signing up for

![The RAG pipeline: index time and query time](/content/phase-2/module-1-embeddings/diagrams/rag-pipeline.svg)

**Index time:** documents → clean → **chunk** → embed → store (with metadata).
**Query time:** question → embed → **retrieve** top-k → (rerank) → inject into prompt → generate with citations.

Each arrow is a failure point: bad chunking splits answers in half (module 2), retrieval misses exact identifiers (module 3's hybrid search), and a model given weak chunks answers *anyway* — fluently, confidently, wrongly — unless prompted to ground itself (Phase 0's "only from the document" rule, now load-bearing). The pipeline is genuinely simple; the quality engineering is the phase.

## The alternatives, honestly

**Long context.** Windows run 200k–1M tokens now. If your whole corpus is an employee handbook, some API docs, a contract — *put it in the context and skip RAG entirely*. With prompt caching (Phase 0!) the marginal cost of a big stable prefix is ~10%, which demolishes the old cost argument at small corpus sizes. Long context loses when: the corpus exceeds the window, content changes per query (cache-hostile), latency matters (reading 500k tokens isn't instant), or "lost in the middle" starts hurting recall of specifics.

**Agentic search.** Give the Phase 1 agent `grep`/`glob`-style tools and let it *navigate* — search, open, follow references, search again. This is how coding agents actually work on repos: no embedding index, just iterative exploration. Wins when documents are structured and navigable (code, wikis with links) and multi-hop reasoning beats one-shot retrieval ("find callers of X, then check each"). Costs more per query (many round-trips) but needs zero index infrastructure — and it composes: an agent's search tool can *be* a RAG query.

**Fine-tuning.** Almost never the answer for *knowledge* — it bakes information into weights (stale immediately, expensive to refresh, can't cite sources). Fine-tune for *style, format or behavior*; retrieve for facts. The interview-ready line: **fine-tuning teaches how, retrieval provides what.**

## The decision, compressed

| Situation | Reach for |
|---|---|
| Corpus fits comfortably in context, mostly static | Long context + caching |
| Large/changing corpus, semantic questions, sub-second answers | RAG |
| Structured/navigable corpus, multi-hop questions, agent already exists | Agentic search |
| Output style/format/domain-behavior problems | Fine-tuning |
| Exact-identifier lookups dominate | Plain keyword/SQL search (seriously) |

Mixtures are normal: RAG for the knowledge base *plus* agentic search over code *plus* a long-context system prompt is an ordinary production shape, not a compromise.

## Anti-signals worth respecting

Skip RAG when: the corpus is under ~50k tokens (context + caching wins on simplicity); questions need *aggregation* ("how many tickets mention X?" — that's a database query, retrieval fundamentally can't count); freshness requirements are transactional (query the system of record, embeddings lag); or the real problem is that nobody wrote the document that would contain the answer. Retrieval cannot retrieve what doesn't exist — a surprising fraction of "our RAG is bad" reports decompose into "the answer isn't in the corpus".

The AgentAcademy tutor is itself a worked example of the decision: one lesson always fits in context, so it's injected whole — RAG would be pure overhead. If the tutor ever needed to answer across *all* lessons and the roadmap, that's when a retrieval layer earns its complexity.

## Try it in code

1. Take a real question-answering need you have (project docs, personal notes) and run the table above against it honestly. Write down the decision and why.
2. Prototype the long-context variant first if it fits: whole corpus in the system prompt, caching on, 10 test questions. This is your quality baseline — RAG must beat it to justify existing.
3. Only then build the RAG variant (you'll finish it over modules 2–3) and compare against the baseline on the same 10 questions.
