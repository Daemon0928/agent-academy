---
slug: p2-m2-l2
title: "Vector stores: from a C# list to pgvector"
minutes: 13
order: 2
objectives:
  - "Choose a vector store by actual requirements: scale, filtering, ops budget"
  - "Explain what ANN indexes (HNSW) trade for speed"
  - "Use metadata filtering as a first-class retrieval feature, not an afterthought"
---

# Vector stores: from a C# list to pgvector

Module 1's linear scan is honest architecture up to ~100k vectors. This lesson is about what changes beyond that — and about the strong default most .NET teams should pick.

## What a vector database actually adds

Three things over your `List<(chunk, vector)>`:

1. **ANN search.** Exact nearest-neighbor is O(n) per query. **Approximate** nearest-neighbor indexes — HNSW (a graph you greedily navigate) being the dominant one — answer in sub-millisecond at million scale, in exchange for *approximate* results: ~95–99% recall of the true neighbors, tunable. You are trading a little recall for a lot of speed; know that you're making that trade and measure it (module 4).
2. **Metadata filtering.** "Nearest neighbors *where* `product = 'mobile'` *and* `date > 2025-01-01`". Filtered ANN is genuinely hard (the filter may exclude most of the graph's neighborhood), and engines differ wildly in how well they do it — this, not raw speed, is where store choice bites.
3. **Ops:** persistence, concurrent writes, replication — database things.

## The menu, honestly

- **In-process / embedded** — your own list, SQLite with a vector extension, FAISS bindings: zero infrastructure, perfect for ≤100k vectors, single writer. Where AgentAcademy-sized projects should live.
- **`pgvector` (PostgreSQL extension)** — vectors as a column type, HNSW indexes, and the killer feature: your chunks, metadata and *business data* in one database, one transaction, one backup, filtered with plain SQL `WHERE`. If you already run Postgres, **this is the default**, and you should need a reason to leave it.
- **Dedicated engines** (Qdrant, Milvus, Weaviate; Pinecone hosted) — better filtered-ANN performance and quantization options at many-millions scale, at the price of a second system to run, secure and back up.
- **Cloud search services** (Azure AI Search et al.) — vector + keyword + reranking as a managed bundle; fine when you're already in that cloud and want ops off your plate.

The classic mistake is resume-driven: standing up a vector-DB cluster for 40k chunks. Scale answers the question — and *pgvector at "we already have Postgres" is the right answer more often than any dedicated engine*.

In MEAI terms, stores sit behind an abstraction too (the `VectorStore` family in `Microsoft.Extensions.VectorData`): define a record with a `[VectorStoreVector]` property, and the same code targets an in-memory store in tests and pgvector/Qdrant in production — the `IChatClient` architecture pattern, third time now.

## Filtering is retrieval design

Treat metadata filters as part of *what retrieval means* in your product, not an optimization:

- **Multi-tenancy / permissions:** `tenant_id` filtering is a *security* boundary — a missing filter here is a data leak, so it belongs in the repository layer where it can't be forgotten, not in each call site.
- **Freshness:** filter or downweight superseded doc versions; the classic RAG embarrassment is confidently quoting the 2023 policy.
- **Scoping:** letting the UI narrow to "only API docs" turns a mediocre global search into a great scoped one — the filter does the work the embedding couldn't.

One operational habit: **store the chunk text and metadata in the same row as the vector.** Systems that store vectors in one place and text in another accumulate drift (re-chunked text, stale vectors) — and you already know from module 1 that you'll need the raw text for the inevitable re-embed migration.

## Keeping the index alive

Corpora change; plan the loop, not just the initial load:

- **Upserts by stable chunk ID** (doc path + section + position hash). Content-hash comparison (module 1's cache) tells you which chunks actually changed — re-embed only those.
- **Deletes matter:** a deleted document that still answers queries from the index is a correctness bug users will find before you do.
- **Rebuild path:** the re-embed migration (model upgrade) should be a boring batch job you've tested, writing to a new index/collection and flipping over — not an emergency performed on the live one.

## Try it in code

1. Move your module-1 in-memory index onto pgvector (Docker Postgres + `CREATE EXTENSION vector`), keeping your retrieval interface unchanged — measure that queries still return the same neighbors.
2. Add an HNSW index and compare recall@10 against the exact scan on 100 queries (your first recall measurement — module 4 formalizes it).
3. Implement upsert-by-content-hash indexing; run it twice and verify the second run embeds nothing and deletes chunks of removed files.
