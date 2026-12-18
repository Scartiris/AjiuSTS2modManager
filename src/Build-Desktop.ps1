param(
    [string]$OutDir=(Join-Path $PSScriptRoot 'bin\Desktop'),
    [string]$DotNet='dotnet',
    [string]$WebViewBootstrapper='',
    [string]$PackageSource='',
    [switch]$LocalOnly
)
$ErrorActionPreference='Stop'
$build=Join-Path $PSScriptRoot 'SpireModDesk.csproj'
$OutDir=[IO.Path]::GetFullPath($OutDir)
if($OutDir -eq $PSScriptRoot -or $OutDir -match '(?i)\\(Mods|workshop)(\\|$)'){throw 'Use a separate output folder'}
if(@(Get-ChildItem -LiteralPath "$PSScriptRoot\lib\Guide" -Filter 'guide-*.png' -File).Count -ne 21){throw 'Missing guide screenshots'}
$files=@{
 'lib\WV\lib_manual\netcoreapp3.0\Microsoft.Web.WebView2.Core.dll'='88A3B62F45225A811CDB85DF6DFD95C2BFF9A0E43E3B04F813B125EACA56CC9F'
 'lib\WV\lib_manual\netcoreapp3.0\Microsoft.Web.WebView2.WinForms.dll'='B3A0E4513A9920BEAD16B5488586211F858CA9091298446E45E4DC8998891208'
 'lib\WV\runtimes\win-x64\native\WebView2Loader.dll'='462B36FD1BE6CA9F7563466A89E57C41EF4A4DEF3E0A84FA885D203AEA4A3AAF'
}
foreach($path in $files.Keys){
    if((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $path)).Hash -ne $files[$path]){throw "SDK verification failed $path"}
}
$options=@('publish',$build,'-c','Release','-o',$OutDir,'-p:SelfContained=true','-p:PublishSingleFile=true')
if($LocalOnly){$options+='-p:LocalOnly=true'}
if($PackageSource){$options+=@('--source',$PackageSource)}
if($WebViewBootstrapper){
    $exe=(Get-Item -LiteralPath $WebViewBootstrapper).FullName
    $signature=Get-AuthenticodeSignature -LiteralPath $exe
    if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,'){throw 'Not a signed Microsoft bootstrapper'}
    $options+="-p:WebViewBootstrapper=$exe"
}
& $DotNet @options
if($LASTEXITCODE){throw 'Desktop publish failed'}
$name=([xml][IO.File]::ReadAllText($build)).Project.PropertyGroup.AssemblyName
$published=Get-Item -LiteralPath (Join-Path $OutDir ($name+'.exe'))
$ver=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'version.txt')).Trim()
if($published.VersionInfo.FileVersion -ne ($ver+'.0') -or $published.Length -gt 128MB -or (Get-ChildItem -LiteralPath $OutDir -File|Where-Object Name -match '\.dll$')){throw 'Unexpected output'}
[pscustomobject]@{Program=$published.FullName;Version=$ver;Bytes=$published.Length;SHA256=(Get-FileHash -LiteralPath $published.FullName).Hash}
