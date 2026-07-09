---
slug: p3-m4-security-l3
title: "Approvals, audit logs, and defensive host/server design"
minutes: 20
order: 3
objectives:
  - "Design approvals that bind informed user consent to one concrete tool call instead of granting vague standing permission"
  - "Capture a useful, privacy-aware audit trail across host, MCP server, and downstream system"
  - "Apply defense in depth to hosts and servers so validation, isolation, recovery, and policy remain effective when the model is wrong"
---

# Approvals, audit logs, and defensive host/server design

Least privilege limits what an agent *can* attempt; injection defenses reduce why it might attempt the wrong thing. Some actions still need a human decision. A useful approval shows the exact effect and authorizes only what the user saw.

## Classify risk before asking

Approval policy follows capability, data, and destination — never model confidence. A practical ladder is:

- **Low risk:** bounded reads of non-sensitive data inside an explicitly selected workspace. These can often run automatically and remain audited.
- **Elevated:** sensitive reads or reversible internal writes, such as updating a draft ticket. Policy may require approval depending on source and scope.
- **High risk:** external communication, production changes, permission changes, purchases, deletion, or disclosure of sensitive data. Require explicit, just-in-time approval and stronger authorization.
- **Prohibited:** operations outside the configured tenant, root, destination allowlist, or organizational policy. Approval cannot make these valid.

Do not ask a user to approve `/etc/shadow` if a tool is meant for one repository; reject it. Approval operates only inside an already valid capability envelope.

## Bind consent to a concrete call

Name the server, tool, target, effect, data leaving the boundary, and reversibility; show a diff or payload where possible. “Allow GitHub?” is too broad. “Post this comment to issue 418 in `acme/payments`?” is answerable.

After approval, the host must prevent bait-and-switch and replay. Bind the decision to the call's server identity, tool name, authenticated subject, canonical arguments, and a short expiry. Keep grants in a trusted store; if a ticket crosses a process boundary, authenticate its complete payload:

```csharp
using System.Text.Json;

public sealed record ProposedToolCall(
    Guid Id,
    string Subject,
    string ServerId,
    string ToolName,
    JsonElement Arguments);

public sealed record ApprovalGrant(
    Guid TicketId,
    Guid CallId,
    string Subject,
    string ServerId,
    string ToolName,
    string CanonicalArguments,
    DateTimeOffset ExpiresAt);

public sealed record ApprovalTicket(ApprovalGrant Grant, string Mac);

public interface ICanonicalJson
{
    string Serialize(JsonElement value); // e.g. RFC 8785
}

public interface IApprovalAuthenticator
{
    string Sign(ApprovalGrant grant);
    bool Verify(ApprovalTicket ticket);
}

public interface IApprovalStore
{
    Task SaveAsync(ApprovalGrant grant, CancellationToken ct);
    Task<bool> TryConsumeAsync(Guid ticketId, CancellationToken ct);
}

public sealed class ApprovalGate(
    IApprovalStore store,
    ICanonicalJson canonical,
    IApprovalAuthenticator authenticator)
{
    public async Task<ApprovalTicket> IssueAsync(
        ProposedToolCall call, DateTimeOffset expiresAt, CancellationToken ct)
    {
        var grant = new ApprovalGrant(
            Guid.NewGuid(), call.Id, call.Subject, call.ServerId, call.ToolName,
            canonical.Serialize(call.Arguments), expiresAt);

        await store.SaveAsync(grant, ct);
        return new ApprovalTicket(grant, authenticator.Sign(grant));
    }

    public async Task<bool> TryConsumeAsync(
        ApprovalTicket ticket, ProposedToolCall call, CancellationToken ct)
    {
        var grant = ticket.Grant;
        if (!authenticator.Verify(ticket) || grant.ExpiresAt <= DateTimeOffset.UtcNow ||
            grant.CallId != call.Id || grant.Subject != call.Subject ||
            grant.ServerId != call.ServerId || grant.ToolName != call.ToolName ||
            grant.CanonicalArguments != canonical.Serialize(call.Arguments))
            return false;

        return await store.TryConsumeAsync(grant.TicketId, ct); // atomic
    }
}
```

