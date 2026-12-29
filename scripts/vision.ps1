$ErrorActionPreference='Stop'
$dir=Join-Path (Split-Path $PSScriptRoot) '.deps/vision'
New-Item -ItemType Directory -Force $dir | Out-Null
function Get-VerifiedAsset($name,$url,$hash){
    $path=Join-Path $dir $name
    if(!(Test-Path $path)){
        & curl.exe -fLsS --retry 2 $url -o "$path.download"
        if($LASTEXITCODE){throw "Could not get $name"}
        if((Get-FileHash "$path.download").Hash -ne $hash){throw "Invalid download $name"}
        Move-Item "$path.download" $path
    }
    if((Get-FileHash $path).Hash -ne $hash){throw "Unexpected hash for $name"}
}
Get-VerifiedAsset vision.tgz https://registry.npmjs.org/@mediapipe/tasks-vision/-/tasks-vision-0.10.22-rc.20250304.tgz 22394F64B4AD92D1E97A586EA08002D73735A390B726AF40BEAC9BB3B0CC6563
Get-VerifiedAsset selfie_segmenter.tflite https://storage.googleapis.com/mediapipe-models/image_segmenter/selfie_segmenter/float16/1/selfie_segmenter.tflite 191AC9529AE506EE0BEEFA6B2C945A172DAB9D07D1E802A290A4E4038226658B
Get-VerifiedAsset hand_landmarker.task https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/1/hand_landmarker.task FBC2A30080C3C557093B5DDFC334698132EB341044CCEE322CCF8BCF3607CDE1
& tar -xf "$dir/vision.tgz" -C $dir
if($LASTEXITCODE){throw 'Vision runtime extraction failed'}
New-Item -ItemType Directory -Force "$dir/runtime" | Out-Null
Copy-Item "$dir/package/vision_bundle.mjs" "$dir/runtime/vision.js"
Copy-Item "$dir/package/wasm/*","$dir/*.task","$dir/*.tflite" "$dir/runtime"
