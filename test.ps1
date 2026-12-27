& "$PSScriptRoot\build.ps1" -Test
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
& "$PSScriptRoot\obj\tests\Tests.exe"
exit $LASTEXITCODE
