# KB manifest — prompt-forge

last-refresh: 2026-12-21

## Articles
| file | source | one-line takeaway |
|---|---|---|
| articles/2026-12-21-anthropic-writing-tools-for-agents.md | https://www.anthropic.com/research/writing-tools-for-agents | Few high-leverage namespaced tools; descriptions are prompt engineering; high-signal token-budgeted responses; evaluate, don't guess. |
| articles/2026-12-21-anthropic-prompting-best-practices.md | https://claude.com/resources/articles/best-practices-for-prompt-engineering | Explicit beats persona; motivated constraints; one-shot examples that model desired behavior exactly; mechanical format enforcement; minimum necessary structure. |
| articles/2026-12-21-openai-gpt5-prompting-guide.md | https://developers.openai.com/cookbook/examples/gpt-5/gpt-5_prompting_guide | Contradictions burn reasoning tokens — audit them out; explicit stop conditions with per-tool risk thresholds; eagerness/persistence budget blocks; preambles. |
| articles/2026-12-21-google-gemini-structured-output.md | https://docs.cloud.google.com/gemini/platform/models/capabilities/control-generated-output | Schema in exactly one place — never duplicate it in the prompt; mirror schema field order if prose must mention it; enums close the label set. |
| articles/2026-12-21-mlflow-prompt-injection-defense.md | https://mlflow.org/articles/prompt-injection-defense | Nonce-suffixed delimiters for untrusted spans, declared as data; prompt hardening alone is brittle — tool scoping and the privileged/quarantined split carry the assurance. |

## Rejected
| source | reason |
|---|---|
| https://thomas-wiegold.com/blog/prompt-engineering-best-practices-2026 | Rehashed caching-placement tips, no original substance. |
| https://pecollective.com/blog/prompt-engineering-best-practices | Listicle; five generic rules restated from vendor docs. |
| https://www.cognativ.com/blog/prompt-engineering-best-practices | Checklist listicle, no evidence. |
| https://www.news.aakashg.com/p/prompt-engineering | Hype marketing ("$50M ARR companies"); framework rehash. |
| https://superprompts.app/blog/agentic-ai-prompt-engineering-best-practices-2026 | Vendor blog plugging its own product; thin claims. |
| https://www.guidde.com/knowledge-hub/best-practices-for-ai-prompts-guide | Beginner listicle from a SaaS vendor. |
| https://stevesailab.com/blog/best-practices-for-training-ai-models-with-prompts | Acronym-framework rehash (C.L.E.A.R.). |
| https://agenticlibrary.net/library/gpt-5-prompting-guide | Condensed copy of the OpenAI guide — read the primary instead. |
| https://laxmikumars.medium.com/writing-effective-tools-for-ai-agents-lessons-from-anthropic | Rehash of the Anthropic article. |
| https://the-decoder.com/openai-publishes-prompting-guide-for-gpt-5-1 | Press coverage of a guide that is itself primary and free. |
| https://aibreakfast.beehiiv.com/p/openai-publishes-prompting-guide-for-gpt-5-1 | Press coverage, rehashed. |
| https://www.vellum.ai/blog/zero-shot-vs-few-shot-prompting-a-guide-with-examples | Aggregator guide; solid but no primary claims beyond cited papers — budget cut, not slop-flagged on quality. |
| https://sureprompts.com/blog/structured-output-prompting-guide | Content-farm cross-vendor listicle. |
