# Compiles and runs the alert timing checks.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$exe = "$env:TEMP\FootballWidgetTests.exe"
& $csc /nologo "/out:$exe" "$PSScriptRoot\..\Model.cs" "$PSScriptRoot\AlertsTest.cs"
if ($LASTEXITCODE -ne 0) { throw "Test build failed" }
& $exe
exit $LASTEXITCODE
