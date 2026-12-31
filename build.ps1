$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
dotnet build ChatDesk.csproj -c Release
if ($LASTEXITCODE) { throw "Build failed ($LASTEXITCODE)" }
