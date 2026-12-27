param([switch]$Test,[switch]$Stage,[switch]$Preview,[switch]$Restart)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
if ($Restart -and ($Test -or $Stage -or $Preview)) { throw "Use -Restart on its own." }
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("Foundation","Globalization","Graphics","Media","Storage") | ForEach-Object { "/r:$env:windir\System32\WinMetadata\Windows.$_.winmd" }
New-Item obj -ItemType Directory -Force | Out-Null
& "$PSScriptRoot\scripts\icon.ps1" -OutputPath "$PSScriptRoot\obj\SnapPin.ico"
$output = if ($Test) {
    New-Item obj\tests -ItemType Directory -Force | Out-Null
    "obj\tests\Tests.exe"
} elseif ($Preview) { "obj\SnapPin.preview.exe" }
elseif ($Stage) { "obj\SnapPin.next.exe" }
else {
    New-Item bin -ItemType Directory -Force | Out-Null
    # Stage under the final file name so the embedded assembly identity is also SnapPin.
    if ($Restart) { "obj\SnapPin.exe" } else { "bin\SnapPin.exe" }
}
$target = if ($Test) { "/target:exe","/main:Tests" } else { "/target:winexe","/main:SnapPin" }
$roots = if ($Test) { "src","tests" } else { "src" }
$sources = Get-ChildItem -Path $roots -Recurse -File -Filter *.cs | Sort-Object FullName | Select-Object -ExpandProperty FullName
& "$framework\csc.exe" /nologo /codepage:65001 @target "/out:$output" /win32icon:obj\SnapPin.ico /platform:x64 /optimize+ /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Security.dll @refs @sources
if ($LASTEXITCODE -ne 0 -or !$Restart) { exit $LASTEXITCODE }

# Replace only this checkout's desktop app in the current Windows session.
$bin = Join-Path $PSScriptRoot "bin"
$obj = Join-Path $PSScriptRoot "obj"
$targetPath = Join-Path $bin "SnapPin.exe"
$stagedPath = Join-Path $PSScriptRoot $output
$expected = (Get-FileHash -LiteralPath $stagedPath).Hash
$names = @("SnapPin","SnapPin.next","SnapPin.preview","SnapTrans","SnapTrans.next","SnapTrans.preview")
$session = (Get-Process -Id $PID).SessionId
$running = Get-Process -Name $names -ErrorAction SilentlyContinue | Where-Object {
    $_.SessionId -eq $session -and (
        $_.Path -eq (Join-Path $bin ($_.ProcessName + ".exe")) -or
        $_.Path -in @("$obj\SnapPin.next.exe","$obj\SnapPin.preview.exe")
    )
}
foreach ($app in $running) {
    Stop-Process -InputObject $app
    if (!$app.WaitForExit(5000)) { throw "SnapPin did not exit." }
}
if (Test-Path -LiteralPath $targetPath) {
    [IO.File]::Replace($stagedPath,$targetPath,(Join-Path $obj "SnapPin.previous.exe"))
} else {
    [IO.File]::Move($stagedPath,$targetPath)
}
$newApp = Start-Process -FilePath $targetPath -WorkingDirectory $bin -WindowStyle Hidden -PassThru
if ($newApp.WaitForExit(1500) -or (Get-FileHash -LiteralPath $targetPath).Hash -ne $expected) {
    throw "SnapPin startup verification failed."
}
Get-Process -Id $newApp.Id | Select-Object Id,Path,Responding
exit 0
