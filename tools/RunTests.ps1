param([ValidateSet("AppsTests","BackupAudit","FileTests","WorkspaceTests")][string]$suite)
$entry=if($suite -eq "AppsTests"){"OrclWAMP.AppsTests"}elseif($suite -eq "WorkspaceTests"){"OrclWAMP.ClassicWindow"}else{$suite}
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$csc=if ($env:ORCLWAMP_CSC) { $env:ORCLWAMP_CSC } else { Join-Path $root "bin\compiler\tasks\net472\csc.exe" }
if (!(Test-Path $csc)) { $csc=$null }
if(!$csc -and (Test-Path $vswhere)) { $csc = & $vswhere -latest -prerelease -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1 }
if (!$csc) { $csc = (Get-ChildItem "$env:ProgramFiles\Microsoft Visual Studio", "${env:ProgramFiles(x86)}\Microsoft Visual Studio" -Recurse -Filter csc.exe -ErrorAction SilentlyContinue | Where-Object FullName -Like "*\Roslyn\csc.exe" | Select-Object -First 1).FullName }
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = 'mscorlib.dll','System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Runtime.Serialization.dll','System.Xml.dll','System.Xml.Linq.dll','System.Xaml.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll' |
    ForEach-Object { '/reference:' + (Join-Path $fw $_) }
$sources = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
$out = Join-Path $env:TEMP ("OrclAudit-" + [guid]::NewGuid().ToString("N") + ".exe")
try {
    & $csc /nologo /noconfig /target:exe "/main:$entry" /optimize+ /langversion:latest /nowarn:1701,1702,0649 "/out:$out" /nostdlib+ @refs @sources "$PSScriptRoot\$suite.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
    & $out
    if ($LASTEXITCODE -ne 0) { throw 'Audit failed' }
}
finally { if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out } }
