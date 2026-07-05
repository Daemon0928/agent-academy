---
slug: p0-m2-l1
title: "Structured outputs: JSON you can actually parse"
minutes: 15
order: 1
objectives:
  - "Explain why 'please respond with JSON' fails in production and what schema-constrained output does differently"
  - "Distinguish prompt-based JSON, tool-call extraction, and native structured output modes"
  - "Design schemas that improve answer quality instead of degrading it"
---

# Structured outputs: JSON you can actually parse

Almost every real LLM feature ends with your code parsing the model's answer. A summarizer returns a string, fine — but a ticket classifier returns a category, a CV screener returns fields, an agent returns a decision. The moment code consumes the output, "mostly JSON" is a production incident.

## Why "respond with JSON" isn't enough

If you just ask for JSON in the prompt, a model will comply *most* of the time. The failure modes are predictable and you will meet all of them:

- **Markdown fences** — the reply is ` ```json {...} ``` ` and `JsonSerializer.Deserialize` throws on the backticks.
- **Prose wrappers** — "Sure! Here is the JSON you asked for:" before the object.
- **Schema drift** — a key renamed (`isCorrect` vs `correct`), an enum value invented, a number returned as a string.
- **Truncation** — the output hit `max_tokens` mid-object and the JSON never closes.

A 98% compliance rate sounds good until you run 10,000 classifications a day — that's 200 unparseable answers daily.

## The three levels of getting structure

**Level 1 — prompt + defensive parsing.** Instruct "respond with ONLY a JSON object, no markdown fences", then parse tolerantly: slice from the first `{` to the last `}` before deserializing, and treat failure as a real case (retry once, or mark the item unprocessed). This is cheap, works with every provider, and is exactly what AgentAcademy's own answer grader does. It is fine for low-stakes flows where an occasional `null` is acceptable.

**Level 2 — tool-call extraction.** Define a "tool" whose parameters are the schema you want, and tell the model to call it. Because providers validate tool arguments against the declared JSON Schema, you get well-formed arguments nearly always. Before native structured outputs existed, this was *the* production technique, and it still works everywhere tools do.

**Level 3 — native structured outputs.** Modern APIs accept a JSON Schema directly and **constrain decoding** so the model is physically unable to emit a token that would violate the schema. Malformed JSON becomes impossible — not unlikely, impossible. In .NET, `Microsoft.Extensions.AI` exposes this as a typed call:

```csharp
public record TicketTriage(string Category, int Severity, string Summary);

ChatResponse<TicketTriage> response = await chatClient.GetResponseAsync<TicketTriage>(
    $"Triage this support ticket:\n{ticketText}");

TicketTriage triage = response.Result;   // already deserialized and shape-valid
```

The library derives a JSON Schema from `TicketTriage`, sends it with the request, and deserializes the reply into your record. With a provider that supports native structured outputs it uses constrained decoding; otherwise it falls back to injecting the schema into the prompt — so your code stays the same across providers.

## Schema design is prompt engineering

A schema is not just a parsing aid — the model *reads* it. Property names, enum values and descriptions steer the answer:

- **Name fields for meaning.** `severity` with `"description": "1 = cosmetic, 5 = data loss"` outperforms a bare `int level`.
- **Use enums for closed sets.** `"category": {"enum": ["billing", "bug", "feature-request"]}` eliminates invented categories entirely.
- **Order fields to sequence the reasoning.** Models generate tokens in order. Putting `"reasoning": string` *before* `"verdict": boolean` lets the model think before it commits — the same trick as chain-of-thought, encoded in the schema. Verdict-first schemas measurably degrade accuracy.
- **Don't over-constrain.** Regex patterns on free-text fields and deeply nested unions make constrained decoding fight the model's fluency. Keep the shape as simple as the task allows.

## Validation still belongs to you

Structured output guarantees *syntax*, not *truth*. `{"severity": 5}` parses perfectly and can still be wrong. Production code validates semantics after parsing: ranges, cross-field consistency, and business rules. The schema moved the failure from "crash while parsing" to "wrong value in a valid shape" — a much easier class of bug, but still yours.

## Try it in code

1. Take any API you've built and add an endpoint that classifies free text into 4–5 enum categories using `GetResponseAsync<T>`.
2. Break it on purpose: remove the enum and compare how often the plain-`string` version invents categories.
3. Move a `reasoning` field from after to before the verdict field in a small eval set (20 inputs) and measure the accuracy difference yourself.
