---
slug: p3-m3-l1
title: "The context window is a budget"
minutes: 14
order: 1
objectives:
  - "Explain context rot: why more tokens can make an agent worse, not better"
  - "Find the smallest set of high-signal tokens for a task"
  - "Write system prompts at the right altitude and keep tool descriptions token-lean"
---

# The context window is a budget

Phase 0 taught you what a token costs and what a context window holds. This module is the discipline built on that fact, and it has a name that's overtaken "prompt engineering" in serious circles: **context engineering** — the art of curating *everything* that occupies the context window at each step of an agent's run, not just the wording of one prompt. Prompt engineering asks "what do I say?"; context engineering asks "what is the complete set of tokens the model sees right now, and is every one of them earning its place?"

The distinction matters because agents changed the game. A single chat turn has a hand-written prompt. An **agent** runs a loop (Phase 1) that accretes context every step — system prompt, tool descriptions, message history, tool results, retrieved documents — often across dozens of turns. Managing that growing pile *is* the engineering.

## Context rot: the counterintuitive core

The instinct is "more context = more informed = better answers." It's wrong past a point, and understanding why is the whole foundation.

An LLM has a finite **attention budget**. Transformer attention is pairwise across all tokens — every token attends to every other — so as the window grows, that budget stretches thinner across more content. Empirically this shows up as **context rot**: as token count climbs, the model's ability to *reliably* use any particular token degrades. You've met its symptoms already — the **lost-in-the-middle** effect from Phase 2 (facts buried mid-context get overlooked), plus distraction by irrelevant retrieved chunks and confusion from stale tool output. Models are also trained on mostly shorter sequences, so precision over very long contexts is simply weaker than over focused ones.

The consequence flips the instinct: **context is a finite resource with diminishing marginal returns.** Every token you add dilutes the rest. So the goal is not "give the model everything it might need" — it's **find the smallest set of high-signal tokens that maximizes the odds of the right outcome.** Frugality isn't about saving money here (though it does — Phase 0); it's about *accuracy*. A lean context is a sharp agent.

## Right-altitude system prompts

The system prompt is where teams most often overspend, in two opposite failure modes:

- **Too low:** brittle if-else logic hardcoding responses to every case. Fragile, unmaintainable, and it bloats context with rules that rarely fire.
- **Too high:** vague aspirations ("be helpful, be accurate") that assume shared context the model doesn't have.

The target is the **right altitude**: specific enough to guide behavior firmly, general enough to give the model room to reason. Concretely — a clear role, a short list of strong heuristics, the handful of constraints that actually matter, and organization into readable sections (a bit of markdown structure earns its tokens). Then *stop*. The AgentAcademy tutor's system prompt (M3) is a good yardstick: persona, the current lesson, the rule to stay in scope — and nothing more. Resist stuffing every edge case in; a few well-chosen instructions beat an exhaustive rulebook the model has to wade through every turn.

## Tools and examples are context too

Two more places the budget leaks:

- **Tool descriptions.** Every tool you expose (Phase 1, and every MCP server you connect in this phase's modules 1–2) spends tokens in the context *on every single turn* — the model re-reads the whole tool list each step. A bloated, overlapping toolset isn't just confusing to the model's *choice*; it's a standing tax on the window. This is the concrete reason module 1 warned against dumping everything into the tool list, and module 2 pushed compact tool contracts. Curate tools like you curate a dependency list.
- **Examples (few-shot).** Still the best way to convey desired behavior — but curate them. Don't stuff every edge case; include a few **diverse, canonical** examples that portray the behavior. In context as in code, quality of examples beats quantity, and ten mediocre examples crowd out the signal of three good ones.

## The reframe

Hold this and the rest of the module follows: **the model's context is a working memory you are actively curating, turn by turn, against a finite attention budget.** Everything left — retrieval (lesson 2), compaction and memory (lesson 3, with memory developed fully in module 5) — is a technique for keeping that working memory small, fresh, and high-signal as a task runs long. This is also the most transferable idea in the whole course: it's true of Gemini and Ollama and every model yet to ship, because it falls out of how attention works, not any one vendor's quirks.

## Try it in code

1. Take an agent prompt you've written and audit it token by token: which lines change behavior, and which are comfort text you could delete? Cut 30% and compare outputs.
2. Count the tokens your tool list spends per turn (Phase 0's tokenizer). Is every tool earning it?
3. Deliberately pad a working agent's context with a few thousand tokens of irrelevant text and watch accuracy on a fixed task drop — context rot, reproduced on your desk.
