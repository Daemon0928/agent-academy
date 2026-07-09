---
slug: p2-m5-l3-operate-capstone
title: "Operate the whole RAG service"
minutes: 20
order: 3
objectives:
  - "Define online quality signals and SLOs that expose freshness, retrieval and generation failures"
  - "Instrument drift, caching and cost without leaking private source content"
  - "Assemble and launch a production-shaped .NET RAG service with a tested degradation path"
---

# Operate the whole RAG service

Offline golden sets test known questions. Production reveals freshness, vocabulary, tenant latency and citation drift. Operating RAG joins offline evidence with online signals and honest degradation.

## Turn reliability into service objectives

Define indicators per stage so “RAG quality dropped” becomes diagnosable:

- **Ingestion freshness:** 99% of accepted source revisions searchable within 15 minutes; deletion/revocation propagated within a stricter security window.
- **Serving availability:** valid answer or explicit grounded refusal for 99.9% of eligible requests—not a fabricated answer disguised as success.
- **Answer coverage and refusal correctness:** at least 90% of verified answerable requests receive a grounded answer, while at least 95% of verified unanswerable requests refuse correctly.
- **Latency:** p95 retrieval under 400 ms and end-to-end under 4 seconds, measured per tenant and route.
- **Retrieval health:** no-hit rate, score/rank distributions, reranker lift and online sampled relevance.
- **Generation health:** citation-valid rate, groundedness from sampled review, refusal rate and repair/fallback rate.
- **Cost:** tokens and provider spend per answered request, per route and tenant.

Cross-tenant leakage is not “99.99% good.” It is a security invariant with zero tolerance. Likewise, an HTTP `200` with an unsupported answer is not availability. Name outcomes such as `answered`, `grounded_refusal`, `degraded_fallback`, `validation_failed` and `unauthorized`; graph them separately.

Error budgets make tradeoffs concrete. If the monthly freshness budget is already spent, pause risky parser changes and fix ingestion. If p95 latency breaches only on table aggregation, optimize or degrade that route rather than swapping the chat model blindly.

## Add online evaluation carefully

Join privacy-safe production events with later evidence:

- “helpful / not helpful” feedback, acknowledging selection bias;
- citation opens, follow-up actions and support escalations as weak signals;
- a small access-controlled sample graded by humans;
- a judge calibrated against humans, plus candidate shadow results never shown to users.

Mine failed and novel queries back into the versioned golden set. Keep tenant and query-category slices. A weekly overall helpfulness number can hide a collapse in one language, content type or customer.

Watch four kinds of drift: **corpus** (document mix), **query** (terminology and intents), **model** (embedding, reranker, generator or judge), and **pipeline** (parser, chunker and config). Track every version and compare distributions across changes.

## Trace the pipeline, not the private text

One logical request should have spans for planning, query embedding, candidate retrieval, reranking, parent expansion, generation and citation validation. Use metrics for fleet-level health:

```csharp
private static readonly ActivitySource Activities = new("RunbookRag");
private static readonly Meter Meter = new("RunbookRag");
private static readonly Histogram<double> RetrievalMs =
    Meter.CreateHistogram<double>("rag.retrieval.duration", "ms");

using var activity = Activities.StartActivity("rag.answer");
activity?.SetTag("rag.route", plan.Kind);
activity?.SetTag("rag.index_generation", indexGeneration);
activity?.SetTag("rag.embedding_model", embeddingModel);
activity?.SetTag("rag.prompt_version", promptVersion);
activity?.SetTag("tenant.bucket", StableTelemetryBucket(scope.TenantId));
```

Record candidate counts, score bands, restricted chunk IDs, cache outcomes, tokens, validation and fallback reason. Keep query/chunk text, groups and email out of ordinary tags. Hashed sensitive text still needs controlled retention and access.

## Cache only with the full security and version context

There are three different caches:

- **Chunk embedding cache:** full embedding-config fingerprint + hash of the exact contextualized embedding input.
- **Query embedding cache:** the same config fingerprint + hash of the exact prefixed query input, with short privacy-appropriate retention.
- **Retrieval/result cache:** full authorization fingerprint + query hash + index generation + retrieval config + every requested scope/filter/locale/route + effective-time context.

The authorization fingerprint covers every effective principal, group, role, claim and policy version used by access checks. For historical `AsOf` queries, key the exact time; for “now,” use an effective-policy epoch and expire no later than the next effective-date boundary. Index generation handles source changes. Answer caches remain riskiest: prefer short retrieval caching, and cache final answers only for public stable content with validated citations.

