---
slug: p1-m2-l2
title: "Stop conditions, guardrails and runaway agents"
minutes: 13
order: 2
objectives:
  - "Enumerate the ways an agent run can end — and the ways it can fail to end"
  - "Implement iteration caps, cost caps and timeouts as first-class loop code"
  - "Handle mid-run API errors (429, 529, truncation) without corrupting the message list"
---

# Stop conditions, guardrails and runaway agents

`while (true)` should have made you twitch. The natural exit — the model answers instead of calling tools — usually happens. This lesson is about the runs where it doesn't, because in production "usually" is a pager alert.

## How runs end well

The clean endings, by stop reason:

- **`end_turn`** — the model produced a final answer. Your exit condition.
- **A terminal tool** — many agents expose an explicit `submit_result` / `task_complete` tool; the loop exits when it's called. This beats parsing "I'm done!" out of prose, and it forces the model to deliver a *structured* final result (Phase 0 pays off again).

## How runs fail to end

**The retry spiral.** The agent tries a failing action, gets an error, tries the same thing again. Root cause is almost always an uninformative error result (module 1) — but even with good errors, models occasionally loop. Detection is cheap: hash the last few (tool, arguments) pairs and bail after N identical attempts, injecting a message like "you've tried this 3 times; stop and report what's blocking you."

**The wandering run.** No repetition, just... continuing. Step 25 of reorganizing files nobody asked it to touch. The fix is scope discipline in the system prompt *plus* hard caps in code.

**The truncated turn.** The response hit `max_tokens` mid-tool-call (`stop_reason: max_tokens`). The tool call is incomplete — don't execute it. Retry with a higher limit or handle it as a failure.

## The three caps every loop needs

```csharp
const int MaxIterations = 25;
const decimal MaxCost = 0.50m;
using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

for (int i = 0; i < MaxIterations; i++)
{
    var response = await client.GetResponseAsync(messages, options, cts.Token);
    totalCost += Price(response.Usage);
    if (totalCost > MaxCost)
        return Fail("cost budget exceeded", messages);
    // ... loop body ...
}
return Fail("iteration cap reached", messages);
```

- **Iteration cap:** pick ~2–3× the honest step count of your hardest expected task. A cap you hit regularly is a design smell — either raise it deliberately or fix the tools.
- **Cost cap:** compute from the usage block per response. This is the cap that protects you from the quadratic bill on runaway runs.
- **Wall-clock timeout:** a `CancellationToken` threaded through *everything*, including your tool executions — an agent stuck on a hung HTTP call isn't looping, it's frozen, and only the timeout notices. On cancellation, **stop cleanly between iterations**, never mid-tool-write.

On any cap: don't just throw. Return the transcript and a reason — a partial run's message list is your debugging evidence and possibly resumable state.

## Mid-run API failures

A 20-step run makes 20+ API calls; some will fail. Rules:

- **Retry with backoff** on `429` (rate limit) and `5xx`/`529` (overloaded): exponential + jitter, honor `retry-after`. Standard resilience — `Polly` if you like.
- **The message list is sacred.** Retry failures *before* appending anything. If you appended the assistant turn but crashed before executing tools, recovery must resume at "execute and respond to outstanding IDs" — half-processed turns violate the protocol (module 1) and poison the run. Design the loop body to be atomic per iteration: easiest is append assistant turn + tool results together, only after both exist.
- **Persist the transcript per iteration** if runs are long or valuable. A crashed process then resumes from the last complete iteration instead of burning the whole run's cost again — the message list is the *only* state you need to store (last lesson's point, now operational).

## Failure is an answer

Design your agent's contract so "I couldn't do it, here's why" is a legitimate structured outcome, distinct from both success and crash. The worst agents are the ones prompted to always succeed: they hallucinate completion instead of reporting blockage. A `task_complete` tool with a `status: success | blocked` field costs nothing and buys honest failure — and honest failure is what makes autonomous use safe.

## Try it in code

1. Take your module-1 loop and add all three caps plus a `task_complete(status, result)` terminal tool.
2. Sabotage a tool to always return the same error; verify your repetition detector fires and the agent reports blockage instead of spiraling.
3. Kill the process mid-run, then implement resume-from-transcript and finish the same run.
