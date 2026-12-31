MADGE LAUNCHER 1.6.5   /   Windows x64

The Graphics summary, VRAM estimate and matching session history use the upscaling mode selected for the next launch. A highlighted mode means your FPS target has changed it. Hover over it to see the saved mode.

Select System to check installed graphics adapters before launching. The check tests Direct3D feature level 12.0, Shader Model 6.6, enhanced barriers, mesh shaders and ray tracing 1.1. It does not measure FPS. Missing mesh support can cause invisible objects even if the game starts.

If an installed VISE runner no longer matches Madge after an update, Modded and Performance ask before replacing its executable. Madge keeps a backup beside the old runner. Clean mode and the fixed benchmark always use the built-in runtime.

Display → Next-launch FPS target is off by default. Choose 30, 40 or 60 real FPS and use DLSS, FSR or XeSS. Play for about a minute in the world. Madge ignores the first 30 qualifying seconds and measures 24 consecutive seconds after that. Loading or pausing can extend this time. If the GPU stays overloaded, Madge selects a lower internal resolution on your next launch. Performance is the lowest automatic choice. The frame cap takes priority. Choose Measure again to retest the current settings in another area. Switching the target off restores the saved mode. The fixed 4K test always disables tuning.

After playing once, open Launcher and choose Pack cache to group shaders and pipelines used on your last startup for a hard drive. Packing is optional and can use up to 1.25 GiB of extra disk space. Repack after changing drivers, builds or graphics profiles. The first run may compile new shaders. Removing the madge-startup.pack files with the game closed leaves the original cache intact.

Extract the ZIP to a writable folder and open Madge Launcher.exe. Use a PC with .NET Framework 4.8, WPF and an x86-64-v3 compatible processor. Madge unpacks its built-in runtime, shaders and graphics libraries into Runtime\1.4 on first launch. Allow about 350 MiB of free space for this step, plus space for the game cache. No separate runtime selection, admin access or download is required. Madge verifies these files on startup and restores missing or damaged components.

1. Select your own game_scarlett_master.exe.
2. Optionally select a separate game executable for mods.
3. Optionally select the data folder containing the title ID folder. Leave it blank for the default data folder. New installations use the data folder beside the launcher.

Save paths and select Check setup to verify the game without entering gameplay. Only use game files and plug-ins you trust. Clean disables runtime mods. Plug-ins installed in a game folder can still run. Modded uses the mods folder shown by the launcher. Performance runs with mods and Balanced scaling. Older profiles retain their game paths. Any former Runtime entry is ignored.

Updates
The top bar shows the launcher version. Madge checks the public GitHub release for farzadmk/Madge-Launcher at launch and every six hours when idle. You can also use Check for updates. Select Update and confirm to download, verify and restart. Wait for the game to close first. The previous executable is saved beside the launcher with a .previous extension. Game files and user settings are left in place. Offline play remains available.

Customize
Choose an accent, base color and background in Customize. The picture menu also lets you change individual preset artwork. Choose a local PNG or JPEG up to 32 MB. Leave it in its original folder. Reset appearance restores the M artwork and default colors.

Settings
The five graphics choices include four presets and manual adjustments. Profiles store launcher overrides and apply them to the child process. Auto removes an override. Reset section restores the values saved in the game. A launcher override can lock that setting in F10. Settings in an existing game data folder are never copied into this package.

4K benchmark
Select Advanced > Test DLSS (supported RTX cards) or Test FSR. This uses the main executable, Series X, hardware ray tracing, Quality upscaling from 2560x1440 to 3840x2160, full textures, 100% draw distance, pedestrians and traffic, and no frame generation. Runtime mods are off. Game folder plug-ins and normal autosaves still apply. The test leaves your launcher profile unchanged.

