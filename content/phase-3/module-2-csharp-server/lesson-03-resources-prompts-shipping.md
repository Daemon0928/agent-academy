---
slug: p3-m2-l3
title: "Resources, prompts, testing, and shipping"
minutes: 15
order: 3
objectives:
  - "Expose resources and prompts alongside tools, matching module 1's control axis"
  - "Test an MCP server and consume it from IChatClient with McpClientFactory"
  - "Choose stdio vs HTTP hosting and ship the server safely"
---

# Resources, prompts, testing, and shipping

Tools are the loud primitive; a complete server usually also offers a **resource** or a **prompt** (module 1, lesson 2). The SDK exposes both with the same attribute-plus-reflection pattern, so once you can write a tool you already know the shape.

## Resources and prompts, briefly

**Resources** are app-loaded, read-only context, addressed by URI:

```csharp
[McpServerResourceType]
public sealed class DocResources(AgentAcademyDbContext db)
{
    [McpServerResource(UriTemplate = "lesson://{slug}"), Description("A lesson's markdown, attachable as context.")]
    public async Task<string> Lesson(string slug) =>
        (await db.Lessons.FirstAsync(l => l.Slug == slug)).MarkdownBody;
}
```

Registered with `.WithResourcesFromAssembly()`. The difference from the `GetLesson` *tool* in the last lesson is entirely about **who initiates**: the resource is something the host/user attaches deliberately; the tool is something the model decides to call. Same data, different control — exactly module 1's axis, now two code paths.

**Prompts** are user-invoked templates, registered with `.WithPromptsFromAssembly()`:

```csharp
[McpServerPromptType]
public static class ReviewPrompts
{
    [McpServerPrompt, Description("Grounded answer from attached lessons.")]
    public static string AnswerFromLessons(string question) =>
        $"Using only the attached lesson resources, answer faithfully and cite slugs. " +
        $"If they don't cover it, say so.\n\nQuestion: {question}";
}
```

That prompt literally encodes Phase 2's grounded-generation discipline so every user gets it for free — a prompt is how you ship expertise, not just data.

## Testing the server

Two layers, mirroring Phase 2's evaluation instinct (unit the mechanics, integration the whole path):

- **Unit** — tools are ordinary methods. Call `ContentTools.GetLesson("p3-m2-l2")` directly and assert; DI'd dependencies are just constructor args you fake, the same `FakeChatClient` trick from M3's tests. No protocol involved.
- **Integration** — connect a real MCP client to your server in-process and drive the protocol. The SDK's `McpClientFactory` can launch your server over stdio and let you call `ListToolsAsync()` / `CallToolAsync()`, so a test asserts the *wire* behavior: does the tool appear in the catalog, does calling it return the right content, does a bad slug surface as an error? That's the MCP analogue of M2's `WebApplicationFactory` round-trip tests.

## Consuming it from IChatClient — closing the loop

The reason this whole phase connects back to Phase 1: an MCP client's tools **are** `AIFunction`s, so they drop straight into the agent loop you already built.

```csharp
await using var mcp = await McpClientFactory.CreateAsync(
    new StdioClientTransport(new()
    {
        Command = "dotnet",
        Arguments = ["run", "--project", "src/AgentAcademy.McpServer"]
    }));

IList<McpClientTool> tools = await mcp.ListToolsAsync();   // each derives from AIFunction

var response = await chatClient.GetResponseAsync(
    "Which lesson covers reciprocal rank fusion?",
    new ChatOptions { Tools = [.. tools] });                 // identical to Phase 1
```

The `IChatClient` and its `ChatOptions.Tools` are exactly Phase 1, module 3. The model can't tell an MCP tool from a local one — and that indistinguishability is MCP's entire value proposition delivered in four lines. Your Phase 1 CLI agent could gain the whole ecosystem of existing MCP servers by adding this block.

## Shipping: stdio or HTTP, and safely

- **stdio** (the default throughout this module) ships as a console executable users run locally — package it as a `dotnet tool` or a self-contained binary. No network surface; the host's process isolation is your boundary.
- **HTTP** for a shared/remote server: host it in ASP.NET Core, swap `WithStdioServerTransport()` for `WithHttpTransport()`, and `app.MapMcp()`. Now the same tools serve many clients — and you own **auth, TLS, and rate limiting**, precisely the concerns of the security module ahead. A remote MCP server is a public endpoint: authenticate it, and never let untrusted tool output flow unfiltered into the model (prompt injection crosses the server boundary — the blast-radius thinking from Phase 1's safety lesson applies doubly).

The safety posture is the same one that's run through the whole course: tools gated by the host, side effects annotated, secrets server-side via config/env (never in the tool code or the repo), and the model never handed more authority than the task needs.

## Try it in code

1. Add a resource and a prompt to your server; attach the resource as context in a host and invoke the prompt as a slash command.
2. Write one unit test (call a tool method) and one integration test (`McpClientFactory` → `ListToolsAsync` → `CallToolAsync`).
3. Wire the server's tools into your Phase 1 CLI agent via `McpClientFactory` and let it answer a question using your tool — the moment MCP stops being abstract.
