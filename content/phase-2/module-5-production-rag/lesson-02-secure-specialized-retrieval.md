---
slug: p2-m5-l2-secure-specialized-retrieval
title: "Secure retrieval, then specialize it"
minutes: 19
order: 2
objectives:
  - "Enforce tenant and document authorization inside the retrieval boundary"
  - "Model metadata that supports freshness, provenance and operational filtering"
  - "Route prose, parent-child documents, tables and code to retrieval strategies that fit their structure"
---

# Secure retrieval, then specialize it

A production retriever answers two questions in order: **may this caller see the chunk?** and **is this chunk relevant?** Reversing that order creates data leaks. Treating every source as generic prose creates mediocre search. This lesson fixes both.

## Metadata is part of retrieval semantics

The vector is only one column. A useful chunk record carries the facts needed to filter, expand, cite and debug it:

```csharp
public sealed record KnowledgeChunk(
    string Id,
    string TenantId,
    string DocumentId,
    string? ParentId,
    string SourceUri,
    string StructuralPath,
    string ContentType,
    string Locale,
    DateTimeOffset EffectiveFrom,
    DateTimeOffset? EffectiveTo,
    IReadOnlySet<string> AllowedGroupIds,
    string Text,
    ReadOnlyMemory<float> Vector,
    string IndexGeneration);
```

Store source revision, page/symbol coordinates, parser version and content hash too, even if they live in a manifest table. They answer the first incident questions: “Which source produced this claim?” and “Was it indexed before or after the fix?”

Do not try to encode tenant IDs, dates or ACLs into the embedding. Similarity is not equality, and an embedding cannot enforce an authorization boundary. These are exact metadata filters.

## Authorization belongs inside the repository

Resolve access from the authenticated server-side principal. The model, query string and browser must not supply trusted tenant or group IDs:

```csharp
public sealed record RetrievalScope(
    string TenantId,
    IReadOnlySet<string> GroupIds,
    DateTimeOffset AsOf);

public sealed record SearchHit(KnowledgeChunk Chunk, double Score);

public interface IKnowledgeRetriever
{
    Task<IReadOnlyList<SearchHit>> SearchAsync(
        RetrievalScope scope,
        RetrievalPlan plan,
        CancellationToken cancellationToken);
}
```

Every implementation must apply `tenant_id`, current/effective version and ACL predicates **before or during** nearest-neighbor search. With PostgreSQL, put the predicate in the SQL query (and consider row-level security as defense in depth). With a dedicated vector store, use its pre-filter capability or isolate indexes physically if its filtering cannot provide the required guarantee.

Searching globally for top 20 and filtering unauthorized chunks afterward is wrong for two reasons. First, restricted data entered the retrieval component and may leak through logs, traces, rerankers or timing. Second, unauthorized chunks consume the top-k slots, so an authorized answer at rank 21 disappears. Post-filtering can be a final assertion; it cannot be the boundary.

Test authorization like an API, not like relevance. Create two tenants with deliberately similar secret phrases, search as each principal, and assert that no returned ID, score, citation or debug field crosses the boundary. Zero cross-tenant results is an invariant, not a quality percentage.

## Choose a tenancy topology deliberately

- **Shared index with mandatory filters:** efficient and simple to operate; demands a repository API that makes an unscoped query impossible.
- **Index or schema per tenant:** strong isolation and easier per-tenant deletion; expensive with thousands of small tenants and awkward for shared public content.
- **Hybrid:** shared infrastructure for ordinary tenants, dedicated indexes for regulated or very large customers.

Encryption keys, backup/restore, noisy-neighbor limits and regional placement belong in the decision too. “One collection per customer” is not automatically secure if credentials still permit reading every collection.

## Retrieve small, expand to the parent

Small chunks embed precisely but may not contain enough context to answer. Parent-child retrieval separates search granularity from prompt granularity:

1. Index child chunks—paragraphs, procedures or table rows—with a `ParentId`.
2. Search and rerank children.
3. Expand winning children to their parent section or selected neighbors.
4. Deduplicate parents and enforce the same ACL/effective-date checks again.

This avoids embedding a four-page section as one blurry vector while still giving generation the complete procedure. Put a token budget on expansion: five matching children from one giant parent should not inject the giant parent five times.

## Tables and code need specialized paths

For tables, repeat headers with row groups and store column names as metadata. Vector search is useful for “Which plan mentions audit retention?” It is the wrong engine for “What is the average latency by region?” Route aggregation, sorting and exact numeric predicates to SQL or the source database, then give the model the computed result with provenance. Do not ask a language model to sum numbers scattered across retrieved prose.

For code, parse syntax trees and index symbols: namespace, type, method signature, comments and body, with repository/path/language metadata. Identifiers such as `IDX_Orders_TenantId` are lexical needles; use BM25 or exact lookup. Conceptual questions such as “where do we retry transient database failures?” benefit from vector search. Hybrid retrieval earns its keep here.

A small deterministic planner can cover most routing:

```csharp
public static RetrievalPlan Plan(string query) => query switch
{
    _ when LooksLikeAggregation(query) => RetrievalPlan.StructuredSql(query),
    _ when ContainsCodeIdentifier(query) => RetrievalPlan.CodeHybrid(query),
    _ => RetrievalPlan.ParentChildHybrid(query, candidates: 30, parents: 5)
};
```

An LLM planner may propose a route for ambiguous queries, but deterministic code must restrict it to allowed sources and operations. A route is capability selection; do not let prompt text manufacture a cross-tenant data source.

## Worked failure: post-filtering leaked the shape of a secret

A SaaS assistant searched one shared vector collection, reranked the top 50 globally, then removed chunks whose `TenantId` did not match. Tenant B’s confidential incident report reached the reranker and its ID and similarity score appeared in a debug trace. The final answer contained no forbidden text, so ordinary response tests passed. Worse, Tenant A often received no answer because Tenant B’s highly similar chunks occupied the candidate set.

The repair moved tenant + ACL predicates into candidate generation, resolved scope from the authenticated principal, removed payloads and raw IDs from normal traces, and added adversarial cross-tenant tests. Final response filtering remained only as a fail-closed assertion.

## Tradeoffs

Physical isolation simplifies reasoning but multiplies indexes and migrations. Rich metadata improves filtering and diagnosis but increases schema discipline. Parent expansion improves answer completeness at a token cost. Specialized routers beat one-size-fits-all search but create more paths to evaluate. Start with a small explicit route set; add a route only when a measured query class needs it.

## Try it in code

1. Add tenant, ACL, effective-date and index-generation fields to your chunk store; make `SearchAsync` impossible to call without a server-created `RetrievalScope`.
2. Build a two-tenant test corpus with identical keywords and prove vector, lexical, reranked and parent-expanded paths never return a forbidden chunk.
3. Add parent-child retrieval plus one table-to-SQL and one code-hybrid route; compare them with generic vector-only retrieval on tagged golden-set questions.

## Key takeaways

- Authorization filters are part of candidate generation, never a cleanup step after global search.
- Metadata carries exact truth—tenant, ACL, freshness and provenance—that embeddings cannot.
- Retrieve precise children and expand controlled parents when answer context is larger than search context.
- Tables, code and aggregations deserve purpose-built routes, all constrained by the same access scope.
