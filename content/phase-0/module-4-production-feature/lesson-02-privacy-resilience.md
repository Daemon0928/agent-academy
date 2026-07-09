---
slug: p0-m4-l2-privacy-resilience
title: "Protect the data and design the failure path"
minutes: 18
order: 2
objectives:
  - "Map and minimize the data that crosses the model boundary"
  - "Validate model output as untrusted input before it reaches business logic"
  - "Use bounded retries and explicit fallbacks without multiplying cost or hiding failure"
---

# Protect the data and design the failure path

The triage contract tells you what a correct result looks like. It says nothing about whether you were allowed to send the ticket to a provider, what gets written to logs, or what happens when the network fails. Those are not deployment details. They are part of the feature.

An LLM call crosses a trust boundary: application data leaves your process and is handled by a model runtime, often operated by another company. Treat that boundary with the same care as a payment or identity integration.

## Draw the data flow before writing the client

Start with a one-page inventory:

1. Where does the ticket originate?
2. Which fields does triage actually require?
3. Which service and region receive them?
4. What does your application log, cache or persist?
5. What does the provider retain, and for how long?
6. Who can inspect inputs and outputs during support or incident response?

Verify provider retention, training, residency and deletion settings for the exact account and API you use; marketing-level assumptions are not a control. If policy says a class of data cannot leave your boundary, route it to a locally hosted model or do not build that model path.

Apply **data minimization** before redaction. Triage probably needs ticket text and locale. It does not need the customer’s full profile, access token, previous invoices or internal agent notes. Data you never send cannot leak from that call.

Then classify and transform what remains. Replace direct identifiers when they are irrelevant, remove secrets, and use stable internal references instead of email addresses. Redaction is domain-specific: a regex can catch an obvious email but miss account numbers, free-form addresses or secrets pasted into logs. Build redaction as an owned application service with tests and a measurable miss rate.

```csharp
public sealed record RedactedSpan(
    int OriginalStart,
    int OriginalLength,
    int ModelStart,
    int ModelLength,
    string Placeholder);

public sealed record RedactionResult(
    string ModelText,
    IReadOnlyList<RedactedSpan> Spans);

public interface IDataRedactor
{
    RedactionResult RedactForTriage(string originalText);
}

var redaction = redactor.RedactForTriage(request.Text);
var modelRequest = request with { Text = redaction.ModelText };
```

Keep `request.Text` and the map inside the trusted boundary; send only `modelRequest`. Model evidence must match `modelRequest.Text` verbatim and is recorded as `redacted_model_input`. Resolve an original span through the server-side map only after validation. The local baseline uses the original request and records `original_ticket`.

Keep raw content out of routine telemetry. Log IDs, sizes, versions, outcome and latency. Put any payload sampling behind separate authorization and retention—not `logger.LogInformation("{Prompt}", prompt)`.

## Validate after deserialization

Native structured output can guarantee that `Category` is an enum and `Evidence` is an array. Your code still has to enforce the contract:

```csharp
public static class TriageRules
{
    public static IReadOnlyList<string> Validate(
        TriageRequest evidenceSource,
        TriageDecision decision)
    {
        var errors = new List<string>();
        var evidence = decision.Evidence ?? [];

        if (string.IsNullOrWhiteSpace(decision.Summary)
            || decision.Summary.Length > 180)
            errors.Add("Summary must contain 1–180 characters.");

        if (evidence.Any(e => string.IsNullOrEmpty(e)
            || !evidenceSource.Text.Contains(e, StringComparison.Ordinal)))
            errors.Add("Every evidence span must occur verbatim in its source.");

        if (decision.Urgency is TicketUrgency.Immediate && evidence.Count == 0)
            errors.Add("Immediate urgency requires evidence.");

        if (decision.Category is TicketCategory.Other && !decision.NeedsHumanReview)
            errors.Add("Unclassified tickets require review.");

        return errors;
    }
}
```

Pass the exact request the implementation saw: `modelRequest` for a model, original `request` for `RuleBasedTriage`.

Treat the result like external input. It must not construct SQL, decide authorization or trigger a refund without independent checks.

One bounded repair can send validation errors back for correction; revalidate it. Repeated repair usually repeats the mistake while charging again.

## Retry transport failures, not bad ideas

Retries help with transient timeouts, connection resets, `429` throttling and some provider `5xx` responses. They do not fix an invalid schema, a safety refusal, an oversized input, or a consistently wrong classification.

A production retry policy needs:

- a per-attempt timeout and an overall deadline;
- at most one or two retries for an interactive feature;
- exponential backoff plus jitter so many instances do not retry together;
- respect for provider `Retry-After` guidance;
- cancellation when the caller disconnects;
- metrics for attempts, not just final outcomes.

Put this policy around the model client, outside prompts and business logic. Retry only safe-to-repeat work: triage is read-only; “issue refund” needs authorization and idempotency.

Retries multiply latency and cost. Define the total deadline first, then fit attempts inside it.

## Build a fallback ladder

“Fallback” should name an intentional behavior, not a catch-all `catch` block. A sensible triage ladder is:

1. Call the selected model once.
2. If the response is structurally valid but violates a repairable semantic rule, make one repair call.
3. For transient transport failure, retry within the deadline.
4. If no validated result exists, run `RuleBasedTriage`.
5. Mark the baseline result for review and expose `Degraded` in internal telemetry.
6. If even the baseline cannot handle the input, enqueue the ticket for manual triage.

Another provider expands the privacy and evaluation surface. Approve its data path and test it like a primary before calling it a fallback.

## Worked example: the failure must remain visible

A ticket includes an email address and a pasted API key. The redactor removes both before the request. The model returns a valid object but quotes evidence that is not in the redacted input. Validation fails. One repair call returns the same invented quote, so the service stops spending, invokes the deterministic baseline, sets `NeedsHumanReview`, and records `outcome=degraded_validation` without logging ticket text.

Support sees a review item rather than confident fiction, while operations can detect the validation spike and roll back.

## Tradeoffs

Redaction can remove needed facts; retries worsen tail latency; provider fallback expands compliance scope; human review costs money. Low-stakes tags can degrade freely, while account-access decisions should fail closed.

## Try it in code

1. Write a data-flow note for the triage request and delete every field the model does not need.
2. Implement the semantic validator, then test missing evidence, fabricated evidence, an overlong summary and `Other` without review.
3. Simulate a timeout, `429`, invalid output and provider outage; assert the exact number of attempts, final fallback and telemetry outcome for each.

## Key takeaways

- Minimize data first, then redact; keep raw prompts and outputs out of ordinary logs.
- Model output remains untrusted after successful JSON deserialization.
- Retry only transient, repeatable work inside a fixed deadline and attempt budget.
- A fallback is safe only when its privacy, quality and visible degradation behavior are designed in advance.
