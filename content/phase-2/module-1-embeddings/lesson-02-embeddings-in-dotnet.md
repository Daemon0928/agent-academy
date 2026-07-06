---
slug: p2-m1-l2
title: "Embeddings in .NET: IEmbeddingGenerator"
minutes: 12
order: 2
objectives:
  - "Use MEAI's IEmbeddingGenerator abstraction with local and hosted embedding models"
  - "Batch embedding calls and cache results keyed by content hash"
  - "Handle the operational gotchas: model pinning, dimensions, token limits"
---

# Embeddings in .NET: IEmbeddingGenerator

Everything module 3 of Phase 1 taught about `IChatClient` has a sibling for embeddings, and the same architecture rules apply — abstraction in app code, provider in DI, middleware for the cross-cutting parts.

## The abstraction

```csharp
public interface IEmbeddingGenerator<TInput, TEmbedding>
{
    Task<GeneratedEmbeddings<TEmbedding>> GenerateAsync(
        IEnumerable<TInput> values, EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default);
}
```

You'll almost always use it as `IEmbeddingGenerator<string, Embedding<float>>`. Note the signature takes an `IEnumerable` — **batching is the default posture**, not an optimization you bolt on. Providers accept dozens-to-thousands of inputs per call; embedding your corpus one string at a time is 100× slower and rate-limit bait.

```csharp
// local, via Ollama — free iteration on your own hardware
IEmbeddingGenerator<string, Embedding<float>> embedder =
    new OllamaApiClient(new Uri("http://localhost:11434"), "nomic-embed-text");

var embeddings = await embedder.GenerateAsync(chunks);   // one call, many chunks
foreach (var (chunk, emb) in chunks.Zip(embeddings))
    store.Add(chunk, emb.Vector);                        // ReadOnlyMemory<float>
```

Hosted options (OpenAI `text-embedding-3-*`, Google, Voyage, Cohere) plug in through their adapters exactly like chat clients did. Embedding calls are cheap — cents per million tokens — so cost pressure is lower than for chat; *consistency* pressure is higher, as you're about to see.

## The rule that bites: one index, one model, forever

Vectors from different models — or different *versions* of one model — live in different, incomparable spaces. Consequences:

- **Query and documents must use the identical model.** Embedding docs with model A and queries with model B produces plausible-looking garbage: scores compute fine, rankings are meaningless. This failure is silent — nothing throws.
- **Pin the model version** in config and *store it alongside the index*. When you later switch models, you must re-embed the entire corpus — plan for that migration from day one (store raw chunk text, not just vectors!).
- Some APIs let you request **truncated dimensions** (e.g. 1536 → 256 for cheaper storage/search). Truncation choices are part of the "same space" contract too — mixed dimensions in one index are the same silent failure.

A dimension mismatch at least throws an exception. A *same-dimension different-model* mix doesn't — it just quietly returns bad neighbors. If your RAG "suddenly got dumb", check this first.

## Caching: content-hash keyed

Chunks re-embed on every pipeline run unless you stop that. The pattern:

```csharp
public async Task<ReadOnlyMemory<float>> GetOrEmbedAsync(string text)
{
    var key = $"emb:{model}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))}";
    if (cache.TryGet(key, out ReadOnlyMemory<float> hit)) return hit;
    var vector = (await embedder.GenerateAsync([text])).First().Vector;
    cache.Set(key, vector);
    return vector;
}
```

Key on **model + content hash** — not on document ID (content changes under stable IDs) and not on text alone (model switches must miss). MEAI ships `UseDistributedCache` for embedding generators too, same builder pattern as Phase 1's middleware; hand-roll only if you need the key structure above.

## Remaining gotchas, quickly

- **Input token limits.** Embedding models cap input (512–8192 tokens typically). Over-limit text gets *silently truncated* by some providers — the tail of your chunk just doesn't exist in the vector. Chunking (next lesson) must respect the embedder's limit.
- **Empty/whitespace input** returns junk vectors that cosine-match everything weakly. Filter before embedding.
- **Prefix conventions.** Some models (the `nomic-embed-text` family, E5) want inputs tagged `search_document:` vs `search_query:` — read your model's card; skipping the prefixes measurably degrades retrieval.
- **Normalize-or-not:** know whether your model returns unit vectors; if not, normalize once at index time so query-time similarity is a bare dot product.

## Try it in code

1. Wire `IEmbeddingGenerator` via DI (Ollama + `nomic-embed-text`), embed 1k chunks batched vs one-by-one, and time both.
2. Deliberately embed queries with a different model than documents; watch retrieval degrade with zero exceptions. Now write the config guard that prevents it (compare stored model tag vs current).
3. Add content-hash caching and confirm a re-run of your indexer makes zero embedding calls.
