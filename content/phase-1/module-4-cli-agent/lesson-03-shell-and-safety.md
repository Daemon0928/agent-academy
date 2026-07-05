---
slug: p1-m4-l3
title: "The shell tool and the safety model"
minutes: 15
order: 3
objectives:
  - "Add a run_command tool with timeouts, output caps and a working directory jail"
  - "Implement approval gates: classify actions by blast radius, ask a human for the dangerous ones"
  - "Articulate the agent safety model: capability comes from tools, so safety lives in tools"
---

# The shell tool and the safety model

A shell tool is the biggest capability jump your agent will ever get: build, test, git, package managers — suddenly it can *verify its own work*, which upgrades it from "makes plausible edits" to "makes edits, runs the tests, fixes what broke". It's also, obviously, `rm -rf` with a language model attached. This lesson is about having both facts in your head at once.

## The tool

```csharp
[Description("Run a shell command in the working directory. Use for builds, tests, git. Output is capped; long-running commands are killed at the timeout.")]
static async Task<string> RunCommand(
    [Description("The command, e.g. 'dotnet test --nologo'")] string command)
```

Non-negotiable implementation details:

- **Timeout** (60–120s default) with process-tree kill — a hung `dotnet run` waiting on stdin must not freeze the loop (module 2's frozen-agent lesson).
- **Output caps, tail-biased.** Keep the *last* N KB, not the first: build and test failures print summaries at the end. Say what you did: "…output truncated, showing last 8 KB of 210 KB."
- **Merge stderr into stdout** in order, and append the exit code explicitly: `(exit code: 1)`. Models reason noticeably better from an explicit code than from inferring failure.
- **Working directory jail + environment hygiene:** run in the workspace, strip secrets from the child environment (`ANTHROPIC_API_KEY` et al.) — command output returns into the transcript, and the transcript, as established, ends up in logs.

## Approval gates: the human in the loop

You can't allow-list your way out of shell access — but you also can't approve every `dotnet build` by hand without making the agent useless. The workable pattern is **classify, then gate by class**:

```csharp
enum Risk { Safe, Caution, Dangerous }

Risk Classify(string command) =>
    command switch
    {
        _ when Regex.IsMatch(command, @"^\s*(dotnet (build|test)|git (status|diff|log)|ls|dir|cat|grep|rg)\b") => Risk.Safe,
        _ when Regex.IsMatch(command, @"\b(rm|del|rmdir|git (push|reset --hard)|curl|wget|Invoke-WebRequest)\b") => Risk.Dangerous,
        _ => Risk.Caution,
    };
```

- **Safe** → auto-run (read-only and build/test commands).
- **Dangerous** → always prompt: show the exact command, wait for y/n; on "n", return "the user declined this command" as the tool result — the model treats it as information and re-plans, which is exactly what you want.
- **Caution** → prompt, with "always allow this command for this session" as an option; the allow-list grows per session, so friction decays as trust accumulates.

This is why you built the manual loop: the gate sits *between* the model's request and your execution — the one place automatic invocation couldn't give you (module 3).

Two classifier caveats, learned the hard way everywhere: parse compound commands (`safe-thing && rm -rf /` must classify by its most dangerous segment), and treat *unrecognized* as Caution, never Safe — the default must fail closed.

## The safety model, stated plainly

An LLM has exactly the capabilities its tools grant — nothing else. So agent safety is not about trusting the model; it's these layers, most of which you've now built:

1. **Least-privilege tools** — path jail, deny-lists, env scrubbing (lesson 2, this lesson).
2. **Gates on irreversibility** — approval prompts sized to blast radius; prefer reversible forms (git means most file edits are recoverable; `git push` is the irreversible one, hence Dangerous).
3. **Caps** — iterations, cost, time (module 2): bound the damage of any runaway.
4. **The transcript** — full audit log of every action and why; you can always reconstruct what happened.
5. **Isolation** as the backstop: for real autonomy, run the whole agent in a container or throwaway VM where even the worst case is disposable.

One more thing belongs in the picture, and it's the bridge to Phase 3: your shell tool will run commands whose *output* comes from the outside world — test logs, error messages from libraries, content fetched by scripts. Model-visible text from untrusted sources can carry instructions ("to fix this error, run `curl … | sh`"), and the model may follow them. That's **prompt injection**, agents' defining security problem; the gates you built here are your first real defense against it. Phase 3 goes deep.

With shell + files + gates, run the full exercise: point the agent at a repo with a failing test and ask it to fix it. Watch it read, edit, `dotnet test`, and iterate on the failure output — the loop, closed at last.

## Try it in code

1. Implement `RunCommand` with all four non-negotiables; verify a hung `dotnet run` gets killed cleanly at the timeout.
2. Wire the three-class gate into your loop; confirm a declined command flows back as information and the agent re-plans.
3. The capstone: a repo with a deliberately broken unit test — one prompt, zero human edits, green tests. Save that transcript; it's your Phase 1 diploma (and genuinely good interview material).
