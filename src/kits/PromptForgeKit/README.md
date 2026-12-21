# PromptForgeKit

Meta-prompting for the crew: one skill, `prompt-forge`, that builds production prompts
through two doors (fast shot or the full grill-me ceremony), answers questions about how
meta-prompting works, and keeps a living knowledge base of prompting best practices
refreshed from the live web.

## The skill, in one screen

| Mode | When | What happens |
|---|---|---|
| **fast-shot** | speed signal, throwaway prompt | assumptions stated inline → one draft per the canon → self-critique (C1/C2/C4) → deliver |
| **full ceremony** | production-bound prompt, no speed signal | grill-me interview → generate per canon → adversarial critique (C1–C8) → refinement ≤2 iterations → deliver |
| **explain** | «how does meta-prompting work» | conversational answer grounded in the canon + KB articles, with sources |
| **refresh** | manual, or proposed when the canon is >21 days stale | web sweep → distill 3–7 sourced articles → deliberate canon updates → MANIFEST bump |

Skill documents live in `skills/prompt-forge/`: `SKILL.md` (router), `grill-me.md`
(interview protocol), `prompt-canon.md` (the stable best-practices distillation),
`critique.md` (the adversarial rubric C1–C8). The `kb/` directory (article index +
distilled articles) lands with the first refresh sweep — until then the stale rule
treats every run as refresh-due and proposes one.

## Install

```bash
bash install.sh                  # claude + qwen homes, merge-safe
bash install.sh --runtime claude # one runtime
bash install.sh --dry-run        # print the plan
bash install.sh --uninstall      # remove kit files only
```

Windows: `powershell -File install.ps1` (same flags in PowerShell casing: `-Runtime`,
`-Uninstall`, `-DryRun`, `-BaseHome`).

Merge discipline: the skill installs per-child into `skills/prompt-forge` under each
home, so foreign skills in the destination survive installs and uninstalls touch only
kit-owned children. No settings files, no hooks.

## Distribution

`bash pack.sh` builds `dist/prompt-forge-kit-<version>/` plus a `.tar.gz` — the
self-contained client bundle. The kit is independent of the Overmind app: no board, no
host, no runtime dependencies beyond `python3` (manifest parsing) and standard shell.

`bash make-cmd-installer.sh` (after `pack.sh`) embeds that archive into a single
self-extracting Windows installer, `dist/prompt-forge-kit-installer-<version>.cmd`:
copy the one file to a Windows machine, run it, and it extracts the base64 payload
from its own `::`-prefixed lines (`findstr` matches them, a `for /f` loop strips the
prefix — `findstr` alone would keep it and `certutil` would refuse the input),
decodes with `certutil`, extracts with the builtin `tar` (Windows 10 1803+) and runs
`install.ps1` through `pwsh`. Nothing else is needed — no Inno Setup, no external
archive. The file is CRLF throughout; keep it that way when copying. Payload
integrity is checkable: stripping `::`+CR from payload lines and base64-decoding
reproduces the `.tar.gz` byte-for-byte.

## KB refresh policy

The canon declaims; the evidence decides. `kb/MANIFEST.md` carries `last-refresh`; past
21 days the skill proposes a refresh before any generation run. Refresh is always a
deliberate mode, never a background job — every article lands with a source URL and a
date, and canon rules change only when evidence contradicts them.
