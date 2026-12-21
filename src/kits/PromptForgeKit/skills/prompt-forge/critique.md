# Critique rubric — C1–C8

The ceremony's phase 3 scores a draft against all eight items; fast-shot checks C1,
C2, C4 only. Findings carry severity (blocker / should-fix / nit), the rubric id, and
a concrete fix — not advice, the actual replacement text. A pass with zero blockers and
zero should-fixes ends the refinement loop early.

| id | Item | The question |
|---|---|---|
| C1 | Contradictions | Do any two instructions fight? Which one wins on a literal read? |
| C2 | Ambiguity | Would two competent readers implement different behaviors from this text? |
| C3 | Testability | Is every requirement checkable against a concrete input, or is it decoration? |
| C4 | Format enforcement | Is the output contract mechanical — schema, template, fixed section list — or adjectives? |
| C5 | Gold-plating | Which sections, rules or examples nobody asked for can be cut without loss? |
| C6 | Failure handling | For malformed, missing and adversarial input: is the posture explicit (ask / assume / degrade)? |
| C7 | Token bloat | What restates the obvious, duplicates another section, or trims without loss? |
| C8 | Injection surface | Can user-controlled text overwrite the prompt's own instructions? Is untrusted content framed as data? |

## How to read the rubric

- C1–C4 are correctness: a draft failing any of them cannot ship as a blocker-free pass.
- C5–C7 are economy: should-fix by default, nit when the bloat is load-bearing for a
  reason the author can name.
- C8 is security: any real overwriting path is a blocker, always.
- Where a C-item maps to a canon section (`prompt-canon.md`), the finding cites the
  section: the fix is then «make the draft match the canon», not a freeform opinion.
- Severity vocabulary: **blocker** = ships broken or unsafe; **should-fix** = quality
  debt visible to the reader; **nit** = taste, fix only if already touching that line.

## The verdict

End every critique pass with one line: `critique: PASS` (nothing above nit) or
`critique: 2 blockers, 1 should-fix` — counts by severity, ids listed. The refinement
loop runs on that line, not on vibes.
