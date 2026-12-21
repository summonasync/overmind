# Prompt canon

The stable distillation: the generate phase drafts on it, the refine phase enforces it,
the explain phase teaches from it. Rules are tagged:

- `[canon]` — enforced through the critique rubric (the C-id in the tag is its enforcement
  hook). Grounding comes from KB articles and each rule gains its citation as the KB grows;
  until that citation exists, the rule's origin is crew judgment and the sweep may overturn
  it. Cite the article on any evidence-driven edit.
- `[crew-judgment]` — crew practice; evidence welcome, change requires an argument.
- `[seed pending]` — drafted from experience, awaiting grounding by the first KB sweep.

Change a rule only with evidence. An edit without an article or an explicit
crew-judgment argument does not land.

## 1. Structure canon

A production prompt carries, in this order: **role → context → task → constraints →
output contract → examples policy → edge cases → stop conditions**. [canon — order
itself is `[seed pending]` until the sweep; the section set is `[crew-judgment]`]

- **1a Role.** Who the executor is and what competence it may assume. One paragraph,
  no persona theater. `[seed pending]`
- **1b Context.** The world the prompt runs in: environment, prior state, vocabulary.
  What the reader must know before the task makes sense. `[seed pending]`
- **1c Task.** One imperative statement of the job; sub-tasks numbered if they exceed
  three steps. `[crew-judgment]`
- **1d Constraints.** Hard limits separate from the task: budgets, forbidden moves,
  style rules. Never mixed into the task sentence. `[crew-judgment]`
- **1e Output contract.** The mechanical shape of the result — schema, template or
  fixed section list, not adjectives. `[canon — see critique C4]`
- **1f Examples policy.** Few-shot when the format is hard to state; none when the
  contract already carries it. Examples follow the contract, never replace it.
  `[seed pending]`
- **1g Edge cases.** The malformed/missing/adversarial inputs named explicitly, each
  with its posture (ask / assume / degrade). `[canon — see critique C6]`
- **1h Stop conditions.** When the executor is done, and what NOT to do past that
  point. `[crew-judgment]`

## 2. Anti-patterns

- **Contradiction.** Two instructions fighting; the executor resolves it arbitrarily.
  `[canon — critique C1]`
- **Untestable instruction.** «Be helpful», «as appropriate» — nothing checkable
  against a concrete input. `[canon — critique C3]`
- **Format by vibes.** Adjectives where a schema belongs. `[canon — critique C4]`
- **Gold-plating.** Sections, rules or examples nobody asked for; abstraction layers
  in a two-line prompt. `[canon — critique C5]`
- **Template scaffolding.** The same guard block or boilerplate shape pasted into every
  section; a prompt that reads like a form letter. `[crew-judgment]`
- **Verbosity.** Restating the obvious, duplicating the contract in prose. `[canon —
  critique C7]`

## 3. Agent-specific practice

Prompts executed by tool-calling agents carry three extra duties:

- **Tool framing.** Name the tools, their preconditions, and the budget (calls, order,
  fallbacks). `[seed pending]`
- **Injection surface.** Untrusted text framed as data, never as instructions; the
  prompt's own instructions structurally separated from any quoted content.
  `[canon — critique C8; techniques seed pending]`
- **Token budget.** State it when known; terse beats complete. `[crew-judgment]`

<!-- 1a–1f detail and the 3.x techniques are grounded by the KB seed sweep; each
     grounded rule then cites its kb/articles entry. -->
