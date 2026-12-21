---
source: https://claude.com/resources/articles/best-practices-for-prompt-engineering
accessed: 2026-12-21
title: Prompt engineering best practices for 2026
publisher: Claude by Anthropic
---

1. Be explicit; lead with action verbs; state what the output must include, not just
   what to work on. Ambiguity is the model's room for misinterpretation.
2. Provide the *why* behind constraints — a motivated rule ("paragraphs because I find
   prose easier to read than bullets") lets the model make better calls on adjacent,
   unstated decisions. Context includes motivation, not just world state.
3. Specificity = clear constraints + relevant context + desired output structure +
   restrictions. «Be helpful» fails precisely because it names none of these.
4. Examples policy: start with one example (one-shot); add more only if output still
   misses. Use examples when the format is easier to show than describe, or simple
   instructions already proved inconsistent.
5. Modern models copy example details closely — the article warns examples must align
   with desired behavior and must not contain patterns you want avoided. Examples are a
   behavior anchor, not decoration.
6. Give explicit permission for uncertainty ("use null rather than guessing", "say so
   rather than speculating") to reduce hallucination — an edge-case posture stated in
   the prompt.
7. Format enforcement is mechanical, not adjectival: prefill the response start (API) or
   "Begin your response with an opening brace"; give the exact skeleton; say "ONLY valid
   JSON with no preamble". Tell the model what TO do, not what NOT to do; the prompt's
   own style influences the output style.
8. Chain of thought: prefer the platform's extended-thinking feature when available;
   structured CoT with tags separates reasoning from the answer.
9. XML tags are demoted from recommended default: modern models read structure without
   them. Keep them only when mixing many content types or needing absolute boundary
   certainty. Clear headings and explicit references work with less overhead.
10. Role prompting is demoted too: heavy persona theater limits helpfulness — "explicit
    perspective > persona". Role only for consistent tone across many outputs or a
    required persona. "The best prompt isn't the longest or most complex... minimum
    necessary structure" — explicit anti-gold-plating stance; and prompt chaining
    (focused subtasks) beats one mega-prompt for complex work.
