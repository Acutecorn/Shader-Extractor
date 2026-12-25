param([Parameter(Mandatory=$true)][string]$Utoc)
Set-Location $PSScriptRoot
dotnet run --project app -c Release --no-build -- $Utoc targets.json
exit $LASTEXITCODE
