#!/usr/bin/env bash
# prompt-forge kit installer — merge-safe: the skill lands in its kit-owned subpath,
# foreign content in the destination skills homes survives. No settings or hooks touched.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BASE_HOME="${HOME:-}"
RUNTIME="all"
UNINSTALL=0
DRY=0

usage() {
    cat <<'EOF'
prompt-forge kit installer

Usage: install.sh [options]
  --home DIR        operate under DIR instead of $HOME (sandbox/testing; creates
                    runtime home dirs instead of requiring them to exist)
  --runtime NAME    claude | qwen | all (default: all)
  --uninstall       remove prompt-forge kit files only
  --dry-run         print what would happen, change nothing
  -h, --help        this text

Merge discipline: skills/prompt-forge installs per-child, so sibling skills in the
destination home survive installs and uninstalls touch only kit-owned children.
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --home) BASE_HOME="${2:?--home needs a value}"; shift 2 ;;
        --runtime) RUNTIME="${2:?runtime needs a value}"; shift 2 ;;
        --uninstall) UNINSTALL=1; shift ;;
        --dry-run) DRY=1; shift ;;
        -h|--help) usage; exit 0 ;;
        *) echo "Unknown argument: $1 (see --help)" >&2; exit 2 ;;
    esac
done

case "$RUNTIME" in claude|qwen|all) ;; *) echo "Bad --runtime '$RUNTIME' (claude|qwen|all)" >&2; exit 2 ;; esac
[[ -n "$BASE_HOME" ]] || { echo "No HOME resolved; pass --home DIR" >&2; exit 1; }
command -v python3 >/dev/null 2>&1 || { echo "python3 is required (manifest parsing)" >&2; exit 1; }

REAL_HOME="${HOME:-}"
SANDBOX=0
[[ "$BASE_HOME" != "$REAL_HOME" ]] && SANDBOX=1

want_runtime() { [[ "$RUNTIME" == "all" || "$RUNTIME" == "$1" ]]; }

home_dir() {  # $1 = runtime name -> base home subpath
    case "$1" in claude) echo "$BASE_HOME/.claude";; qwen) echo "$BASE_HOME/.qwen";; esac
}

home_active() {  # explicit --home means a managed sandbox: create and proceed; real $HOME: skip runtimes absent from the machine
    local hp
    hp="$(home_dir "$1")"
    if [[ $SANDBOX == 1 ]]; then
        [[ $DRY == 1 ]] || mkdir -p "$hp"
        return 0
    fi
    [[ -d "$hp" ]]
}

entries_tsv() {
    python3 - "$ROOT" <<'PYEOF'
import json, sys
m = json.load(open(f"{sys.argv[1]}/manifest.json"))
for e in m["entries"]:
    print("\t".join([e["source"], e["home"], e["type"], e["mode"], e["dest"]]))
PYEOF
}

mirror_dir() {  # $1 = src file or dir, $2 = dst path (dir target for dirs, file target for files)
    if [[ $DRY == 1 ]]; then echo "Would sync $1 -> $2"; return 0; fi
    if [[ -f "$1" ]]; then
        mkdir -p "$(dirname "$2")"
        cp "$1" "$2" || exit 1
    else
        mkdir -p "$2"
        if command -v rsync >/dev/null 2>&1; then
            rsync -a --delete "$1/" "$2/" || exit 1
        else
            echo "rsync not found - falling back to additive cp (stale kit files are NOT removed)" >&2
            cp -r "$1/." "$2/" || exit 1
        fi
    fi
}

ENTRIES="$(entries_tsv)" || exit 1
while IFS=$'\t' read -r src home type mode dest; do
    [[ -n "$src" ]] || continue
    want_runtime "$home" || continue
    home_active "$home" || { echo "Home $(home_dir "$home") not found, skipping its entries."; continue; }
    hp="$(home_dir "$home")"
    [[ -e "$ROOT/$src" ]] || { echo "Missing kit source $ROOT/$src" >&2; exit 1; }

    if [[ $UNINSTALL == 1 ]]; then
        for child in "$ROOT/$src"/*; do
            [[ -e "$child" ]] || continue
            t="$hp/$dest/$(basename "$child")"
            if [[ $DRY == 1 ]]; then [[ -e "$t" ]] && echo "Would remove $t"
            elif [[ -e "$t" ]]; then rm -rf "$t"; echo "Removed $t"; fi
        done
        continue
    fi

    if [[ "$mode" == "merge" ]]; then
        for child in "$ROOT/$src"/*; do
            [[ -e "$child" ]] || continue
            mirror_dir "$child" "$hp/$dest/$(basename "$child")"
        done
    else
        mirror_dir "$ROOT/$src" "$hp/$dest"
    fi
done <<< "$ENTRIES"

if [[ $UNINSTALL == 1 ]]; then
    echo "prompt-forge kit removed."
elif [[ $DRY == 1 ]]; then
    echo "Dry run complete."
else
    echo "prompt-forge kit installed."
fi
