# Windows PowerShell 5.1 or PowerShell 7, MSVC x64 and a Windows SDK.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string] $OutDir,
    [string] $AdlxRoot
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($OutDir -notmatch '^(?:[A-Za-z]:[\\/]|\\\\[^\\/]+[\\/][^\\/]+)') {
    throw 'OutDir must be an absolute Windows path.'
}
$destination = [IO.Path]::GetFullPath($OutDir)
$objectDir = Join-Path $destination 'obj'
$binary = Join-Path $destination 'Hardware.exe'
$install = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio\Installer'
$vswhere = Join-Path $install 'vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) {
    throw 'vswhere.exe is missing. Install Visual Studio Build Tools with Desktop development with C++.'
}
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ($LASTEXITCODE -ne 0 -or -not $vs) {
    throw 'No Visual Studio installation with MSVC x64 tools was found.'
}
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
if (-not (Test-Path -LiteralPath $vcvars -PathType Leaf)) {
    throw "MSVC environment setup is missing at $vcvars."
}

# Keep the Visual Studio environment local to the child process. Pass paths
# through quoted variables so spaces and shell metacharacters stay literal.
$start = New-Object System.Diagnostics.ProcessStartInfo
$start.FileName = Join-Path ([Environment]::SystemDirectory) 'cmd.exe'
$start.UseShellExecute = $false
$start.WorkingDirectory = [IO.Path]::GetDirectoryName($vcvars)
$start.EnvironmentVariables.Remove('CL')
$start.EnvironmentVariables.Remove('_CL_')
$start.EnvironmentVariables['PF_VCVARS'] = $vcvars
$start.EnvironmentVariables['PF_SOURCE'] = Join-Path $PSScriptRoot 'hardware.cpp'
$start.EnvironmentVariables['PF_OBJECT'] = Join-Path $objectDir 'hardware.obj'
$start.EnvironmentVariables['PF_BINARY'] = $binary
$options = '/nologo /std:c++17 /EHsc /O2 /MT /utf-8 /DUNICODE /D_UNICODE'
if ($AdlxRoot) {
    $headers = Join-Path (Get-Item -LiteralPath $AdlxRoot).FullName 'SDK\Include'
    foreach ($header in 'ADLX.h', 'I3DSettings1.h') {
        if (-not (Test-Path -LiteralPath (Join-Path $headers $header) -PathType Leaf)) {
            throw "ADLX header $header is missing from $headers."
        }
    }
    $start.EnvironmentVariables['PF_ADLX'] = $headers
    $options += ' /DPUCKLABS_WITH_ADLX /I"%PF_ADLX%"'
}
[void][IO.Directory]::CreateDirectory($objectDir)
$start.Arguments = '/d /v:off /s /c ""%PF_VCVARS%" >nul && cl.exe ' + $options +
    ' /Fo"%PF_OBJECT%" /Fe"%PF_BINARY%" "%PF_SOURCE%" /link /INCREMENTAL:NO /Brepro dxgi.lib user32.lib"'
$compiler = [Diagnostics.Process]::Start($start)
try {
    $compiler.WaitForExit()
    if ($compiler.ExitCode -ne 0) {
        throw "MSVC build failed (exit $($compiler.ExitCode)). Check MSVC and Windows SDK installation."
    }
} finally {
    $compiler.Dispose()
}
$digest = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $destination 'hw.sha'), $digest, [Text.Encoding]::ASCII)
Write-Verbose "Built $binary (SHA256 $digest)"
