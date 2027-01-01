# Preenche ficha.json com a versao, o tamanho e o SHA-256 do ZIP que compilar.ps1 gerou. Resultado: saida\addons-entry.json.
param([Parameter(Mandatory)][ValidatePattern('^[\w.-]+/[\w.-]+$')][string]$Repo, [string]$Tag)
$ErrorActionPreference = 'Stop'
$v = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\RustySafe.cs"), 'AssemblyVersion\("(\d+\.\d+\.\d+)\.').Groups[1].Value
if (-not $v) { throw 'Versao nao encontrada em RustySafe.cs' }
if ($Tag -and $Tag -ne "v$v") { throw "A tag $Tag nao e a versao v$v de RustySafe.cs" }
$zip = Get-Item -LiteralPath "$PSScriptRoot\saida\rustysafe-$v-x64.zip"
$t = [IO.File]::ReadAllText("$PSScriptRoot\ficha.json")
$t = $t.Replace('{REPO}', $Repo).Replace('{OWNER}', $Repo.Split('/')[0]).Replace('{VERSION}', $v).Replace('{SIZE}', "$($zip.Length)")
$t = $t.Replace('{SHA256}', (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash.ToLowerInvariant())
$null = $t | ConvertFrom-Json
[IO.File]::WriteAllText("$PSScriptRoot\saida\addons-entry.json", $t)
$t
