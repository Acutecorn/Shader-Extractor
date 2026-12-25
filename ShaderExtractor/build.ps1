$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!(Test-Path app)) { dotnet new console -o app; if ($LASTEXITCODE) { exit $LASTEXITCODE } }
Copy-Item Extract.cs app/Program.cs -Force
dotnet add app package CUE4Parse
if ($LASTEXITCODE) { exit $LASTEXITCODE }
dotnet build app -c Release
exit $LASTEXITCODE
