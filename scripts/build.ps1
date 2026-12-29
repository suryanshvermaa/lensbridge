param([switch]$Android,[switch]$Integration,[string]$ObsBin)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
& "$PSScriptRoot/vision.ps1"
function Invoke-Checked([string]$exe,[string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE) { throw "$exe returned $LASTEXITCODE" }
}
if (!(Test-Path .deps/obs/libobs/obs.h)) {
    Invoke-Checked git @('clone','--filter=blob:none','--sparse','--depth','1','--branch','33.0.3','https://github.com/obsproject/obs-studio','.deps/obs')
    Invoke-Checked git @('-C','.deps/obs','sparse-checkout','set','libobs')
}
if ((git -C .deps/obs rev-parse HEAD) -ne 'f2aa9ce69caa7239ef26660b5889de4f53d9880e') {throw 'Unexpected OBS checkout'}
Invoke-Checked cmake @('-S','.','-B','build','-A','x64','-DBUILD_OBS=ON')
Invoke-Checked cmake @('--build','build','--config','Release','--parallel','3')
Invoke-Checked ctest @('--test-dir','build','-C','Release','--output-on-failure')
Invoke-Checked dotnet @('run','--project','windows/LensBridge.Tests')
if($ObsBin){Invoke-Checked python @('tests/obs.py',$ObsBin)}
if($Integration){
    Invoke-Checked dotnet @('build','windows/LensBridge.Desktop','-c','Release','-p:Platform=x64','-p:Integration=true')
    $exe='windows/LensBridge.Desktop/bin/x64/Release/net10.0-windows10.0.26100.0/win-x64/LensBridge.exe'
    $test=Start-Process -FilePath $exe -ArgumentList '--smoke' -WindowStyle Hidden -PassThru
    if(!$test.WaitForExit(45000) -or $test.ExitCode){throw 'WebRTC integration failed. Check smoke.log beside the executable.'}
}
Invoke-Checked dotnet @('build','windows/LensBridge.Desktop','-c','Release','-p:Platform=x64','-p:Integration=false')
Invoke-Checked dotnet @('build','windows/LensBridge.Compact','-c','Release')
if($Android){
    Push-Location android
    try {Invoke-Checked .\gradlew.bat @('assembleDebug')} finally {Pop-Location}
}
