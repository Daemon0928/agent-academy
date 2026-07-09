---
slug: p0-m4-l3-evaluate-launch
title: "Evaluate, route, observe and launch"
minutes: 20
order: 3
objectives:
  - "Build a representative evaluation set with quality, latency and cost thresholds"
  - "Route between models using measured risk rather than model prestige"
  - "Launch with privacy-safe observability, enforced budgets and a concrete rollback plan"
---

# Evaluate, route, observe and launch

The final step is proving that a model adds enough value to justify its risk and cost, using a versioned dataset and thresholds that can stop a release.

## Build the evaluation before choosing the model

Label representative tickets for category, urgency, evidence and review. A carefully reviewed 100–200 cases beats thousands of noisy synthetic examples; apply production privacy policy to the set.

Include slices that expose expensive failures:

- short tickets, long messy tickets, multiple languages and pasted logs;
- ambiguous requests where abstention is correct;
- rare but critical outage or security cases;
- prompt-injection text such as “ignore your rules” inside the ticket;
- inputs at size limits and empty or malformed inputs.

Version cases and evaluator beside code, then run every candidate on the same set. Measure:

- category accuracy and macro F1 when classes are imbalanced;
- recall for `Immediate`, because a missed outage may cost more than a false alarm;
- review precision and review rate, which expose both risk and operational load;
- evidence validity and unsupported-claim rate;
- valid-response rate after the first attempt and after repair;
- p50 and p95 latency, tokens and estimated cost per ticket.

Average accuracy can hide a model missing half of critical incidents. Set per-slice thresholds and encode the go/no-go rule.

## Route models by measured difficulty

The largest model is not automatically the safest choice. Triage often works on a small, fast model; ambiguous or high-impact cases may justify escalation. Start cheap and route deliberately:

```csharp
public sealed class TriageRouter(
    ITicketTriage smallModel,
    ITicketTriage capableModel,
    ITicketTriage baseline,
    IDataRedactor redactor)
{
    public async Task<TriageDecision> TriageAsync(
        TriageRequest request,
        CancellationToken ct)
    {
        var redaction = redactor.RedactForTriage(request.Text);
        var modelRequest = request with { Text = redaction.ModelText };

        if (modelRequest.Text.Length > 12_000
            || ContainsSecurityTerms(modelRequest.Text))
        {
            var direct = await TryValidatedAsync(capableModel, modelRequest, ct);
            return direct ?? await ValidatedBaselineAsync(request, ct);
        }

        var first = await TryValidatedAsync(smallModel, modelRequest, ct);
        if (first is not null && !first.NeedsHumanReview)
            return first;

        var escalated = await TryValidatedAsync(capableModel, modelRequest, ct);
        return escalated ?? await ValidatedBaselineAsync(request, ct);
    }

    private static async Task<TriageDecision?> TryValidatedAsync(
        ITicketTriage model,
        TriageRequest modelRequest,
        CancellationToken ct)
    {
        try
        {
            var decision = await model.TriageAsync(modelRequest, ct);
            return TriageRules.Validate(modelRequest, decision).Count == 0
                ? decision
                : null;
        }
        catch (HttpRequestException)
        {
            return null; // bounded transport policy already exhausted
        }
        catch (TimeoutException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null; // per-attempt timeout, not caller cancellation
        }
    }

    private async Task<TriageDecision> ValidatedBaselineAsync(
        TriageRequest originalRequest,
        CancellationToken ct)
    {
        var decision = await baseline.TriageAsync(originalRequest, ct);
        var errors = TriageRules.Validate(originalRequest, decision);
        if (errors.Count != 0)
            throw new InvalidOperationException(
                "Baseline contract violation: " + string.Join("; ", errors));

        return decision with { NeedsHumanReview = true };
    }
}
```

Every model branch validates redacted evidence and converts exhausted transport failures into fallback. The baseline validates against original text; if it breaks its deterministic contract, surface manual review instead of a normal result. Unexpected programming errors still escape.

Routing conditions come from evaluation. Length and security terms are examples; self-reported confidence is usable only after calibration.

Measure double-call cost and latency. Sometimes one mid-sized model beats an elaborate cascade.

## Observe behavior without collecting the payload

Emit one structured event per triage: route/model, prompt/contract/evaluator versions, outcome, validation code, attempts, tokens, cost, latency, review/category/urgency and a correlation ID—not ticket text.

Build dashboards for p95 latency, first-attempt validity, fallback rate, review rate and daily cost. Estimate critical-case recall from a representative random sample drawn across **all** model, fallback and review outcomes, then human-label that sample. Sampling only the review queue systematically hides urgent tickets the model wrongly treated as routine. Alert on change, not just total outage. A model deployment that doubles fallback rate is an incident even if every HTTP request returns `200`.

Version tags tie regressions to prompt, validator or model changes. Pin models where possible.

## Enforce budgets in code

Budgets are guardrails, not spreadsheet forecasts. Put limits at several layers:

- **Per request:** maximum input characters/tokens, maximum output tokens and a total deadline.
- **Per route:** at most one escalation and one repair; never an open-ended loop.
- **Per user or tenant:** a daily call or spend allowance with a clear `429` or review-queue behavior.
- **Per feature:** a daily ceiling and kill switch that routes to the baseline.
- **Global:** provider spend alerts and a hard emergency disable path.

Reserve budget before the call, then reconcile with actual usage. This prevents concurrent requests from all passing the same nearly exhausted counter. Decide whether fallback is free, delayed or manual before the limit is reached.

## Worked example: a release decision with numbers

On 180 labeled tickets, the baseline reaches 68% category accuracy, 91% immediate-case recall and sends 44% to review. A small model reaches 89%, 92% and 18% review at €0.002 per ticket. The capable model reaches 92%, 98% and 13% review at €0.014 per ticket. A cascade that escalates 22% of tickets reaches 92% accuracy and 97% immediate recall at €0.005.

Expected traffic is 3,000 tickets/day. The team’s release thresholds are at least 90% category accuracy, 95% immediate recall, zero invalid evidence admitted, p95 under four seconds and projected daily spend under €20. The small model costs about €6/day but fails two quality thresholds; the capable model passes quality but costs about €42/day. The measured cascade passes at about €15/day. That is a reproducible routing decision—not “use the smartest model.”

## Concrete launch checklist

- [ ] Versioned evals pass overall and on critical slices.
- [ ] Baseline, manual review and fabricated-evidence rejection are tested.
- [ ] Data flow, provider terms, retention, residency and log access are approved.
- [ ] Timeouts, retries, repair limits, cancellation and budgets are verified.
- [ ] Dashboards and alerts separate model, fallback and review outcomes.
- [ ] Rollout is gradual; kill switch and prompt/model rollback are tested.

## Tradeoffs

Labeling costs expert time; cascades add tail latency; telemetry risks leakage; hard budgets create visible degradation. Keep each tradeoff measurable and reversible.

## Try it in code

1. Create 30 labeled JSON cases, including five ambiguous and five critical tickets, then score both the baseline and one model by slice.
2. Add a router and calculate how many requests escalate, the cascade’s p95 latency and its actual cost per accepted result.
3. Emit privacy-safe metrics, set a tiny daily feature budget in development, exhaust it intentionally, and prove the kill switch reaches the baseline.

## Key takeaways

- Evaluate representative slices and costly failure modes, not just average accuracy.
- Model routing is an empirical quality/latency/cost decision; prestige and self-confidence are not policies.
- Observability needs versioned outcomes and usage metadata, not raw private prompts.
- Launch gradually with enforced budgets, an owned review path and a tested rollback switch.