Play the same route each time. The window title shows a 30-second warm-up and a 60-second capture. Avoid pausing or opening menus. Close the game once capture completes. Madge shows the results and writes a local text file under Benchmarks. The 1% low is calculated from the mean duration of the slowest 1% of frames. No scores or logs are uploaded.

Shader preparation
The startup window shows completed pipelines and the current queue total. The game opens when that queue clears. Select Show game or press Esc to reveal it earlier. The loader reads xbs_splash.png or a matching logo in the selected game folder. Missing artwork falls back to the Madge logo.

Balanced uses 16× anisotropic filtering for clearer angled surfaces. Quality also requests full-detail reflections, which can cost GPU time. Performance and Max FPS use the standard filtering and reflection settings. You can adjust both under Graphics. Changing filtering can cause some pipelines to rebuild.

In Advanced, Previously used prioritizes pipelines from earlier play and important cutscenes. It waits for missing shaders as you play, which can cause a pause the first time you enter an area. Full queues the entire known list at startup. Auto uses the runtime default. The 4K benchmark uses Previously used.

Shader cache folder
Go to Launcher > Shader cache folder > Change. Enter a full path or browse to a folder, then select Save folder. Choosing a drive creates a MadgeCache folder on it. Madge checks the folder before saving and at launch. Select Use default and Save folder to restore the previous default.

This setting applies to all profiles and launch modes. Compiled shaders, pipelines, image and DirectStorage caches go to the selected folder. The game, saves, built-in runtime and graphics driver caches stay in their original locations. Changing folders leaves the old files in place. A fresh folder may require recompiling shaders on the next launch.

VRAM readings
Estimated VRAM is an approximate rendering cost based on resolution, internal scale, console quality, textures, frame generation and related effects. The budget uses the latest recorded Windows allowance on the same GPU and driver when available. Otherwise the launcher reserves part of the card for Windows. Balanced and Quality share the same rendering settings. The unmeasured line shows which draw and population settings still need a run.

With the updated Madge runtime, play in the world with each preset and return to the launcher. Recorded VRAM shows the peak and median from the latest matching session after at least three sampling windows. The launcher checks the GPU, driver, rendering settings, draw distance, pedestrian density, traffic density and mod mode. A Similar run comes from an older runtime that omitted the world settings and mod mode. Changing scenes, installed mods or background applications can affect the next run. A pressure warning means the runtime saw memory pressure or exceeded its target during that session.

The runtime writes vram-observed.json in the title data folder. The launcher keeps up to 48 configurations locally in madge-vram-history.json beside it. Both files stay on your machine.

Live usage shows dedicated GPU memory across applications on the selected Windows adapter. Madge checks Windows GPU counters every five seconds while visible. NVIDIA systems can also use nvidia-smi as a fallback. If counters are unavailable, the launcher keeps the estimate and shows live usage as unavailable. Shared system memory is excluded.

Meditation
The updated Madge runtime with TrueKeys supports WASD for the left circle and U held with mouse movement for the right. Release U to recenter. Remove any previous U-to-WASD right-stick layer from your own TrueKeys configuration and use host_pad = keep.

Share only the original ZIP. The launcher creates Madge.local.ini and Madge-check.log on your machine. Those files may contain personal paths. This package excludes game files, mods, player profiles, VRAM history and saves. Your picture paths and colors are stored in Madge.theme.ini and stay local.

Source and credits
Use .\Source\Build.ps1 -ReuseBundle in PowerShell on a trusted extracted copy to rebuild the launcher UI. Madge-Source.zip contains the runtime and launcher sources plus build instructions. See the licenses directory and the notices in the extracted runtime folders for dependency credits. Graphics presets are adapted from Vodka Continued, based on the VODKA project by skuza and contributors. Upstream project by ClemEsBot1 and the VODKA contributors.
Madge is an independent fork. Madge includes a WPF launcher, portable setup, profiles, illustrated presets and a VRAM estimate adapted from the upstream launcher model. Distributed under GPL-3.0-or-later. See LICENSE.
