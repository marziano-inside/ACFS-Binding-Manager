param([switch]$Test, [switch]$GuiTests)
$ErrorActionPreference = 'Stop'
$root=$PSScriptRoot
$build=Join-Path $root 'build'
New-Item -ItemType Directory -Force $build | Out-Null
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw '.NET Framework 4.x C# compiler not found.' }
$exe=Join-Path $build 'ACFSBindingManager.exe'
$icon=Join-Path $root 'assets\app.ico'
$logo=Join-Path $root 'assets\logo.png'
$alien=Join-Path $root 'assets\alien.png'
$refs=@('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Xml.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll')
$files=Get-ChildItem (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$exe" "/win32icon:$icon" "/resource:$icon,AppIcon" "/resource:$logo,BrandLogo" "/resource:$alien,AlienIcon" @refs @files
if($LASTEXITCODE -ne 0){throw "Build failed ($LASTEXITCODE)."}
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
      CoreTests { & $testExe $demo $results }
      DiscoveryTests { & $testExe $results $factory }
      ActivationTests { & $testExe $demo $results }
      FinderTests { & $testExe $results }
    }
    if($LASTEXITCODE -ne 0){throw "$name failed ($LASTEXITCODE)."}
  }
}

