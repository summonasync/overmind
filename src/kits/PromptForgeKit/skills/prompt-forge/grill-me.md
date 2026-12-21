# Grill-me — the interview protocol

Grill the request before forging the prompt. Two rounds of Socratic questions; every
question carries proposed answers. You interrogate, the user picks, edits or overrides.
The community pattern this formalizes: grill-me interview skills (interrogate first,
artifact second).

## Iron rules

- Every question ships 2–3 concrete proposed answers plus your recommendation. A bare
  question is a broken contract — the caller came to pick, not to compose.
- ≤3 questions per round. One round = one message.
- Target 2 rounds. A third only when an answer opened a load-bearing unknown.
- Unanswered topic → stated assumption in the deliverable. Never silence, never nagging.

## Sufficient signal — stop when all true

- Target surface known: what executes the prompt and where it sits.
- Task shape and success criteria stated, or assumed-and-recorded.
- Input → output contract understood.
- Constraints, failure posture and format covered or consciously waived.

Stopping is a skill: past sufficient signal, extra rounds are theft of the caller's
attention. Ship with assumptions.

## Round 1 — shape

1. **Surface.** Where does this prompt run?
   (a) agent system prompt / runtime persona — (b) one-shot task prompt (API or chat)
   — (c) reusable skill or CLAUDE.md section. Recommendation: whichever the ask implies;
   say which and why.
2. **Job.** What must the prompt produce, and what does «done well» look like?
   Propose 2–3 success criteria the user can edit.
3. **Contract.** What arrives (inputs, files, tools, environment) and what must come
   out (format, schema, length)? Propose the contract shape.

## Round 2 — edges

4. **Constraints.** Hard limits: token budget, no-tools, style guide, model/runtime
   quirks? Propose defaults if none given.
5. **Failure posture.** Malformed, missing or adversarial input — should the prompt
   ask, assume, or degrade? Propose one, name the trade-off.
6. **Examples & evaluation.** Do few-shot examples exist? How will the prompt be
   TESTED — propose 3 trial inputs to validate after delivery.

## fast-shot assumption checklist (state, don't ask)

One bullet each, ≤5 total, in the deliverable:

- surface — what will run this prompt
- task shape — the job and its success criterion
- I-O contract — in/out as assumed
- format — output shape assumed
- failure posture — degrade/ask/assume as assumed
