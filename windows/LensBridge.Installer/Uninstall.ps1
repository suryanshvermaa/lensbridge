#Requires -RunAsAdministrator
$ErrorActionPreference='Stop'
$root=Join-Path $env:ProgramFiles LensBridge
$key='HKLM:\SOFTWARE\LensBridge'
$record=Get-ItemProperty $key
if($record.Owner -ne [Security.Principal.WindowsIdentity]::GetCurrent().User.Value){throw 'Run as the installing account.'}
if((Get-Item $root).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected installation path'}
if(Get-Process LensBridge,obs64 -ErrorAction SilentlyContinue){throw 'Close LensBridge and OBS first.'}
& "$root\camera.exe" remove
if($LASTEXITCODE){throw 'Camera removal failed. Close camera clients and retry.'}
$reg=Start-Process "$env:windir\System32\regsvr32.exe" -ArgumentList "/u /s `"$root\LensCamera.dll`"" -WindowStyle Hidden -Wait -PassThru
if($reg.ExitCode){throw 'COM removal failed.'}
if($record.Plugin -and (Split-Path $record.Plugin -Leaf) -eq 'lensbridge-obs.dll' -and (Test-Path -LiteralPath $record.Plugin)){
    Remove-Item -LiteralPath $record.Plugin
}
$shortcut=Join-Path ([Environment]::GetFolderPath('Programs')) 'LensBridge.lnk'
if(Test-Path $shortcut){Remove-Item -LiteralPath $shortcut}
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' LensBridge -ErrorAction SilentlyContinue
$target=(Resolve-Path -LiteralPath $root).Path
if($target -ne (Join-Path ([Environment]::GetFolderPath('ProgramFiles')) 'LensBridge')){throw 'Unexpected removal path'}
Remove-Item -LiteralPath $target -Recurse -Force
Remove-Item -LiteralPath $key
