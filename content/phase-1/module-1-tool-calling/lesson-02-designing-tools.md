---
slug: p1-m1-l2
title: "Designing tools a model can actually use"
minutes: 14
order: 2
objectives:
  - "Write tool names and descriptions that function as the model's only documentation"
  - "Choose the right granularity: task-shaped tools over API-shaped tools"
  - "Design tool results (including errors) as prompts, not as raw payloads"
---

# Designing tools a model can actually use

The model chooses and fills tools using exactly three things: the **name**, the **description**, and the **parameter schema**. Tool design is therefore a writing task with an unusual audience — and it's the highest-leverage skill in agent building. The same agent loop with well-designed tools versus sloppy ones is the difference between "it just works" and "it flails".

## Names and descriptions are the documentation

Rules that consistently pay off:

- **Name by intent, verb-first:** `search_customer_orders`, not `ordersApiV2Query`. The model maps user intent to tool names; make the mapping obvious.
- **Describe when to use it, not just what it does:** "Search the customer's order history. Use when the user asks about a past or current order. Not for product catalog questions — use `search_products` for those." Cross-references between overlapping tools dramatically cut wrong-tool calls.
- **Document every parameter** with a description and an example: `"orderId": "The order identifier, e.g. ORD-2941"`. Examples in descriptions are the cheapest accuracy win in tool design.
- **State units, formats and defaults.** "dates in ISO 8601", "amounts in HUF, integer fillér not supported". Every ambiguity you leave open, the model will eventually resolve wrong.

If a competent new hire couldn't use your tool correctly from its description alone, neither can the model.

## Granularity: task-shaped beats API-shaped

The classic mistake is exposing your internal service layer one method at a time: `getCustomer`, `getCustomerOrders`, `getOrderLines`, `getShipment`, `getShipmentEvents`. Now answering "where's my order?" requires the model to orchestrate five calls in the right order — five chances to misfire, five round-trips of latency and tokens.

Design tools around **what the agent needs to accomplish**, and do the orchestration in C#:

```csharp
// One task-shaped tool that internally hits three services
[Description("Get everything about an order: status, items, shipment history, ETA.")]
public async Task<OrderOverview> GetOrderOverview(string orderId) { ... }
```

Heuristics:

- One user intent that always requires tools A→B→C in sequence? Wrap them into one tool.
- A tool nobody's prompt could describe without the word "then"? Split it.
- **Fewer, broader tools beat many narrow ones** — model accuracy degrades noticeably as the tool count grows; ~5–15 well-separated tools is a comfortable zone, and beyond that you should route between tool *subsets* per request.

## Results are prompts too

Whatever the tool returns lands in the context and the model must read it. Design the return value like you'd design a briefing, not like a DB dump:

- **Trim to what the task needs.** Returning 40 fields when 6 matter wastes tokens and buries the signal. (Phase 0, lever 1.)
- **Prefer flat, labeled text or compact JSON.** `"status: shipped, eta: 2026-07-08"` reads better than four levels of nesting.
- **Paginate and cap.** A search tool must never be able to return 10 MB. Return the top N with a `totalCount` and let the model ask for more.

**Error messages deserve the most care** — they're the tool's way of teaching the model mid-conversation:

```text
Bad:   "Exception: Sequence contains no elements"
Good:  "No order found with ID 'ORD 2941'. Order IDs have no spaces —
        did you mean 'ORD-2941'? Use search_customer_orders to find IDs."
```

A good error tells the model what went wrong, why, and what to try instead. Agents recover from good errors on the next step; bad errors send them into retry spirals.

## Schemas: strict where it counts

Reuse the Phase 0 schema-design rules: enums for closed sets, descriptions on every property, no gratuitous nesting. Mark truly-required parameters `required` and give everything else sensible server-side defaults — every optional decision you take away from the model is one it can't get wrong.

## Try it in code

1. Take a real service class from one of your projects and write tool definitions for it twice: once mirroring the methods 1:1, once task-shaped. Count how many calls each needs for a realistic user question.
2. Write the "good" error message for the three most likely failures of your main tool.
3. Give a model two deliberately overlapping tools with and without "use X instead for…" cross-references in the descriptions, and measure the wrong-tool rate over 10 varied questions.
