param([string]$OutFile=(Join-Path $PSScriptRoot '阿九·管理器发版助手.exe'))
$ErrorActionPreference='Stop'
$here=$PSScriptRoot
$common=Split-Path $here -Parent
if(Test-Path -LiteralPath "$common\src\UpdateFormat.cs"){$common=Join-Path $common 'src'}
$lib=Join-Path $common 'lib\WV'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$argsCsc=@('/nologo','/codepage:65001','/target:winexe','/platform:x64','/optimize+',"/out:$OutFile","/win32icon:$common\app.ico","/win32manifest:$common\app.manifest",'/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Security.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
foreach($part in @('Core','WinForms')){
    $file="Microsoft.Web.WebView2.$part.dll"
    $argsCsc+="/r:$lib\lib\net462\$file"
    $argsCsc+="/resource:$lib\lib\net462\$file,$file"
}
$argsCsc+="/resource:$lib\runtimes\win-x64\native\WebView2Loader.dll,WebView2Loader.dll"
foreach($item in @('SpireUpdateKey.xml','logo.png','plush.png','THIRD-PARTY.txt')){$argsCsc+="/resource:$common\$item,$item"}
foreach($item in @('Publisher.html','Publisher.css','Publisher.js','shelf.jpg')){$argsCsc+="/resource:$here\$item,$item"}
& $csc @argsCsc "$here\PublishDesk.cs" "$here\PublisherKeys.cs" "$here\ReleaseBuilder.cs" "$here\GitDraft.cs" "$common\UpdateFormat.cs" "$common\UpdateSource.cs" "$common\StartupStorage.cs" "$common\BrowserStartup.cs" "$common\ExecutionSafety.cs"
if($LASTEXITCODE){throw 'Author console build failed'}
Get-Item -LiteralPath $OutFile | Select-Object FullName,Length
