#!/bin/bash
# metas.sh : gives every new file and folder under Game/Assets that has no .meta file a small one with an own id (Unity fills in the rest).
# Needed when files are made without Unity: otherwise every machine would invent another id.
cd "$(dirname "$0")/../../Game/Assets" || exit 1
find . -mindepth 1 ! -name '*.meta' ! -name '.*' | while read -r f; do
    [ -e "$f.meta" ] && continue
    id=$(head -c 16 /dev/urandom | od -An -tx1 | tr -d ' \n')
    if [ -d "$f" ]; then printf 'fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\n' "$id" > "$f.meta"; else printf 'fileFormatVersion: 2\nguid: %s\n' "$id" > "$f.meta"; fi
    echo "meta $f"
done
