---
slug: p1-m2-l1
title: "Anatomy of the agent loop"
minutes: 15
order: 1
objectives:
  - "Write the core agent loop from memory: call → execute tools → append → repeat"
  - "Explain why the whole conversation is resent every iteration and what that costs"
  - "Identify where the loop's intelligence actually lives (hint: not in the loop)"
---

# Anatomy of the agent loop

Strip away the frameworks and an "AI agent" is a chat model, some tools, and a **while loop**. This lesson is the conceptual center of the whole course; everything later (RAG, MCP, multi-agent, harnesses) is elaboration on these ~30 lines.

## The loop

```csharp
var messages = new List<ChatMessage> { new(ChatRole.User, task) };

while (true)
{
    var response = await client.GetResponseAsync(messages, options); // options carries the tools

    messages.Add(response.ToAssistantMessage());        // record what the model said/requested

    if (!response.HasToolCalls)
        return response.Text;                           // model chose to answer → done

    var results = await ExecuteAllAsync(response.ToolCalls);  // your code acts (Task.WhenAll, module 1)
    messages.Add(ToolResultsMessage(results));                 // ONE message, all results
}
```

That's an agent. Each iteration: the model looks at everything so far and decides — answer, or act again. The model plans; your loop executes and bookkeeps.

![The agent loop](/content/phase-1/module-2-agent-loop/diagrams/agent-loop.svg)

## Where the intelligence lives

Notice what the loop *doesn't* contain: no plan data structure, no task decomposition, no state machine. The **message list is the agent's entire working memory**, and the plan lives inside the model's own outputs — often literally, as text like "I'll first check the schema, then run the query." When people say agents are "just prompting", this is what they mean: the loop is trivial; behavior quality comes from the model, the tool design (module 1), and the system prompt.

This has a very practical debugging consequence: **to understand any agent bug, read the message list**. It is the complete state. There is nothing else.

## The quadratic bill

The conversation is resent on every iteration — stateless API, Phase 0. So iteration *n* pays for everything from iterations 1…n-1 again. Token cost across a run grows roughly **quadratically** with the number of steps: a 40-step agent run where each step adds ~2k tokens resends ~80k tokens by the end, per step.

Two mitigations you already know, one you'll learn later:

1. **Prompt caching** (Phase 0): appending to the end is prefix-friendly, so cached steps cost ~10%. This is why caching matters *most* for agents — it turns the quadratic bill into a nearly-linear one.
2. **Compact tool results** (module 1): every verbose result is re-paid on all later steps.
3. **Context compaction** (Phase 3): summarizing old turns when the window fills.

## What each iteration really looks at

The model has no memory of "last iteration" — it re-reads the whole message list fresh each time. This explains agent behaviors that otherwise seem mysterious:

- An agent "forgets" a constraint you gave 30 steps ago → it's mid-context now, victim of *lost in the middle* (Phase 0).
- An agent repeats a failed action → the error result it got was uninformative (module 1), and rereading it taught nothing.
- An agent works better when your tools echo key facts ("file saved as /src/Program.cs, 214 lines") → those facts persist in context where the model rereads them every step.

## Streaming and the loop

Users shouldn't stare at a spinner for a 12-step run. Real agent UIs stream two things: the model's text as it generates (SSE, exactly like AgentAcademy's tutor), and **progress events** between iterations — "calling search_orders…", "3 results". Structure your loop to emit an event per state change; you'll wire the UI in module 4.

## Try it in code

1. Write the loop above with one tool (`get_time`) against any provider, and log every message appended. Read the transcript top to bottom — internalize that the transcript *is* the agent.
2. Give it a two-step task ("what time is it in the zone where our Vienna office is?") and watch it chain calls without any planning code.
3. Log token usage per iteration on a 10-step run; plot input tokens against step number and see the growth — then enable caching and compare.
