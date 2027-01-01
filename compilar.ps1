# Compila com o compilador que ja vem no Windows. Nao instala nada.
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$saida = Join-Path $PSScriptRoot 'saida'
New-Item -ItemType Directory -Force $saida | Out-Null
$wpf = 'PresentationFramework','PresentationCore','WindowsBase','UIAutomationTypes' | ForEach-Object { "/r:$fw\WPF\$_.dll" }
$fontes = 'RustySafe.cs','Janela.cs','Motor.cs','Instalador.cs','Idioma.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
$base = '/nologo','/codepage:65001','/optimize+','/platform:x64','/r:System.Management.dll'

& "$fw\csc.exe" $base $wpf "/r:$fw\System.Xaml.dll" /target:winexe "/win32icon:$PSScriptRoot\rustysafe.ico" "/out:$saida\rustysafe.exe" $fontes
if ($LASTEXITCODE) { throw 'Falhou: rustysafe.exe' }
# O instalador e o mesmo codigo com o rustysafe.exe embutido.
& "$fw\csc.exe" $base $wpf "/r:$fw\System.Xaml.dll" /target:winexe /define:INSTALADOR "/resource:$saida\rustysafe.exe,rustysafe.exe" "/win32icon:$PSScriptRoot\rustysafe.ico" "/out:$saida\RustySafe-Setup.exe" $fontes
if ($LASTEXITCODE) { throw 'Falhou: RustySafe-Setup.exe' }
& "$fw\csc.exe" $base /target:exe "/out:$saida\teste.exe" "$PSScriptRoot\Teste.cs" "$PSScriptRoot\Motor.cs"
if ($LASTEXITCODE) { throw 'Falhou: teste.exe' }
Compress-Archive -LiteralPath "$saida\rustysafe.exe" -DestinationPath "$saida\rustysafe-0.2.0-x64.zip" -Force
Get-ChildItem $saida -Include *.exe,*.zip -Exclude teste.exe -Recurse | Get-FileHash -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLower() + '  ' + (Split-Path $_.Path -Leaf) } | Set-Content "$saida\SHA256.txt" -Encoding ascii
Get-ChildItem $saida | Select-Object Name, Length
