[CmdletBinding()]
param([string] $AdlxRoot, [switch] $Test, [switch] $Package)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$version='1.3.1-rc.2'
$edition=if($AdlxRoot){'local'}else{'win-x64'}
$out=Join-Path $PSScriptRoot "artifacts\$edition"
$obj=Join-Path $out 'obj'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $fx 'csc.exe'
if(-not (Test-Path -LiteralPath $compiler)){ throw 'MS .NET Framework 4.8 x64 required.' }
& (Join-Path $PSScriptRoot 'Build-Native.ps1') -OutDir $out -AdlxRoot $AdlxRoot
& (Join-Path $PSScriptRoot 'Build-Icon.ps1') -OutDir $obj
if($AdlxRoot){
 Copy-Item -LiteralPath (Join-Path $AdlxRoot 'LICENSE') -Destination (Join-Path $out 'LICENSE-ADLX.txt') -Force
}
$exe=Join-Path $out 'PuckLabs.exe'
$flags=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+','/langversion:5','/warn:4')
$ui=@('/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll")
$assets=@('archive-sizes.tsv','official.json','duy.json','hashes.tsv','duy.tsv','ranges.txt','cas-map.tsv','cas-extra.tsv','textures.tsv','ebx.tsv','crowd.tsv','mesh.tsv','images.tsv','Main.xaml','cas22.tsv','extra-crowd.tsv','languages.tsv')
$resources=@("/resource:$out\hw.sha,hw.sha","/resource:$obj\PuckLabs.ico,PuckLabs.ico")
foreach ($file in $assets){$resources+="/resource:$file,$file"}
$source=@('Core.cs','RenderCleanup.cs','Career.cs','SaveBackup.cs','Arena35.cs','GameFolder.cs','Preflight.cs','SessionLog.cs','DesktopMode.cs','Telemetry.cs','Archives.cs','Main.cs','Diagnostics.cs','Custom.cs','Benchmark.cs','BenchPanel.cs','Health.cs','Recovery.cs','TextureRecovery.cs','EbxRecovery.cs','CrowdRecovery.cs','MeshRecovery.cs','ImageRecovery.cs','Playable.cs','PkgImport.cs','PkgTool.cs','PkgPanel.cs','Cas22Repair.cs','ExtraCrowd.cs','UiLanguage.cs','ReleaseFeed.cs','UpdatePackage.cs','InstallBundle.cs','Updater.cs','UpdateUI.cs','Sidebar.cs','CrashReport.cs')
Push-Location -LiteralPath $PSScriptRoot
try{
 & $compiler @flags @ui @resources "/win32icon:$obj\PuckLabs.ico" /target:winexe "/out:$exe" @source
 if($LASTEXITCODE -ne 0){throw 'Launcher build failed'}
 & $compiler @flags "/r:$exe" "/out:$out\PuckLabs.Audit.exe" Audit.cs
 if($LASTEXITCODE -ne 0){throw 'CLI build failed'}
 if($Test){
  $info=(Get-Item -LiteralPath $exe).VersionInfo
  if($info.ProductVersion -cne $version){throw "Package version $version does not match executable $($info.ProductVersion)"}
  & $compiler @flags /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/r:$exe" "/out:$out\PuckLabs.Tests.exe" Tests.cs CareerTests.cs SaveBackupTests.cs SessionLogTests.cs SceneTests.cs
  if($LASTEXITCODE -ne 0){throw 'Test build failed'}
  Push-Location -LiteralPath $obj
  try {
   & "$out\PuckLabs.Tests.exe"
   if($LASTEXITCODE -ne 0){throw 'Regression tests failed'}
   & $exe --controllo-ui | Out-Null
   if($LASTEXITCODE -ne 0){ if(Test-Path .\ui-error.txt){Get-Content .\ui-error.txt}; throw 'WPF test failed' }
   if((Get-Content .\ui-test.txt).Count -ne 20){throw 'WPF cases missing'}
   Write-Output 'OK 20 WPF configurations'
  }finally{Pop-Location}
 }
}finally{Pop-Location}
if($Package){
 if(!$Test){throw 'Run build.ps1 -Test -Package to check the release before packaging.'}
 $files=@('PuckLabs.exe','Hardware.exe','PuckLabs.Audit.exe')
 if($AdlxRoot){$files+='LICENSE-ADLX.txt'}
 foreach($f in 'README.md','NOTICE.md'){
  Copy-Item -LiteralPath (Join-Path $PSScriptRoot $f) -Destination (Join-Path $out $f) -Force
  $files+=$f
 }
 $list=foreach($f in $files){(Get-FileHash -LiteralPath (Join-Path $out $f)).Hash.ToLowerInvariant()+'  '+$f}
 $list|Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding Ascii
 $files+='SHA256SUMS.txt'
 $paths=@($files|ForEach-Object {Join-Path $out $_})
 $zip=Join-Path $PSScriptRoot "artifacts\PuckLabs-$version-$edition.zip"
 Compress-Archive -LiteralPath $paths -DestinationPath $zip -Force
 (Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()+'  '+(Split-Path $zip -Leaf)|Set-Content -LiteralPath ($zip+'.sha256') -Encoding Ascii
 Write-Output $zip
}
