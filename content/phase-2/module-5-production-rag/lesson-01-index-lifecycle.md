---
slug: p2-m5-l1-index-lifecycle
title: "The index is a lifecycle, not a one-off script"
minutes: 19
order: 1
objectives:
  - "Design a repeatable source-to-index pipeline for parsing, OCR, normalization and deduplication"
  - "Use stable document and chunk identities to make updates and deletes correct"
  - "Migrate embedding models through parallel index generations without mixing vector spaces"
---

# The index is a lifecycle, not a one-off script

The first RAG demo walks a folder, chunks every file, embeds everything and exits. Production begins the next morning: a PDF was replaced, a page moved, one policy was deleted, a scanned document contains no extractable text, and the embedding model has a new version. If the pipeline cannot reconcile those changes, the index becomes a slowly growing collection of confident lies.

This module’s capstone is a multi-tenant runbook assistant built in .NET. Its indexer consumes Markdown, HTML and PDF sources, keeps provenance and permissions, and publishes immutable index generations that the query service can switch atomically.

## Start with source snapshots

Do not let parsers invent identity. A connector should first describe what the source system says exists:

```csharp
public sealed record SourceSnapshot(
    string TenantId,
    string SourceSystem,
    string ExternalId,
    string Revision,
    string MimeType,
    Uri CanonicalUri,
    DateTimeOffset ModifiedAt,
    ReadOnlyMemory<byte> Content);

public sealed record IndexedManifest(
    string DocumentId,
    string SourceRevision,
    string SourceContentHash,
    string ParserVersion,
    string ChunkerVersion,
    string EmbeddingConfigFingerprint,
    string IndexGeneration);
```

`ExternalId` must be the source’s durable ID—a SharePoint item ID, database key or repository object identity—not a display title or file path. A path can change without the document becoming a new document. Derive your internal `DocumentId` from tenant + source system + external ID, using a deterministic hash if those values should not be exposed.

The snapshot revision makes incremental sync cheap. The source-content hash catches revision metadata that lies. Keep both; neither replaces the chunk-level fingerprints used below.

## Parse first; OCR only when needed

Extraction is part of retrieval quality, not plumbing. Route by MIME type to a parser that preserves useful structure:

- Markdown and HTML: headings, lists, links, code fences and table boundaries.
- Office documents: heading styles, tables, footnotes and tracked-version policy.
- PDFs: page numbers, reading order, columns and coordinates for citations.
- Source code: syntax tree, symbol names and file paths rather than plain lines.

A PDF may contain text, images, or both. Measure text density per page; send image-only or suspiciously sparse pages through OCR. Store extraction warnings and OCR confidence. A page that produced three garbage characters should fail ingestion or enter review—not become a vector that weakly matches random queries.

Normalize enough to make content stable: Unicode normalization, consistent line endings, repeated whitespace, soft hyphens and obvious header/footer noise. Do not flatten headings, remove table headers, lowercase case-sensitive code, or discard page boundaries. Preserve the raw source and extracted representation so a parser fix can rebuild the index without fetching everything again.

## Deduplicate without erasing provenance

Exact duplicates waste embedding calls and crowd search results. Cache by the hash of the **exact embedding input**—contextual header, body and document/query prefix—plus the complete embedding configuration. Identical body text under different headings may need different vectors. Near-duplicates—copied policies with a changed title, versioned pages, boilerplate—need more care. Keep one canonical body if useful, but retain every source reference, effective date and permission set.

Never merge content across tenants or ACLs in a way that broadens access. “These chunks have the same hash” does not mean their authorization is interchangeable. Deduplication is a storage optimization; provenance and access remain per source.

## Stable chunks make reconciliation possible

Use three separate values:

- **Chunk ID:** stable identity, such as `DocumentId + structural anchor` (`heading:recovery/step-3`, `symbol:RetryPolicy.ExecuteAsync`, `page:14/table:2`).
- **Embedding-input fingerprint:** hash of the exact bytes sent to the embedder plus model version, dimensions, normalization and prefix conventions. A change requires a new vector.
- **Record fingerprint:** hash of every stored field that affects serving—embedding-input fingerprint, tenant/ACL, effective dates, provenance and retrieval metadata. A change requires a row update even when the vector is reusable.

