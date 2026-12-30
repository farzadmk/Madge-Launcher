# Madge Launcher

A Windows x64 launcher based on VODKA Continued. The ZIP includes the runtime. You supply the game files.

[Download the Windows ZIP](https://github.com/farzadmk/Madge-Launcher/releases/latest/download/Madge-Launcher-Windows-x64.zip) · [Release history](https://github.com/farzadmk/Madge-Launcher/releases) · [Launcher preview](docs/customize.png)

## What's new in 1.6.3

The launcher shows shader progress before opening the game window. Under **Advanced**, choose **Previously used** to prioritize shaders from earlier sessions and known slow first uses. Select **Test DLSS** or **Test FSR** for the 4K benchmark. **Balanced** enables 16× filtering. **Quality** also enables full-detail reflections.

An RTX 4060 8 GB averaged **15.89 FPS** over 994 frames in a local DLSS Quality stress test with selected pipeline history removed. One first-use frame took **393 ms**. New areas can still stutter. See the [release notes](https://github.com/farzadmk/Madge-Launcher/releases/tag/v1.6.3) for test conditions.

## 4K performance test · Madge v1.6.2

**GeForce RTX 4060 8 GB** · Core i7-13700 · 32 GB RAM · Windows 11 Pro

**Test settings** — Series X, hardware ray tracing on, 2560 × 1440 upscaled to 3840 × 2160 with DLSS or FSR Quality, frame generation off. Both runs used full textures, 100% draw distance, pedestrian density and traffic density, with runtime mods off.

| Upscaler | Rendered FPS | Mean frame time | Frames / seconds | Session peak VRAM |
| --- | ---: | ---: | ---: | ---: |
| DLSS Quality | 16.52 | 60.53 ms | 1,022 / 61.86 | 6.38 GiB |
| FSR Quality | 16.05 | 62.32 ms | 990 / 61.70 | 6.60 GiB |

These averages cover 12 consecutive gameplay intervals per run in an outdoor roadside scene on one PC with NVIDIA driver 621.47. The 4K window ran on a 1080p desktop. Traffic varied, a background build ran during the FSR test, and both runs logged asset read failures that may affect image quality. **No official score or fidelity rating is available.**

### How the community test works

The test settings and scoring rules come from [Portwatch VI](https://portwatch-vi.xyz/). The RTX 4060 results above were measured locally with Madge v1.6.2.

| Milestone | Cumulative points | What testers verify |
| --- | ---: | --- |
| Executable starts | 6 | The program loads and begins executing its own code. |
| First frame | 12 | A logo, loading screen or intro appears. |
| Main menu | 18 | The title screen or menu responds to input. |
| In the world | 24 | The story world loads and renders. |
| Playable | 30 | The player can move and use the HUD or pause menu. |

After Playable, **frame rate** contributes up to 35 points using the median tester FPS divided by 30. Results above 60 FPS can earn bonus points. **Graphical fidelity** contributes up to 35 points based on comparison with Xbox Series X. It receives full weight from 20 FPS and scales down proportionally below that.

Each milestone needs three testers. From In the world onward, each report needs a screenshot or log. A mode needs 25 testers measuring both frame rate and picture quality to qualify. Reports expire after 14 days. Fidelity reports lose half their weight every two days, with more weight given to screenshots and frame-time logs and less to new accounts.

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
