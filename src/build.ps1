param([string]$OutFile = (Join-Path $PSScriptRoot '阿九的尖塔Mod管理器.exe'),[string]$Version='',[switch]$LocalOnly)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
if(!$Version){$Version=[IO.File]::ReadAllText((Join-Path $here 'version.txt')).Trim()}
if($Version -notmatch '^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})$' -or @($Version.Split('.') | Where-Object {[int]$_ -gt 65534}).Count){throw 'Use three version fields, e.g. 1.0.4'}
if($LocalOnly -and !$PSBoundParameters.ContainsKey('OutFile')){$OutFile=Join-Path $here 'SpireModDesk-Local.exe'}
$OutFile=[IO.Path]::GetFullPath($OutFile)
if(!(Test-Path -LiteralPath "$here\SpireUpdateKey.xml" -PathType Leaf)){throw 'Public update verification key required'}

$lib = Join-Path $here 'lib\WV'
$zip = Join-Path $here 'lib\webview.zip'
if (!(Test-Path -LiteralPath "$lib\lib\net462\Microsoft.Web.WebView2.Core.dll")) {
    New-Item -Path (Join-Path $here lib) -ItemType Directory -Force | Out-Null
    $pkg = 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.2903.40/microsoft.web.webview2.1.0.2903.40.nupkg'
    Invoke-WebRequest -UseBasicParsing -Uri $pkg -OutFile $zip
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne 'EF128016DD1E51C59178C827ED5B8AA3322C57AFA8675D930F8109505542AD74') { throw 'WebView2 package checksum failed.' }
    Expand-Archive -LiteralPath $zip -DestinationPath $lib -Force
}
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw '.NET Framework 4.8 compiler required.' }
$opts = @('/nologo','/target:winexe','/optimize+','/codepage:65001','/platform:x64',"/out:$OutFile","/win32icon:$here\app.ico",'/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
if($LocalOnly){$opts+='/define:LOCAL_ONLY'}
foreach ($part in @('Core','WinForms')) {
    $name = "Microsoft.Web.WebView2.$part.dll"
    $opts += "/r:$lib\lib\net462\$name"
    $opts += "/resource:$lib\lib\net462\$name,$name"
}
$opts += "/resource:$lib\runtimes\win-x64\native\WebView2Loader.dll,WebView2Loader.dll"
$opts += "/resource:$here\DefaultChannel.txt,DefaultChannel.txt"
$opts += "/resource:$here\Guide.js,Guide.js"
$opts += "/resource:$here\AutoApply.js,AutoApply.js"
$opts += "/resource:$here\Guide.css,Guide.css"
$shots=@(Get-ChildItem -LiteralPath "$here\lib\Guide" -File -Filter 'guide-*.png')
if($shots.Count -ne 21){throw 'Missing localized guide images'}
foreach($shot in $shots){$opts += "/resource:$($shot.FullName),$($shot.Name)"}
foreach ($asset in @('ui.html','locales.tsv','SpireUpdateKey.xml','ManagerUpdate.js','ManagerUpdate.css','WorkshopSync.js','Compatibility.js','ModDrag.js','ModDesk.css','WorkshopSync.css','StartupAudit.js','Language.js','style.css','Theme.css','app.js','Profiles.js','Tools.js','Workspace.js','Creator.js','Advanced.js','Gallery.js','Coop.js','Duplicates.js','sky.jpg','logo.png','plush.png','shy.png','fierce.png','THIRD-PARTY.txt')) {
    $opts += "/resource:$here\$asset,$asset"
}
$versionSource=Join-Path $here ('.build-'+[guid]::NewGuid().ToString('N')+'.cs')
$appInfo=$versionSource+'.manifest'
try{
    $versionCode='using System.Reflection;[assembly:AssemblyVersion("'+$Version+'.0")][assembly:AssemblyFileVersion("'+$Version+'.0")][assembly:AssemblyInformationalVersion("v'+$Version+'")]'
    [IO.File]::WriteAllText($versionSource,$versionCode,[Text.Encoding]::UTF8)
    [IO.File]::WriteAllText($appInfo,([IO.File]::ReadAllText("$here\app.manifest") -replace 'assemblyIdentity version="[\d.]+"',('assemblyIdentity version="'+$Version+'.0"')),[Text.Encoding]::UTF8)
    & $csc @opts "/win32manifest:$appInfo" /r:System.Security.dll $versionSource "$here\UpdateFormat.cs" "$here\UpdateSource.cs" "$here\UpdateSwap.cs" "$here\ManagerUpdate.cs" "$here\WorkshopSync.cs" "$here\WorkshopMonitor.cs" "$here\WorkshopHost.cs" /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$here\StartupStorage.cs" "$here\BrowserStartup.cs" "$here\ExecutionSafety.cs" "$here\SteamNotices.cs" "$here\LocationDialog.cs" "$here\SteamAppIdGuard.cs" "$here\Host.cs" "$here\Desk.cs" "$here\GameRelease.cs" "$here\Scanner.cs" "$here\Config.cs" "$here\Workshop.cs" "$here\Audit.cs" "$here\Share.cs" "$here\Local.cs" "$here\Folders.cs" "$here\Creator.cs" "$here\Publishing.cs" "$here\StartupAudit.cs" "$here\SteamDiscovery.cs" "$here\SteamAccess.cs" "$here\SteamWorkshopCache.cs" "$here\SteamBridge.cs" "$here\Changes.cs" "$here\CoreFiles.cs"
    if ($LASTEXITCODE -ne 0) {throw 'Build failed.'}
}finally{
    foreach($generated in @($versionSource,$appInfo)){if(Test-Path -LiteralPath $generated){Remove-Item -LiteralPath $generated}}
}
Get-Item -LiteralPath $OutFile | Select-Object FullName,Length
