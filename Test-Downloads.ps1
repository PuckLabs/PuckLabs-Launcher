# Optional integration test. Downloads the two pinned engine archives from GitHub.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$folder=Join-Path $PSScriptRoot 'artifacts\network-test'
[IO.Directory]::CreateDirectory($folder) | Out-Null
Push-Location -LiteralPath $PSScriptRoot
try {
    & "$root\csc.exe" /nologo /utf8output /codepage:65001 /platform:x64 /optimize+ /define:SELF_TEST /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /resource:archive-sizes.tsv,archive-sizes.tsv /resource:hashes.tsv,hashes.tsv /resource:duy.tsv,duy.tsv /resource:official.json,official.json /resource:duy.json,duy.json "/out:$folder\Online.exe" Core.cs RenderCleanup.cs Career.cs SaveBackup.cs ReleaseFeed.cs Arena35.cs GameFolder.cs Preflight.cs SessionLog.cs DesktopMode.cs Telemetry.cs Online.cs
    if($LASTEXITCODE -ne 0){throw 'Network test build failed'}
    Push-Location -LiteralPath $folder
    try {
        & .\Online.exe
        if($LASTEXITCODE -ne 0){throw 'Network test failed'}
    } finally {Pop-Location}
} finally {Pop-Location}
