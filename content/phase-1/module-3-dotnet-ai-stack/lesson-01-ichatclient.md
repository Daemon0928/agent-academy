---
slug: p1-m3-l1
title: "IChatClient: one interface, every provider"
minutes: 13
order: 1
objectives:
  - "Explain what Microsoft.Extensions.AI standardizes and why it exists"
  - "Use GetResponseAsync and GetStreamingResponseAsync with ChatMessage/ChatRole"
  - "Swap providers (OpenAI, Anthropic, Ollama, Azure) behind DI without touching call sites"
---

# IChatClient: one interface, every provider

Every LLM provider ships its own SDK with its own request shapes, streaming events and tool-call formats. Building against one directly welds your application to it. **`Microsoft.Extensions.AI`** (MEAI) is Microsoft's answer — the `ILogger`/`HttpClientFactory` move applied to AI: a small set of abstractions (`IChatClient`, `ChatMessage`, `AITool`, `IEmbeddingGenerator`) that provider SDKs implement and applications consume.

AgentAcademy itself runs on this: the tutor and the answer grader are written against `IChatClient`, and configuration decides whether Ollama (local) or a hand-rolled Gemini client sits behind it. The application code cannot tell the difference — that's the whole point.

## The core surface

```csharp
public interface IChatClient : IDisposable
{
    Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        CancellationToken cancellationToken = default);

    object? GetService(Type serviceType, object? serviceKey = null);
}
```

Everything you learned in Phases 0–1 maps onto its types: `ChatMessage` has a `ChatRole` (`System`, `User`, `Assistant`, `Tool`); `ChatOptions` carries `Temperature`, `MaxOutputTokens`, `Tools`, `ToolMode` (the `tool_choice` control); `ChatResponse` exposes text, `FinishReason` and `Usage`; streaming yields `ChatResponseUpdate` chunks exactly like the ones AgentAcademy's tutor relays over SSE.

```csharp
var response = await client.GetResponseAsync(
    [
        new ChatMessage(ChatRole.System, "You are a concise code reviewer."),
        new ChatMessage(ChatRole.User, diff),
    ],
    new ChatOptions { Temperature = 0.2f, MaxOutputTokens = 800 });

Console.WriteLine(response.Text);
```

And the typed structured-output call from Phase 0 — `GetResponseAsync<T>` — is an extension on this same interface, so it works against any provider.

## Providers are packages

Each provider ships (or the community ships) an adapter implementing `IChatClient`:

- `OllamaSharp` — local models (`new OllamaApiClient(uri, "gpt-oss:20b")`)
- OpenAI's official .NET SDK — `.AsIChatClient()`
- `Anthropic.SDK` — Claude models
- `Microsoft.Extensions.AI.AzureAIInference` / Azure OpenAI adapters
- …or your own ~100-line REST adapter when none exists, which is exactly what AgentAcademy's `GeminiChatClient` is.

Registration is ordinary DI, and this is where the swap happens:

```csharp
builder.Services.AddSingleton<IChatClient>(sp =>
    config["Ai:Provider"] switch
    {
        "ollama" => new OllamaApiClient(new Uri(config["Ai:Endpoint"]!), config["Ai:Model"]!),
        "gemini" => new GeminiChatClient(config["Ai:Model"]!, config["Ai:ApiKey"]!),
        _        => throw new InvalidOperationException("No AI provider configured"),
    });
```

Every consumer — tutor, grader, your future agents — just takes `IChatClient` in its constructor.

## What the abstraction buys (and costs)

**Buys:** provider portability (pricing and models shift fast — being able to re-point is leverage); testability (a fake `IChatClient` makes agent logic unit-testable with zero network, as AgentAcademy's test suite does); one mental model across projects; and a shared middleware pipeline (next lessons).

**Costs:** lowest-common-denominator pressure. Provider-specific features — explicit cache-control breakpoints, thinking configuration, server-side tools — may not have first-class MEAI representations. The escape hatches are `AdditionalProperties` / `RawRepresentation` on the option and message types, and `GetService` to reach the underlying native client when you must. The pragmatic stance: write 95% of code against the abstraction, and isolate the provider-specific 5% behind your own small interfaces so the weld stays in one file.

## Try it in code

1. Wire `IChatClient` through DI with an Ollama backend and write one feature against it (a commit-message generator, say).
2. Add a second provider config and flip between them with only an appsettings change — verify zero code edits.
3. Write a unit test for your feature using a hand-rolled `FakeChatClient` that returns canned responses. Notice your agent logic is now just... testable code.
