---
slug: p3-m4-security-l1
title: "Capability scoping, authentication, and trust boundaries"
minutes: 18
order: 1
objectives:
  - "Map the identities and trust boundaries in a local or remote MCP connection"
  - "Scope tools, credentials, files, and network access to the smallest capability a task needs"
  - "Enforce authentication and authorization in the server instead of treating the model or tool metadata as a security principal"
---

# Capability scoping, authentication, and trust boundaries

MCP makes tools portable, not safe. A server can let a model read files, query customer data, create tickets, or deploy code. The protocol carries requests; **host and server decide their authority**. Security starts by drawing it precisely.

## Draw the system before writing policy

An MCP interaction usually crosses more boundaries than its diagram suggests:

1. A **user** asks a host to do something.
2. The **host** sends selected context and tool definitions to a model provider.
3. The **model** proposes a tool call; it does not execute one.
4. An MCP **client** in the host sends that call to a server.
5. The **server** touches a downstream system: a filesystem, database, SaaS API, or deployment platform.

Each arrow changes identity, data, or authority. Ask: *Who calls? What crosses? What may the receiver do? What evidence remains?* “It runs locally” is not an answer. A stdio server may inherit the OS account, environment, and home directory. Remote HTTP adds network and multi-user concerns; a local subprocess with ambient authority can be equally damaging.

The model is absent from the identity chain. It cannot prove an administrator or approval; those claims are generated text. The model proposes; deterministic code authenticates, authorizes, and executes.

## Capabilities are narrower than connectivity

A connection says *where* a host can reach. A capability says *what* it can do there. Grant capabilities at several layers:

- Expose only the tools required for this workflow, not every tool a server implements.
- Split read and write operations so `repo:read` does not quietly imply `repo:write`.
- Restrict filesystem tools to explicit roots and network tools to named destinations.
- Give downstream credentials only the scopes the server needs, with short lifetimes where possible.
- Separate tenants and users; never use one shared cache or conversation to carry another user's authority.

Read-only and destructive annotations help choose policy, but they are **server claims, not enforcement**. A server can mislabel a deleting tool. The host treats unknown tools conservatively, and the server authorizes every operation even after a host check, preventing bypass through another client.

Prefer capability-shaped APIs. `ReadFile(relativePath)` over a configured workspace is safer than `ReadAnyPath(path)`; `PostComment(issueId, text)` is safer than generic HTTP. Narrow contracts improve tool selection and remove classes of misuse.

## Enforce a scoped session in C#

Do not let tool methods reach directly for process-wide credentials or arbitrary paths. On HTTP, identity must come from transport authentication for the **current invocation**. The C# SDK injects a `ClaimsPrincipal` as a special parameter (it is not exposed in the tool schema), while a server-owned store maps that subject to a root and scopes:

```csharp
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

public sealed record WorkspaceGrant(
    string WorkspaceRoot, IReadOnlySet<string> Scopes);

public interface IWorkspaceGrantStore
{
    Task<WorkspaceGrant> GetForSubjectAsync(
        ClaimsPrincipal subject, CancellationToken ct);
}

public sealed class WorkspacePolicy(IWorkspaceGrantStore grants)
{
    public async Task<string> ResolveReadAsync(
        ClaimsPrincipal subject, string relativePath, CancellationToken ct)
    {
        if (subject.Identity?.IsAuthenticated != true)
            throw new UnauthorizedAccessException("Authentication required.");

        var grant = await grants.GetForSubjectAsync(subject, ct);
        if (!grant.Scopes.Contains("repo:read"))
            throw new UnauthorizedAccessException("Missing repo:read scope.");

        var root = Path.GetFullPath(grant.WorkspaceRoot);
        var candidate = Path.GetFullPath(Path.Combine(root, relativePath));
        var fromRoot = Path.GetRelativePath(root, candidate);

        if (Path.IsPathRooted(fromRoot) || fromRoot == ".." ||
            fromRoot.StartsWith($"..{Path.DirectorySeparatorChar}"))
            throw new UnauthorizedAccessException("Path leaves the workspace.");

        return candidate;
    }
}

[McpServerToolType]
public sealed class RepoTools(WorkspacePolicy policy)
{
    [McpServerTool, Description("Reads a UTF-8 text file inside the approved workspace.")]
    [Authorize(Policy = "RepoRead")]
    public async Task<string> ReadText(
        [Description("Path relative to the approved workspace root.")] string relativePath,
        ClaimsPrincipal subject,
        CancellationToken ct)
    {
        var path = await policy.ResolveReadAsync(subject, relativePath, ct);
        return await File.ReadAllTextAsync(path, ct);
    }
}
```

Register `WorkspacePolicy` as scoped, configure ASP.NET Core authentication, and call `.AddAuthorizationFilters()` to hide and reject unauthorized tools. Never cache a request principal in a singleton. The grant store keys from validated claims; roots and scopes stay server-side.

This is not a complete sandbox: symbolic links, case rules, sizes, types, and races still need handling. Production can replace direct access with a sandboxed service. For stdio there is no bearer-authenticated remote user: derive a per-session grant from immutable launch configuration and the constrained OS identity, never tool arguments.

## Authenticate the transport; authorize the action

For a local stdio server, the host controls process launch. Pin the executable or package you intend to run, pass an explicit workspace root, clear unnecessary environment variables, and run under a constrained operating-system identity or container when the tools are powerful. Do not assume a command found first on `PATH` is the server you reviewed.

For HTTP, use TLS and a standard authentication scheme. Validate token signature, issuer, audience, expiry, and the subject or client identity. The inbound MCP access token must be audience-bound to this MCP server. Then map authenticated claims to server-owned policies such as `repo:read` or `tickets:comment`. Authentication answers *who connected*; authorization answers *whether this identity may perform this exact call on this exact resource*. You need both.

Avoid the **confused deputy**: a server with a powerful service credential must not perform an action merely because any authenticated host asked. Bind calls to a tenant and resource and re-check ownership. An MCP server **must never pass through the access token it received from its client to a downstream API**. When it calls that API, the server acts as a separate OAuth client and obtains a separate token minted for that downstream audience and narrow operation. Secrets remain server-side; return data, not credentials, to the model.

## Exercise: design the capability envelope

You are connecting a coding host to a repository server and an issue-tracker server. The task is “read issue 418, inspect the repository, and propose a patch.” Write the exact capability set for the first run. A strong answer includes issue read, repository read limited to one root, and no write, shell, network, or issue-comment capability. Then extend the task to “apply the patch and post a summary”: identify which two new capabilities appear, where approval belongs, and which credential each server receives. Finally, try to express the same policy with one generic filesystem tool and one generic HTTP tool; the difficulty is evidence that those contracts are too broad.

## Key takeaways

- The host is a policy-enforcement boundary, the server is another, and the model is never an authenticated principal.
- Scope tool catalogs, parameters, files, network destinations, and downstream credentials independently; least privilege is a stack, not one checkbox.
- Authenticate connections and authorize every sensitive operation at the server, even when the host also gates it.
- Prefer narrow capability-shaped tools and trusted session configuration over ambient process authority and model-supplied boundaries.
