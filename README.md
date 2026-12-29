# Nun of Your Business - Aim Fix

A mod for **Nun of your Business** (Steam) that removes the aim jump:
in the original game, aiming pulls your aim up and to the side, away
from the point you were already looking at. With this mod the point
you aim at stays where it was, standing or crouching, entering or
leaving aim.

## Video

[![Aim Fix mod showcase](https://img.youtube.com/vi/6cnng1U3vQE/maxresdefault.jpg)](https://www.youtube.com/watch?v=6cnng1U3vQE)

Watch the mod in action: https://www.youtube.com/watch?v=6cnng1U3vQE

## Features

- **No aim jump** (always on)
- **Extra settings menu (F2)**: toggle aim (click to aim / click to
  release), mouse wheel switches weapon, free camera sensitivity and
  aim sensitivity in 1% steps, free camera FOV, aim FOV, camera
  height, camera angle, camera side (left/right)
- **Key remapping** in the F2 menu, including mouse side buttons.
  A remapped key fully replaces the original.
  Known issue: Interact and Scanner remapping does not work yet.
- **Dodge / Dash** (default Mouse 4, remappable): a short fast dash
  with the sprint animation, stamina cost and a small cooldown

## Download / Installation

Download the full package from the Releases page (it includes
MelonLoader), extract everything into the game root folder (next to
`Nun of your Business.exe`), run `1-Install-library-fix.bat` once,
then start the game and press **F2** for the settings menu.
The README.txt inside the package has a full tutorial in English,
Portuguese (Brazil) and Spanish.

## AI disclosure and safety

This mod was created with the help of AI (Muse, by Meta): the AI
analyzed how the game's camera/aim code works and wrote the mod code,
guided and tested by the author on a real copy of the game.

The full source code is open in this repository
(`src/NunOfYourBusinessAimFix.cs`) so anyone can read exactly what the
mod does before installing it. In short, it only:

- adjusts camera state values (angle/shoulder/FOV/sensitivity) at
  runtime, without modifying game files;
- reads keyboard/mouse input for its menu, remapping and dash;
- saves its own settings to `AimFix.cfg` in the game folder;
- prunes old MelonLoader logs (keeps the latest 3).

It makes **no network connections**, collects no data and sends
nothing anywhere. The bundled MelonLoader is free and open source
software by [LavaGang](https://github.com/LavaGang/MelonLoader),
licensed under the Apache License 2.0 (license and notices included
in the package under `MelonLoader/Documentation`).

No game files are included in this repository or in the release
package. You need your own copy of the game.

## Building from source

The mod is a single C# file for MelonLoader (net472). It references
MelonLoader, Harmony, UnityEngine modules and the game's
`Assembly-CSharp.dll` (from your own installation, not included here).

## License

MIT - see [LICENSE](LICENSE).