Do not put either fingerprint in the chunk ID: every edit would look like delete + insert and break stored citations. Do not use only ordinal position: inserting a section at the top would rename every later chunk. Structural anchors sometimes collide, so add a deterministic disambiguator and test stability against representative edits.

The sync loop is reconciliation, like a deployment controller:

```csharp
var desired = await pipeline.BuildSnapshotAsync(sourceSnapshots, nextGeneration, ct);
var current = await vectorStore.OpenGenerationAsync(tenantId, currentGeneration, ct);
await using var staging =
    await vectorStore.CreateStagingGenerationAsync(tenantId, nextGeneration, ct);

foreach (var chunk in desired.Chunks)
{
    var old = await current.FindAsync(chunk.Id, ct);
    if (old?.RecordFingerprint == chunk.RecordFingerprint)
    {
        await staging.CopyAsync(currentGeneration, chunk.Id, ct);
        continue;
    }

    var vector = old is not null &&
                 old.EmbeddingInputFingerprint == chunk.EmbeddingInputFingerprint
        ? await current.ReadVectorAsync(chunk.Id, ct)
        : await embedder.EmbedAsync(chunk.EmbeddingInput, ct);

    await staging.UpsertAsync(chunk, vector, ct); // metadata is always current
}

await staging.VerifyCompleteAsync(desired.ChunkIds, ct);
await generationCatalog.PublishAsync(tenantId, nextGeneration, desired.Manifest, ct);
```

Only desired chunks enter staging, so a missing source is deleted from the new generation without touching the rollback generation. Publication atomically changes the serving pointer only after verification; failed staging remains invisible. Record discovered, rejected, added, changed and deleted counts. Deletes are not cleanup: a revoked document still answering is a correctness and possibly a security incident.

## Migrate embeddings with a new generation

Changing embedding model, dimension, prefix convention or chunking strategy creates a new retrieval space. Never update the live index row by row: during the migration, queries would compare incompatible vectors or see an arbitrary mixture of old and new content.

Build `runbooks-v3` beside `runbooks-v2`. For an embedding-only change, reuse existing chunk text and re-embed it. For a chunker change, reuse normalized **documents**, rerun chunking, then embed the new chunks; parser changes require re-extraction. Record the full configuration in the manifest, validate counts, run the golden set, and shadow both generations. Switch one pointer atomically, keep v2 for rollback, then delete it after the rollback window.

## Worked failure: the policy that would not die

An HR policy moves from `/policies/2025/leave.pdf` to `/policies/2026/leave.pdf` and changes the entitlement. An indexer keyed documents by path and only upserted files it saw. It created a second document but never deleted the first. Both ranked well; the old policy sometimes won because its wording matched user queries more closely.

The fix is not a prompt saying “prefer recent documents.” Use the source’s stable item ID, reconcile the full snapshot, mark versions/effective dates in metadata, and delete or exclude superseded chunks before retrieval. The bug lived in lifecycle state, not generation.

## Tradeoffs

Full snapshots make deletes obvious but can be expensive for huge sources; change feeds are faster but need periodic reconciliation because events get lost. OCR recovers scanned content but costs time and introduces errors. Stable structural IDs preserve citations but require format-specific logic. Dual generations double storage during migration, but buy atomic cutover and rollback—the cheapest insurance in the pipeline.

## Try it in code

1. Build an indexer over Markdown and PDFs that emits stable IDs plus source, embedding-input and record fingerprints.
2. Run it, rename one document, edit one section and delete another; assert one identity survives, only changed chunks re-embed, and deleted chunks disappear.
3. Create a second index generation with a different embedding model, run the same golden set against both, and switch through one configuration pointer.

## Key takeaways

- Parsing quality and preserved structure set the ceiling for everything downstream.
- Stable identity, exact embedding-input fingerprints and full record fingerprints solve different problems; production indexes need all three.
- Sync means add, update and delete, published as one complete revision.
- Embedding or chunking migrations belong in parallel generations with measured cutover and rollback.
