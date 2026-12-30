#!/usr/bin/env bash
# Starts Meitou with only the mods of test-mods.cfg, on separate settings, saves and caches.
#   ./test.sh                      loads test-save: Mu (Greenlander), a pure Saiyan and a hybrid at The Hub
#   ./test.sh --new-game Wanderer  other Meitou options in place of the default ones
#   SAIYAN_DEBUG=0 ./test.sh       with the real rules: by default every form is open and permanent, with no waiting
# The Kenshi folder comes from $KENSHI_PATH or from kenshi-path.txt (one line).
set -euo pipefail

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
main=${MEITOU_MAIN:-$HOME/.local/share/Meitou}
[ -n "${KENSHI_PATH:-}" ] || KENSHI_PATH=$(cat "$here/kenshi-path.txt" 2>/dev/null) || { echo "Set KENSHI_PATH, or write the Kenshi folder in $here/kenshi-path.txt." >&2; exit 1; }
export KENSHI_PATH
export SAIYAN_DEBUG=${SAIYAN_DEBUG:-1}
export MEITOU_DATA_DIR=${MEITOU_TEST_DATA:-$HOME/.local/share/Meitou-saiyan-test}

[ -f "$KENSHI_PATH/mods/SaiyanMeitou/SaiyanMeitou.dll" ] || { echo "Mod not installed in $KENSHI_PATH/mods: run dotnet build first." >&2; exit 1; }
game=$(printf '%s\n' "$main"/versions/*/MeitouClient | sort -V | tail -1)
[ -x "$game" ] || { echo "MeitouClient not found in $main/versions." >&2; exit 1; }

# First run: takes over settings and shaders, not the saves.
if [ ! -f "$MEITOU_DATA_DIR/meitou.user.json" ]; then
  mkdir -p "$MEITOU_DATA_DIR"
  cp -r "$main"/shader-cache "$main"/pipeline-cache.* "$MEITOU_DATA_DIR"/ 2>/dev/null || true
  python3 - "$main/meitou.user.json" "$MEITOU_DATA_DIR/meitou.user.json" <<'PY'
import json, sys
c = json.load(open(sys.argv[1], encoding="utf-8"))
c.pop("continueSave", None)
c["hideKenshiSaves"] = True
json.dump(c, open(sys.argv[2], "w", encoding="utf-8"), indent=2, ensure_ascii=False)
PY
fi

# Not --new-game: from the command line it skips the character editor, which is what applies the start's race.
[ $# -gt 0 ] || set -- --load "$here/test-save"
cd "$MEITOU_DATA_DIR"
echo "Log: $(dirname "$game")/log.txt"
exec "$game" --mods-cfg "$here/test-mods.cfg" "$@"
