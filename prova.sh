#!/usr/bin/env bash
# Avvia Meitou con le sole mod di prova-mods.cfg, su impostazioni, salvataggi e cache separati.
#   ./prova.sh                      carica prova-save: a The Hub, Mu (Greenlander), un Saiyan puro e un ibrido
#   ./prova.sh --new-game Wanderer  altre opzioni di Meitou al posto di quelle predefinite
set -euo pipefail

here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
main=${MEITOU_MAIN:-$HOME/.local/share/Meitou}
export KENSHI_PATH=${KENSHI_PATH:-/home/dave/Mount/GameSpace/SteamLibrary/steamapps/common/Kenshi}
export MEITOU_DATA_DIR=${MEITOU_TEST_DATA:-$HOME/.local/share/Meitou-prova-saiyan}

[ -f "$KENSHI_PATH/mods/SaiyanMeitou/SaiyanMeitou.dll" ] || { echo "Mod non installata in $KENSHI_PATH/mods: lancia prima dotnet build." >&2; exit 1; }
game=$(printf '%s\n' "$main"/versions/*/MeitouClient | sort -V | tail -1)
[ -x "$game" ] || { echo "MeitouClient non trovato in $main/versions." >&2; exit 1; }

# Primo avvio: riprende impostazioni e shader, non i salvataggi.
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

# Non --new-game: da riga di comando salta l'editor del personaggio, che è chi applica la razza dell'avvio.
[ $# -gt 0 ] || set -- --load "$here/prova-save"
cd "$MEITOU_DATA_DIR"
echo "Log: $(dirname "$game")/log.txt"
exec "$game" --mods-cfg "$here/prova-mods.cfg" "$@"
