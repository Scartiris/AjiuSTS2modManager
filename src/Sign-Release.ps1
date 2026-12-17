# Requires Windows, a CA-issued code signing certificate and Microsoft SignTool.
# Run this optional author step BEFORE packaging a new, unpublished version.
[CmdletBinding(SupportsShouldProcess=$true,ConfirmImpact='High')]
param(
    [Parameter(Mandatory=$true)][string]$Program,
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9A-Fa-f]{40}$')][string]$CertificateThumbprint,
    [Parameter(Mandatory=$true)][string]$SignTool,
    [Parameter(Mandatory=$true)][uri]$TimestampServer,
    [ValidateSet('CurrentUser','LocalMachine')][string]$Store='CurrentUser'
)
$ErrorActionPreference='Stop'
$programFile=Get-Item -LiteralPath $Program
if($programFile.PSIsContainer -or $programFile.Extension -ine '.exe' -or ($programFile.Attributes -band [IO.FileAttributes]::ReparsePoint)){
    throw '请选择本次待发版的普通 EXE 文件。'
}
$name=$programFile.VersionInfo.ProductName
if($name -notin @('阿九的尖塔Mod管理器','阿九的尖塔Mod管理器（本地模式）','阿九·管理器发版助手','阿九 · Steam 弹窗排查')){
    throw '仅支持本项目的 Windows 桌面程序。'
}
if(!$TimestampServer.IsAbsoluteUri -or $TimestampServer.Scheme -notin @('http','https') -or !$TimestampServer.IsDefaultPort -or $TimestampServer.UserInfo -or $TimestampServer.Query -or $TimestampServer.Fragment -or $TimestampServer.OriginalString -match '[\s"<>]'){
    throw '请填写证书机构提供的 RFC 3161 时间戳网址。'
}
$source=$programFile.FullName
$destination=Join-Path $programFile.DirectoryName ($programFile.BaseName+'.signed.exe')
if(Test-Path -LiteralPath $destination){throw '已存在同名签名副本。请核实已有文件并改用其他工作目录。'}
if((Get-AuthenticodeSignature -LiteralPath $source).Status -ne 'NotSigned'){throw '文件已有签名或未能确认签名状态。请核对原文件。'}
$tool=Get-Item -LiteralPath $SignTool
$signature=Get-AuthenticodeSignature -LiteralPath $tool.FullName
if($tool.Name -ine 'signtool.exe' -or $signature.Status -ne 'Valid' -or $signature.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false) -notin @('Microsoft Corporation','Microsoft Windows','Microsoft Windows Publisher')){
    throw '请提供 Microsoft Windows SDK 内签名有效的 signtool.exe 完整路径。'
}
$now=[DateTime]::Now
$cert=Get-Item -LiteralPath ('Cert:\'+$Store+'\My\'+$CertificateThumbprint)
$eku=@($cert.EnhancedKeyUsageList | ForEach-Object {$_.ObjectId.Value})
if(!$cert.HasPrivateKey -or $cert.NotBefore -gt $now -or $cert.NotAfter -lt $now -or $eku -notcontains '1.3.6.1.5.5.7.3.3' -or $cert.Issuer -eq $cert.Subject -or !$cert.Verify()){
    throw '需要可验证、在有效期内且在本机可使用的代码签名证书。'
}
$hash=(Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
if(!$PSCmdlet.ShouldProcess(($name+' v'+$programFile.VersionInfo.FileVersion+' · '+$hash),('使用 '+$cert.Subject+' 签署独立副本，并请求时间戳 '+$TimestampServer.Host))){return}
$pending=Join-Path $programFile.DirectoryName ('.pending-sign-'+[guid]::NewGuid().ToString('N')+'.exe')
[IO.File]::Copy($source,$pending,$false)
try{
    if((Get-FileHash -LiteralPath $pending -Algorithm SHA256).Hash -ne $hash){throw '源文件已变更，签名已停止。'}
    $flags=@('sign','/s','My','/sha1',$CertificateThumbprint,'/fd','SHA256','/tr',$TimestampServer.AbsoluteUri,'/td','SHA256')
    if($Store -eq 'LocalMachine'){$flags+='/sm'}
    & $tool.FullName @flags $pending
    if($LASTEXITCODE){throw '签名或时间戳操作未完成，已停止。'}
    & $tool.FullName verify /pa /all /tw $pending
    if($LASTEXITCODE){throw 'SignTool 未能确认签名及时间戳。'}
    $verified=Get-AuthenticodeSignature -LiteralPath $pending
    if($verified.Status -ne 'Valid' -or !$verified.TimeStamperCertificate -or $verified.SignerCertificate.Thumbprint -ne $CertificateThumbprint){
        throw '签名验证未通过。不要使用该副本发版。'
    }
    if((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $hash){throw '源文件已变更，请核对后重新开始。'}
    [IO.File]::Move($pending,$destination)
    Get-FileHash -Algorithm SHA256 -LiteralPath $destination
}finally{
    if(Test-Path -LiteralPath $pending -PathType Leaf){Remove-Item -LiteralPath $pending}
}
