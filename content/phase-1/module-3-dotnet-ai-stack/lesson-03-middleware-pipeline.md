---
slug: p1-m3-l3
title: "The middleware pipeline: logging, caching, telemetry"
minutes: 12
order: 3
objectives:
  - "Compose IChatClient decorators with ChatClientBuilder and reason about their order"
  - "Add OpenTelemetry tracing and response caching with one line each"
  - "Write a custom DelegatingChatClient for cross-cutting concerns like budgets or PII scrubbing"
---

# The middleware pipeline: logging, caching, telemetry

If `IChatClient` is MEAI's `HttpClient`, this lesson is its `DelegatingHandler` story. Because every capability is a decorator around the same small interface, cross-cutting concerns compose like ASP.NET Core middleware — and the pattern is identical to ones you already know from .NET.

## The builder

```csharp
IChatClient client = new OllamaApiClient(uri, model)
    .AsBuilder()
    .UseDistributedCache(cache)     // outermost: identical requests short-circuit here
    .UseLogging(loggerFactory)
    .UseOpenTelemetry(sourceName: "agent-academy")
    .UseFunctionInvocation()        // innermost: the agent loop
    .Build();
```

Each `Use*` wraps the client below it; a request flows top-down, the response bubbles back up. **Order is semantics**, exactly like middleware:

- `UseDistributedCache` *outside* `UseFunctionInvocation`: caches the final answer of whole agent runs. Inside: would cache individual model calls mid-loop (rarely what you want — tool results change).
- `UseLogging` outside the function invoker logs one request/response pair per user call; inside, it logs every iteration of the loop — which is usually what you actually want when debugging agents.

There's no magic: read any `Use*` as "wrap the current client in another `IChatClient`".

## What you get for one line each

**`UseOpenTelemetry`** emits spans following the semantic conventions for generative AI: model name, token usage, finish reasons, per-function-call child spans. Pointed at any OTLP backend (Aspire dashboard, Jaeger, Grafana), you get the agent-debugging view you built manually with transcript logging — timeline, per-step latency, token burn — for free. If you ship agents to production, this is non-negotiable plumbing: cost regressions and retry spirals show up as span patterns before they show up on the invoice.

**`UseDistributedCache`** hashes the request (messages + options) and serves identical requests from `IDistributedCache`. Note carefully what this is: **exact-match response caching in your process**, unrelated to provider-side *prompt* caching (Phase 0), which discounts prefix recomputation on the provider's GPUs. They stack: response cache saves 100% on identical requests; prompt caching saves ~90% of input on merely similar ones. Response caching shines for idempotent, repeated calls — classification of duplicate inputs, demo traffic, tests.

**`UseLogging`** writes requests and responses through `ILogger`. Turn it on in dev; in production, mind that transcripts may contain user data — which brings us to writing your own layer.

## Rolling your own

Anything cross-cutting you'd otherwise sprinkle through call sites belongs in a `DelegatingChatClient`:

```csharp
public sealed class BudgetGuardClient(IChatClient inner, AiUsageService usage)
    : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken ct = default)
    {
        if (!await usage.TryConsumeAsync(ct))
            throw new BudgetExceededException();
        var response = await base.GetResponseAsync(messages, options, ct);
        usage.Record(response.Usage);        // actual token spend, from the provider
        return response;
    }
}
```

Classic candidates: per-user budget enforcement (the AgentAcademy pattern, now as middleware), PII scrubbing before requests leave your network, provider failover (catch 429/5xx, retry on a fallback `IChatClient`), and A/B routing between models with metrics. Each is ~30 lines, testable in isolation, and invisible to feature code.

## The takeaway pattern

Notice what happened across this module: the provider became a config detail (lesson 1), the agent loop became a decorator (lesson 2), and operations became composable middleware (this lesson). That's the mature shape of LLM code in .NET — *your* logic lives in tools, prompts and policies; the plumbing is infrastructure someone else maintains. When you interview about "how would you integrate AI into a .NET system", this three-layer answer is the one that lands.

## Try it in code

1. Add `UseLogging` + `UseOpenTelemetry` to your CLI agent and view a run's spans in the Aspire dashboard.
2. Move `UseLogging` inside vs outside `UseFunctionInvocation` and compare what gets logged for one multi-tool run.
3. Write a `DelegatingChatClient` that throws when cumulative daily tokens exceed a limit, and unit-test it with a fake inner client.
