---
slug: p0-m4-l1-output-contract-baseline
title: "Start with a contract, not a prompt"
minutes: 18
order: 1
objectives:
  - "Define an output contract that turns an ambiguous LLM task into testable application behavior"
  - "Build a deterministic baseline before introducing a model"
  - "Design explicit responses to hallucination and poorly calibrated confidence"
---

# Start with a contract, not a prompt

This module is a small capstone: you will design a support-ticket triage feature that could survive real traffic. The tempting first step is opening a model playground and polishing a prompt. Resist it. A prompt is one implementation detail. The feature starts with a contract: what enters, what may come out, what counts as failure, and what the application does when the answer is uncertain.

Without that contract, every impressive demo becomes its own definition of success. You cannot compare models, write meaningful tests, or tell whether a prompt change improved anything.

## Define behavior at the application boundary

Suppose the feature must assign a category and urgency, produce a short summary, and identify evidence from the ticket. Model those requirements as ordinary .NET types:

```csharp
public enum TicketCategory { Billing, Access, Defect, FeatureRequest, Other }
public enum TicketUrgency { Routine, Soon, Immediate }

public sealed record TriageRequest(
    string TicketId,
    string Text,
    string Locale);

public sealed record TriageDecision(
    TicketCategory Category,
    TicketUrgency Urgency,
    string Summary,
    IReadOnlyList<string> Evidence,
    bool NeedsHumanReview);

public interface ITicketTriage
{
    Task<TriageDecision> TriageAsync(
        TriageRequest request,
        CancellationToken cancellationToken);
}
```

The record is not yet a complete contract. Add rules in plain language that product, support and engineering can all challenge:

- `Summary` is one sentence and describes only facts stated in the ticket.
- Every `Evidence` item is an exact, case-preserving substring of the text used for that decision—not a model-generated paraphrase. The service records whether that source was the original ticket (local baseline) or the redacted model input.
- `Immediate` means the customer reports an active service outage, security incident, data loss, or total account lockout. Anger alone is not urgency.
- `NeedsHumanReview` is true when evidence is missing, the category is `Other`, the input is ambiguous, or the decision could trigger a high-impact workflow.
- Invalid or unavailable results do not silently become `Routine`; they enter the review queue.

That last rule matters. An enum default is convenient for C#, but it is a dangerous business fallback. Failure must stay visible.

## Establish a deterministic baseline

Before calling a model, implement the simplest non-LLM version that can satisfy the interface. It may be deliberately crude:

```csharp
public sealed class RuleBasedTriage : ITicketTriage
{
    public Task<TriageDecision> TriageAsync(
        TriageRequest request,
        CancellationToken cancellationToken)
    {
        var text = request.Text;
        var category = text.Contains("invoice", StringComparison.OrdinalIgnoreCase)
            ? TicketCategory.Billing
            : text.Contains("password", StringComparison.OrdinalIgnoreCase)
                ? TicketCategory.Access
                : TicketCategory.Other;

        const string outageNeedle = "production is down";
        var outageAt = text.IndexOf(outageNeedle, StringComparison.OrdinalIgnoreCase);
        var outage = outageAt >= 0;
        var evidence = outage
            ? new[] { text.Substring(outageAt, outageNeedle.Length) }
            : Array.Empty<string>();

        return Task.FromResult(new TriageDecision(
            category,
            outage ? TicketUrgency.Immediate : TicketUrgency.Routine,
            text.Length <= 100 ? text : text[..100],
            evidence,
            NeedsHumanReview: category is TicketCategory.Other || evidence.Length == 0));
    }
}
```

This baseline will miss synonyms and produce ugly summaries. Good. Its job is not to win; its job is to create a floor. It is deterministic, nearly free, fast, easy to test, and honest about uncertainty. If the model cannot beat it on a labeled evaluation set, the model has not earned a place in the architecture.

The baseline also exposes product questions early. Does an invoice dispute belong to Billing even when the customer cannot log in? Can one ticket have multiple categories? Which failure is more expensive: unnecessary review or missed urgency? No amount of prompt tuning answers those questions for you.

## Hallucination is a contract violation

Models generate plausible continuations; they do not look up a hidden truth table. A summary such as “The customer lost €2,000” can sound excellent even when the ticket says only “I cannot see my balance.” Calling this hallucination describes the symptom. Engineering needs a detectable rule.

Requiring extractive evidence creates one. Validate that every evidence string occurs in the original input. Ask the model to quote the smallest relevant span, then reject invented spans. This does not prove the category is correct, but it converts some invisible factual errors into ordinary validation failures.

Do the same wherever possible: IDs must come from an allowed set, dates must parse and fall within sensible ranges, and actions must be authorized by application code. Structured output guarantees shape, not truth.

## Calibration: uncertainty must change behavior

A model saying `confidence: 0.97` does not mean it is correct 97% of the time. Unless you measure that claim against representative labeled data, it is decorative precision. Models can be confidently wrong, and prompt wording can shift the number without shifting accuracy.

Prefer an operational field such as `NeedsHumanReview`, backed by rules your code can verify. If you retain a score for routing, calibrate it: group evaluation results into score bands and compare predicted confidence with observed accuracy. A useful score separates easy cases from hard ones. An impressive-looking score that does not predict error should not control production behavior.

## Worked example: two tickets, two honest outcomes

Ticket A says: “After yesterday’s deploy, checkout returns 500 for every customer. Production is down.” The rule baseline finds the exact outage phrase and marks it `Immediate`, but probably chooses `Other`. A model can improve the category to `Defect` and summarize the incident. Its evidence passes because the quoted spans exist.

Ticket B says: “This happened again. Please fix it today.” There is no object, failure, or impact to classify. A fluent model may invent context from common support patterns. The correct contract-level result is `Other` with `NeedsHumanReview = true`. Abstaining is not a model failure; pretending to know is.

## Tradeoffs

More fields can improve auditability, but every field adds generation and validation complexity. Exact evidence is easy to verify but cannot capture every legitimate inference. A deterministic baseline is cheap and trustworthy, but weak on language variation. Human review protects quality, but costs time and money. The contract makes these tradeoffs explicit so the product can choose them rather than inheriting whatever the model happens to do.

## Try it in code

1. Create the request, decision and interface types above, then write at least six contract tests before implementing any model call.
2. Implement a rule baseline with two categories and one urgency rule; record its accuracy and review rate on 20 hand-labeled tickets.
3. Add an evidence validator and feed it a valid quote, a paraphrase and a fabricated claim. Make the latter two fail visibly.

## Key takeaways

- The application contract—not the prompt—defines success, failure and abstention.
- A deterministic baseline gives you a measurable floor and often becomes a useful fallback.
- Structured output prevents malformed shapes; semantic validation catches a different class of failure.
- Confidence matters only when measured, calibrated and connected to safer behavior.
