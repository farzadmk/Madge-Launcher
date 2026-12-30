# Madge Launcher

A Windows x64 launcher based on VODKA Continued. The ZIP includes the runtime. You supply the game files.

[Download the Windows ZIP](https://github.com/farzadmk/Madge-Launcher/releases/latest/download/Madge-Launcher-Windows-x64.zip) · [Release history](https://github.com/farzadmk/Madge-Launcher/releases) · [Launcher preview](docs/customize.png)

## What's new in 1.6.4

- **Display → Next-launch FPS target** lets you choose 30, 40 or 60 rendered FPS with DLSS, FSR or XeSS. Madge measures 24 consecutive seconds of gameplay. If the GPU stays overloaded, Madge lowers the internal resolution the next time you play. The footer shows the selected mode. Performance is the lowest automatic setting. The feature starts off, and switching it off restores your saved mode.
- **Launcher → Pack cache** groups the shaders and pipelines used at startup into larger files for hard drives. Run it after playing once. On our test drive, packing only the startup set reduced the extra files from 1,065 MB to 671 MB (37%). Repacking took 94 seconds. The original cache stays in place.
- **Shader preparation** now recognizes more previously drawn pipelines during startup. The progress window shows how many are ready. New areas can still pause while the driver builds missing pipelines.
- **VRAM history** now accounts for anisotropic filtering, reflection detail and shadow smoothing. Live usage includes other apps on the same GPU. The estimate uses your settings until Madge records a matching session.

## 4K gameplay with ray tracing

**GeForce RTX 4060 8 GB · Core i7-13700 · 32 GB RAM · Windows 11 Pro**

| DLSS mode | Internal resolution | Average FPS | Mean frame | Longest frame | Frames ≥100 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| Quality | 2560 × 1440 | 16.24 | 61.57 ms | 965.4 ms | 7 |
| Balanced | 2224 × 1248 | 17.76 | 56.31 ms | 61.9 ms | 0 |

The 30 FPS target suggested Balanced after sampling the Quality run. **Neither run reached 30 FPS.** Balanced rendered fewer pixels and averaged 9.4% more FPS in this comparison. It ran second with a shared cache and fewer draw calls per frame. The difference could change on another route or a cold cache.

Six of the seven long frames in Quality included a pipeline wait. The Quality run also logged five failed asset reads, which may affect detail and timing. Both runs reused the startup shader cache without translation misses.

We tested the release candidate once per mode using the same save and Series X settings. Output was a 3840 × 2160 window on a 1080p desktop, with hardware ray tracing, full textures, 100% draw distance, pedestrians and traffic. Frame generation, ray reconstruction and runtime mods were off. We divided total frames by elapsed time across [12 gameplay intervals per mode](docs/benchmarks/4060-4k-1.6.4.csv) after warm-up. These are local measurements. Only the Quality run uses the community test resolution. We have no official score or visual fidelity rating.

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
