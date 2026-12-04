---
id: TASK-1063
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-04
depends-on: []
blocks: []
related: [TASK-1062, TASK-531]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Birko.AI: trace and measure every LLM provider call (OpenTelemetry GenAI)

## Context

Asked for by DraCode (its TASK-124, Birko telemetry in the Aspire dashboard); the user chose "build it" with one span per
request covering its retries (2026-12-04). Birko.AI emitted no telemetry: no ActivitySource or Meter outside Birko.Telemetry's
store wrappers, so an LLM call never showed up as a span.

## Acceptance criteria

- [x] `LlmTelemetryConventions` (Birko.AI.Contracts, the one producer): source and meter `Birko.AI`, OpenTelemetry GenAI
      tag and metric names.
- [x] `LlmProviderBase.SendMessageAsync` / `SendMessageStreamingAsync` are non-virtual and instrument the call around the
      provider's `SendMessageCoreAsync` / `SendMessageStreamingCoreAsync` (rule 12); the 16 providers moved to the Core
      methods. One `chat {model}` span per call, retries included; a streamed call's span ends when the stream ends, when
      the response is disposed unread, or at once when it failed to connect.
- [x] Tags: provider (`TelemetryProviderName`, without the model Ollama / Z.AI / the compatible base put into `Name`),
      request model, response model, input / output tokens, finish reason, streaming; on failure `error.type` (the
      `LlmFailureKind`, or the exception type, a cancellation included) and status Error. No prompt or response text.
- [x] Metrics: `gen_ai.client.operation.duration` (s), `gen_ai.client.token.usage` (input / output), `birko.ai.client.errors`.
- [x] `AddBirkoOpenTelemetry` adds the `Birko.AI` source and meter (`BirkoTelemetryConventions.AiSourceName`, pinned equal
      to the producer by a test, which also fails when the registration is removed).
- [x] Tests: `Task1063LlmTelemetryTests` (real Claude / OpenAI / Ollama providers over a fake handler, ActivityListener and
      MeterListener; 7) and `Task1063AiSourceTests` (2). Without the change they do not compile. Regression: every test
      project importing Birko.AI, Birko.AI.Contracts, Birko.AI.Providers or Birko.Telemetry passes; the Sandbox builds.
- [x] Docs: Birko.AI, Birko.AI.Contracts, Birko.AI.Providers, Birko.Telemetry.OpenTelemetry, docs/ai.md, docs/telemetry.md,
      Recent Updates.

## Human test plan

Verified by DraCode when its ServiceDefaults call `AddBirkoOpenTelemetry`: run DraCode under Aspire, make one Dragon
request, and in the Aspire dashboard's Traces see one `chat <model>` span under it with the provider, model and token
tags; force a failure (a wrong API key) and see an Error span with `error.type = Unauthorized`; Metrics shows
`gen_ai.client.operation.duration` and `gen_ai.client.token.usage` under the `Birko.AI` meter.

## Outcome (2026-12-04)

Done; signed off by the user. Verified by DraCode in its Aspire dashboard (TASK-124): a Dragon reply shows a `chat glm-5.3`
span (1.75 s) with its HTTP POST to api.z.ai as a child.
