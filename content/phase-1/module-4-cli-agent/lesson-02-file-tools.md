---
slug: p1-m4-l2
title: "File tools: read, list, edit"
minutes: 15
order: 2
objectives:
  - "Implement read_file, list_directory and edit_file with model-friendly contracts"
  - "Design edit_file around exact-match replacement and understand why agents edit that way"
  - "Bound every tool's output so no single result can flood the context"
---

# File tools: read, list, edit

Three tools turn your REPL into a coding agent. Their *implementations* are trivial .NET IO; their *contracts* are where the engineering is — every design rule from module 1 gets applied for real here.

## read_file — pagination and line numbers

```csharp
[Description("Read a text file. Returns numbered lines. Large files are paged.")]
static string ReadFile(
    [Description("Path relative to the working directory")] string path,
    [Description("1-based first line to read")] int offset = 1,
    [Description("Max lines to return")] int limit = 500)
```

Design decisions that matter:

- **Cap the output.** A 20k-line generated file must not be able to flood the context (Phase 0's window, module 1's "results are prompts"). Return a page plus `"…file continues, 19,500 more lines; call again with offset=501"` — an instruction, not just a truncation.
- **Number the lines.** `214: var user = …` costs a few tokens per line and buys precise references in the model's answers and edit targeting.
- **Errors that teach:** file not found should list near-miss candidates ("no `Porgram.cs`; did you mean `Program.cs`?"). You wrote this rule in module 1; here's where it saves real iterations.

## list_directory — the map, bounded

Return names with sizes and a type marker, one level at a time; **always exclude** `bin/`, `obj/`, `node_modules/`, `.git/` — the model never needs them, and one accidental recursive listing of `node_modules` is a context catastrophe. A `glob`-style file-search tool (`**/*.cs`) is a worthy fourth tool once you have these three; capped at N results, of course.

## edit_file — the interesting one

How should a model edit a file? Rewriting whole files is wasteful (a 300-line file re-emitted to change one line — output tokens, remember, are the expensive kind) and *risky*: a model regenerating the untouched 299 lines occasionally "improves" one of them silently. Line-number-based patches are worse — numbers drift after every edit, and the model's mental line numbers go stale the moment its first edit lands.

The contract that won industry-wide is **exact-match replacement**:

```csharp
[Description("Replace an exact text snippet in a file. The snippet must appear EXACTLY once; include enough surrounding lines to make it unique.")]
static string EditFile(string path, string oldText, string newText)
```

Implementation rules:

- `oldText` found **zero** times → error: "snippet not found — re-read the file; your copy may be stale."
- Found **more than once** → error: "appears 3 times — include more surrounding context to disambiguate." Refuse to guess.
- Exactly once → replace, save, and return confirmation *with a few lines of the result* so the model sees its edit landed (facts echoed into context persist — module 2).

Why this design is genuinely clever: it makes staleness *self-detecting*. If the file changed since the model read it, the remembered snippet no longer matches and the edit fails loudly with a "re-read" instruction — instead of a line-based patch landing in the wrong place silently. The error path *is* the consistency mechanism.

## Path safety — not optional

Every path from the model is untrusted input (module 1's security framing). Canonicalize and confine before any IO:

```csharp
static string Resolve(string path)
{
    var full = Path.GetFullPath(Path.Combine(workRoot, path));
    if (!full.StartsWith(workRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal)
        && full != workRoot)
        throw new ToolException($"Path escapes the working directory: {path}");
    return full;
}
```

This kills `../../../etc/passwd` and absolute-path escapes in one place. Add a deny-list for sensitive files *inside* the root too (`.env`, `secrets.json`, `.git/config`) — an agent summarizing "all config files" will otherwise cheerfully read credentials into the transcript, and transcripts get logged (Phase 0's thinking-leak warning generalizes: **context ends up in logs**).

With read/list/edit wired, give your agent a real task — "add null-checking to the constructor in UserService.cs" — and watch the loop you understand completely: list → read → edit → confirm.

## Try it in code

1. Implement the three tools with all the bounds above; give the agent a small real repo and a two-file refactoring task.
2. Test the staleness path: edit a file yourself mid-run (between the agent's read and its edit) and watch exact-match fail safely and recover via re-read.
3. Try to escape: ask the agent to read `..\..\Windows\win.ini` and confirm your `Resolve` blocks it — then check the error message teaches rather than just says "denied".
