---
slug: p3-m1-l1
title: "What MCP is and the problem it kills"
minutes: 13
order: 1
objectives:
  - "Explain the M×N integration problem MCP was designed to collapse into M+N"
  - "Place MCP correctly relative to Phase 1's tool calling — protocol, not a new capability"
  - "Identify the host / client / server roles and what each owns"
---

# What MCP is and the problem it kills

In Phase 1 you gave a model tools: you wrote a C# function, described it as an `AIFunction`, and the agent loop called it. That works — until you want the *same* tool available in Claude Desktop, in your IDE, in a colleague's Python agent, and in your own app. You'd re-implement the wiring four times, in four languages, against four different tool-calling conventions. The **Model Context Protocol (MCP)** exists to make you write it once.

## The M×N problem

Every AI application needs to connect to external systems — your file system, GitHub, a database, Jira, a search index. Every one of those connections is a bespoke integration. With **M** AI apps and **N** systems to connect, you're on the hook for **M×N** integrations, and each app vendor re-solves the same GitHub connector the next one already built.

This is the exact shape of a problem the industry has solved before. Before the **Language Server Protocol (LSP)**, every editor needed a custom plugin for every language — M editors × N languages. LSP defined one protocol; now any LSP-speaking editor gets any LSP-speaking language for free. **M×N collapsed to M+N.** MCP is LSP's idea aimed at AI: define one open protocol for "how an application feeds tools and context to a model," and any MCP host can talk to any MCP server. Anthropic introduced it in November 2024 and open-sourced it; it is now implemented across many vendors and languages, which is the whole point — a protocol only one company uses is just an API.

The tagline that stuck: **MCP is a USB-C port for AI applications.** One standardized connector; plug in any compliant peripheral.

## MCP does not give the model a new ability

This is the misconception to kill early. MCP invents no new model capability. The model could already call tools (Phase 1). MCP standardizes the **plumbing around** tool calling so the tools become portable across applications and process boundaries. Concretely, it answers questions Phase 1's in-process `AIFunction` never had to: How does an app *discover* what tools a server offers, at runtime, without recompiling? How do tools live in a *separate process* — even a different machine, a different language, maintained by a different team? How does a server describe not just tools but also readable **context** and reusable **prompts** in one wire format?

So the mental model is: **Phase 1 taught the agent loop; MCP is how the loop's tools arrive from the outside world** — dynamically, cross-process, cross-vendor.

## The three roles

MCP is a client-server protocol with three roles. Keep them straight, because "client" and "server" are counterintuitive here (as in LSP, the *server* is the humble tool provider, not the AI):

- **Host** — the AI application the user interacts with: Claude Desktop, an IDE extension, Claude Code, or *your* app (the one you build in module 2's client half). The host owns the LLM interaction and decides which servers to connect to. It enforces trust and permission — the host is the security boundary.
- **Client** — a connector *inside* the host, one per server, maintaining a stateful 1:1 session. If the host connects to three servers, it runs three clients. The client speaks the protocol; the host manages the clients.
- **Server** — an external program exposing capabilities (tools, resources, prompts) over the protocol. A GitHub server, a filesystem server, a Postgres server — or the AgentAcademy-flavored C# server you'll build in module 2. Servers are small, focused, and know nothing about which LLM is on the other end.

![MCP architecture: a host runs one client per server, connecting over stdio or HTTP to independent tool servers](/content/phase-3/module-1-mcp-protocol/diagrams/mcp-architecture.svg)

The payoff of the role split: the server author never thinks about models, prompts, or the agent loop; the host author never re-implements the GitHub connector. Each side evolves independently against a fixed contract. That contract — the primitives and the lifecycle — is the next two lessons.

## Where it fits your stack

The .NET AI stack you learned in Phase 1 (module 3) plugs straight in. On the **client** side, the official C# SDK turns a connected server's tools into the same `AIFunction` list you already hand to `IChatClient` — MCP tools and local tools are indistinguishable to the agent loop. On the **server** side, you expose C# methods with attributes and the SDK does the protocol. You already know both ends conceptually; MCP is the standardized cable between them.

## Try it in code

1. Install an existing MCP server (e.g. the filesystem or GitHub reference server) into Claude Desktop or Claude Code and watch new tools appear in the tool list without you writing any code — that runtime discovery *is* MCP.
2. Sketch your last integration project as an M×N grid: how many app-to-system connectors did it really contain, and which ones would have been free under a shared protocol?
3. Read the JSON the host and server exchange (Claude Code can show MCP logs) — you'll recognize tool schemas identical in spirit to Phase 1's function descriptions.
