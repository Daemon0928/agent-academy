---
slug: p1-m1-l1
title: "What tool calling actually is"
minutes: 14
order: 1
objectives:
  - "Explain the tool-calling contract: the model only ever emits a structured request; your code executes it"
  - "Trace a full tool round-trip through the message list, including IDs"
  - "Recognize that tool definitions live in the prompt and cost tokens"
---

# What tool calling actually is

A language model cannot call an API, read a file, or query a database. It emits tokens. **Tool calling** (also *function calling*) is a training-time trick plus a wire protocol that lets those tokens *request* actions which **your code** then performs. Get this straight once and half the magic evaporates — usefully.

## The contract

You send, alongside your messages, a list of **tool definitions** — each a name, a description, and a JSON Schema for its parameters:

```json
{
  "name": "get_order_status",
  "description": "Look up the current status of a customer order by its ID.",
  "input_schema": {
    "type": "object",
    "properties": { "orderId": { "type": "string", "description": "e.g. ORD-2941" } },
    "required": ["orderId"]
  }
}
```

The model, trained to recognize when a tool would help, may respond not with prose but with a **tool-use block**: "call `get_order_status` with `{"orderId": "ORD-2941"}`", tagged with a unique ID. The API response then has a stop reason like `tool_use` instead of a normal end-of-turn.

Then — nothing happens. The model is done; it produced tokens and stopped. **Your code** decides whether to honor the request, runs the actual C# method, and sends the result back as a new message:

```text
user:      "Where is my order ORD-2941?"
assistant: [tool_use id=tu_1  get_order_status {"orderId":"ORD-2941"}]
user:      [tool_result for=tu_1  {"status":"shipped","eta":"2026-07-08"}]
assistant: "Your order shipped and should arrive by July 8."
```

Three things to internalize:

1. **The tool result travels in a `user`-role message.** From the model's perspective, tool output is *incoming information*, like anything else the outside world tells it — and, importantly, it's **untrusted data** (remember the instructions-vs-data rule from Phase 0).
2. **IDs bind results to calls.** Every tool-use block has an ID and every result must reference it. Lose the pairing and the request is rejected.
3. **The model never sees your implementation.** Only name, description and schema. Those three strings *are* your API documentation for the model — which is why writing them well is next lesson's whole topic.

## Tool definitions are prompt content

Definitions are serialized into the prompt on **every request**. Consequences you can now predict from Phase 0:

- **They cost input tokens** — 30 verbose tools can be thousands of tokens per request, forever.
- **They're cacheable** — keep the list stable and ordered, and caching makes them nearly free.
- **They compete for attention.** A model choosing among 50 near-identical tools misfires more than one choosing among 8 distinct ones.

## Forcing and forbidding tools

The API gives you a `tool_choice` control: **auto** (model decides — the default), **any/required** (must call some tool), a **specific tool** (must call this one), or **none**. Forcing a specific tool turns tool calling into the Level-2 structured extraction you met in Phase 0 — schema-validated arguments, guaranteed. Agents almost always run on `auto`; extraction pipelines force the tool.

## It's still just sampling

The model *generates* the tool call token-by-token like any text, which means everything from Phase 0 applies: arguments can be subtly wrong (`"ORD 2941"` with a space), a hallucinated-but-plausible order ID can appear if the user never gave one, and low temperature helps precision. Providers validate the call against your schema — structure is enforced — but **semantic** validation (does this order exist? is this user allowed to see it?) is your code's job, exactly like any other untrusted input to an endpoint.

## Try it in code

1. With raw HTTP or any SDK, send a request with the `get_order_status` tool and the question above; inspect the raw tool-use block and its ID.
2. Return a fake result and confirm the model folds it into a natural answer.
3. Ask an unrelated question ("what's 2+2?") and confirm the model answers without calling the tool — then set `tool_choice` to force it, and watch it call the tool anyway with invented arguments. That's a lesson about forcing.
