# Madge

Madge is an independent Windows x64 fork of Vodka Continued 1.1.3 by ClemEsBot1, based on VODKA by skuza and contributors. The original notices and license terms remain in effect. See LICENSE and the individual dependency notices.

## Changes on 2026-12-28

- Madge branding in the Windows runtime, performance panel, settings and launcher.
- GPU memory retention and texture mip changes.
- VRAM observations now include draw distance, pedestrian and traffic density, and mod mode. The WPF launcher uses them to separate recorded peaks by configuration and labels older observations as similar runs.
- A separate WPF launcher with file pickers, three profiles, hardware information and graphics presets.
- Independent mouse-to-right-stick input for meditation with TrueKeys. Hold U while moving the mouse and use WASD for the left circle. Release U to recenter the right stick. This requires TrueKeys with host_pad = keep and the runtime keyboard mapper disabled. Remove previous U layers that route WASD to the right stick.

## Building the Windows runtime

Use a Windows x64 developer shell with MSVC, Windows SDK, DXC and rustup. The toolchain is pinned in rust-toolchain.toml. From the Madge source directory run the following in PowerShell.

~~~powershell
.\scripts\fetch-ffx.ps1
cargo build --locked --release -p larp
cargo test --locked -p larp-hle --lib meditation_mouse_and_wasd_are_independent
~~~

To build the self-contained WPF launcher, open PowerShell in this Madge source directory after the release build. Use a clean Dependencies directory. The runtime preparation script downloads and verifies the listed components.

~~~powershell
$deps = Join-Path (Split-Path (Get-Location).Path -Parent) 'Dependencies'
.\scripts\get-runtimes.ps1 -Destination $deps -Components D3D12,SDL3,DLSS,DLSSRR,DLSSLATEWARP,Streamline,FSR,XeSS
..\Launcher\MakeRuntime.ps1 -Dependencies $deps
..\Launcher\Build.ps1
~~~

Madge Launcher.exe embeds the runtime, compiled shaders, and verified dependencies. It prepares its own Runtime folder automatically. Only the game path is required. The additional modded game and data paths are optional. Keep game files and personal data out of the release.

## Compatibility

Existing LARP settings, TrueKeys configuration keys, shader cache identifiers, upstream credits and some legacy executable names are intentionally preserved for interoperability. The WPF launcher ignores old Runtime entries and preserves existing game paths and graphics profiles.