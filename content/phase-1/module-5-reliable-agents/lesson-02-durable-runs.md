---
slug: p1-m5-l2
title: "Durable runs, checkpoints, and failure recovery"
minutes: 19
order: 2
objectives:
  - "Separate a protocol-valid conversation checkpoint from the execution journal needed to recover in-flight tool calls"
  - "Resume a run after process failure without repeating completed side effects or losing partial parallel results"
  - "Use explicit run states, leases, and optimistic versions to prevent two workers from advancing one run"
---

# Durable runs, checkpoints, and failure recovery

The Phase 1 loop kept state in a `List<ChatMessage>`. Saving it helps, but a crash can still land between a tool's side effect and the message recording its result.

Reliable recovery needs two related records:

1. **Conversation checkpoint:** the last provider-valid message sequence the model may continue from.
2. **Execution journal:** outstanding tool calls, approvals, attempts, idempotency keys, and results that may not yet form a valid next message.

After an assistant emits three calls, the conversation is incomplete until every result returns. Persist the calls **before** executing them without advancing the valid checkpoint.

## Give the run a real state machine

Do not infer lifecycle from whichever rows happen to exist. Store it explicitly:

```csharp
public enum RunStatus
{
    ReadyForModel,
    ExecutingTools,
    WaitingForApproval,
    CancelRequested,
    Cancelled,
    Completed,
    Blocked,
    Failed
}

public sealed record RunCheckpoint(
    string RunId,
    long Version,
    RunStatus Status,
    string ConversationJson,
    string? PendingAssistantMessageJson,
    DateTimeOffset UpdatedAt);

public sealed record JournaledCall(
    string RunId,
    string CallId,
    int Ordinal,
    string ToolName,
    string ArgumentsJson,
    Effect Effect,
    string IdempotencyKey,
    ToolCallStatus Status,
    string? ResultJson);
```

`ReadyForModel` ends at a valid boundary. `ExecutingTools` stores `PendingAssistantMessageJson` verbatim—including text, IDs and opaque blocks—plus calls, but forbids another model turn. `Ordinal` preserves order; `Effect` comes from the trusted registry, never model arguments. `WaitingForApproval` restores the same preview after restart.

Use `Version` for optimistic updates and a short lease to avoid duplicate workers. Neither replaces tool idempotency: a worker can lose its lease after changing the outside world.

## The durable iteration

One iteration now has deliberate commit points:

```csharp
async Task AdvanceAsync(string runId, CancellationToken ct)
{
    var run = await store.LoadAsync(runId, ct);

    if (run.Status == RunStatus.CancelRequested)
    {
        await store.ReconcileAndCancelAsync(run, ct);
        return;
    }

    if (run.Status is RunStatus.Cancelled
        or RunStatus.Completed
        or RunStatus.Blocked
        or RunStatus.Failed)
        return;

    if (run.Status == RunStatus.ReadyForModel)
    {
        var assistant = await model.GetResponseAsync(
            Deserialize(run.ConversationJson), options, ct);

        if (!assistant.HasToolCalls)
        {
            await store.CompleteAsync(run, assistant, ct);
            return;
        }

        // One DB transaction: persist assistant intent and every call
        // before any tool is allowed to run.
        run = await store.JournalAssistantTurnAsync(run, assistant, ct);
    }

    if (run.Status == RunStatus.WaitingForApproval)
        return;

    if (run.Status == RunStatus.ExecutingTools)
    {
        await RecoverAndExecuteCallsAsync(run, ct);
        await store.CommitToolResultsMessageAsync(run.RunId, ct);
    }
}
```

`JournalAssistantTurnAsync` atomically stores the full assistant message and calls while leaving the valid checkpoint unchanged. Calls advance through `Pending → Approved → Running → Completed/Blocked`.

Only after every call has a terminal result does `CommitToolResultsMessageAsync` append `PendingAssistantMessageJson` verbatim and build one combined tool-results message ordered by `Ordinal`. It then clears the pending message and returns the run to `ReadyForModel`. This preserves the parallel-call protocol from module 1 while still retaining partial progress.

## Recovery is reconciliation, not replay

On startup, scan non-terminal runs and resume by state:

- **ReadyForModel:** safe to ask the model for the next turn. The last checkpoint is valid.
- **WaitingForApproval:** restore the exact preview and wait. Approval is state, not a console prompt you can forget.
- **ExecutingTools with Pending calls:** apply policy, then execute using the journaled idempotency key.
- **Running with no result:** outcome is uncertain. Query the idempotency store or downstream system before retrying.
- **Some parallel calls Completed:** keep their stored results, execute only the remainder, then assemble all results in original call order.
- **CancelRequested:** schedule nothing new, request cancellation from running tools, reconcile every uncertain effect, and then persist `Cancelled`.
- **Cancelled:** terminal. Never restart it automatically; an explicit user resume creates a new run from a chosen valid checkpoint.
- **Blocked:** return the durable blocker to the user; do not wake it automatically because the process restarted.

Cancellation is durable intent: atomically set `CancelRequested`. Running tools receive cancellation, but recovery still reconciles anything that ignored it or committed first. Set `Cancelled` only when every outcome is known; keep the journal as audit evidence.

## Worked failure: crash between commit and transcript

The agent completes `edit_file` and `create_issue`, then dies before recording results. Reloading only the old transcript may request both again.

With the journal:

1. Both calls were stored before execution.
2. `edit_file` completed with the resulting file hash recorded.
3. `create_issue` timed out after the service accepted its idempotency key.
4. Recovery keeps the edit result, looks up the issue by key, and records its existing ID.
5. It constructs one tool-results message for both original call IDs.
6. Only then does it call the model again.

The transcript stays coherent, and the world changes once.

## How much durability is enough?

SQLite gives a CLI transactions and unique constraints. Multi-worker hosting needs shared storage and stronger leases, not a different state model.

Store only recovery data, set retention and keep secrets out of transcript and journal. Broader governance comes later.

## Try it in code

1. Persist `RunCheckpoint`, its full pending assistant message, and ordered `JournaledCall` rows in SQLite. Kill the process after journaling, after one parallel result, and after all results; verify each restart resumes at the correct state.
2. Start two workers against the same run and use the optimistic `Version` to prove only one can advance it.
3. Restart once with approval pending, then again while a fake tool is committing after cancellation; verify the preview is stable, the effect is reconciled, and cancellation stays terminal.

## Key takeaways

- A valid conversation checkpoint and an in-flight execution journal are different records; reliable agents need both.
- Persist intent before effects, reconcile uncertain outcomes with idempotency, and append tool results only when every call is accounted for.
- Explicit states—including durable cancellation—optimistic versions, and leases make recovery understandable instead of a pile of restart heuristics.
