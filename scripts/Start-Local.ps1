param([Parameter(Mandatory=$true)][ValidateSet('GenPower','DieselFlow')][string]$App)
$ErrorActionPreference='Stop'
$solutionRoot=Split-Path $PSScriptRoot -Parent
$projectPath=if($App -eq 'GenPower'){Join-Path $solutionRoot 'src\GenPower\Genpower.clientapp.csproj'}else{Join-Path $solutionRoot 'src\DieselFlow\diesel.adminapp.csproj'}
$profile=if($App -eq 'GenPower'){'http'}else{'DieselFlow'}
$env:ASPNETCORE_ENVIRONMENT='Development'
dotnet run --project $projectPath --launch-profile $profile
