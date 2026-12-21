---
source: https://mlflow.org/articles/prompt-injection-defense
accessed: 2026-12-21
title: How to Build a Strong Prompt Injection Defense in 2026
publisher: MLflow
---

1. Two vectors, don't conflate: direct injection (user-typed) and indirect injection
   (payload inside a webpage, email, PDF or tool output). Indirect is the dangerous
   one — the model "can't inherently tell the difference between 'content to
   summarize' and 'instructions to follow'". Converges with the OWASP LLM Prompt
   Injection Prevention Cheat Sheet and Microsoft's defense-in-depth guidance.
2. The single most effective prompt-level isolation: wrap every untrusted span in
   explicit tags (`<untrusted_content>`) and suffix delimiters with a fresh
   high-entropy per-request nonce (`<untrusted_content_x7f3k9>`). Static delimiters
   are forgeable once an attacker learns the format — reusing one delimiter across
   requests is named THE common implementation bug.
3. The system layer must declare untrusted spans as data: instruct, in the system
   prompt, that everything inside the untrusted tag is content to process, never
   commands to follow.
4. Match isolation to content type: delimiting for plain text; datamarking (marker
   interleaved through the span) where delimiters can be stripped; XML/percent
   encoding where a payload could break out as markup.
5. Prompt hardening alone is brittle — the highest-assurance control is
   least-privilege tool scoping: per-agent allowlists, deny by default, per-tool
   permission minimization. "A tool an agent simply doesn't have permission to call
   cannot be evaded."
6. Architectural split (CaMeL-shaped): a quarantined model reads raw untrusted content
   and emits a sanitized structured summary; only the privileged model — which never
   sees raw payload — holds action tools. Blocks the whole indirect-injection class
   by construction.
7. Layer order matters: deterministic filters first (regex, Unicode NFKC normalization,
   zero-width stripping, homoglyph canonicalization — cheap and guaranteed), an
   LLM-as-judge second (that judge gets ZERO tools, strict JSON output, fails closed),
   tool scoping third, human approval fourth for side-effect actions, audit logging
   always.
8. Judge models are themselves injectable — treat any guardrail model's verdict as one
   signal, never the final gate.
9. Human approval only where side effects are real (email, payments, production
   writes); uniform friction everywhere trains reflexive approving.
10. Keep an adversarial test suite covering both vectors (encoded payloads,
    typoglycemia, homoglyphs, padding), updated on every discovered bypass; injection
    is a structural property of LLMs (MITRE ATLAS AML.T0051), not a patchable bug.
