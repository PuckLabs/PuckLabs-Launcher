# Technical notes and dependencies

PuckLabs is an independent launcher. Version 1.3.1-rc.1 applies to the launcher only. PuckLabs checks local installations of `PPSA34063`, version `01.003.001`. Other versions require their own indexes and validation.

## Publishing an update

Use only the name PuckLabs and the version shown in the launcher as the release title. List the fixes in the release notes. A commit alone does not trigger an update.

1. Run `.\build.ps1 -Test -Package`.
2. Create a release in PuckLabs/PuckLabs-Launcher with the tag `vX.Y.Z` or `vX.Y.Z-rc.N`. For release candidates, select *Pre-release*.
3. Attach `PuckLabs-X.Y.Z-win-x64.zip` or `PuckLabs-X.Y.Z-rc.N-win-x64.zip` and the matching `.sha256` file.

Stable builds receive only stable releases. Release candidates can update to a stable release. The updater ignores drafts.

The updater checks the 30 most recent public releases over HTTPS without credentials. It includes the current launcher version in the User-Agent header. It sends no local paths, hardware profiles or saved games.

The updater compares the ZIP size and SHA-256 digest with the values from the GitHub API. It then verifies the six expected files, their internal checksums and the launcher version. The `.sha256` file is available for manual verification. These checks rely on the security of GitHub and the repository. They do not provide an independent signature from the author.

## External components

- [pkg-to-anyps5 v0.2.5](https://github.com/awake-devel/pkg-to-anyps5/releases/tag/v0.2.5) is an external tool for unencrypted FIH packages. PuckLabs downloads the Windows x64 build from the original project. `PkgTool.cs` verifies the tool, its license and its guide. PKG selection and validation take place locally. The reader skips unnecessary encrypted entries and rejects protected content it cannot read.
- [Kyty](https://github.com/InoriRus/Kyty) by InoriRus is the original project from which KytyPS5 derives.
- [KytyPS5](https://github.com/KytyPS5/KytyPS5) is the upstream project for the engines that PuckLabs runs as separate processes.
- [Faceoff v0.70.1](https://github.com/MatusRiedl/nhl27-pc-faceoff/releases/tag/v0.70.1) is the engine package for the standard profiles.
- [duy64, build 290](https://github.com/duy64/KytyPS5-nhl/releases/tag/KytyPS5-2026-12-13-main-290) is the alternative package used by the FSR 4 profile. FSR 4 availability depends on the GPU, driver version and engine support.
- [AMD ADLX](https://github.com/GPUOpen-LibrariesAndSDKs/ADLX) is optional and lets PuckLabs read AMD settings. To build with the ADLX headers, pass the local SDK path to `-AdlxRoot`. The standard build uses DXGI to identify the GPU.
- External components may require the [Microsoft Visual C++ Redistributable](https://learn.microsoft.com/it-it/cpp/windows/latest-supported-vc-redist).

`Core.cs` pins the engine versions. `hashes.tsv` and `duy.tsv` list the expected file hashes. The first download includes the complete archive for the selected engine. PuckLabs extracts the components required by the profile and verifies cached files before reusing them. Engine updates require revalidation of the indexes. Each component remains subject to its project's license.

## Finish Game fix

For the supported offline Faceoff build, the launcher checks the local renderer by size and SHA-256. It generates a temporary compatibility file for Faceoff’s built-in game patch reader. This changes how the renderer handles a missing resource during cleanup. Faceoff checks the original instruction sequence before applying the change in memory. PuckLabs removes the temporary file after Faceoff reads it or when the session ends. The launcher leaves the installed game files untouched. An unrecognized module or conflicting version skips the fix.

## Scope of verification

- The initial PKG check samples the package. A successful sample still requires a final check of every listed file and all known CAS regions. This procedure is experimental and needs an end-to-end test with an intact PKG and sufficient free disk space.
- In CAS 22, reference hashes cover 26,189,505 bytes in the suspect regions. Another 8,053,008 bytes belong to 14 resources without reference hashes, and 98,351 bytes remain unmapped. SHA-256 checks on the three outer regions confirm compatibility with the reference layout. Regions without reference hashes rely on heuristic checks.
- For the CAS 35 test, the input and output hashes identify two known local variants. They do not establish the integrity of the original game. PuckLabs reads the headers from the local CAS file. The ZIP contains no game assets.
- The CAS indexes list relative paths, offsets, sizes and expected hashes. They contain no game assets. Catalog hashes let PuckLabs check whether local data matches the reference.
- Recovery compares data outside the regions being repaired and preserves resources that already match. Reconstruction may depend on local fragments unique to a particular installation.
- Early submission uses Faceoff’s readback queue. Diagnostics checks the requested flags and the engine mask. The memory request counter includes writes. Waits can overlap on multiple threads.
- Tests with simulated GPUs verify profile and file selection. Measuring frame pacing, stability and visual quality requires actual gameplay on the target hardware.
- The source code, tests and documentation are kept separate from games, downloaded archives, logs, personal profiles and saved games.
