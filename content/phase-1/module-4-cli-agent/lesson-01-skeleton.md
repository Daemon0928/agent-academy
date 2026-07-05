---
slug: p1-m4-l1
title: "The skeleton: REPL, streaming, transcript"
minutes: 15
order: 1
objectives:
  - "Structure a CLI agent: REPL over a persistent transcript with streaming output"
  - "Combine the manual loop's control with streamed model text"
  - "Design the run lifecycle: one transcript per session, tasks appended as user turns"
---

# The skeleton: REPL, streaming, transcript

Everything from Phase 1 converges here. Over this module you'll build a real terminal coding agent — the "Claude Code from scratch, small" project — and by the end you'll understand every agentic product you use, because you'll have hit their design problems yourself.

## Shape of the program

```text
agent/
├── Program.cs          # REPL: read task → run agent loop → print, repeat
├── AgentLoop.cs        # the module-2 loop with caps and events
├── Tools/
│   ├── FileTools.cs    # read_file, list_directory, edit_file (next lesson)
│   └── ShellTool.cs    # run_command (lesson 3 — the dangerous one)
└── SystemPrompt.md     # six-section agentic prompt (module 2), loaded at startup
```

One session = one conversation. The REPL reads a task, appends it as a user turn, and runs the loop until the model answers; the next task **appends to the same transcript**, so the agent remembers what it did earlier in the session — file paths it found, decisions you approved. That persistence-by-transcript is also what makes follow-ups like "now do the same for the other controller" work with zero extra code. (And per Phase 0: appending to a stable prefix means every turn after the first is nearly all cache hits.)

## Streaming inside the manual loop

You need the manual loop (approval gates are coming), but users still expect text to appear as it's generated. The combination:

```csharp
async Task<ChatMessage> StreamTurnAsync(List<ChatMessage> messages, ChatOptions options)
{
    var updates = new List<ChatResponseUpdate>();
    await foreach (var update in client.GetStreamingResponseAsync(messages, options, ct))
    {
        Console.Write(update.Text);            // paint tokens as they arrive
        updates.Add(update);                   // keep everything
    }
    return updates.ToChatResponse().Messages.Last();   // reassembled full turn, tool calls included
}
```

The key trick is `ToChatResponse()`: stream for the human, then reassemble the complete assistant message — including any tool-call blocks that arrived interleaved with text — for the transcript. Never rebuild the message by concatenating what you printed; tool-call metadata isn't in the display text.

Between iterations, print progress lines (`→ read_file("src/Program.cs")`… `✓ 214 lines`). The console UI writes itself once your loop emits an event per state change, which module 2 already told you to do.

## The system prompt, loaded not embedded

Keep `SystemPrompt.md` as a file, using the module-2 six-section structure. Two of its sections deserve CLI-specific care:

- **ENVIRONMENT:** inject at startup — working directory, OS, git branch, and (the big one) a directory listing or project map. That map is what saves the agent five exploratory `list_directory` calls per task.
- **OUTPUT CONTRACT:** in a terminal, ask for concise answers ("summarize what you changed in ≤5 lines; no code blocks unless asked") — models default to verbose, and verbosity in a loop costs money (Phase 0) and scroll-back.

Since the environment block changes per directory but not per turn, it sits at the *top* of the system prompt where the whole session caches it (Phase 0's ordering rule — stable content first *within the session*).

## What "done" looks like for this lesson

A REPL where you can type "what does this repo do?", watch the answer stream, ask a follow-up that references the first answer, and see per-iteration progress lines when tools run (stub one `get_time` tool for now). Iteration/cost/time caps from module 2 wired in. No file access yet — that's next lesson, and it changes the safety story completely.

## Try it in code

1. Build the skeleton above against your `IChatClient` setup (Ollama for free iteration; you already have the DI pattern from module 3).
2. Verify transcript persistence: task 1 "pick a random city", task 2 "what city did you pick?".
3. Log input-token counts per turn across a 10-turn session, with and without a timestamp planted at the top of your system prompt — a live demo of the cache-busting lesson.
