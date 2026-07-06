---
slug: p2-m4-l2
title: "LLM-as-judge and end-to-end evaluation"
minutes: 14
order: 2
objectives:
  - "Grade generated answers at scale with an LLM judge: faithfulness, relevance, refusal correctness"
  - "Design judge prompts that resist their known biases"
  - "Assemble the full evaluation stack: retrieval metrics + judged generation + CI"
---

# LLM-as-judge and end-to-end evaluation

Retrieval metrics end where generation begins: the right chunk was in the prompt — did the model *use* it faithfully? Grading 100 free-text answers by hand takes an afternoon once, and you need it per experiment. The scalable answer is having a model grade the answers — **LLM-as-judge** — which happens to be exactly what AgentAcademy is doing when it grades the quiz answer you'll type in a few minutes.

## What the judge grades

For RAG, three questions per answer, each a separate judgment:

- **Faithfulness / groundedness:** is every claim in the answer supported by the retrieved chunks? This is *the* anti-hallucination metric. The judge gets question + chunks + answer and hunts for unsupported claims.
- **Answer relevance:** does it actually answer what was asked (not a related question, not a summary of the chunks)?
- **Refusal correctness:** on your can't-answer rows (you included them, per lesson 1), did the system refuse — and on answerable rows, did it *not* refuse? False refusals are a quality bug too; systems tuned only against hallucination drift toward refusing everything.

The judge call is Phase 0 machinery end to end — structured output, reasoning field *before* the verdict field, temperature 0:

```csharp
public record Judgment(string Reasoning, bool Faithful, List<string> UnsupportedClaims);

var verdict = await judge.GetResponseAsync<Judgment>(
    $"Question: {q}\n\nRetrieved sources:\n{chunks}\n\nAnswer to grade:\n{answer}\n\n" +
    "Is every factual claim in the answer supported by the sources? List any unsupported claims.");
```

## Judges have biases — design around them

An LLM judge is a measurement instrument with known systematic errors:

- **Position bias:** in A-vs-B comparisons, judges favor the first option. Fix: judge each answer *independently* against criteria (as above), or run pairs both ways and keep only consistent verdicts.
- **Verbosity bias:** longer answers score higher. Fix: criteria-based scoring, and instruct explicitly that unsupported length is a defect.
- **Self-preference:** models rate their own family's style higher. Fix: judge with a different model than the one generating.
- **Score compression:** asked for 1–10, judges cluster at 7–8. Fix: binary or 3-level judgments per criterion ("supported / partially / unsupported") — coarse scales are *more* reliable, not less.
- **Leniency drift:** a judge that never sees bad answers forgets what bad looks like. Fix below.

**Calibrate the judge before trusting it:** hand-grade 30 answers yourself, run the judge on the same 30, and check agreement. Below ~85–90% agreement on binary faithfulness, fix the judge prompt (clearer criteria, few-shot examples of failures — Phase 0's fabricated-dialogue trick) before using it to steer engineering. An uncalibrated judge automates your blind spots at scale.

## The full stack, assembled

```text
Level 1 — retrieval metrics (lesson 1):  recall@k, MRR, per tag     — every commit, seconds
Level 2 — judged generation (this):      faithfulness, relevance,
                                         refusal correctness         — per experiment/nightly, cents
Level 3 — human eyeballs:                you, reading 10 transcripts — weekly, and before any launch
```

Each level catches what the one below can't; none replaces the others. Wire levels 1–2 into CI (level 1 blocking, level 2 as a report — judged metrics are noisier, so gate on *large* regressions only), and keep level 3 a habit: judges score answers, but only reading transcripts shows you *why* — the tone, the almost-failures, the weird chunk that keeps surfacing.

Costs stay honest via Phase 0: judge with a small model (calibration tells you if it suffices), batch API for nightly runs, cache unchanged rows (same answer + chunks = same verdict — content-hash caching, module 1 of this phase).

## Evaluation is the moat

Two teams build the same RAG product. Team A tunes by vibes; every change is an argument, regressions ship silently, and "is it better now?" has no answer. Team B has this module: 50 golden questions, recall@5 per tag, judged faithfulness in CI. Team B ships improvements weekly *with numbers attached* and catches the embedding-model regression on Tuesday instead of in a customer call. The models are identical; the engineering discipline is the product. This is also — not coincidentally — the story to tell in interviews when asked "how do you know your AI feature works?".

And with that, Phase 2 is complete: you can build retrieval that works and *prove* it works. Phase 3 turns to the other half of context engineering — what to do when the context itself becomes the bottleneck.

## Try it in code

1. Build the faithfulness judge (structured output, reasoning-first) and run it over your pipeline's answers to the lesson-1 golden set.
2. Calibrate: hand-grade 30 answers, measure agreement, iterate the judge prompt until ≥85%. Save the disagreement cases — they're your judge's few-shot examples.
3. Wire retrieval metrics + judged faithfulness into your CI (GitHub Actions is fine); make a deliberately bad change (fixed-200 chunking) and watch the pipeline catch it.
