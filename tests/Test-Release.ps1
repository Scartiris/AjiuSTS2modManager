#requires -Version 7.2
# Offline release checks. This script never starts a program from a package.
param(
    [Parameter(Mandatory)][string]$Folder,
    [string]$Version=([IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\version.txt')).Trim())
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$dir=(Get-Item -LiteralPath $Folder).FullName
$utf8=[Text.UTF8Encoding]::new($false,$true)
$public=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\SpireUpdateKey.xml')).Trim()
$key=[Security.Cryptography.RSA]::Create()
$key.FromXmlString($public)
function Assert-Release([bool]$condition,[string]$reason){
    if(!$condition){throw "Verification failed - $reason"}
}
function Get-ReleaseDigest([byte[]]$bytes){
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)).ToLowerInvariant()
}
function Read-SignedObject([byte[]]$bytes,[string]$domain){
    $signed=ConvertFrom-Json -InputObject $utf8.GetString($bytes) -AsHashtable
    $check=$key.VerifyData($utf8.GetBytes("SpireModDesk/$domain/v1"+[char]10+$signed.body),
        [Convert]::FromBase64String($signed.signature),[Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    Assert-Release $check "invalid $domain signature"
    ConvertFrom-Json -InputObject $signed.body -AsHashtable
}
function Test-Payload([string]$filename,[long]$size,[string]$sha){
    $file=Get-Item -LiteralPath (Join-Path $dir $filename)
    Assert-Release ($file.Length -eq $size -and (Get-FileHash -LiteralPath $file.FullName).Hash -eq $sha) $filename
}
function Test-Archive([string]$filename,$model,[bool]$starter){
    $path=Join-Path $dir $filename
    $z=[IO.Compression.ZipFile]::OpenRead($path)
    try{
        Assert-Release ($z.Entries.Count -eq (1+[int]$starter)) "$filename entry count"
        $exe=$z.Entries[0]
        Assert-Release ($exe.FullName -ceq '阿九的尖塔Mod管理器.exe' -and $exe.Length -eq $model.size) "$filename program"
        $stream=$exe.Open()
        try{
            $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream))
            Assert-Release ($hash -eq $model.sha256) "$filename executable digest"
        }finally{$stream.Dispose()}
        if($starter){
            $entry=$z.Entries[1]
            Assert-Release ($entry.FullName -ceq 'SpireModDesk.channel' -and $entry.Length -lt 8192) "$filename channel"
            $stream=$entry.Open()
            $buffer=[IO.MemoryStream]::new()
            try{$stream.CopyTo($buffer);$ticket=$buffer.ToArray()}finally{$stream.Dispose();$buffer.Dispose()}
            $source=Read-SignedObject $ticket 'update-source'
            Assert-Release ($source.source -ceq 'https://github.com/Scartiris/AjiuSTS2modManager' -and !$source.mirror) 'source'
            $code='SMD1-'+[Convert]::ToBase64String($ticket).TrimEnd('=').Replace('+','-').Replace('/','_')
            $given=[IO.File]::ReadAllText((Join-Path $dir 'SpireModDesk-update-code.txt')).Trim()
            Assert-Release ($given -ceq $code) 'update code'
        }
    }finally{$z.Dispose()}
}
try{
    Assert-Release ($Version -match '^\d+\.\d+\.\d+$') 'version'
    Assert-Release ($key.KeySize -eq 3072 -and (Get-ReleaseDigest $utf8.GetBytes($public)).StartsWith('3decd4bf5af41298')) 'publication key'
    foreach($desktop in $true,$false){
        $prefix=if($desktop){'SpireModDesk-Desktop-'}else{'SpireModDesk-'}
        $manifest=if($desktop){'SpireModDesk.desktop.json'}else{'SpireModDesk.latest.json'}
        $product=if($desktop){'SpireModDesk.desktop-x64/1'}else{'SpireModDesk.windows-x64/1'}
        $max=if($desktop){128MB}else{48MB}
        $r=Read-SignedObject ([IO.File]::ReadAllBytes((Join-Path $dir $manifest))) 'windows-release'
        Assert-Release ($r.product -ceq $product -and $r.version -ceq $Version -and $r.size -gt 64KB -and $r.size -le $max) "$manifest target"
        $zip="$prefix$Version.zip"
        Test-Payload $zip $r.fullSize $r.fullSha256
        Test-Archive $zip $r $false
        Test-Archive ($prefix+'Starter-'+$Version+'.zip') $r $true
        if($r.patchSize){
            Assert-Release ($r.fromVersion -match '^\d+\.\d+\.\d+$' -and [version]$r.fromVersion -lt [version]$Version) 'delta base'
            Test-Payload "$prefix$Version-from-$($r.fromVersion).spdelta" $r.patchSize $r.patchSha256
        }
        Write-Output "PASS $manifest v$Version $($r.size) bytes $($r.sha256)"
    }
}finally{$key.Dispose()}
