---
slug: p3-m2-l2
title: "Exposing tools with attributes and DI"
minutes: 15
order: 2
objectives:
  - "Turn a C# method into an MCP tool with [McpServerTool] and a good description"
  - "Inject services, IMcpServer, and CancellationToken into tools via DI"
  - "Handle errors and design tool contracts the model can actually use well"
---

# Exposing tools with attributes and DI

An empty server is a handshake with nothing behind it. This lesson fills it in — and the punchline is that an MCP tool is just a C# method with an attribute. Everything you learned about *describing* tools in Phase 1 (module 1) now pays off, because the description is still the part the model actually reads.

## The minimal tool

```csharp
using System.ComponentModel;
using ModelContextProtocol.Server;

[McpServerToolType]
public static class TimeTools
{
    [McpServerTool, Description("Gets the current UTC time as an ISO-8601 string.")]
    public static string GetUtcNow() => DateTime.UtcNow.ToString("O");
}
```

`WithToolsFromAssembly()` from lesson 1 finds this at startup. The SDK generates the JSON Schema for the tool from the **method signature** — parameter names, types, and their `[Description]` attributes — and serves it in `tools/list`. This is the same schema shape Phase 1 sent in-process; now it travels over JSON-RPC. Note what you *didn't* write: no schema by hand, no serialization, no protocol. The reflection does it.

Parameters and their descriptions matter as much here as they did in Phase 1:

```csharp
[McpServerTool, Description("Searches the AgentAcademy content and returns matching lesson slugs.")]
public static async Task<string[]> SearchLessons(
    [Description("Free-text query, e.g. 'reciprocal rank fusion'")] string query,
    [Description("Max results, 1-20. Default 5.")] int limit = 5)
{ … }
```

The model chooses whether and how to call this based *entirely* on those descriptions — a vague description is a tool the model misuses or ignores. Return types are flexible: a `string`, a serializable object (the SDK JSON-serializes it), an array, or a `Task<T>` for async work. Prefer returning **structured, compact** data — you're paying context-window tokens for every result (Phase 0's cost lesson, and about to be module 3's central theme).

## Dependency injection into tools

Static methods are the demo; real tools need collaborators, and the Generic Host from lesson 1 delivers them. Make the tool class **instance-based** and take dependencies through the constructor — the SDK resolves them from DI per call:

```csharp
[McpServerToolType]
public sealed class ContentTools(AgentAcademyDbContext db, ILogger<ContentTools> logger)
{
    [McpServerTool, Description("Returns the markdown body of a lesson by slug.")]
    public async Task<string> GetLesson(
        [Description("Lesson slug, e.g. 'p3-m2-l2'")] string slug,
        CancellationToken ct)
    {
        logger.LogInformation("Fetching lesson {Slug}", slug);   // → stderr, safe
        var lesson = await db.Lessons.FirstOrDefaultAsync(l => l.Slug == slug, ct);
        return lesson?.MarkdownBody ?? throw new McpException($"No lesson '{slug}'.");
    }
}
```

Three things worth naming:

- **Injected services** (`db`, `logger`) come straight from the host container — the same `AddDbContext` you registered in M1. Your MCP tools reuse your app's whole service graph.
- **Special parameters** are injected by the SDK, not the model: `CancellationToken` (honor it — hosts cancel long tools), and `IMcpServer` if the tool needs to call *back* into the host (e.g. request sampling from module 1). These never appear in the tool's public schema; the model doesn't see them.
- **Errors:** throw a meaningful exception (the SDK marks the tool result as an error the model can read and react to) rather than returning `null` or an empty string that the model will misread as success. A tool that fails silently is worse than one that throws — the agent loop can recover from an error it's told about.

## Designing tools the model uses well

The protocol is the easy part; the *contract design* is the skill, and it's the same judgment as Phase 1's tools plus module 1's control axis:

- **One clear job per tool.** `create_or_update_or_delete_record(action, …)` forces the model to reason about a mode flag; three focused tools are easier for it to call correctly. But don't over-shard either — every tool is tokens in the list on every turn.
- **Annotate side effects.** Mark read-only tools as such (`readOnlyHint`) and destructive ones honestly; the host uses these to decide what needs user approval, which is your safety net from Phase 1's shell-command lesson.
- **Return what the model needs, not your whole domain object.** A 4 KB JSON blob where a slug and a title would do is context pollution — the lesson module 3 will hammer.
- **Descriptions are prompt engineering.** Write them for the model as the reader: what it does, when to use it, what it returns, units and bounds. This *is* the tool's UI.

## Try it in code

1. Add the `GetUtcNow` tool, connect the server, and have the model call it — watch the round-trip in the host's tool view.
2. Convert a tool to instance-based and inject a service (an `HttpClient` or your DB context); confirm DI resolves it per call.
3. Make a tool `throw` on bad input and observe how the model reads the error and retries — then compare with a version that returns `null`, and see the model sail past the failure. That contrast is the lesson.
