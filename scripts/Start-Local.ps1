param([Parameter(Mandatory=$true)][ValidateSet('Client','Admin')][string]$App)
$ErrorActionPreference='Stop'
$solutionRoot=Split-Path $PSScriptRoot -Parent
$projectPath=Join-Path $solutionRoot "src\GenPower.$App\GenPower.$App.csproj"
$env:ASPNETCORE_ENVIRONMENT='Development'
dotnet run --project $projectPath --launch-profile http
