#!/bin/zsh
# HoMM Accelerator installer: finds the game in CrossOver by itself. Run again to update, with "uninstall" to remove.
set -eu
REPO=LuminiteTime/homm-accelerator
GAME="Heroes of Might and Magic Olden Era" EXE=HeroesOldenEra.exe
BOTTLES=~/"Library/Application Support/CrossOver/Bottles"
BEPINEX=794
BEPINEX_URL="https://builds.bepinex.dev/projects/bepinex_be/794/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.794%2B54792c7.zip"
BEPINEX_SHA=0db23e255f957d8c8e1eb5fa4c3a02487b14b9440eb2864abf30e9ec76ca1f60
OVERRIDES="HKCU\\Software\\Wine\\AppDefaults\\$EXE\\DllOverrides"

fail() { print -u2 "✗ $1"; exit 1 }
step() { print "✓ $1" }

# Sets BOTTLE and GAME_DIR from the Steam library list of every bottle.
find_game() {
  local vdf library drive
  for vdf in $BOTTLES/*/drive_c/"Program Files (x86)"/Steam/steamapps/libraryfolders.vdf(N); do
    BOTTLE=${${vdf#$BOTTLES/}%%/*}
    for library in ${(f)"$(sed -n 's/.*"path"[^"]*"\(.*\)".*/\1/p' $vdf)"}; do
      library=${library//\\\\//} drive=${(L)library[1]}
      GAME_DIR="$BOTTLES/$BOTTLE/dosdevices/$drive:${library[3,-1]}/steamapps/common/$GAME"
      [[ -f $GAME_DIR/$EXE ]] && { GAME_DIR=${GAME_DIR:A}; return }
    done
  done
  fail "The game is not found in CrossOver bottles. If it is on an external drive, connect the drive."
}

find_wine() {
  for WINE in {,~}/Applications/CrossOver.app/Contents/SharedSupport/CrossOver/bin/wine; do [[ -x $WINE ]] && return; done
  fail "CrossOver is not found in Applications."
}

registry() { "$WINE" --bottle $BOTTLE reg "$@" >/dev/null 2>&1 }

is_ours() { grep -q proxy_GetFileVersionInfoA "$1" }

install_bepinex() {
  [[ -f BepInEx/core/.build && $(<BepInEx/core/.build) == $BEPINEX ]] && return
  curl -fL# $BEPINEX_URL -o $TEMP/bepinex.zip
  [[ $(shasum -a 256 $TEMP/bepinex.zip) == $BEPINEX_SHA* ]] || fail "The BepInEx download is damaged, try again."
  unzip -qo $TEMP/bepinex.zip -d .
  print $BEPINEX > BepInEx/core/.build
  step "BepInEx $BEPINEX"
}

install_accelerator() {
  [[ ! -f version.dll ]] || is_ours version.dll || fail "Another mod already uses version.dll in the game folder."
  local package=${PACKAGE:-$TEMP/package.zip}
  [[ -f $package ]] || curl -fL# https://github.com/$REPO/releases/latest/download/homm-accelerator.zip -o $package
  unzip -qo $package version.dll -d .
  unzip -qo $package HommAccelerator.dll -d BepInEx/plugins
  registry add $OVERRIDES /v winhttp /d native,builtin /f && registry add $OVERRIDES /v version /d native,builtin /f \
    || fail "Cannot write to the registry of the bottle $BOTTLE."
  step "HoMM Accelerator"
}

uninstall() {
  registry delete $OVERRIDES /v winhttp /f || true
  registry delete $OVERRIDES /v version /f || true
  [[ -f version.dll ]] && is_ours version.dll && rm version.dll
  rm -f BepInEx/plugins/HommAccelerator.dll BepInEx/config/luminais.homm-accelerator.cfg
  local others=(BepInEx/plugins/*(N) BepInEx/patchers/*(N))
  if (( $#others )); then
    step "Removed. BepInEx stays: other mods use it, and they need the winhttp override back."
  else
    rm -rf BepInEx dotnet winhttp.dll doorstop_config.ini .doorstop_version changelog.txt
    step "Removed. The game folder is as it was."
  fi
}

find_game
find_wine
step "Game: $GAME_DIR (bottle $BOTTLE)"
! pgrep -f "$GAME.$EXE" >/dev/null || fail "Close the game first."
cd $GAME_DIR
TEMP=$(mktemp -d)
trap 'rm -rf $TEMP' EXIT
case ${1:-install} in
  install)
    install_bepinex
    install_accelerator
    print "\nStart the game from Steam. The first start takes about a minute." ;;
  uninstall) uninstall ;;
  *) fail "Usage: install.sh [install|uninstall]" ;;
esac
