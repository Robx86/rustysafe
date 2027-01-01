# Builds with the compiler that ships with Windows. Installs nothing.
$ErrorActionPreference = 'Stop'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$version = [regex]::Match([IO.File]::ReadAllText("$PSScriptRoot\RustySafe.cs"), 'AssemblyVersion\("(\d+\.\d+\.\d+)\.').Groups[1].Value
$wpf = 'PresentationFramework','PresentationCore','WindowsBase','UIAutomationTypes' | ForEach-Object { "/r:$fw\WPF\$_.dll" }
$sources = 'RustySafe.cs','MainWindow.cs','Engine.cs','Texts.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
$common = '/nologo','/codepage:65001','/optimize+','/platform:x64','/r:System.Management.dll'

& "$fw\csc.exe" $common $wpf "/r:$fw\System.Xaml.dll" /target:winexe "/win32icon:$PSScriptRoot\rustysafe.ico" "/out:$dist\rustysafe.exe" $sources
if ($LASTEXITCODE) { throw 'Failed: rustysafe.exe' }
# The one above, for the store, has no setup or removal code. The installed copy is the same program plus its own removal.
# The installer is the same code with that copy embedded.
$sources += Join-Path $PSScriptRoot 'Installer.cs'
New-Item -ItemType Directory -Force "$dist\installed" | Out-Null
& "$fw\csc.exe" $common $wpf "/r:$fw\System.Xaml.dll" /target:winexe /define:INSTALLED "/win32icon:$PSScriptRoot\rustysafe.ico" "/out:$dist\installed\rustysafe.exe" $sources
if ($LASTEXITCODE) { throw 'Failed: installed\rustysafe.exe' }
& "$fw\csc.exe" $common $wpf "/r:$fw\System.Xaml.dll" /target:winexe /define:INSTALLER "/resource:$dist\installed\rustysafe.exe,rustysafe.exe" "/win32icon:$PSScriptRoot\rustysafe.ico" "/out:$dist\RustySafe-Setup.exe" $sources
if ($LASTEXITCODE) { throw 'Failed: RustySafe-Setup.exe' }
& "$fw\csc.exe" $common /target:exe "/out:$dist\selftest.exe" "$PSScriptRoot\SelfTest.cs" "$PSScriptRoot\Engine.cs"
if ($LASTEXITCODE) { throw 'Failed: selftest.exe' }
Compress-Archive -LiteralPath "$dist\rustysafe.exe" -DestinationPath "$dist\rustysafe-$version-x64.zip" -Force
'rustysafe.exe',"rustysafe-$version-x64.zip",'RustySafe-Setup.exe' | ForEach-Object { (Get-FileHash -LiteralPath "$dist\$_" -Algorithm SHA256).Hash.ToLower() + '  ' + $_ } | Set-Content "$dist\SHA256.txt" -Encoding ascii
Get-ChildItem $dist | Select-Object Name, Length