`ICanonicalJson` uses one documented representation (for example RFC 8785), and the UI displays that logical payload. `IApprovalAuthenticator` canonicalizes the full grant and signs it with a host-held HMAC key (or asymmetric signature), verifying in constant time. `TryConsumeAsync` is one conditional database update from `ConsumedAt IS NULL`, succeeding once. A copied ticket then fails, while changing arguments, expiry, or identity breaks authentication or matching. “Always allow” belongs only in an explicit, revocable policy.

Ask immediately before the side effect, after the agent can show the real action. For a batch, show the bounded set or approve each high-risk item; never ask at session start for hypothetical authority.

## Build an audit trail that answers questions

Give one correlation ID to the host proposal, MCP request, server operation, and downstream API call. Record:

- timestamp, authenticated subject, tenant, and session;
- host, server identity/version, transport, and tool name/schema version;
- a redacted argument summary, target resource, and risk classification;
- provenance relevant to policy, such as whether external content influenced the call;
- approval result, approver, policy rule, approval fingerprint, and expiry;
- outcome, duration, cancellation, downstream request ID, and error category.

Do **not** turn the audit store into a second breach. Exclude tokens, secrets, sensitive documents, and raw model context. Store hashes, stable identifiers, and redacted summaries. Log observable inputs, policy decisions, calls, and effects — not model chain-of-thought.

In .NET, use structured `ILogger` properties and an `ActivitySource` so OpenTelemetry can connect traces across HTTP and server boundaries:

```csharp
using var scope = logger.BeginScope(new Dictionary<string, object>
{
    ["CallId"] = call.Id,
    ["Subject"] = call.Subject,
    ["ServerId"] = call.ServerId,
    ["Tool"] = call.ToolName
});

logger.LogInformation(
    "Tool call approved for {Target}; approval fingerprint {ApprovalFingerprint}",
    redactedTarget,
    ticket.Mac);
```

Restrict audit access, define retention, monitor for gaps, and send high-value logs to storage the server cannot rewrite. Alert on denied calls, catalog changes, unusual destinations, and volume spikes.

## Defensive servers: assume every caller can be wrong

Server code owns the side effect and must defend itself independently:

- Validate schemas, lengths, enums, tenant ownership, and business invariants. Canonicalize paths and identifiers before authorization.
- Make writes idempotent with request keys where possible; use transactions and optimistic concurrency so retries do not duplicate or overwrite work.
- Offer `dryRun` or a separate preview operation that returns the exact diff, then bind execution to that version or hash.
- Enforce timeouts, cancellation, rate limits, output-size limits, and concurrency bounds.
- Keep credentials in a vault or server configuration and scope them to the downstream operation.
- Return compact errors without stack traces, connection strings, internal paths, or secret-bearing payloads.

Tool annotations and host approval never replace these checks. The server may be called by another host, an older policy, or a compromised client.

## Defensive hosts: contain servers and composition

Hosts should pin server identity/version and require renewed consent when capabilities materially change. Run local servers with restricted roots, a minimal environment, resource limits, and egress policy. Separate sessions and caches by user and tenant.

At runtime, enforce source-to-sink rules, validate calls, cap results, and honor cancellation. Provide a capability kill switch; on abuse, revoke tokens, stop sessions, and preserve evidence.

## Exercise: make a deployment tool reviewable

Design `deploy_release(environment, artifactId)` for staging and production. Preview the artifact digest, environment, changed services, and rollback reference. Define automatic versus approved calls, ticket-bound fields, and execution revalidation. Write audit events for a successful deploy and a rejection after the artifact changed, retaining evidence without secrets.

## Key takeaways

- Ask for approval only after resolving a concrete effect, and bind consent to immutable call details with a short, one-shot lifetime.
- Policy can prohibit an action outright; human confirmation does not expand the server's capability or authorization boundary.
- Audit observable identities, provenance, policy decisions, calls, and effects with correlation IDs — while keeping secrets and raw sensitive context out of logs.
- Hosts contain composition and untrusted servers; servers enforce invariants and side-effect safety. Secure MCP requires both layers to hold.
