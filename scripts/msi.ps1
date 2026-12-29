param([Parameter(Mandatory)][string]$Bundle)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$stage=(Resolve-Path -LiteralPath $Bundle).Path
$wix=Join-Path ${env:ProgramFiles(x86)} 'WiX Toolset v3.14\bin'
if($env:WIX){$wix=Join-Path $env:WIX 'bin'}
if(!(Test-Path "$wix\candle.exe")){throw 'Install WiX Toolset 3.14 or set WIX to its installation directory.'}
$work=(New-Item -ItemType Directory -Force build/msi).FullName
$license=(Get-Content -Raw "$stage\LICENSE").Replace('\','\\').Replace('{','\{').Replace('}','\}') -replace '\r?\n','\par '
('{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\f0\fs18 '+$license+'}') | Set-Content "$work\license.rtf" -Encoding ascii
& "$wix\heat.exe" dir "$stage\desktop" -nologo -srd -sreg -scom -ag -dr DesktopFiles -cg Payload -var var.Desktop -out "$work\Files.wxs"
if($LASTEXITCODE){throw 'WiX harvesting failed'}
[xml]$manifest=Get-Content -Raw "$work\Files.wxs"
$exe=$manifest.SelectSingleNode('//*[local-name()="File" and @Source="$(var.Desktop)\LensBridge.exe"]')
if(!$exe){throw 'Missing desktop executable'}
$exe.SetAttribute('Id','DesktopExe')
$shortcut=$manifest.CreateElement('Shortcut',$manifest.DocumentElement.NamespaceURI)
$shortcut.SetAttribute('Id','StartMenu')
$shortcut.SetAttribute('Name','LensBridge')
$shortcut.SetAttribute('Icon','LensBridge.ico')
$shortcut.SetAttribute('Directory','ProgramMenuFolder')
$shortcut.SetAttribute('Advertise','yes')
$shortcut.SetAttribute('WorkingDirectory','DesktopFiles')
$overlay=$manifest.SelectSingleNode('//*[local-name()="File" and @Source="$(var.Desktop)\LensBridge.Overlay.exe"]')
if(!$overlay){throw 'Overlay missing'}
$monitor=$shortcut.CloneNode($true)
$monitor.SetAttribute('Id','MonitorMenu')
$monitor.SetAttribute('Name','LensBridge Monitor')
[void]$overlay.AppendChild($monitor)
[void]$exe.AppendChild($shortcut)
$manifest.Save("$work\Files.wxs")
& "$wix\candle.exe" -nologo -arch x64 "-dBundle=$stage" "-dDesktop=$stage\desktop" "-dLicenseRtf=$work\license.rtf" -out "$work\" windows/LensBridge.Installer/Product.wxs "$work\Files.wxs"
if($LASTEXITCODE){throw 'WiX compilation failed'}
& "$wix\light.exe" -nologo -ext WixUIExtension -cultures:en-us -spdb -sval -out "$work\LensBridge-Setup-x64.msi" "$work\Product.wixobj" "$work\Files.wixobj"
if($LASTEXITCODE){throw 'WiX linking failed'}

# WinUI includes multilingual DLLs whose language list exceeds MSI's 20-character
# field and three satellite locales that WiX 3's ICE03 does not recognize.
# Treat these as neutral for file replacement. Leave the signed binaries intact.
Add-Type -Path "$wix\Microsoft.Deployment.WindowsInstaller.dll"
$msi="$work\LensBridge-Setup-x64.msi"
$db=[Microsoft.Deployment.WindowsInstaller.Database]::new($msi,[Microsoft.Deployment.WindowsInstaller.DatabaseOpenMode]::Transact)
try {
    foreach($file in $manifest.SelectNodes('//*[local-name()="File"]')){
        if($file.Source -match '\\Microsoft\.UI\.Xaml(\.Phone)?\.dll$|\\(gd-gb|mi-NZ|ug-CN)\\Microsoft\.UI\.Xaml(\.Phone)?\.dll\.mui$'){
            if($file.Id -notmatch '^fil[A-F0-9]+$'){throw 'Unexpected WiX file identifier'}
            $db.Execute(("UPDATE ``File`` SET ``Language`` = '0' WHERE ``File`` = '{0}'" -f $file.Id))
        }
    }
    $db.Commit()
} finally {$db.Dispose()}
# Run the full ICE suite on the final database, after metadata normalization.
& "$wix\smoke.exe" -nologo $msi
if($LASTEXITCODE){throw 'Windows Installer validation failed'}
Copy-Item -LiteralPath $msi -Destination out -Force


