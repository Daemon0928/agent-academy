---
slug: p1-m1-l3
title: "Parallel tool calls"
minutes: 12
order: 3
objectives:
  - "Explain when and why a model emits several tool calls in one turn"
  - "Return all results in a single message, correctly paired by ID"
  - "Decide when to execute tool calls concurrently in C# and when not to"
---

# Parallel tool calls

Ask "compare the weather in Budapest and Vienna" and a modern model won't do two round-trips — it emits **two tool-use blocks in one assistant turn**:

```text
assistant: [tool_use id=tu_1 get_weather {"city":"Budapest"}]
           [tool_use id=tu_2 get_weather {"city":"Vienna"}]
```

This is strictly better when the calls are independent: half the API round-trips, half the added latency, and (because the conversation is resent each round) fewer total tokens.

![Parallel tool calls: one turn, all results in one message](/content/phase-1/module-1-tool-calling/diagrams/parallel-calls.svg)

## The one rule everyone breaks

All results for one assistant turn go back in **one** user message, each tool result paired to its call ID:

```text
user: [tool_result for=tu_1 {"temp":31,"sky":"clear"}]
      [tool_result for=tu_2 {"temp":27,"sky":"rain"}]
```

The tempting-but-wrong alternative — send `tu_1`'s result, get a response, then send `tu_2`'s — breaks the protocol: the API requires every outstanding tool call answered before the model continues, and providers reject the incomplete message. The classic bug is a loop that processes calls one at a time and calls the API inside the inner loop. Process **all** calls, then respond once.

Failures follow the same rule. If `tu_2`'s execution threw, you still answer both IDs — one success, one error result (with a *good* error message, per last lesson). Never omit a result; never invent a result for an ID the model didn't ask about.

## Concurrency in C#: the natural fit

Independent tool calls are exactly what `Task.WhenAll` is for:

```csharp
ToolUseBlock[] calls = response.ToolCalls;

var tasks = calls.Select(c => ExecuteToolAsync(c));   // start all
var results = await Task.WhenAll(tasks);              // await together

messages.Add(BuildToolResultsMessage(calls, results)); // ONE message back
```

Wrap each execution so one failure doesn't take down the batch — catch inside `ExecuteToolAsync` and return an error-shaped result rather than letting `WhenAll` throw:

```csharp
async Task<ToolResult> ExecuteToolAsync(ToolUseBlock call)
{
    try     { return ToolResult.Ok(call.Id, await dispatch(call)); }
    catch (Exception ex) { return ToolResult.Error(call.Id, Describe(ex)); }
}
```

## When parallel is wrong

The model decides *what* to call; you decide *how* to run it. Reasons to execute sequentially (or reject) even when calls arrive together:

- **Write operations.** Two calls that both mutate state (transfer money, edit the same file) may not be safe concurrently — or at all. Serialize writes; better, design tools so a "turn" contains at most one write.
- **Rate limits and connection pools.** Ten parallel `search_web` calls may trip your downstream API's limits. A `SemaphoreSlim` throttle is usually enough.
- **Dependent calls the model got wrong.** Occasionally a model emits "create invoice" and "email invoice" together when the second needs the first's output. Good tool descriptions ("returns the invoiceId required by send_invoice_email") mostly prevent this; your executor should catch the leftover cases rather than execute garbage.

Note the flip side: models sometimes *under*-parallelize, doing one call per turn where five would batch. A line in the system prompt — "when multiple independent lookups are needed, call all tools in a single turn" — measurably improves it.

## Try it in code

1. Build the two-city weather example; log the assistant turn to see both tool-use blocks and IDs.
2. Break it on purpose: answer only one of the two IDs and observe the API error you get.
3. Add `Task.WhenAll` execution with a per-call try/catch, then make one city throw and verify the model gracefully reports the partial failure.
