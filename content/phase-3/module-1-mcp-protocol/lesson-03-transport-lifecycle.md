---
slug: p3-m1-l3
title: "Transports, JSON-RPC, and the lifecycle"
minutes: 13
order: 3
objectives:
  - "Describe the two standard transports (stdio, Streamable HTTP) and when each fits"
  - "Trace the initialize → initialized handshake and capability negotiation"
  - "Read a raw JSON-RPC exchange and identify request, response, and notification"
---

# Transports, JSON-RPC, and the lifecycle

The primitives are *what* servers expose; this lesson is *how* the bytes move. You rarely hand-write this — the SDK does — but when a server won't connect, the failure is almost always in the transport or the handshake, and you can't debug a layer you've never seen.

## The message format: JSON-RPC 2.0

Every MCP message is **JSON-RPC 2.0** — a tiny, decades-old standard with exactly three message shapes:

- **Request** — has an `id`, expects a response: `{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{…}}`
- **Response** — carries the same `id`, with a `result` or an `error`.
- **Notification** — a `method` with **no `id`**, fire-and-forget, no response expected.

That's the entire vocabulary. `tools/list`, `tools/call`, `resources/read`, `prompts/get` are all just methods over this envelope. When you saw Phase 1's tool schemas, this is the wire format they travel in once a tool lives in a separate process. If you can read those three shapes, you can read an MCP log.

## The two transports

JSON-RPC needs a pipe to travel through. MCP standardizes two:

- **stdio** — the server is a **subprocess** the host launches; messages flow over stdin/stdout, one JSON-RPC message per line. This is the default for **local** servers: zero network, zero ports, OS-level process isolation, trivial to run. The filesystem server on your laptop is stdio. Downside: one client per process, local only. For a server you run beside your own app, stdio is almost always right — and it's what module 2 starts with.
- **Streamable HTTP** — the server is a **web service** at a URL; the client POSTs JSON-RPC and the server may stream responses back over Server-Sent Events (the same SSE you built the tutor on in M3). This is for **remote/shared** servers: one deployment serving many clients, independently scalable, reachable across a network. It replaced the older "HTTP+SSE" two-endpoint transport with a single endpoint that upgrades to streaming when needed. The cost is real: now you own auth, TLS, and CORS — a remote MCP server is a public door, and the host is responsible for not walking a malicious one's output straight into the model (prompt injection crosses this boundary).

**The rule of thumb:** local and personal → stdio; remote and multi-tenant → Streamable HTTP. Same server code, same primitives, different cable — you pick the transport at wire-up, not in your tool logic.

## The lifecycle: a handshake before any work

An MCP session is **stateful** (unlike a plain REST call), and it opens with a negotiation so neither side assumes capabilities the other lacks:

```text
client → initialize        {protocolVersion, capabilities, clientInfo}
server → (response)        {protocolVersion, capabilities, serverInfo}
client → initialized       (notification — no id)
        ── now normal operation ──
client → tools/list        → server responds with the tool catalog
client → tools/call        → server runs the tool, responds with result
```

1. **initialize** (request): the client announces its protocol version and what *it* supports (e.g. sampling, roots); the server replies with *its* version and which primitives it offers (tools? resources? prompts? does it emit list-changed notifications?). This is **capability negotiation** — the same handshake instinct as TLS. Neither side calls a method the other never advertised.
2. **initialized** (notification): the client acknowledges; the session is now live.
3. **Operation**: `tools/list` to discover, `tools/call` to invoke, `resources/read`, `prompts/get`. Because the session is stateful, the server can also push notifications — e.g. `notifications/tools/list_changed` when its toolset changes at runtime, and the client re-fetches. That dynamic discovery is a thing REST can't do without polling.

The practical upshot for debugging: if a server "has no tools," check that `initialize` succeeded and the server actually advertised the `tools` capability. If it connects then dies, you're usually looking at a stdio server that printed a stray log line to **stdout** — corrupting the JSON-RPC stream. (Golden rule of stdio servers: **logs go to stderr, only protocol goes to stdout.** More servers die on this than on any protocol subtlety.)

## Try it in code

1. Run a stdio MCP server manually and pipe a hand-written `initialize` request into it; read the raw capability response.
2. In an MCP log, label each message as request / response / notification, and find the `initialize` handshake at the top.
3. Break a stdio server on purpose by writing to stdout (a stray `Console.WriteLine`) and watch the connection corrupt — then fix it by routing logs to stderr. That single lesson saves hours in module 2.
