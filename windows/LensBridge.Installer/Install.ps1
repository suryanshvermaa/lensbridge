#Requires -RunAsAdministrator
param([string]$ObsRoot,[switch]$LaunchAtLogin)
$ErrorActionPreference='Stop'
if(![Environment]::Is64BitProcess -or [Environment]::OSVersion.Version.Build -lt 22000){throw 'Use x64 PowerShell on Windows 11.'}
if(!(Get-Command dotnet -ErrorAction SilentlyContinue) -or !((dotnet --list-runtimes) -match 'Microsoft.WindowsDesktop.App 10\.')){throw 'Install .NET 10 Desktop Runtime x64.'}
if(!(Test-Path "$env:windir\System32\vcruntime140_1.dll")){throw 'Install the x64 Visual C++ redistributable.'}
if(!(Test-Path "$PSScriptRoot\desktop\LensBridge.exe")){throw 'Run Install.ps1 from the extracted Windows bundle.'}
$root=Join-Path $env:ProgramFiles LensBridge
$key='HKLM:\SOFTWARE\LensBridge'
$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
if(Test-Path $root){
    if((Get-Item $root).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected installation path'}
    if((Get-ItemProperty $key).Owner -ne $sid){throw 'Installation belongs to another user.'}
}
if($ObsRoot){
    $obs=Get-Item -LiteralPath (Join-Path $ObsRoot 'bin\64bit\obs.dll')
    if($obs.VersionInfo.ProductVersion -ne '33.0.3'){throw 'This package targets OBS Studio 33.0.3 x64.'}
    $plugin=Join-Path $ObsRoot 'obs-plugins\64bit\lensbridge-obs.dll'
    if(Get-Process obs64 -ErrorAction SilentlyContinue){throw 'Close OBS before installing the plugin.'}
}
New-Item -Path $root -ItemType Directory -Force | Out-Null
New-Item -Path $key -Force | Out-Null
Set-ItemProperty $key Owner $sid
Copy-Item "$PSScriptRoot\desktop" -Destination $root -Recurse -Force
foreach($name in 'LensCamera.dll','camera.exe','Uninstall.ps1','LICENSE','THIRD_PARTY_NOTICES.md'){
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $root -Force
}
$reg=Start-Process "$env:windir\System32\regsvr32.exe" -ArgumentList "/s `"$root\LensCamera.dll`"" -WindowStyle Hidden -Wait -PassThru
if($reg.ExitCode){throw 'COM registration failed. Use Uninstall.ps1 for cleanup.'}
& "$root\camera.exe" install
if($LASTEXITCODE){throw 'Camera creation failed. Check camera privacy settings and run Uninstall.ps1.'}
if($ObsRoot){
    Copy-Item -LiteralPath "$PSScriptRoot\lensbridge-obs.dll" -Destination $plugin -Force
    Set-ItemProperty $key Plugin $plugin
}
$shell=New-Object -ComObject WScript.Shell
$shortcut=$shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'LensBridge.lnk'))
$shortcut.TargetPath="$root\desktop\LensBridge.exe"
$shortcut.WorkingDirectory="$root\desktop"
$shortcut.Save()
if($LaunchAtLogin){Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' LensBridge ('"'+$shortcut.TargetPath+'"')}
& "$root\camera.exe" list
if($LASTEXITCODE){throw 'Camera started but enumeration failed. Restart the camera client.'}
