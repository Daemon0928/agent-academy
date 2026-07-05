---
slug: p0-m3-l1
title: "Sampling: temperature and top-p without the mysticism"
minutes: 12
order: 1
objectives:
  - "Explain what the model actually outputs (a probability distribution) and how sampling picks a token from it"
  - "Choose temperature deliberately for extraction vs generation tasks"
  - "Explain why temperature 0 still doesn't guarantee identical outputs"
---

# Sampling: temperature and top-p without the mysticism

Each forward pass, the model doesn't output a token — it outputs a **probability distribution over the entire vocabulary**. "The capital of France is" might yield: ` Paris` 97%, ` the` 1.5%, ` located` 0.4%, and a long tail over 100k+ other tokens. *Sampling* is how one token gets picked from that distribution, and the sampling parameters are the knobs on that choice.

## Temperature: reshaping the distribution

Temperature rescales the distribution before sampling:

- **Low temperature (→ 0):** sharpens it — probability concentrates on the top choices. At exactly 0 (greedy decoding), the most likely token always wins.
- **Temperature 1:** the distribution as the model learned it.
- **High temperature (> 1):** flattens it — unlikely tokens get real chances. Output becomes diverse, then erratic, then word salad.

The practical mapping is less exciting than blog posts suggest:

| Task | Temperature |
|---|---|
| Extraction, classification, structured output, code fixes | 0 – 0.3 |
| General assistant answers, summaries | ~0.5 – 0.8 |
| Brainstorming, name generation, creative variants | 0.8 – 1.2 |

For agentic and tool-calling work you generally want **low** temperature: you're asking for correct decisions, not variety. One genuinely useful high-temperature trick: when you need *N different* options (taglines, test cases, hypotheses), raise the temperature instead of begging the model "make them diverse".

## Top-p: cutting off the tail

Temperature reshapes probabilities; **top-p (nucleus sampling)** truncates them. With `top_p: 0.9`, only the smallest set of tokens whose probabilities sum to 90% stay in the running; the long tail of weird tokens is deleted outright, and sampling happens among the survivors.

The two interact — both narrow the choice — which is why providers commonly advise: **adjust temperature or top-p, not both**. Defaults for top-p are fine for almost everything you'll build; temperature is the knob you'll actually use.

## The determinism myth

A common expectation: "temperature 0 means the same input always gives the same output." In practice, **mostly, but not guaranteed**. Production inference runs on batched GPU kernels where floating-point addition order can differ between runs; a tie between two near-equal top tokens can then break either way, and one different token early cascades into a completely different continuation. Providers explicitly do not promise bit-identical outputs.

Engineering consequences:

- **Don't build correctness on exact-output equality.** Tests that assert a byte-identical LLM response are flaky by construction. Assert on parsed structure or semantic checks instead.
- **Reproducibility needs logging.** If you must debug "why did it say that", store the full request and response — you can't reliably regenerate the moment.
- **Idempotency is your job.** If a retried request must not act twice, deduplicate on your side (request IDs), not on "same prompt gives same answer".

## Where sampling meets structured outputs

Constrained decoding (last module) composes with sampling: invalid tokens are masked to zero probability, then temperature/top-p act on what remains. So you can have schema-guaranteed shape *and* creative content inside the string fields — they're orthogonal controls.

Also note that **extended thinking modes often ignore or restrict your sampling settings** — reasoning models typically require temperature 1 in the thinking phase. Check the provider's docs instead of assuming the knob works everywhere.

## Try it in code

1. Run the same extraction prompt 10× at temperature 0 and 10× at 1.0; diff the outputs. Notice the temperature-0 runs are near-identical but not always byte-identical.
2. Build a tagline generator and compare "generate 10 diverse taglines" at temperature 0.2 vs one-at-a-time calls at 1.0.
3. Find a flaky LLM test in any project (or write one that asserts exact output) and rewrite it to assert on parsed fields.
