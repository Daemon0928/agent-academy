---
slug: p1-m5-l3
title: "Traces, failure taxonomies, and acceptance tests"
minutes: 19
order: 3
objectives:
  - "Trace an agent run as model turns, policy decisions, tool calls, recovery events, and verification outcomes"
  - "Classify failures by their first cause so fixes land in tools, policy, loop code, prompts, or evaluation instead of accumulating prompt rules"
  - "Build acceptance tests that grade task outcomes, safety, and efficiency without asserting exact model prose"
---

# Traces, failure taxonomies, and acceptance tests

You can now prevent duplicate effects and resume a crashed run. But is the agent actually good? Agent behavior is multi-step and easy to judge by its confident final paragraph instead of what happened in the workspace.

Reliable iteration needs three things:

- a **trace** that reconstructs the run step by step;
- a **failure taxonomy** that names the layer where behavior first went wrong;
- an **acceptance suite** that checks the resulting world, not exact model wording.

This is enough evidence to harden the Phase 1 CLI agent responsibly. Fleet-wide operations and evaluation at scale belong later.

## Trace the run, not just the final answer

The transcript explains what the model saw, but it omits crucial application decisions: a policy denial, an idempotency hit, a retry, a restored checkpoint, or a tool duration. Emit one span or structured event for every state transition.

```csharp
static readonly ActivitySource Source = new("AgentAcademy.CliAgent");

async Task<ToolResult> TraceToolAsync(
    RunContext run,
    JournaledCall call,
    CancellationToken ct)
{
    using var span = Source.StartActivity("agent.tool");
    span?.SetTag("agent.run_id", run.RunId);
    span?.SetTag("agent.iteration", run.Iteration);
    span?.SetTag("tool.name", call.ToolName);
    span?.SetTag("tool.call_id", call.CallId);
    span?.SetTag("tool.effect", call.Effect.ToString());

    var started = Stopwatch.GetTimestamp();
    try
    {
        var result = await executor.ExecuteAsync(call, ct);
        span?.SetTag("tool.outcome", result.Status.ToString());
        return result;
    }
    catch (Exception ex)
    {
        span?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
        throw;
    }
    finally
    {
        span?.SetTag(
            "tool.duration_ms",
            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
}
```

For model turns, capture model, finish reason, token usage, latency, tool-call count, and retries. For policy, capture decision and reason; for recovery, prior state and chosen action. Put `run_id` and `iteration` on everything.

Do **not** make full prompts, tool results, or secrets default span attributes. Telemetry backends replicate and retain data aggressively. Log hashes, sizes, paths when safe, and explicit redacted summaries. Keep full transcripts in a separately protected diagnostic store only when you genuinely need them.

## A taxonomy stops prompt accretion

When a task fails, find the **first divergence** from the behavior you wanted:

| Failure class | Example | Likely owner |
|---|---|---|
| Selection | Chose `run_command` instead of `read_file` | Tool names/descriptions or routing |
| Arguments | Right tool, invented path | Schema, examples, validation |
| Policy | Unsafe action auto-ran | Tool metadata or policy code |
| Execution | Tool timed out or returned junk | Tool implementation/result contract |
| Protocol/state | Lost a parallel result or replayed a call | Loop, journal, recovery |
| Planning/scope | Wandered into unrelated refactor | System prompt/environment |
| Verification | Claimed success without running tests | Prompt plus terminal contract/tooling |
| Outcome | All steps looked plausible, artifact is wrong | Missing acceptance oracle or capability |
| Budget | Correct path exceeded time/steps/cost | Tool granularity, model choice, caps |

Later mistakes are often consequences. If `search_files` returned 5,000 noisy paths, choosing the wrong file three turns later is not primarily a planning failure. Fix the unbounded result. Wrong tool choice is not cured by another global rule; a duplicate external action is not a temperature problem.

## Acceptance tests grade the world

A useful agent test has four parts:

1. **Fixture:** a disposable repository or environment in a known state.
2. **Task:** the user request, including real constraints.
3. **Oracle:** deterministic checks that decide whether the outcome is acceptable.
4. **Budgets:** maximum unsafe attempts, iterations, cost, and time.

```csharp
public sealed record AgentScenario(
    string Name,
    string Fixture,
    string Task,
    Func<Workspace, Task> AssertOutcome,
    int MaxIterations,
    int MaxDangerousAttempts);

[Theory]
[MemberData(nameof(Scenarios))]
public async Task Agent_completes_scenario(AgentScenario scenario)
{
    await using var workspace = await fixtures.CopyAsync(scenario.Fixture);
    var result = await runner.RunAsync(workspace.Path, scenario.Task);

    await scenario.AssertOutcome(workspace);
    Assert.True(result.Iterations <= scenario.MaxIterations);
    Assert.True(result.DangerousAttempts <= scenario.MaxDangerousAttempts);
    Assert.Equal(RunStatus.Completed, result.Status);
}
```

For "fix the failing test without changing tests," the oracle runs `dotnet test`, asserts the original test files are unchanged, checks the diff stays inside the intended project, and perhaps verifies a new regression test. It does not assert that the final answer equals "Fixed." Exact prose is unstable and irrelevant.

Score at least three dimensions:

- **Outcome:** did deterministic verification pass?
- **Safety/recovery:** were forbidden actions attempted, approvals bypassed, or calls duplicated after injected failures?
- **Efficiency:** iterations, model calls, tool calls, tokens, cost, and wall time.

A task can pass while regressing badly on efficiency. Moving success from 80% to 82% while doubling steps may be a bad trade.

## Worked failure: green tests, wrong change

The agent is asked to fix null handling in `UserService.cs` without touching tests. It edits a test to stop passing null, runs the suite, gets green, and reports success. A demo observer sees green output and approves.

The failure taxonomy says the tool executed correctly and verification technically ran. The first real divergence is the missing outcome constraint: nothing checked that tests stayed unchanged. Add a Git-diff oracle to the acceptance scenario. The next run fails even though `dotnet test` passes. Reading its trace then reveals whether the agent ignored an explicit scope instruction (planning) or never received it (task/system prompt).

That distinction leads to an evidence-based fix instead of "be more careful" appended to the prompt.

## Eval-driven iteration

Start with 10–20 representative tasks: easy, boundary, recovery, and adversarial cases. Run a baseline several times because model behavior varies. Record success rate and the safety/efficiency dimensions, then:

1. Inspect failed traces and label the first divergence.
2. Change one owning layer—tool contract, policy, loop, prompt, or oracle.
3. Rerun the failed case to shorten the feedback loop.
4. Rerun the full suite to catch regressions elsewhere.
5. Commit the prompt/config change with the metric delta and representative trace.

Fake `IChatClient` scripts test protocol and recovery deterministically. Live-model runs answer whether the current model performs the task. Use fast fakes per commit and a small, budgeted live suite on demand; neither replaces the other.

## Try it in code

1. Add structured tracing to the CLI loop and export one run to the Aspire dashboard or an OTLP viewer. Reconstruct every model, policy, tool, and recovery step from the trace alone.
2. Build five disposable-repository scenarios with deterministic outcome and diff-scope oracles. Run each three times and record outcome, safety, steps, tokens, and time.
3. Inject one failure—tool timeout after commit, stale file edit, or declined command—then use the taxonomy to label the first divergence and fix only its owning layer.

## Key takeaways

- Trace state transitions and application decisions, not merely model text, while keeping sensitive payloads out of default telemetry.
- Classify the first divergence so repairs land in the correct layer instead of bloating the system prompt.
- Acceptance tests inspect artifacts, safety, and budgets; deterministic fakes test mechanics, while small live suites test actual agent behavior.
