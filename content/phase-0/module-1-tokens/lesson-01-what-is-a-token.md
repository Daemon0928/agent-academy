---
slug: p0-m1-l1
title: "What is a token, really?"
minutes: 12
order: 1
objectives:
  - "Explain what a tokenizer does and why models don't see characters or words"
  - "Estimate token counts for English text and for source code"
  - "Know why you must count tokens with the provider's API, not a third-party library"
---

# What is a token, really?

Every large language model reads and writes **tokens** — not characters, not words. A tokenizer converts your text into a sequence of integer IDs from a fixed vocabulary (typically 50k–250k entries), and the model predicts the next token ID given all the previous ones. Everything you'll learn in later phases — context limits, pricing, caching, why agents "forget" — is downstream of this one fact.

## How text becomes tokens

Modern tokenizers use variants of *byte-pair encoding* (BPE): they start from raw bytes and repeatedly merge the most frequent pairs into larger units. The practical consequences:

- **Common English words are usually one token** — `" the"`, `" developer"`, `" building"`.
- **Rare words get split** — `"Pestszentlőrinc"` might become 5–6 tokens. Hungarian text generally tokenizes *less* efficiently than English, because the vocabulary was trained on mostly-English data and agglutinative word forms are rare in it.
- **Whitespace matters** — `"hello"` and `" hello"` are different tokens. Code with deep indentation spends real tokens on spaces.
- **Numbers are weird** — `1234567` may be `123`|`45`|`67`. This is one reason LLMs are unreliable at arithmetic: they don't see digits the way you do.

A useful mental model for estimation:

| Content | Rough ratio |
|---|---|
| English prose | ~4 characters ≈ 1 token, ~0.75 words ≈ 1 token |
| Source code | ~3 characters ≈ 1 token (punctuation-heavy) |
| Hungarian prose | ~3 characters ≈ 1 token (worse than English) |
| JSON | expensive — braces, quotes and keys all cost tokens |

So a 10,000-word English document is ~13k tokens; a 500-line C# file is often 4–6k tokens.

## Why this matters to you as an engineer

**1. Cost is billed per token.** Providers price per million input tokens and per million output tokens (output is typically 3–5× more expensive). If your feature sends a 50-page PDF with every request, you're paying for it every time.

**2. Every tokenizer is different.** A "token" in one model family is not a token in another. The same C# file might be 4,100 tokens for one provider and 5,300 for another — and the *same provider* can change tokenizers between model generations. This is why you should never hard-code token estimates.

**3. Count with the provider's API.** Every serious provider exposes a token-counting endpoint. In C# with the Anthropic SDK, for example:

```csharp
var count = await client.Messages.CountTokens(new MessageCountTokensParams
{
    Model = Model.ClaudeOpus4_8,
    Messages = [new() { Role = Role.User, Content = fileText }],
});
Console.WriteLine($"Input tokens: {count.InputTokens}");
```

Third-party estimators (like `tiktoken`, which is OpenAI-specific) can be off by 15–20% or more for other providers — enough to blow a budget or overflow a context window in production.

**4. Output tokens are generated one at a time.** The model produces one token per forward pass. That's why responses *stream* token-by-token, why long outputs are slow, and why latency scales with output length far more than input length.

## Try it in code

Take a project of yours (e.g. a scraper or an API controller file) and:

1. Call a token-counting endpoint on the raw file text.
2. Compare against the `length / 4` estimate — how far off is it?
3. Count the same text as English prose vs. wrapped in a JSON envelope (`{"file": "..."}`). Notice the overhead.

## Key takeaways

- Models see token IDs, not text. Tokenization explains cost, speed, and several classic LLM failure modes.
- Estimate with ~4 chars/token for English, ~3 for code — but *bill* and *budget* with the provider's counting API.
- Output tokens cost more and take longer than input tokens. Design features to keep outputs short.
