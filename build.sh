#!/bin/zsh
# Runs the tests and builds dist/homm-accelerator.zip. Needs the .NET 8 SDK, mingw-w64 and GAME_DIR, the folder of the game
# with BepInEx installed and started once: the plugin compiles against assemblies BepInEx makes from the game.
set -eu
cd ${0:a:h}
: ${GAME_DIR:?set GAME_DIR to the game folder} ${DOTNET:=dotnet}
export GAME_DIR
rm -rf dist && mkdir dist
$DOTNET run --project tests
$DOTNET build HommAccelerator.csproj -c Release -v q -nologo -o dist
x86_64-w64-mingw32-gcc -shared -Os -s -Wall -D_WIN32_WINNT=0x0A00 -o dist/version.dll retina/retina.c retina/version.def -ladvapi32 -luser32
cd dist && zip -q homm-accelerator.zip HommAccelerator.dll version.dll && ls -l homm-accelerator.zip
