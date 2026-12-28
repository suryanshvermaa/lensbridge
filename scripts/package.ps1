param([switch]$Android)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$desktop='windows/LensBridge.Desktop/bin/x64/Release/net10.0-windows10.0.26100.0/win-x64'
if(Test-Path "$desktop/loopback.js"){throw 'Rebuild without Integration before packaging.'}
$stage=Join-Path 'build' ("bundle-"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
New-Item -ItemType Directory -Path out -Force | Out-Null
Copy-Item -LiteralPath $desktop -Destination "$stage/desktop" -Recurse
Copy-Item 'windows/LensBridge.Installer/*.ps1','build/Release/LensCamera.dll','build/Release/camera.exe','build/obs-plugin/Release/lensbridge-obs.dll','LICENSE','THIRD_PARTY_NOTICES.md','README.md' -Destination $stage
Copy-Item windows/LensBridge.VirtualCamera/LICENSE "$stage/VCamSample-LICENSE"
Copy-Item docs "$stage/docs" -Recurse
function Write-Zip([string]$name,[string]$source,[string[]]$items){
    & tar.exe -a -cf "out/$name.zip" -C $source @items
    if($LASTEXITCODE){throw "Cannot create $name"}
}
Write-Zip 'LensBridge-Windows-x64' $stage @('.')
Write-Zip 'LensBridge-OBS-33-x64' $stage @('lensbridge-obs.dll','LICENSE','THIRD_PARTY_NOTICES.md','docs/obs-plugin.md')
Write-Zip 'LensBridge-Portable-x64' "$stage/desktop" @('.')
if($Android){Copy-Item android/app/build/outputs/apk/debug/app-debug.apk out/LensBridge-debug.apk}
Get-ChildItem out -File | Where-Object Extension -In '.apk','.zip' | Sort-Object Name | ForEach-Object {
    (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower()+'  '+$_.Name
} | Set-Content out/SHA256SUMS -Encoding ascii
