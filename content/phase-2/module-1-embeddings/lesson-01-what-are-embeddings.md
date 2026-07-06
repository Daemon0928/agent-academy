---
slug: p2-m1-l1
title: "What embeddings are (and aren't)"
minutes: 13
order: 1
objectives:
  - "Explain what an embedding vector represents and why similar meanings land near each other"
  - "Compute and interpret cosine similarity between texts"
  - "List what embeddings capture poorly: negation, exact identifiers, numbers"
---

# What embeddings are (and aren't)

Why does an LLM-powered app need search at all? Because of two Phase 0 facts: the model **knows nothing after its training cutoff and nothing private to you**, and the context window can't hold your whole wiki (nor would you pay to resend it per request — Phase 0's cost lesson). So you fetch the few relevant pieces per question and inject them. That's **RAG — retrieval-augmented generation** — and its retrieval half usually starts with embeddings.

## Text as a point in space

An **embedding model** (a separate, cheaper model than the chat one) maps a piece of text to a vector — typically 384 to 3072 floats:

```text
"How do I reset my password?"  →  [0.021, -0.108, 0.377, …]   (1536 numbers)
```

The model is trained so that **semantically similar texts map to nearby vectors**. "How do I reset my password?" and "I forgot my login credentials" share almost no words, yet their vectors sit close together — the geometry encodes meaning, not spelling. That single property is the whole trick: search stops being about matching words and becomes finding **nearest neighbors in meaning-space**.

## Measuring "near": cosine similarity

The standard metric is the cosine of the angle between vectors:

```csharp
static float Cosine(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
{
    float dot = 0, magA = 0, magB = 0;
    for (int i = 0; i < a.Length; i++)
    {
        dot += a[i] * b[i];
        magA += a[i] * a[i];
        magB += b[i] * b[i];
    }
    return dot / (MathF.Sqrt(magA) * MathF.Sqrt(magB));
}
```

1.0 = same direction (near-identical meaning), 0 = unrelated, negative = rare in practice. Two operational notes: most providers return **normalized** vectors (length 1), which makes cosine equal to a plain dot product — cheaper; and **absolute scores aren't comparable across models** — 0.82 from one embedding model isn't "the same similarity" as 0.82 from another. Thresholds must be calibrated per model, empirically (the evaluation module will make this systematic).

## The naive-but-real semantic search

Before any vector database, understand that this is all a search *is*:

```csharp
// index time
foreach (var doc in documents)
    index.Add((doc, await embedder.EmbedAsync(doc)));

// query time
var q = await embedder.EmbedAsync(question);
var top = index
    .Select(e => (e.doc, score: Cosine(q, e.vector)))
    .OrderByDescending(x => x.score)
    .Take(5);
```

Linear scan, in-memory, ~50 lines with the boilerplate. For 10,000 chunks this runs in milliseconds and is *the correct architecture* — databases enter when scale, persistence, or filtering demand them (module 2), not by default.

## What embeddings are bad at

The failure modes matter more than the magic, because they dictate the rest of this phase:

- **Negation and direction.** "enable logging" and "disable logging" embed nearly identically — small words carrying big meaning get averaged away.
- **Exact identifiers.** Error codes, invoice numbers, function names: `ORD-2941` vs `ORD-2942` are almost the same vector, but for the user they're everything. Keyword search handles these trivially; embeddings don't. (This single weakness is why module 3's *hybrid* search exists.)
- **Numbers and comparisons.** "revenue above 1M" won't reliably retrieve "revenue: 1.2M" over "revenue: 0.8M".
- **Long text dilution.** One vector summarizes the *whole* input; embed a 10-page document and every specific fact blurs into the average. This is why we chunk (module 2).
- **Domain vocabulary.** General-purpose embedding models fuzz distinctions your domain considers critical ("stornó" vs "helyesbítő számla" may embed as near-synonyms when your accounting logic says otherwise).

None of these are exotic — every RAG system in production hits all five. The rest of Phase 2 is, honestly, engineering around this list.

## Try it in code

1. Embed 20 sentences from your own project's docs plus 5 unrelated ones; compute the full similarity matrix and eyeball whether the clusters match your intuition.
2. Reproduce the negation failure: embed "always enable X" / "never enable X" / "X is a feature" and compare the scores.
3. Build the 50-line semantic search over your README files and ask it questions in different words than the docs use — feel the difference from Ctrl+F.
