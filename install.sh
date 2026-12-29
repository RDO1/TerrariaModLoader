#!/bin/bash
# Copies the built loader and mods (out/, from ./build.sh) and Harmony (deps/)
# into the game folder.
#
#   ./install.sh [GAME_DIR]              install or update
#   ./install.sh --uninstall [GAME_DIR]  remove the files this script added
#
# Only adds files next to Terraria.exe; no vanilla file is changed.
set -euo pipefail
ROOT="$(dirname "$(readlink -f "$0")")"

UNINSTALL=0
if [ "${1:-}" = "--uninstall" ]; then UNINSTALL=1; shift; fi
GAME_DIR="${1:-$HOME/.local/share/Steam/steamapps/common/Terraria}"

if [ ! -f "$GAME_DIR/Terraria.exe" ]; then
    echo "Terraria.exe not found in $GAME_DIR" >&2
    exit 1
fi

# Files from older versions of this script, and everything it adds now.
OLD=(0Harmony.dll TerrariaModLoaderMono TerrariaModLoaderMono.exe
     TerrariaModLoaderNet TerrariaModLoader.bin.x86_64)
FILES=(TerrariaModLoader TerrariaModLoader.exe TerrariaModLoader.log
       TerrariaModLoader.runtimeconfig.json TerrariaModLoader.deps.json
       net10/0Harmony.dll net10/libSDL3.so net10/libFNA3D.so net10/libFAudio.so net10/libmsvcrt.so)

if [ $UNINSTALL = 1 ]; then
    for f in "${OLD[@]}" "${FILES[@]}"; do rm -f "$GAME_DIR/$f"; done
    rmdir "$GAME_DIR/net10" 2>/dev/null || true
    echo "Removed the loader from $GAME_DIR (Mods/ left in place)"
    exit 0
fi

if [ ! -f "$ROOT/out/loader/TerrariaModLoader.exe" ]; then
    echo "Nothing built yet: run ./build.sh first" >&2
    exit 1
fi

for f in "${OLD[@]}"; do rm -f "$GAME_DIR/$f"; done

# The loader, with a start script and settings for .NET 10, and Harmony. The game asks
# for some libraries by names that Mono looks up in FNA.dll.config and monoconfig.
# .NET doesn't read those, so links have the names.
cp "$ROOT/out/loader/TerrariaModLoader.exe" "$GAME_DIR/"
cp "$ROOT"/src/net10/TerrariaModLoader* "$GAME_DIR/"
mkdir -p "$GAME_DIR/net10"
cp "$ROOT/deps/net10/0Harmony.dll" "$GAME_DIR/net10/"
for lib in SDL3 FNA3D FAudio; do
    ln -sfn "../lib64/lib$lib.so.0" "$GAME_DIR/net10/lib$lib.so"
done
ln -sfn "$(ldd "$(command -v env)" | awk '/libc\.so/ { print $3 }')" "$GAME_DIR/net10/libmsvcrt.so"

mkdir -p "$GAME_DIR/Mods"
shopt -s nullglob
mods=("$ROOT"/out/mods/*.dll)
for m in "${mods[@]}"; do cp "$m" "$GAME_DIR/Mods/"; done

echo "Installed to $GAME_DIR (${#mods[@]} mod(s))"
echo "Run: $GAME_DIR/TerrariaModLoader"
echo "Steam launch options:  \"$GAME_DIR/TerrariaModLoader\" %command%"
if ! dotnet --list-runtimes 2>/dev/null | grep '^Microsoft.NETCore.App 10\.' > /dev/null; then
    echo "It still needs the .NET 10 runtime (Arch: sudo pacman -S dotnet-runtime-10.0)"
fi
