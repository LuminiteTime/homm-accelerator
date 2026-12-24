<div align="center">

<img src="assets/icon.svg" width="104" alt="HoMM Accelerator icon">

# HoMM Accelerator

**Heroes of Might and Magic: Olden Era on a Mac in full Retina resolution, with 36–64% less power.**

![macOS](https://img.shields.io/badge/macOS-Apple%20Silicon-0c1428?logo=apple&logoColor=white)
![CrossOver 26](https://img.shields.io/badge/CrossOver-26-27406f)
![Game 0.82.25](https://img.shields.io/badge/game-0.82.25-b9772c)
![License MIT](https://img.shields.io/badge/license-MIT-d9ad5b)

</div>

The game redraws the whole 3D scene 60 times a second even when nothing moves. This plugin redraws it only when the picture changes, and keeps the interface at full rate and full resolution.

## Results

Power of the whole chip in watts. MacBook Pro M4 Pro, 3024×1964, high settings, version 1.1.0.

| Scene | Without | With | |
|---|---:|---:|---:|
| Map, scrolling | 37.7 | 19.0 | −50% |
| Map, moving the mouse | 38.6 | 23.7 | −39% |
| Map, idle | 38.2 | 21.7 | −43% |
| Town, moving the mouse | 40.1 | 25.6 | −36% |
| Town, idle | 39.8 | 14.2 | −64% |
| Battle, your turn | 27.6 | 16.8 | −39% |

60 FPS in both columns, except idle: there the plugin drops to 30 FPS until you touch the mouse. Attacks are drawn in full and save nothing.

The cost: on the map 23–39% of frames arrive about 8 ms early or late, against 1–12% without the plugin. In town and battle there is no such difference.

## Install

You need a Mac with Apple Silicon, [CrossOver](https://www.codeweavers.com/crossover) 26 and the game installed through Steam in a CrossOver bottle.

```sh
curl -fsSL https://raw.githubusercontent.com/LuminiteTime/homm-accelerator/main/install.sh | zsh
```

Start the game from Steam as usual. The first start takes about a minute. Then pick the highest resolution in the video settings, once.

## Use

The main menu shows whether the accelerator is on. Click the label to switch it, or press <kbd>F8</kbd> (<kbd>Fn</kbd>+<kbd>F8</kbd>) anywhere in the game.

**After a game update** there is nothing to do: the plugin finds the render code by its structure, not by name. If an update changes that structure, the label says so and the game runs as usual. No real update has come out yet to test this on.

**Other games** in the bottle are not affected. Retina resolution is on only for this game and only while it runs.

**Saves and game files** are not touched. Multiplayer is untested, switch the plugin off there. External displays are untested too.

Remove everything:

```sh
curl -fsSL https://raw.githubusercontent.com/LuminiteTime/homm-accelerator/main/install.sh | zsh -s uninstall
```

## How it works

- **Scene cache.** 3D and interface are split. The next 3D redraw is due in `n = threshold / (v·dt)` frames, where `v` is the measured rate of change on screen.
- **Map scrolling.** Every second frame is the previous one moved by a homography of the ground plane.
- **Moving camera.** 3D is drawn at 0.7 size while the camera moves, and in full size at rest.
- **Retina for one game.** Wine has only a bottle-wide switch, so a small `version.dll` turns it on for the moment the game loads the display driver.

Built on [BepInEx](https://github.com/BepInEx/BepInEx). `build.sh` builds the package.
