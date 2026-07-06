---
slug: p3-m2-l1
title: "Scaffolding a C# MCP server"
minutes: 13
order: 1
objectives:
  - "Stand up a minimal stdio MCP server with the official ModelContextProtocol SDK and the Generic Host"
  - "Wire logging correctly for stdio — the mistake that sinks first servers"
  - "Understand what AddMcpServer / WithStdioServerTransport / WithToolsFromAssembly each do"
---

# Scaffolding a C# MCP server

Time to be on the *server* side of module 1's diagram. The official **`ModelContextProtocol`** C# SDK — maintained with Microsoft and built on the same `Microsoft.Extensions.*` foundation you used all through Phase 1 — turns a plain console app into an MCP server in about fifteen lines. If you can write a hosted service, you can write an MCP server.

## The whole server

Start a console app and add the packages: `ModelContextProtocol` and `Microsoft.Extensions.Hosting`. Then:

```csharp
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

// STDIO GOLDEN RULE: logs go to stderr. stdout is reserved for JSON-RPC.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services
    .AddMcpServer()                 // register the server + its dispatch
    .WithStdioServerTransport()     // speak JSON-RPC over stdin/stdout
    .WithToolsFromAssembly();       // discover [McpServerTool] methods by reflection

await builder.Build().RunAsync();
```

That's a complete, spec-compliant server. It has no tools yet (next lesson), but it will complete the `initialize` handshake, advertise a `tools` capability, and respond to `tools/list` with an empty catalog. Run it and it sits reading stdin — exactly what a host subprocess should do.

## Reading the three lines that matter

- **`AddMcpServer()`** registers the MCP server machinery into DI: the JSON-RPC dispatcher, capability tracking, and the lifecycle handling from module 1's lesson 3. You never hand-write `initialize`; this owns it.
- **`WithStdioServerTransport()`** binds that dispatcher to stdin/stdout. Swap this one call for `WithHttpTransport()` (lesson 3) and the *same tools* become a remote server — the transport is a wire-up detail, not something your tool code knows about. This is module 1's "same server, different cable," made literal.
- **`WithToolsFromAssembly()`** scans the assembly for classes marked `[McpServerToolType]` and registers their `[McpServerTool]` methods. Reflection at startup means adding a tool is adding a method — no registry to maintain, no switch statement to update. (There's also an explicit `WithTools<T>()` if you'd rather list them.)

Because it's the **Generic Host**, everything you know applies: `appsettings.json`, `IOptions<T>`, `ILogger<T>`, and full **dependency injection** into your tools — which the next lesson leans on hard. A tool that needs an `HttpClient` or your `AgentAcademyDbContext` just takes it as a constructor parameter, and the host provides it. This is why "build an MCP server" is, for a .NET developer, mostly "write a hosted service with attributes on the methods."

## The logging trap, one more time

Look again at the `LogToStandardErrorThreshold` line. On a stdio server, **stdout is the protocol channel.** The default console logger writes to stdout. Leave the default and your very first `_logger.LogInformation(...)` injects a non-JSON line into the stream, the client's parser chokes, and the connection dies with a baffling error. Routing all log levels to **stderr** (which the host captures separately for diagnostics) fixes it permanently. Every experienced MCP author has debugged this once; you get to skip it. This is the concrete payoff of lesson 3's golden rule.

## How you'll run and connect it

Two ways to exercise it, both worth doing:

- **Register it in a host** (Claude Desktop / Claude Code config) as a stdio server with the command `dotnet run --project path/to/Server` — the host launches your process and your tools appear in its tool list.
- **Connect from your own client code** with the SDK's `McpClientFactory` (lesson 3), which is how you'll wire the server's tools into an `IChatClient` agent loop — closing the circle back to Phase 1.

## Try it in code

1. Create the console app, add the two packages, paste the server above, and run it. Confirm it starts and *waits* (it's reading stdin).
2. Register it in Claude Code / Claude Desktop and verify it connects with zero tools — a clean handshake is the milestone.
3. Deliberately change the logger back to stdout, add a `LogInformation` at startup, and watch the connection break. Revert. You'll never make that mistake in anger now.
