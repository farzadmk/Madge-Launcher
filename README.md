# Madge Launcher

A Windows x64 launcher based on VODKA Continued. The ZIP includes the runtime. You supply the game files.

[Download the Windows ZIP](https://github.com/farzadmk/Madge-Launcher/releases/latest/download/Madge-Launcher-Windows-x64.zip) · [Release history](https://github.com/farzadmk/Madge-Launcher/releases) · [Launcher preview](docs/customize.png)

## Tested performance

**GeForce RTX 4060 8 GB** · Core i7-13700 · 32 GB RAM · Windows 11 Pro

The RTX 4060 is the only GPU tested here. In an outdoor roadside scene, the game rendered **33 FPS** and displayed **66 FPS** with DLSS 2× frame generation. The extra frames smooth out motion while the game still renders a new frame about every 30 ms.

| Gameplay capture | Reading |
| --- | --- |
| Internal resolution → display | 1280 × 720 → 1920 × 1080 |
| Rendered frame time | 30.2 ms |
| 1% low / 0.1% low | 30 FPS / 27 FPS |
| GPU utilization | 99% |
| VRAM in use | 4.2 GB |

These are overlay readings from one scene on VODKA Continued 1.1.3. Performance can vary with traffic, location and settings.

## Measured VRAM at 1080p

Madge recorded these separate runs on the RTX 4060 with NVIDIA driver 621.47. Both used the same graphics settings.

| Launch mode | Samples | Median VRAM | Peak VRAM |
| --- | ---: | ---: | ---: |
| Clean | 36,537 | 4.83 GiB | 5.18 GiB |
| Modded | 248,062 | 5.38 GiB | 6.28 GiB |

The median uses the last reading in each sampling interval. The Modded run had almost seven times as many samples. These runs do not isolate the VRAM cost of mods.

### Settings used for the VRAM runs

| Tab | Settings |
| --- | --- |
| Graphics | Series S · DLSS · Performance upscaling |
| Display | 1920 × 1080 · DLSS frame generation 2× |
| Game | Full textures · 50% draw distance · 40% pedestrian density · 40% traffic density |

If VRAM gets close to the Windows budget, try **Game → Texture quality → 1 level down**. The launcher's **Live usage** includes other apps using the GPU. **Estimated VRAM** predicts usage until Madge has a matching recording.

## First launch

Use Windows x64 with .NET Framework 4.8 and an x86-64-v3 compatible CPU. Allow about 350 MiB for the runtime, plus space for the shader cache.

1. Extract the ZIP to a writable folder and open **Madge Launcher.exe**. Madge unpacks the runtime on first launch.
2. Open **Game paths**, select your own `game_scarlett_master.exe` and click **Save paths**. Leave the optional modded executable and data folder blank for a fresh setup.
3. To put compiled shaders on another drive, open **Launcher → Shader cache folder → Change**, choose a folder and click **Save folder**.
4. Select **Clean**, click **Check setup**, then **Play**. The runtime compiles shaders and pipelines locally. Keep the same cache folder so later launches can reuse them.

The download excludes game files, mods and saves. See the [launcher guide](Launcher/README.txt) for profiles, updates and cache settings.

## Build and contribute

The [WPF source](Launcher) and [runtime source](Madge) are included. Follow the [build instructions](Madge/README.md) to build the complete project. To rebuild the UI from a trusted release, extract its ZIP and run `./Source/Build.ps1 -ReuseBundle` in PowerShell.

Keep local settings, pictures, saves, mods and caches out of commits. Report issues with the launcher version and steps to reproduce. Remove personal paths from any screenshots.

## Credits and license

Based on VODKA by skuza and contributors and VODKA Continued by ClemEsBot1 and contributors. Madge is an independent fork. See [GPL-3.0-or-later](LICENSE), [third-party notices](licenses), and the license files in the runtime package.
