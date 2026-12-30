#!/bin/bash
# Builds the loader and every mod with mcs, Mono's C# compiler. No project
# files needed: each mcs call takes the .cs files to compile, the kind of
# output (-target), where to write it (-out) and the DLLs the code uses (-r).
#
#   ./build.sh [GAME_DIR]     output goes to out/loader/ and out/mods/
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
GAME_DIR="${1:-$HOME/.local/share/Steam/steamapps/common/Terraria}"
mkdir -p out/loader out/mods

# The loader: an .exe that uses Harmony, and the game for ExactLights.cs. mcs belongs to Mono, but
# .NET 10 can run the result.
# Warning 436 is about StandIns.cs, which has types that Mono has as well.
mcs -target:exe -optimize+ -nowarn:436 \
    -out:out/loader/TerrariaModLoader.exe \
    -r:deps/0Harmony.dll \
    -r:System.Drawing.dll \
    -r:"$GAME_DIR/Terraria.exe" \
    -r:"$GAME_DIR/FNA.dll" \
    src/loader/*.cs
echo "Built out/loader/TerrariaModLoader.exe"

# Each folder in src/mods/, subfolders included, becomes one mod DLL. Mods use Harmony, the loader
# (for Loader.Log, Settings, CardClock and ExactLights) and the game's own Terraria.exe and FNA.dll.
# The .fxb files, which are programs for the graphics card, go inside the DLL (-resource).
# compile_shaders.py makes them.
for dir in src/mods/*/; do
    name="$(basename "$dir")"
    shaders=()
    while IFS= read -r file; do
        shaders+=("-resource:$file,$(basename "$file")")
    done < <(find "$dir" -name '*.fxb')
    mcs -target:library -optimize+ \
        -out:"out/mods/$name.dll" \
        -r:deps/0Harmony.dll \
        -r:out/loader/TerrariaModLoader.exe \
        -r:"$GAME_DIR/Terraria.exe" \
        -r:"$GAME_DIR/FNA.dll" \
        "${shaders[@]}" \
        -recurse:"$dir*.cs"
    echo "Built out/mods/$name.dll"
done
