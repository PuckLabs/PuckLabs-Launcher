<img src="https://raw.githubusercontent.com/PuckLabs/PuckLabs-Launcher/main/PuckLabs.svg" width="84" height="84" alt="PuckLabs">

# PuckLabs 1.3.3

[Latest stable Windows release](https://github.com/PuckLabs/PuckLabs-Launcher/releases/download/v1.3.3/PuckLabs-1.3.3-win-x64.zip) · [Release notes](https://github.com/PuckLabs/PuckLabs-Launcher/releases/tag/v1.3.3) · [Report an issue](https://github.com/PuckLabs/PuckLabs-Launcher/issues)

PuckLabs is a Windows launcher for the 2027 hockey game. It detects your GPU, suggests graphics settings and sets up Faceoff 0.70.2. The launcher supports English, Italian and German. Changing the launcher language leaves the game language unchanged.

## Getting started

You need Windows x64, .NET Framework 4.8, an AVX2 CPU, a Vulkan driver and the x64 Visual C++ runtime. The launcher requires a local copy of `PPSA34063`, version `01.003.001`, including the patch. The download contains no game files.

1. Extract the ZIP to a writable folder and run `PuckLabs.exe`.
2. Open **System → Choose folder** and select the folder containing `eboot.bin`, `Data`, `Patch` and `sce_sys`. You can also drag that folder into the launcher.
3. Select **Save**, then **System → Check and prepare**. With downloads enabled, PuckLabs downloads the required engine from GitHub and checks its files.
4. Choose a preset under **Graphics** and select **Start Play**. You can save three profiles per GPU and desktop resolution.

To exit, return to the game menu and wait for saving to finish. Press **Alt+Tab** to switch to PuckLabs, select **Stop Play** and confirm. PuckLabs asks the game to close and waits for it to exit. If the game stops responding, the launcher leaves it open. The session log records the request and the actual exit code separately.

At launch, Faceoff prepares shaders and pipelines recorded on this PC. The pipeline stage can use up to 120 seconds by default. It finishes early when possible. Choose a shorter budget under Custom. New effects and arenas may still require compilation during play.

The first game after the Faceoff 0.70.2 update may stutter while shaders rebuild. If the engine cannot prepare any entries in a populated cache because of missing programs, errors or timeouts, PuckLabs records frame times and keeps your quality settings for the next run. Leave the cache in place for the next launch.

## Test system

We develop, test and play on a Windows PC with an Intel Core i9-14900K, an AMD Radeon RX 7900 XT and 32 GB of RAM. Our 4K match tests use this setup. Performance can vary with other hardware and drivers.

## 4K settings

On supported Radeon systems with at least 15 GiB of VRAM and 22 GiB of detected system memory, open **Graphics** and select a profile.

| Profile | Internal resolution | Presentation |
| --- | --- | --- |
| **4K · Match** | Controlled by the game | FSR, 60 FPS target, FIFO, 15% sharpening |
| **4K · Career** (fixed scale) | 2560 × 1440 or 2304 × 1296 | FSR, 60 FPS target, FIFO, sharpening off |
| **4K · Replay** | Balanced preset | Experimental 60 FPS target for replays and bench scenes |

The **FSR** option uses the game’s built-in upscaler. Existing profiles and diagnostic logs retain the `FSR 2` identifier for compatibility.

For Play Now, select **4K · Match** and **Save**. This profile leaves resolution changes to the game and waits for the next presentation cycle when a frame is late. To set a fixed render scale, choose **Quality** under **Graphics** and adjust the scale under **Custom**.

On the Radeon RX 7900 XT, **4K · Match** uses a separate GPU queue for readbacks. Choose **In-game scaling** in Graphics to return to the original queue.

For Be a Pro, start with **4K · Career → Quality**. The **Finish Game fix** in **System** is on by default. It prevents a crash when the renderer tries to release a resource that is already missing. **Diagnostics** confirms whether Faceoff applied the fix. Unrecognized renderer builds keep their original behavior. You can turn the fix off until the next launcher restart.

On our test PC, we completed a full Be a Pro game in 4K, returned to the career menu and verified the result with **Continue** after restarting the game.

**Custom → Image copies** controls how Faceoff loads large images. In Auto, the 4K match profile uses two extra CPU threads on the RX 7900 XT with an Intel Core i9-14900K or KF. Other systems keep the engine default. On supported Radeon systems you can try two extra threads or switch back to Standard. The setting preserves the render resolution and the original frame rates for replays and bench scenes.

**Custom → Commands** is available for **4K · Match** on the RX 7900 XT with an Intel Core i9-14900K or KF and 32 logical processors. It requires the separate GPU queue, two extra image copy threads and standard GPU read timing.

- **Standard** keeps the original 1.3 settings. This is the default.
- **Single wait** skips the timed diagnostic wait on the draw thread. This turns off the detailed slow-command trace. Frame timing, GPU waits and crash logs remain available.
- **Short batches** combines Single wait with a 1.5 ms submission threshold. Faceoff checks the time after a complete work packet. This setting does not cap frame time. Select Standard to restore the original settings.
- **Separate cores** keeps two additional cores free for graphics commands within Faceoff. Results varied across games. Diagnostics checks whether Windows applied the selection.

Diagnostics counts transitions with at least one frame interval of 150 ms or more. It reports entries into scenes and returns to gameplay separately, alongside the average time over 100 ms per transition. A 140 ms frame contributes 40 ms. A smooth transition contributes zero. This comparison requires a complete 60 FPS log with consistent timing and no display changes. The live benchmark reuses the fault checks performed by the session logger. If two consecutive CPU samples during play show at least 50% total load and a gap of 25 percentage points or more above the game process, Auto keeps the current settings and retries next game. The measurements remain visible. At a replay boundary, Auto keeps the on-ice FPS sample and excludes frame timing that also covers a different frame rate. Individual on-ice gaps above 50 ms still count when their timestamps place them inside the sample.

File checks use larger read buffers for engine files, renderer modules and save backups. The launcher still checks the full contents with SHA-256.

**Custom → GPU reads** controls when Faceoff submits GPU commands that produce data needed by the CPU. **Auto** enables early submission for **4K · Career → Quality** on the RX 7900 XT with an Intel Core i9-14900K or KF. **4K · Match** keeps its existing timing in Auto. Choose **Early submission** to try it manually or **Standard GPU reads** to restore the previous timing. The setting leaves resolution and frame rate targets unchanged.

**Diagnostics** shows how long the engine produced a 3840 × 2160 image during play. It checks both the source and the final image rectangle. The monitor and stream may show a lower resolution.

For 4K streaming, request 3840 × 2160 at 60 FPS in Moonlight and enable Apollo’s virtual display. With that display active, save your 4K settings in profile 3. Both Apollo launch commands preserve fixed-scale profiles, including the 2304 × 1296 option and GPU read timing. **Stream** compares the client request with the Windows desktop. Check Moonlight’s statistics for the frame rate received by the client.

## Updates

At startup, PuckLabs checks GitHub for stable releases and verifies the download before installing it. **Check for updates** is in the lower left corner. You can disable **System → Update automatically at startup**. Direct launches from Apollo skip this check.

## Saves and troubleshooting

Before starting Faceoff, PuckLabs copies changed saves and checks their SHA-256 hashes. **Sessions → Create backup** makes a manual copy while the game is closed. **Open backups** opens the backup folder under `%LOCALAPPDATA%\PuckLabs\Backup`.

If the game closes after **Finish Game** or **Quit Game**, check **Diagnostics** for the session details and backup status. In Career, use **Continue** to check whether the result was saved. The automatic backup contains the state before the match.

For the known `0x27` read error, **Diagnostics → Try 1080p** opens a temporary windowed configuration at 60 FPS with **Wait for cycle**. Select **Reset** to return to the saved profile.

**Diagnostics → Crash report** lets you review, copy or save a local JSON report. It excludes paths, account details, saves and full logs. A generic process exit alone does not trigger a crash report. To share the report, open [GitHub Issues](https://github.com/PuckLabs/PuckLabs-Launcher/issues), sign in and attach it to your issue. PuckLabs sends nothing automatically.

<details>
<summary>Performance and backups</summary>

- The automatic benchmark targets 60 FPS on the ice. It skips warm-up, measures at least one minute of action and applies changes on the next launch. A newer manual 4K preset or custom preparation time takes priority over an older benchmark result. After reducing the scale for repeated waits, Auto requires a complete log with at least three entries into scenes and no transitions of 150 ms or more in either direction before counting a run toward restoring the original scale. A single hitch does not lower the scale. Frames with more than 25 ms of pipeline work, shader compilation or waiting on a compiler still appear in Diagnostics, but do not count as evidence that the resolution is too high.
- **Diagnostics** counts each affected frame rate change once. Hover over the count to see how many frame intervals exceeded 50 and 100 ms in the first second after each change, along with the longest interval and the cumulative time above 100 ms. A 150 ms interval contributes 50 ms to that total. The 150 ms counter counts each transition once, even when several frames hit the threshold. Hover over the pipeline counts to see image copy times and intervals with more than 100 ms of pipeline work. The startup count includes the introduction up to the first full gameplay interval.
- A new graphics pipeline can briefly pause the game, including on the way back to the menu. Diagnostics reports slow first uses after gameplay begins separately from startup. Keep the local cache so Faceoff can prepare saved pipelines before the next game.
- **Sessions** groups internal FPS into intervals of about five seconds. Gameplay excludes mixed intervals. The full view includes menus, bench scenes and replays.
- **Temporary 4K** uses a display mode available at the current refresh rate. Some ultrawide desktops show a centered 3840 × 2160 image with bars on either side.
- The automatic profile uses DLSS on compatible RTX GPUs and FSR on other upscaling profiles. XeSS and supported DLSS frame generation modes are also available. Experimental FSR 4 uses duy64 290 and separate saves.
- PuckLabs keeps existing shader caches. The first launch after an engine update can take longer while pipelines are rebuilt.
- Automatic backups are limited to 256 MiB and 8,192 entries per folder. If a backup fails or exceeds those limits, the game can still launch. Check the session date tooltip in **Diagnostics** before restoring files manually.

</details>

<details>
<summary>Package import and file checks</summary>

**Import PKG** supports complete, unencrypted FIH debug packages with data and patch files. Encrypted packages and separate LIH updates are unsupported. The initial check requires 2 GiB of free space. Extracting a 49 GiB package can require over 206 GiB. **Extract and set up** checks the extracted files in a new folder before selecting it.

The quick check covers four modules and minimum sizes for 252 CAS archives. **Integrity → Check CAS** checks 62 ranges across 32 archives and compares up to 837 resources against known hashes. These checks cover only part of the installation.

- Patch 05, CAS 22. Recovery checks 65 resources across two ranges. Another 14 have no reference hashes. Reports are stored in `%LOCALAPPDATA%\PuckLabs\Recuperi\CAS22`.
- CAS 35. For the known variant with five empty headers, recovery can create a test folder on the same NTFS volume. Allow at least 8 GiB of free space. Unchanged archives may use hard links, so the test folder shares data with the original.
- **Compare copy** checks a second local installation of the same version. Resources that cannot be verified remain flagged.

</details>

<details>
<summary>Build and test</summary>

Install Visual Studio Build Tools with the x64 C++ desktop tools and Windows SDK. Run the following in PowerShell from the source directory.

```powershell
.\build.ps1 -Test -Package
```

The build runs the local test suite, checks 20 WPF configurations in all three languages and creates `artifacts\PuckLabs-1.3.3-win-x64.zip` and its SHA-256 file. The optional `.\Test-Downloads.ps1` checks two engine packages and five profiles over the network. Neither test launches the game.

Run the audit tool from the launcher directory.

```powershell
.\PuckLabs.Audit.exe scenes 'D:\Logs\match.log'
.\PuckLabs.Audit.exe preflight 'D:\Games\Hockey'
.\PuckLabs.Audit.exe cas22 'D:\Games\Hockey'
.\PuckLabs.Audit.exe pkg-check 'D:\Packages\base.pkg' 'D:\Games\Hockey'
.\PuckLabs.Audit.exe pkg-install 'D:\Packages\base.pkg' 'D:\Games'
.\PuckLabs.Audit.exe scan 'D:\Games\Hockey'
.\PuckLabs.Audit.exe recover 'D:\Games\Hockey' 'D:\Recovery'
```

`scenes` reads an existing log. `preflight`, `cas22` and `scan` return 0 for success, 1 for an error and 2 when additional checks or data are required. The PKG commands can download a package reader. `recover` writes to a separate folder and accepts a second installation as its last argument.

</details>

## Acknowledgments

PuckLabs uses [Faceoff by MatusRiedl and contributors](https://github.com/MatusRiedl/nhl27-pc-faceoff) and the hockey-specific work by [duy64](https://github.com/duy64/KytyPS5-nhl). Both build on [KytyPS5](https://github.com/KytyPS5/KytyPS5) and [InoriRus’s Kyty](https://github.com/InoriRus/Kyty).

[Contributors and upstream projects](https://github.com/PuckLabs/PuckLabs-Launcher/blob/main/CONTRIBUTORS.md) · [Third-party notices](NOTICE.md)
