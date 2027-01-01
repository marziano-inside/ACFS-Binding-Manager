# SPDX-License-Identifier: GPL-3.0-only
param([Parameter(Mandatory=$true)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$exe=Join-Path $root 'build\ACFSBindingManager.exe'
if(!(Test-Path -LiteralPath $exe)){throw 'Build first.'}
if((Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne "$Version.0"){throw 'Executable version mismatch.'}
$name="ACFS-Binding-Manager-$Version-Windows-x64-GPL"
$folder=Join-Path $OutputDirectory $name
$zip="$folder.zip"
if((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $zip)){throw 'Package already exists.'}
$source=Join-Path $folder 'source'
New-Item -ItemType Directory -Force $source | Out-Null
Copy-Item -LiteralPath $exe,(Join-Path $root 'LICENSE'),(Join-Path $root 'NOTICE.md'),(Join-Path $root 'assets') -Destination $folder -Recurse
Copy-Item -LiteralPath (Join-Path $root 'src'),(Join-Path $root 'tests'),(Join-Path $root 'Build.ps1'),(Join-Path $root 'Package.ps1'),(Join-Path $root 'LICENSE'),(Join-Path $root 'NOTICE.md'),(Join-Path $root 'README.md'),(Join-Path $root 'CHANGELOG.md'),(Join-Path $root 'docs') -Destination $source -Recurse
Copy-Item -LiteralPath (Join-Path $root 'docs\ACFS-Binding-Manager-0.7.2-Manual-IT-EN-DE.pdf') -Destination $folder
Copy-Item -LiteralPath (Join-Path $root "docs\releases\v$Version.md") -Destination (Join-Path $folder 'WHATS-NEW.md')
@"
ACFS Binding Manager $Version
IT: Estrai tutto lo ZIP, avvia ACFSBindingManager.exe. Le novità sono in WHATS-NEW.md e source/docs/README.it.md.
EN: Extract the entire ZIP, run ACFSBindingManager.exe. See WHATS-NEW.md and source/README.md.
DE: ZIP vollständig entpacken, ACFSBindingManager.exe starten. Siehe WHATS-NEW.md und source/docs/README.de.md.
The illustrated PDF covers v0.7.2; the updated Markdown guides cover the new swap feature. See LICENSE and NOTICE.md.
"@ | Set-Content -LiteralPath (Join-Path $folder 'LEGGIMI.txt') -Encoding UTF8
Compress-Archive -LiteralPath $folder -DestinationPath $zip -CompressionLevel Optimal
Write-Host "Packaged $zip"
