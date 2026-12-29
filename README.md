# Madge Launcher

A Windows x64 launcher based on **VODKA Continued**, with a built-in runtime, graphics profiles and customizable artwork.

[Download the latest Windows ZIP](https://github.com/farzadmk/Madge-Launcher/releases/latest/download/Madge-Launcher-Windows-x64.zip) · [Release history](https://github.com/farzadmk/Madge-Launcher/releases)

![Madge Launcher and its Customize tab](docs/customize.png)

## Get started

Extract the ZIP to a writable folder and run **Madge Launcher.exe**. Select your game executable. A separate modded executable and a data folder are optional. The first launch prepares the included runtime. Game files, mods and saves are not included.

- **Customize** lets you select colors and a local PNG or JPEG for the window and each preset. Keep the pictures on your PC.
- **Launcher → Shader cache folder** lets you place the cache on another drive.
- **Graphics** shows an estimate until the runtime records a matching session. Live usage is for the whole GPU.
- **Check for updates** checks GitHub for stable releases. An available update appears in the top bar. Select it to review the download and confirm the restart.

Requires Windows x64, .NET Framework 4.8 and an x86-64-v3 compatible processor. See the [launcher guide](Launcher/README.txt) for details.

## Build and contribute

The [WPF source](Launcher) and [runtime source](Madge) are included. Follow the [build instructions](Madge/README.md) to build the complete project. To rebuild the UI from a trusted release, extract its ZIP and run `./Source/Build.ps1 -ReuseBundle` in PowerShell.

Keep local settings, pictures, saves, mods and caches out of commits. Report issues with the launcher version and steps to reproduce. Remove personal paths from any screenshots.

## Credits and license

Based on VODKA by skuza and contributors and VODKA Continued by ClemEsBot1 and contributors. Madge is an independent fork. See [GPL-3.0-or-later](LICENSE), [third-party notices](licenses), and the license files in the runtime package.