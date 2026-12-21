# Prompt canon

The stable distillation: the generate phase drafts on it, the refine phase enforces it,
the explain phase teaches from it. Rules are tagged:

- `[canon]` — enforced through the critique rubric (the C-id in the tag is its enforcement
  hook). Grounding comes from KB articles and each rule gains its citation as the KB grows;
  until that citation exists, the rule's origin is crew judgment and the sweep may overturn
  it. Cite the article on any evidence-driven edit.
- `[crew-judgment]` — crew practice; evidence welcome, change requires an argument.
- `[seed pending]` — drafted from experience, awaiting grounding by the first KB sweep.
- `[grounded: <slug>]` — a former `[seed pending]` rule now backed by that
  `kb/articles/` entry.
- `[crew-judgment — supported: <slug>]` — crew rule with direct evidence behind it;
  changing it still requires an argument.
- Combined form `[canon — critique CN; supported|grounded: <slug>]` — a rubric-enforced
  rule that also carries its evidence citation; both halves read as their own entries
  above.

Change a rule only with evidence. An edit without an article or an explicit
crew-judgment argument does not land.

## 1. Structure canon

A production prompt carries, in this order: **role → context → task → constraints →
output contract → examples policy → edge cases → stop conditions**. [canon — the
section set is `[crew-judgment]`, supported across the kb articles (all eight sections
appear in the 2026-12-21 sweep); the order itself stays `[seed pending]` — no kept
source prescribes a full ordering]

- **1a Role.** Who the executor is and what competence it may assume. One paragraph,
  no persona theater: a role earns its place only when the persona carries a real
  constraint (consistent tone, required persona, domain framing); otherwise state the
  perspective explicitly — decorative or over-constrained roles limit helpfulness.
  `[grounded: 2026-12-21-anthropic-prompting-best-practices]`
- **1b Context.** The world the prompt runs in: environment, prior state, vocabulary.
  What the reader must know before the task makes sense — including the *why* behind
  each constraint, since a motivated rule lets the executor make better calls on
  adjacent, unstated decisions. `[grounded: 2026-12-21-anthropic-prompting-best-practices]`
- **1c Task.** One imperative statement of the job; sub-tasks numbered if they exceed
  three steps. `[crew-judgment]`
- **1d Constraints.** Hard limits separate from the task: budgets, forbidden moves,
  style rules. Never mixed into the task sentence. `[crew-judgment]`
- **1e Output contract.** The mechanical shape of the result — schema, template or
  fixed section list, not adjectives. The contract lives in exactly one place: when an
  API-level response schema exists, the prompt defers to it and never restates it; a
  mechanical trigger («begin with {») beats a description. `[canon — see critique C4;
  grounded: 2026-12-21-google-gemini-structured-output,
  2026-12-21-anthropic-prompting-best-practices]`
- **1f Examples policy.** Start with one example; add more only after an observed
  miss. Use examples when the format is easier to show than describe, or plain
  instructions already proved inconsistent. Examples follow the contract, never
  replace it: they must model the desired behavior exactly (executors copy example
  details, including the ones you want avoided), and the contract itself is never
  restated in prose beside its schema. `[grounded: 2026-12-21-anthropic-prompting-best-practices,
  2026-12-21-google-gemini-structured-output]`
- **1g Edge cases.** The malformed/missing/adversarial inputs named explicitly, each
  with its posture (ask / assume / degrade); a stated uncertainty posture («use null
  rather than guessing») is the minimum form. `[canon — see critique C6; supported:
  2026-12-21-anthropic-prompting-best-practices]`
- **1h Stop conditions.** When the executor is done, and what NOT to do past that
  point; scale the clarify-first threshold to the action's risk (destructive tools
  stop and ask, read-only tools never interrupt). `[crew-judgment — supported:
  2026-12-21-openai-gpt5-prompting-guide]`

## 2. Anti-patterns

- **Contradiction.** Two instructions fighting; the executor resolves it arbitrarily —
  or worse, burns reasoning tokens hunting for a reconciliation that isn't there.
  `[canon — critique C1; supported: 2026-12-21-openai-gpt5-prompting-guide]`
- **Untestable instruction.** «Be helpful», «as appropriate» — nothing checkable
  against a concrete input. `[canon — critique C3]`
- **Format by vibes.** Adjectives where a schema belongs. `[canon — critique C4]`
- **Gold-plating.** Sections, rules or examples nobody asked for; abstraction layers
  in a two-line prompt. `[canon — critique C5]`
- **Template scaffolding.** The same guard block or boilerplate shape pasted into every
  section; a prompt that reads like a form letter. `[crew-judgment]`
  > Amendment suggestion (2026-12-21 sweep, 2026-12-21-openai-gpt5-prompting-guide):
  > qualify the rule — named, single-purpose guard blocks in their one proper place
  > (OpenAI's `<persistence>`, `<context_gathering>`, `<tool_preambles>`) are
  > recommended agent practice, not scaffolding; the anti-pattern should target only
  > the same block pasted across multiple sections. Not applied — needs crew sign-off.
- **Verbosity.** Restating the obvious, duplicating the contract in prose. «The best
  prompt isn't the longest or most complex… minimum necessary structure.» `[canon —
  critique C7; supported: 2026-12-21-anthropic-prompting-best-practices]`

## 3. Agent-specific practice

Prompts executed by tool-calling agents carry three extra duties:

- **Tool framing.** Name the tools, their preconditions, and the budget (calls, order,
  fallbacks). Sharp form: few high-leverage, consolidated tools beat many narrow
  wrappers; tool names namespaced and parameter names unambiguous (`user_id`, not
  `user`); descriptions written as new-hire onboarding with implicit context made
  explicit; responses return high-signal context (readable names over raw IDs),
  token-capped with sensible defaults, and errors that teach the fix.
  `[grounded: 2026-12-21-anthropic-writing-tools-for-agents,
  2026-12-21-openai-gpt5-prompting-guide]`
- **Injection surface.** Untrusted text framed as data, never as instructions; the
  prompt's own instructions structurally separated from any quoted content.
  Techniques: delimit untrusted spans with fresh per-request nonce suffixes (static
  delimiters are forgeable once observed); the system layer states that the span's
  contents are data to process, never commands; pick isolation per content type
  (delimit / datamark / encode). Prompt wording alone stays brittle — real assurance
  is least-privilege tool scoping and keeping action tools away from any model that
  reads raw untrusted content. `[canon — critique C8; grounded:
  2026-12-21-mlflow-prompt-injection-defense]`
- **Token budget.** State it when known; terse beats complete. Global-terse plus
  scoped-verbose overrides is the production shape (low verbosity globally, high only
  where output density pays). `[crew-judgment — supported:
  2026-12-21-openai-gpt5-prompting-guide]`

<!-- Grounded by the 2026-12-21 seed sweep; every grounded rule cites its kb/articles
     entry. Still ungrounded: the section ORDER itself (1), rules 1c and 1d, and the
     template-scaffolding amendment awaiting crew sign-off. -->
