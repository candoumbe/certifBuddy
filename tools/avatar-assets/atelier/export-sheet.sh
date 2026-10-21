#!/bin/sh
# Rejoue une recette Atelier dans un ATELIER_HOME jetable et exporte la
# spritesheet PNG RGBA (échelle 1) avec ses métadonnées "standard".
#
#   export-sheet.sh RECIPE OUT_DIR
#
# Environnement :
#   ATELIER_BIN  binaire Atelier (défaut : ~/.local/atelier-v0.2.0/bin/atelier)
set -eu

recipe=${1:?recette Atelier attendue}
out_dir=${2:?dossier de sortie attendu}
atelier=${ATELIER_BIN:-$HOME/.local/atelier-v0.2.0/bin/atelier}

expected_version="atelier 0.2.0"
actual_version=$("$atelier" --version)
[ "$actual_version" = "$expected_version" ] ||
  { echo "export-sheet: $expected_version attendu, $actual_version trouvé" >&2; exit 1; }

home=$(mktemp -d)
trap 'rm -rf "$home"' EXIT

"$atelier" replay --home "$home" "$recipe" >/dev/null 2>&1 ||
  { echo "export-sheet: échec du replay de $recipe" >&2; exit 1; }

doc_id=$("$atelier" call --home "$home" list_docs '{}' 2>/dev/null |
  python3 -c 'import json,sys; d=json.load(sys.stdin)["documents"]; assert len(d)==1, d; print(d[0]["doc_id"])')

mkdir -p "$out_dir"
"$atelier" call --home "$home" doc_export \
  "{\"doc_id\":\"$doc_id\",\"op\":\"sheet\",\"meta\":\"standard\",\"scale\":1,\"color_mode\":\"rgba\",\"out_path\":\"$out_dir/sheet.png\"}" \
  >/dev/null 2>&1 ||
  { echo "export-sheet: échec de l'export" >&2; exit 1; }

ls "$out_dir"
