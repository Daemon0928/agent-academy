---
slug: p1-m5-l1
title: "Authorization, idempotency, and side-effect policies"
minutes: 18
order: 1
objectives:
  - "Keep authorization and side-effect policy in deterministic code instead of delegating either decision to the model"
  - "Make retried tool calls idempotent so an uncertain response cannot duplicate a real-world action"
  - "Match approval, preview, and verification requirements to an action's blast radius"
---

# Authorization, idempotency, and side-effect policies

Your CLI agent can now read files, edit them, and run shell commands. That makes it useful. It also means a sentence sampled by a model can become a real side effect on your machine. The next step is not a stronger system prompt; it is a deterministic boundary between what the model **proposes** and what your application **permits**.

Three ideas do most of the work:

- **Authorization:** may this user, in this run, use this capability on this resource?
- **Side-effect policy:** may it run automatically, must a human approve it, or is it forbidden?
- **Idempotency:** if the same approved action is delivered twice, does the outside world change once or twice?

They solve different failures. Approval without authorization lets the wrong user ask for a dangerous action. Authorization without idempotency lets a retry duplicate it. Idempotency without policy makes a terrible action reliably happen once.

## The model proposes; policy disposes

Never ask the model, "Is this command safe?" The same untrusted text that influenced the command would influence its safety judgment. Put the decision in code over normalized facts:

```csharp
public enum Effect
{
    ReadOnly,
    ReversibleWrite,
    IrreversibleWrite
}

public sealed record ToolIntent(
    string RunId,
    string CallId,
    string Tool,
    string Resource,
    Effect Effect);

public sealed record Actor(
    string UserId,
    IReadOnlySet<string> Permissions);

public sealed record PolicyDecision(
    bool Allowed,
    bool RequiresApproval,
    string Reason);

static PolicyDecision Decide(Actor actor, ToolIntent intent)
{
    if (!actor.Permissions.Contains("tool:" + intent.Tool))
        return new(false, false, "Actor is not authorized for this tool.");

    return intent.Effect switch
    {
        Effect.ReadOnly          => new(true, false, "Read-only operation."),
        Effect.ReversibleWrite   => new(true, true,  "Write requires approval."),
        Effect.IrreversibleWrite => new(false, false, "Irreversible operation is disabled."),
        _                        => new(false, false, "Unknown effect class.")
    };
}
```

The model may supply arguments, but it must not supply its own `Effect` classification. Your tool registry owns that metadata. A tool named `run_command` may need a second deterministic classifier because its argument contains another language; as the previous module established, parse compound commands and fail closed on anything unknown.

Authorization should also be resource-aware. "Can run `edit_file`" is too broad if the actor may edit `docs/` but not `.github/workflows/`. Resolve and canonicalize the path first, then authorize the resolved resource. For a hosted agent, the same rule becomes tenant, repository, branch, and environment checks. The vocabulary grows; the boundary does not change.

## Shape side effects before approving them

A binary allow/deny gate throws away useful distinctions. A practical policy has at least four outcomes:

| Action | Default treatment | Example |
|---|---|---|
| Pure/read-only | Auto-run | Read a file, inspect `git diff` |
| Reversible local write | Run or approve by session policy | Edit a tracked file |
| External or consequential write | Preview, then explicit approval | Create an issue, send email |
| Destructive/irreversible | Deny or require a separate privileged workflow | Delete production data |

Prefer **preview → commit** tools for consequential work. `preview_email` returns recipients, subject, and body but sends nothing. A separate `send_email` accepts the preview ID after approval. The human reviews the actual artifact, not a vague prompt saying "the agent wants to send an email."

For mutable resources, include a precondition such as an expected file hash, row version, or Git commit. Approval was based on a particular state; if that state changed before execution, fail and ask for a fresh preview. This closes the time-of-check/time-of-use gap where a once-safe action changes underneath the approval.

## Idempotency: make "did it happen?" answerable

Networks fail at the worst moment: after the server committed the action but before your client received the response. A timeout therefore means **unknown**, not "nothing happened." Blind retry turns unknown into duplicate.

Give every logical side effect a stable idempotency key. For an agent tool call, `runId + callId` is a useful starting point because replaying the same persisted call produces the same key. Store the key with a fingerprint of the normalized arguments and the result:

```csharp
public async Task<ToolResult> ExecuteOnceAsync(
    ToolIntent intent,
    string argumentFingerprint,
    Func<CancellationToken, Task<ToolResult>> execute,
    CancellationToken ct)
{
    var key = string.Concat(intent.RunId, ":", intent.CallId);
    var prior = await operations.FindAsync(key, ct);

    if (prior is not null)
    {
        if (prior.ArgumentFingerprint != argumentFingerprint)
            throw new InvalidOperationException(
                "Idempotency key was reused with different arguments.");

        if (prior.Status == OperationStatus.Completed)
            return prior.Result;

        throw new OutcomeUnknownException(key); // reconcile; do not replay blind
    }

    await operations.RecordStartedAsync(key, argumentFingerprint, ct);
    var result = await execute(ct);
    await operations.RecordCompletedAsync(key, result, ct);
    return result;
}
```

The database needs a unique constraint on the key; an in-memory dictionary does not protect two processes racing. When the downstream API supports an idempotency header, pass the same key through—that is the strongest design because the system performing the effect deduplicates it atomically.

If the downstream system does **not** support idempotency, you need reconciliation. Before retrying `create_issue`, search for the marker or external ID stored with the original attempt. Some operations cannot be made safely retryable at all. Surface them as "status unknown; human review required" instead of pretending another call is harmless.

Authorize before returning a cached idempotent result, and scope operation records to the actor and resource. Otherwise the deduplication table becomes a side channel through which an unauthorized caller can learn another user's result.

## Worked failure: the duplicated release announcement

An agent calls `publish_release("1.4.0")`. The service publishes successfully, but the HTTP response is lost. The loop sees a timeout, retries, and publishes the same announcement again. The model did nothing irrational; your tool contract made "retry" the only recovery it had.

The hardened path is:

1. Policy classifies publishing as an external write and requires a preview plus approval.
2. The approved call carries one stable idempotency key.
3. The publishing service records that key in the same transaction as the announcement.
4. A retry returns the original announcement ID instead of publishing again.
5. If status remains unknowable, the tool returns `blocked: outcome_unknown` and the agent stops honestly.

The tradeoff is machinery: policy metadata, an operation table, and more explicit tool states. Spend it on actions whose duplication or unauthorized execution matters. A token counter does not need a deduplication ledger; a payment, deployment, message, or account change does.

## Try it in code

1. Add `Effect` and required permission metadata to every tool in your CLI agent. Generate a startup report and fail if any tool has no declared policy.
2. Wrap one fake external-write tool in an SQLite-backed idempotency store. Simulate "committed, then timed out" and prove the retry returns the first result.
3. Split a consequential tool into preview and commit. Change the target between approval and execution, then verify the precondition rejects the stale approval.

## Key takeaways

- Models propose actions; deterministic application code authorizes, classifies, and gates them.
- A timeout after a side effect means "unknown." Stable idempotency keys and reconciliation prevent blind duplication.
- Match friction to blast radius: auto-run reads, preview consequential writes, and fail closed when policy or outcome is uncertain.
