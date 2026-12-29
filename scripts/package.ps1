param([switch]$Android)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$desktop='windows/LensBridge.Desktop/bin/x64/Release/net10.0-windows10.0.26100.0/win-x64'
if(Test-Path "$desktop/loopback.js"){throw 'Rebuild without Integration before packaging.'}
foreach($asset in 'vision.js','selfie_segmenter.tflite','hand_landmarker.task','vision_wasm_internal.wasm'){
    if(!(Test-Path "$desktop/web/vision/$asset")){throw 'Run scripts/vision.ps1 and rebuild the receiver first.'}
}
$stage=Join-Path 'build' ("bundle-"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage | Out-Null
New-Item -ItemType Directory -Path out -Force | Out-Null
Copy-Item -LiteralPath $desktop -Destination "$stage/desktop" -Recurse
Copy-Item -LiteralPath '.md' -Destination "$stage/.md" -Recurse
Copy-Item -LiteralPath '.md' -Destination "$stage/desktop/.md" -Recurse
& dotnet build windows/LensBridge.Overlay -c Release -p:NuGetAudit=false
if($LASTEXITCODE){throw 'Overlay build failed'}
Copy-Item windows/LensBridge.Overlay/bin/Release/net10.0-windows/LensBridge.Overlay.* "$stage/desktop"
Copy-Item 'windows/LensBridge.Installer/*.ps1','build/Release/LensCamera.dll','build/Release/camera.exe','build/obs-plugin/Release/lensbridge-obs.dll','LICENSE','THIRD_PARTY_NOTICES.md','README.md' -Destination $stage
Copy-Item windows/LensBridge.VirtualCamera/LICENSE "$stage/VCamSample-LICENSE"
Copy-Item docs "$stage/docs" -Recurse
Copy-Item assets "$stage/assets" -Recurse
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Write-Zip([string]$name,[string]$source,[string[]]$items){
    $base=(Resolve-Path -LiteralPath $source).Path + '\'
    $temp=Join-Path (Resolve-Path build).Path ("$name-"+[guid]::NewGuid().ToString('N')+'.zip')
    $zip=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
    try {
        if($items){$files=foreach($item in $items){Get-Item -LiteralPath (Join-Path $base $item)}}
        else {$files=Get-ChildItem -LiteralPath $base -File -Recurse -Force}
        foreach($file in $files){
            # Explorer hides the archive contents if entries start with "./".
            $entry=$file.FullName.Substring($base.Length).Replace('\','/')
            if(!$entry -or $entry -match '(^/|(^|/)\.{1,2}(/|$))'){throw "Invalid ZIP path $entry"}
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,$entry)
        }
        if(!$files){throw "Empty package $name"}
    } finally {$zip.Dispose()}
    Move-Item -LiteralPath $temp -Destination "out/$name.zip" -Force
}
Write-Zip 'LensBridge-Windows-x64' $stage
Write-Zip 'LensBridge-OBS-33-x64' $stage @('lensbridge-obs.dll','LICENSE','THIRD_PARTY_NOTICES.md','docs/obs-plugin.md','.md/OBS_PLUGIN_SETUP.md','.md/APP_SETUP.md')
Write-Zip 'LensBridge-Monitor-0.2.4-x64' "$stage/desktop" @('LensBridge.Overlay.exe','LensBridge.Overlay.dll','LensBridge.Overlay.deps.json','LensBridge.Overlay.runtimeconfig.json','.md/APP_SETUP.md','.md/OBS_PLUGIN_SETUP.md')
Write-Zip 'LensBridge-Portable-x64' "$stage/desktop"
if($Android){Copy-Item android/app/build/outputs/apk/debug/app-debug.apk out/LensBridge-debug.apk}
& "$PSScriptRoot/msi.ps1" -Bundle $stage
Get-ChildItem out -File | Where-Object Extension -In '.apk','.zip','.msi' | Sort-Object Name | ForEach-Object {
    (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower()+'  '+$_.Name
} | Set-Content out/SHA256SUMS -Encoding ascii

