# SPDX-License-Identifier: GPL-3.0-only
# Copyright (c) 2026 ACFS Binding Manager contributors
param([switch]$Test, [switch]$GuiTests, [switch]$NoBranding)
$ErrorActionPreference = 'Stop'
$root=$PSScriptRoot
$build=Join-Path $root $(if($NoBranding){'build-unbranded'}else{'build'})
New-Item -ItemType Directory -Force $build | Out-Null
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw '.NET Framework 4.x C# compiler not found.' }
$exe=Join-Path $build 'ACFSBindingManager.exe'
$license=Join-Path $root 'LICENSE'
$refs=@('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xml.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll')
$files=Get-ChildItem (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName
$branding=@()
if(!$NoBranding){
  $icon=Join-Path $root 'assets/app.ico'
  $logo=Join-Path $root 'assets/logo.png'
  $alien=Join-Path $root 'assets/alien.png'
  foreach($asset in @($icon,$logo,$alien)){
    if(!(Test-Path -LiteralPath $asset -PathType Leaf)){throw "Required ACFS branding resource missing: $asset. Use -NoBranding only for a neutral build."}
  }
  $branding=@("/win32icon:$icon","/resource:$icon,BrandAppIcon","/resource:$logo,BrandLogo","/resource:$alien,AlienIcon")
}
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$exe" "/resource:$license,GPLLicense" @branding @refs @files
if($LASTEXITCODE -ne 0){throw "Build failed ($LASTEXITCODE)."}
Copy-Item -LiteralPath $license,(Join-Path $root 'NOTICE.md') -Destination $build -Force
Write-Host "Built $exe"
if($Test -or $GuiTests){
  $results=Join-Path $build ('t-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
  New-Item -ItemType Directory -Force $results | Out-Null
  $demo=Join-Path $root 'tests\fixtures\SyntheticDemo.4.2.binds'
  $factory=Join-Path $root 'tests\fixtures\SyntheticFactory.binds'
  $names=@('CoreTests','DiscoveryTests')
  if($GuiTests){$names+=@('ActivationTests','FinderTests')}
  foreach($name in $names){
    $testExe=Join-Path $build "$name.exe"
    & $csc /nologo /target:exe /platform:x64 "/out:$testExe" "/r:$exe" @refs (Join-Path $root "tests\$name.cs")
    if($LASTEXITCODE -ne 0){throw "$name compilation failed."}
    switch($name){
      CoreTests { & $testExe $demo $results $(if($NoBranding){"neutral"}else{"branded"}) }
      DiscoveryTests { & $testExe $results $factory }
      ActivationTests { & $testExe $demo $results }
      FinderTests { & $testExe $results }
    }
    if($LASTEXITCODE -ne 0){throw "$name failed ($LASTEXITCODE)."}
  }
}

