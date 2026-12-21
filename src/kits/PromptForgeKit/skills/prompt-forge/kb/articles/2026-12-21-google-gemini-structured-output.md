---
source: https://docs.cloud.google.com/gemini/platform/models/capabilities/control-generated-output
accessed: 2026-12-21
title: Structured output (Gemini platform)
publisher: Google Cloud
---

1. A response schema is a blueprint the model always follows — "guarantee that a
   model's generated output always adheres to a specific schema". Schema + JSON mime
   type together give valid JSON; the mime type ALONE is only "a strong hint" with a
   small risk of malformed output.
2. No schema available? Fall back to a client-side JSON validator with a retry
   mechanism — their named best practice for prompt-only enforcement.
3. Do NOT duplicate the schema in the prompt — "Don't also specify the schema in the
   prompt. Doing both can reduce performance." The contract lives in exactly one place.
4. Field names and per-field descriptions carry the intent: iterate on schema
   descriptions first. If you must discuss the schema in the prompt (rare, for
   examples or nuance), mirror the EXACT field order of the schema — mixing field
   order between prompt and schema causes output errors.
5. Output follows schema key order; use `propertyOrdering` to control generation
   order explicitly (defaults to alphabetical otherwise).
6. Enums constrain labels to the closed set you define — the model cannot invent
   `good`/`bad` variants of your `positive`/`negative`.
7. Schema size counts against the input token limit; over-constrained schemas (long
   property names, big enums, many optionals, nested arrays, complex formats) can
   hard-fail with a 400 — simplify before adding constraints.
8. A low `max_output_tokens` truncates or empties output even with a schema set; on
   thinking models the cap includes thinking tokens.
