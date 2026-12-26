& "$PSScriptRoot\build.ps1" -Test
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& "$PSScriptRoot\bin\Tests.exe"
exit $LASTEXITCODE
