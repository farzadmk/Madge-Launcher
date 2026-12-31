# Madge Launcher

A Windows x64 launcher based on VODKA Continued. The ZIP includes the runtime. You supply the game files.

[Download the Windows ZIP](https://github.com/farzadmk/Madge-Launcher/releases/latest/download/Madge-Launcher-Windows-x64.zip) · [Release history](https://github.com/farzadmk/Madge-Launcher/releases) · [Launcher preview](docs/customize.png)

## What's new in 1.6.5

- **Graphics** shows the upscaling mode Madge will use next. Hover over a highlighted mode to see your saved choice. The VRAM estimate and session history follow the next launch mode, even with an FPS target enabled.
- **Display → Next-launch FPS target** waits for 30 seconds of gameplay before measuring 24 consecutive seconds. Select **Measure again** to retest in a different area. If the GPU stays overloaded, the next launch can reduce internal resolution as far as Performance. Turn the target off to restore your saved mode.
- **Shader preparation** prioritizes 13 additional pipelines that caused long waits in our captures. Replaying the same cache selected 14 of 16 previously slow pipelines, up from one. Two were missing from that cache. The prediction cap and memory limits are unchanged.
- **System** checks each adapter for Direct3D 12, Shader Model 6.6, enhanced barriers, mesh shaders and ray tracing 1.1. Missing mesh shaders can leave parts of the world invisible.
- **Modded and Performance modes** ask before replacing an outdated VISE runner and keep a backup. Clean mode and the fixed benchmark use the built-in runtime.

## Gameplay tests

**GeForce RTX 4060 8 GB · Core i7-13700 · 32 GB RAM · Windows 11 Pro**

| Output | DLSS | Internal resolution | Average FPS | Mean frame | Longest frame | Frames ≥100 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 4K | Quality | 2560 × 1440 | 16.36 | 61.14 ms | 72.1 ms | 0 |
| 4K | Performance | 1920 × 1088 | 18.23 | 54.84 ms | 87.3 ms | 0 |
| 1080p | Quality | 1280 × 720 | 34.68 | 28.83 ms | 409.2 ms | 2 |

**4K** used Series X, 100% draw distance, pedestrians and traffic in a 3840 × 2160 window on a 1080p desktop. The 30 FPS target recommended Performance after the Quality run. Performance averaged 11.4% more FPS with fewer input pixels. Neither reached 30 FPS. Quality logged two failed asset reads and Performance logged none. Both captures used the 1.6.5 candidate runtime before its final version stamp.

**1080p** used the packaged 1.6.5 runtime with Series S, 80% draw distance and 75% pedestrian and traffic density. One asset read failed. Both frames over 100 ms included pipeline waits. The quality settings also changed, so resolution alone cannot explain the difference.

All runs used the same starting save, hardware ray tracing and full textures. Frame generation, ray reconstruction and mods were off. We discarded six warm-up intervals and divided total frames by elapsed time over [12 consecutive intervals per run](docs/benchmarks/4060-1.6.5.csv). Each capture lasted about a minute. Traffic, driver cache warmth and scene complexity varied. These local runs do not establish a stutter-free experience or a visual fidelity score. Only 4K Quality uses the community test resolution.

### How the community test works

The test settings and scoring rules come from [Portwatch VI](https://portwatch-vi.xyz/). For a matching run, choose **Advanced → Test DLSS** or **Test FSR**. Both use Quality upscaling from 1440p to 4K, hardware ray tracing and no frame generation. Madge disables FPS tuning for this test. Follow the same route for the 30-second warm-up and 60-second capture. Close the game when capture finishes to find the report in the **Benchmarks** folder.

| Milestone | Cumulative points | What testers verify |
| --- | ---: | --- |
| Executable starts | 6 | The program loads and begins executing its own code. |
| First frame | 12 | A logo, loading screen or intro appears. |
| Main menu | 18 | The title screen or menu responds to input. |
| In the world | 24 | The story world loads and renders. |
| Playable | 30 | The player can move and use the HUD or pause menu. |

After Playable, **frame rate** contributes up to 35 points using the median tester FPS divided by 30. Results above 60 FPS can earn bonus points. **Graphical fidelity** contributes up to 35 points based on comparison with Xbox Series X. It receives full weight from 20 FPS and scales down proportionally below that.

Each milestone needs three testers. From In the world onward, each report needs a screenshot or log. A mode needs 25 testers measuring both frame rate and picture quality to qualify. Reports expire after 14 days. Fidelity reports lose half their weight every two days, with more weight given to screenshots and frame-time logs and less to new accounts.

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
