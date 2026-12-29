# Open a read-only setup session. Do not run the install sequence.
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$msi=(Resolve-Path out/LensBridge-Setup-x64.msi).Path
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class CheckMsi {
 [DllImport("msi.dll",CharSet=CharSet.Unicode)] public static extern uint MsiOpenPackageEx(string path,uint flags,out uint h);
 [DllImport("msi.dll",CharSet=CharSet.Unicode)] public static extern uint MsiDoAction(uint h,string action);
 [DllImport("msi.dll",CharSet=CharSet.Unicode)] public static extern uint MsiGetProperty(uint h,string name,StringBuilder text,ref int length);
 [DllImport("msi.dll")] public static extern uint MsiCloseHandle(uint h);
 [DllImport("msi.dll")] public static extern int MsiSetInternalUI(int level,IntPtr hwnd);
}
'@
[void][CheckMsi]::MsiSetInternalUI(2,[IntPtr]::Zero)
[uint32]$h=0
if([CheckMsi]::MsiOpenPackageEx($msi,1,[ref]$h)){throw "Cannot open MSI"}
try{
if([CheckMsi]::MsiDoAction($h,'AppSearch')){throw 'Search failed'}
foreach($name in 'VC64','DOTNET10','WEBVIEW','WINBUILD','VersionNT64'){
 $value=[Text.StringBuilder]::new(512);$length=512;[void][CheckMsi]::MsiGetProperty($h,$name,$value,[ref]$length); "$name=$value"
}
if([CheckMsi]::MsiDoAction($h,'LaunchConditions')){throw 'Prerequisites failed'}
}finally{[void][CheckMsi]::MsiCloseHandle($h)}
$dest=Join-Path $PWD ('build\admin-'+[guid]::NewGuid().ToString('N'))
$log=Join-Path $PWD 'build\msi-admin.log'
$process=Start-Process -FilePath "$env:windir\System32\msiexec.exe" -ArgumentList "/a `"$msi`" /qn TARGETDIR=`"$dest`" /L*v `"$log`"" -WindowStyle Hidden -Wait -PassThru
if($process.ExitCode){throw "Administrative extraction failed. See $log"}
foreach($entry in 'LensBridge\camera.exe','LensBridge\LensCamera.dll','LensBridge\desktop\LensBridge.exe','LensBridge\desktop\web\receiver.html','obs-studio\plugins\lensbridge-obs\bin\64bit\lensbridge-obs.dll'){
    if(!(Get-Item -LiteralPath (Join-Path $dest $entry)).Length){throw "Missing $entry"}
}
foreach($entry in '.md\APP_SETUP.md','.md\OBS_PLUGIN_SETUP.md','web\vision\selfie_segmenter.tflite','web\vision\hand_landmarker.task','web\studio.js','web\director.js','web\effects.js','web\vision-worker.js','web\camera-style.js'){
    if(!(Get-Item -LiteralPath (Join-Path "$dest\LensBridge\desktop" $entry)).Length){throw "Missing $entry"}
}
$overlay=Start-Process -FilePath "$dest\LensBridge\desktop\LensBridge.Overlay.exe" -ArgumentList '--smoke' -WindowStyle Hidden -PassThru
if(!$overlay.WaitForExit(15000) -or $overlay.ExitCode){throw 'Extracted monitor failed capture exclusion check'}
$test=Start-Process -FilePath "$dest\LensBridge\desktop\LensBridge.exe" -ArgumentList '--smoke' -WindowStyle Hidden -PassThru
if(!$test.WaitForExit(45000) -or $test.ExitCode){throw 'Extracted desktop startup failed'}
"Passed prerequisite checks, extraction and desktop startup in $dest"
