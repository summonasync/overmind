---
source: https://developers.openai.com/cookbook/examples/gpt-5/gpt-5_prompting_guide
accessed: 2026-12-21
title: GPT-5 prompting guide
publisher: OpenAI Cookbook
---

1. Contradictions are a first-class failure mode: GPT-5 "expends reasoning tokens
   searching for a way to reconcile the contradictions rather than picking one
   instruction at random" — a vague or self-fighting prompt damages it more than other
   models. Their fix ritual: audit the prompt library, resolve every conflict with an
   explicit carve-out (e.g. "Do not do lookup in the emergency case").
2. State stop conditions explicitly, and scale the ask-first threshold by action risk:
   checkout/payment and file-deletion get a LOW uncertainty threshold (always clarify),
   search/grep get a HIGH one (never interrupt). Also outline safe vs unsafe actions and
   when handing back to the user is acceptable.
3. Calibrate agentic eagerness with a named budget block: `<context_gathering>` with
   search depth, early-stop criteria ("you can name exact content to change", "top hits
   converge ~70%"), and absolute tool-call caps. Pair a tight budget with an escape
   hatch clause ("even if it might not be fully correct") — without it the model
   fights the budget.
4. For more autonomy, a `<persistence>` block: keep going until fully resolved, never
   hand back on uncertainty, decide the most reasonable assumption, proceed, and
   document it afterwards. Persistence reminders are critical at low reasoning effort to
   prevent premature termination.
5. Tool preambles are trained behavior you can steer: restate the goal, outline the
   plan, narrate each tool step, then summarize completed work distinctly from the plan.
6. Peak performance when separable tasks split across multiple agent turns — one turn
   per task.
7. Verbosity is controllable in two layers: global default (API parameter) plus
   natural-language per-context overrides. Cursor's production tuning: low verbosity
   globally, high verbosity only inside coding tools; user-configurable rules files gave
   the most reliable steering (asserted as their reported experience).
8. Structured, scoped prompts yield the most reliable results (Cursor's finding);
   direct explicit instruction beats clever phrasing.
9. Minimal reasoning effort needs compensating prompt structure: brief up-front
   explanation, thorough tool preambles, maximally disambiguated tool instructions,
   prompted planning.
10. Markdown is off by default in the API and must be induced by prompt; structured
    output adherence comes from API schema features, not prompt phrasing (the guide's
    own format guidance leans on API-level controls, e.g. verbosity parameters and
    Responses API persistence).
