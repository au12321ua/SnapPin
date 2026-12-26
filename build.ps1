param([switch]$Test,[switch]$Stage)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("Foundation","Globalization","Graphics","Media","Storage") | ForEach-Object { "/r:$env:windir\System32\WinMetadata\Windows.$_.winmd" }
New-Item bin -ItemType Directory -Force | Out-Null
& "$PSScriptRoot\scripts\icon.ps1" -OutputPath "$PSScriptRoot\bin\SnapTrans.ico"
$output = if ($Stage) { "bin\SnapTrans.next.exe" } else { "bin\SnapTrans.exe" }
$target = if ($Test) { "/target:exe","/main:Tests","/out:bin\Tests.exe" } else { "/target:winexe","/main:SnapTrans","/out:$output" }
$roots = if ($Test) { "src","tests" } else { "src" }
$sources = Get-ChildItem -Path $roots -Recurse -File -Filter *.cs | Sort-Object FullName | Select-Object -ExpandProperty FullName
& "$framework\csc.exe" /nologo /codepage:65001 @target /win32icon:bin\SnapTrans.ico /platform:x64 /optimize+ /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Security.dll @refs @sources
exit $LASTEXITCODE
