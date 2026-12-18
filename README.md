# MINE VISUALS LAUNCHER

Emerald-themed Windows companion app for installing and managing **MINE VISUALS 100**.

## Current preview (0.1.0)

- Detects the default `%APPDATA%\\.minecraft` folder when it exists.
- Lets you select another Minecraft directory.
- Installs a selected MINE VISUALS `.jar` into `mods\\mine-visuals-100.jar`.
- Creates a timestamped backup before replacing an existing launcher-managed mod file.
- Opens the game and mods folders.
- Does not collect Microsoft credentials. Sign in and launch the game with the official Minecraft Launcher.

## Build

The GitHub Actions workflow builds a self-contained Windows x64 app using .NET 8:

1. Open **Actions** in this repository.
2. Select **Build MINE VISUALS LAUNCHER**.
3. Download the `MINE-VISUALS-LAUNCHER-win-x64` artifact from a successful run.
4. Extract it and run `MineVisualsLauncher.exe`.

## Requirements

- Windows 10/11 x64
- Minecraft Java Edition
- Fabric profile matching the mod build (currently 1.21.1)

Automatic mod downloads, update checks, Java diagnostics and profile management are planned for later versions. The current build is an installer/manager preview, not a replacement Minecraft account launcher.
