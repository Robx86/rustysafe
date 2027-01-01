# Fills addon.json with the version, size and SHA-256 of the ZIP that build.ps1 made. Result: dist\addons-entry.json.
param([Parameter(Mandatory)][ValidatePattern('^[\w.-]+/[\w.-]+$')][string]$Repo, [string]$Tag)
$ErrorActionPreference = 'Stop'
$v = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\RustySafe.cs"), 'AssemblyVersion\("(\d+\.\d+\.\d+)\.').Groups[1].Value
if (-not $v) { throw 'Version not found in RustySafe.cs' }
if ($Tag -and $Tag -ne "v$v") { throw "The tag $Tag is not the version v$v in RustySafe.cs" }
$zip = Get-Item -LiteralPath "$PSScriptRoot\dist\rustysafe-$v-x64.zip"
$t = [IO.File]::ReadAllText("$PSScriptRoot\addon.json")
$t = $t.Replace('{REPO}', $Repo).Replace('{OWNER}', $Repo.Split('/')[0]).Replace('{VERSION}', $v).Replace('{SIZE}', "$($zip.Length)")
$t = $t.Replace('{SHA256}', (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash.ToLowerInvariant())
$null = $t | ConvertFrom-Json
[IO.File]::WriteAllText("$PSScriptRoot\dist\addons-entry.json", $t)
$t
