---
slug: p1-m3-l2
title: "AIFunction and automatic function invocation"
minutes: 14
order: 2
objectives:
  - "Turn C# methods into tools with AIFunctionFactory and understand what reflection generates"
  - "Use UseFunctionInvocation to run the agent loop declaratively"
  - "Decide when automatic invocation is right and when you need the manual loop"
---

# AIFunction and automatic function invocation

You've hand-built the agent loop: define schemas, parse tool calls, dispatch, pair results by ID, repeat. MEAI can generate almost all of that from ordinary C# methods — as long as you remember (from experience, now) what it's doing underneath.

## From method to tool

`AIFunctionFactory.Create` reflects over a delegate and produces an `AIFunction` — name from the method, description from attributes, JSON Schema from the parameters:

```csharp
[Description("Get the current weather for a city.")]
static async Task<string> GetWeather(
    [Description("City name, e.g. 'Budapest'")] string city,
    [Description("Units: 'metric' or 'imperial'")] string units = "metric")
{
    var data = await weatherApi.FetchAsync(city, units);
    return $"temp: {data.Temp}°, sky: {data.Sky}";  // a prompt, not a payload (module 1!)
}

var options = new ChatOptions
{
    Tools = [AIFunctionFactory.Create(GetWeather)],
};
```

Everything module 1 taught about tool design applies through the attributes: `[Description]` on the method *is* the tool description; `[Description]` on parameters *are* the parameter docs; optional parameters with defaults become non-required schema fields. Skipping the descriptions doesn't fail — it just ships an undocumented tool, and you know exactly what that does to accuracy.

## The loop, as middleware

`AIFunction`s in `Tools` only *advertise* the tools. The loop that executes them comes from a decorator:

```csharp
IChatClient client = new OllamaApiClient(uri, model)
    .AsBuilder()
    .UseFunctionInvocation()   // wraps the client in the agent loop
    .Build();

var response = await client.GetResponseAsync("What's the weather in Budapest?", options);
// -> "It's 31° and clear in Budapest."  — tool was called, executed, folded in
```

`UseFunctionInvocation` wraps the inner client in a `FunctionInvokingChatClient` that does precisely your module-2 loop: call the model; if the response contains function calls, execute the matching `AIFunction`s (concurrent execution for parallel calls is supported), append the results, call again; return when a turn has no calls. It handles ID pairing, exception capture into error results, and has a configurable maximum iteration count — every concern you built by hand, now maintained by someone else.

The final `ChatResponse` contains the full sub-conversation (tool calls and results included), so your transcript-reading debugging habit still works.

## Automatic vs manual: an engineering decision

**Use automatic invocation when** the tools are safe to run unattended (read-only lookups, pure computations), you want the answer rather than the journey, and per-step control isn't needed. It collapses your entire module-1/module-2 apparatus into one builder line.

**Drop to the manual loop when you need:**

- **Approval gates** — a human confirms `delete_file` before execution. Automatic invocation runs tools as the model requests them; there's no "pause and ask" in the middle. (You can get partway with a custom `AIFunction` that itself prompts, but flow control belongs in your loop.)
- **Per-step streaming/progress UI** — "calling search_orders…" events between iterations.
- **Custom policies** — cost caps per run, repetition detection, resumable transcripts (module 2). The built-in loop has an iteration cap, but your richer guardrails live outside it.
- **Stateful routing** — choosing different tool subsets per iteration, or handing off between models mid-run.

A useful middle path: keep automatic invocation, but put the control inside the tools — budget checks, authorization, audit logging in the `AIFunction` implementations. AgentAcademy's grader-budget pattern (check `TryConsumeAsync` before spending an LLM call) is exactly this shape.

## Testing gets easier, not harder

Because the loop is a decorator over `IChatClient`, you can unit-test *your tools* directly (they're just methods), and integration-test *the loop behavior* by wrapping a `FakeChatClient` that scripts "call weather → then answer". No network, deterministic, fast — agent tests stop being scary.

## Try it in code

1. Rewrite your hand-built module-2 agent using `AIFunctionFactory` + `UseFunctionInvocation`; diff the line count.
2. Script a fake client that emits a function call, and assert your tool executed and the loop terminated.
3. Add a daily-budget check inside one `AIFunction` and verify the model receives your "budget exhausted" message as a tool result and reports it gracefully.
