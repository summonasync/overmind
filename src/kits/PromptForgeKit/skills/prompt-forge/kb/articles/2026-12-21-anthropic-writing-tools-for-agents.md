---
source: https://www.anthropic.com/research/writing-tools-for-agents
accessed: 2026-12-21
title: Writing effective tools for AI agents
publisher: Anthropic
---

1. Tools are a contract between deterministic systems and non-deterministic agents:
   design for agent affordances, not API fidelity — an agent may call the tool, answer
   from general knowledge, or hallucinate a parameter. Validated via internal Slack/Asana
   tool evals with held-out test sets.
2. Fewer, higher-leverage tools beat many narrow wrappers. Consolidate chained operations
   into one tool (`schedule_event` over `list_users` + `list_events` + `create_event`;
   `search_logs` over `read_logs`). Overlapping tools distract agents from efficient
   strategies.
3. Namespace tool names by service and resource (`asana_projects_search`) to delineate
   boundaries; prefix vs suffix choice measurably affected their tool-use evals — pick
   via evaluation, not taste.
4. Tool descriptions are prompt engineering. Write them as onboarding for a new hire:
   make implicit context explicit (specialized query formats, niche terminology,
   relationships between resources). Parameter names must be unambiguous (`user_id`,
   not `user`); enforce with strict data models.
5. Return high-signal context: prefer natural-language names over raw UUIDs — resolving
   UUIDs to readable identifiers measurably improved retrieval precision and reduced
   hallucinations in their evals. Offer a `response_format` enum (concise/detailed) so
   the agent trades tokens for identifiers when it needs them.
6. Budget tool-response size: pagination, range selection, filtering, truncation with
   sensible defaults (Claude Code caps tool responses at 25,000 tokens). Truncation
   messages should steer the agent toward targeted follow-up queries.
7. Error responses must teach the fix — specific, actionable improvement text instead of
   opaque codes or tracebacks; prompt-engineer errors like any other model-facing text.
8. Small description refinements can yield dramatic gains (their claim: Sonnet 3.5's
   SWE-bench Verified state-of-the-art came after precise tool-description refinement —
   asserted, not demonstrated in this article).
9. Evaluate before believing: eval tasks grounded in real-world complexity (dozens of
   tool calls), verifiers tolerant of formatting variance, no overspecification of
   expected tool paths. Response structure (XML/JSON/Markdown) has no universal winner —
   choose by eval.
