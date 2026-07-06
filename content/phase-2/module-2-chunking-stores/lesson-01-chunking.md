---
slug: p2-m2-l1
title: "Chunking: the decision that makes or breaks retrieval"
minutes: 14
order: 1
objectives:
  - "Explain the chunk-size trade-off between retrieval precision and answer completeness"
  - "Apply structure-aware chunking with overlap and contextual headers"
  - "Match chunking strategy to content type: prose, code, tables, FAQs"
---

# Chunking: the decision that makes or breaks retrieval

Module 1 ended with a warning: embed a 10-page document into one vector and every specific fact blurs into the average. So we split documents into **chunks** and embed each separately. How you split is the single highest-leverage decision in a RAG pipeline — more than the embedding model, more than the database — because no later stage can retrieve text that chunking put in the wrong place.

## The core trade-off

- **Small chunks (100–300 tokens):** each vector is *about* one thing → precise matching. But the retrieved text may lack the surrounding context needed to actually answer ("increase the limit as described above" — above is in another chunk).
- **Large chunks (1000+ tokens):** complete context, but the vector averages several topics → mediocre matching for all of them, and every retrieval spends more of your context window (Phase 0 economics: k × chunk size tokens per query, forever).

Practical starting point: **300–800 tokens, split on structural boundaries, 10–20% overlap**. Then tune with evaluation (module 4) — never by gut feel.

![Chunking strategies compared](/content/phase-2/module-2-chunking-stores/diagrams/chunking-strategies.svg)

## Structure beats arithmetic

Fixed-size splitting ("every 500 tokens, cut") is the baseline that mutilates: it slices mid-sentence, separates headings from their sections, and splits code mid-function. Every real document has structure — use it, in descending preference:

1. **Split on headings/sections** (markdown `##`, HTML `<h2>`, docx styles). A section is usually one topic — exactly what you want a vector to represent.
2. **Then paragraphs**, if a section exceeds the size budget.
3. **Sentences** as the last resort; never mid-sentence.

**Overlap** (repeating the last ~10–20% of a chunk at the start of the next) is cheap insurance against boundary-straddling answers. It costs storage and a bit of index redundancy, not query tokens.

## The metadata trick that outperforms everything else

A chunk that says "The limit can be raised to 50 via configuration" embeds poorly — *which* limit? The fix is **contextual headers**: prepend each chunk's provenance before embedding.

```text
Document: Deployment Guide > Scaling > Worker pools
---
The limit can be raised to 50 via configuration…
```

Now the vector carries the topic path, pronouns have referents, and retrieval quality jumps — this one technique routinely beats swapping embedding models. The industrial-strength version ("contextual retrieval") uses a cheap LLM at index time to write a 1–2 sentence situating blurb per chunk; it costs one batch job (Phase 0: batch API, 50% off) and cuts retrieval failures dramatically on ambiguous corpora.

Store rich metadata alongside every chunk regardless: source path, section, dates, access tags. Module 2's filtering and module 3's hybrid search both feed on it.

## By content type

- **Prose/docs:** headings-first, as above.
- **Code:** split on function/class boundaries (syntax-aware, not line counts); keep signatures with bodies; a file-path + symbol header is your contextual header.
- **Tables:** never split a table row from its header. Small tables: one chunk each. Large tables: consider per-row chunks with the header repeated — or admit it's structured data and query it as such (module 1's aggregation lesson).
- **FAQs/tickets:** the natural unit is the Q&A pair / ticket; don't merge unrelated pairs into one chunk just to fill the size budget.
- **Slides/PDFs:** extraction quality dominates — garbage text in, garbage vectors out. Budget real time for the parsing step; it's unglamorous and decisive.

## Two failure smells to memorize

**Retrieval returns the right document but the wrong part** → chunks too large, or headers missing (the section that matched isn't the section that answers). **Retrieval returns fragments that need their neighbors** → chunks too small or no overlap; consider also *retrieving* small but *injecting* the chunk plus its neighbors (small-to-large retrieval) — index granularity and prompt granularity don't have to be the same.

## Try it in code

1. Implement heading-aware markdown chunking with overlap and contextual headers (~80 lines). Run it on this course's own lesson files.
2. Chunk the same corpus three ways: fixed-300, fixed-800, structure-aware-with-headers. Ask the same 10 questions against each index and score by hand — this is your first taste of module 4's evaluation discipline.
3. Break a table on purpose (split header from rows) and watch the model misread the retrieved fragment — then fix the chunker and re-ask.