Coalesce identical misses, and cap every cache by time and size. A cache is another data store, so apply encryption, deletion, tenancy and incident-response rules.

## The .NET capstone, assembled

The ASP.NET Core endpoint accepts a query plus non-authoritative filters such as content type, locale and `AsOf`. Authentication resolves tenant and authorization; cache identity includes both. A deterministic planner selects prose parent-child, code hybrid or structured-table retrieval. The repository pre-filters authorization and current generation. The service fits context to budget, generates structured citations, validates them, then answers or refuses.

```csharp
public sealed record AnswerRequest(
    string Query, string? ContentType, string? Locale, DateTimeOffset? AsOf);

public async Task<AnswerResult> AnswerAsync(
    ClaimsPrincipal principal,
    AnswerRequest request,
    CancellationToken ct)
{
    var scope = await access.ResolveScopeAsync(principal, request.AsOf, ct);
    var plan = planner.Create(request.Query, request.ContentType, request.Locale);
    var hits = await retriever.SearchAsync(scope, plan, ct);
    var accepted = hits.Where(h => h.Score >= plan.MinimumScore).ToArray();

    if (accepted.Length == 0)
        return AnswerResult.Refused("No authorized source supports an answer.");

    var context = contextBuilder.ExpandDeduplicateAndFit(accepted, tokenBudget: 6_000);
    var answer = await generator.GenerateAsync(request.Query, context, ct);

    return citationValidator.IsGrounded(answer, context)
        ? AnswerResult.Success(answer)
        : AnswerResult.Refused("The generated answer could not be verified.");
}
```

A background worker independently discovers sources, parses/OCRs, reconciles manifests and publishes a generation. The serving path reads one generation pointer; it never queries a half-built index. If the model or reranker is down, return retrieved excerpts with source links or a refusal—never silently answer from general model knowledge.

## Worked failure: a fast cache became a tenant leak

A team cached final answers by normalized query text. “How long are backups retained?” produced one excellent answer, then every tenant received it—even though contracts and policies differed. After an index update, the stale answer also kept old citations alive. Latency looked fantastic while correctness and isolation failed.

The team removed general answer caching and keyed retrieval entries by the full authorization fingerprint, query, filters, effective-time context, generation and config version. Cache-hit authorization tests, bounded TTLs and generation-aware keys made both permission and source changes miss safely.

## Production launch checklist

- [ ] Full and incremental ingestion produce reconciled manifests, including deletes.
- [ ] Parser/OCR rejection queues and freshness lag are observable.
- [ ] Embedding, chunker and index generations are pinned and reversible.
- [ ] Tenant/ACL filters run before retrieval on every route and have adversarial tests.
- [ ] Golden-set retrieval, groundedness and refusal thresholds pass per slice.
- [ ] Online sampling and human-review access follow the data policy.
- [ ] Citations, no-hit behavior and prompt-injection cases fail closed.
- [ ] Cache keys include full authorization, time/filter scope, exact embedding config and every relevant version.
- [ ] SLO dashboards separate ingestion, retrieval, generation and fallback.
- [ ] Token/context budgets, timeouts, rate limits and spend caps are enforced.
- [ ] Canary and shadow traffic compare the next generation before cutover.
- [ ] Owners can switch index generation or disable generation without redeploying.

## Tradeoffs

Tighter freshness SLOs cost more indexing capacity. Online samples improve quality visibility but expand sensitive-data handling. Caching cuts latency and spend but multiplies state and invalidation rules. More granular telemetry speeds diagnosis but raises cardinality and privacy risk. Set the simplest targets that protect users, then add sophistication in response to measured failure modes.

## Try it in code

1. Implement the capstone endpoint with an authenticated scope, three retrieval routes, citation validation and a grounded refusal path.
2. Add traces and metrics for each stage; simulate stale ingestion, no authorized hits, reranker failure and invalid citations, then verify distinct outcomes and alerts.
3. Add a retrieval cache with authorization + filter/time + generation keys; prove tenant, permission, effective-date and index changes cannot reuse stale hits.

## Key takeaways

- Offline evaluation is necessary; online outcomes and drift show whether production still resembles the test set.
- SLOs and telemetry must decompose ingestion, retrieval and generation while keeping private payloads out of routine observability.
- Cache identity includes authorization, filter/time scope, index generation and configuration—or it becomes a leak and staleness engine.
- A production RAG service publishes complete generations, validates grounding and has an honest non-generative fallback.
