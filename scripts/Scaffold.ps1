# Compatibility helper: scaffold from the preserved legacy admin.sql/client.sql schemas.
# Runtime table aliases are reapplied by the handwritten context partials. New DieselFlow/Fuel entities use EF migrations.
param(
    [Parameter(Mandatory=$true)][ValidateSet('Client','Admin')][string]$App,
    [string]$ConnectionString = $env:GENPOWER_SCAFFOLD_CONNECTION
)
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($ConnectionString)) { throw 'Set GENPOWER_SCAFFOLD_CONNECTION to the database connection string for this application.' }
$solutionRoot = Split-Path $PSScriptRoot -Parent
$projectPath = Join-Path $solutionRoot 'src\Genpower.clientapp\Genpower.clientapp.csproj'
$startupPath=Join-Path $solutionRoot 'src\Genpower.clientapp\Genpower.clientapp.csproj'
$modelPrefix = if($App -eq 'Admin'){'Management/'}else{''}
$contextDirectory = "Data/$($modelPrefix)Generated"
$entityDirectory = "Models/$($modelPrefix)Entities"
$contextPath = Join-Path $solutionRoot "src/Genpower.clientapp/$contextDirectory/$($App)DbContext.cs"
$tableMap = Get-Content (Join-Path $solutionRoot 'database\tables.json') -Raw | ConvertFrom-Json
Push-Location $solutionRoot
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'EF Core tool restore failed.' }
    dotnet build $startupPath /m:1
    if ($LASTEXITCODE -ne 0) { throw 'Build failed before scaffolding.' }
    $scaffoldArgs = @('ef','dbcontext','scaffold',$ConnectionString,'MySql.EntityFrameworkCore',
      '--project',$projectPath,'--startup-project',$startupPath,'--context',"$($App)DbContext",
      '--context-dir',$contextDirectory,'--output-dir',$entityDirectory,
      '--namespace',"GenPower.$App.Models.Entities",'--context-namespace',"GenPower.$App.Data",
      '--no-onconfiguring','--force','--no-build')
    foreach ($tableName in $tableMap.$App) { $scaffoldArgs += @('--table',$tableName) }
    dotnet @scaffoldArgs
    if ($LASTEXITCODE -ne 0) { throw 'EF Core scaffolding failed.' }
    # Identity owns its seven tables. Custom mappings remain in a separate partial file.
    $generated = Get-Content $contextPath -Raw
    $generated = $generated.Replace(": DbContext", ": Microsoft.AspNetCore.Identity.EntityFrameworkCore.IdentityDbContext<GenPower.$App.Models.ApplicationUser, GenPower.$App.Models.$(if($App -eq 'Admin'){'ManagementRole'}else{'ResidentRole'}), string>")
    if ($App -eq 'Admin') {
        $generated = $generated.Replace('DbContextOptions<AdminDbContext> options)', 'DbContextOptions<AdminDbContext> options, GenPower.Admin.Security.ManagerScope? managerScope = null)')
        $generated = $generated.Replace(': base(options)' + [Environment]::NewLine + '    {', ': base(options)' + [Environment]::NewLine + '    {' + [Environment]::NewLine + '        _managerScope = managerScope;')
        if (-not $generated.Contains('_managerScope = managerScope;')) { throw 'Review the scaffolded constructor: manager scoping must be retained.' }
    }
    [IO.File]::WriteAllText($contextPath,$generated,[Text.UTF8Encoding]::new($false))
    dotnet build $startupPath /m:1
    if ($LASTEXITCODE -ne 0) { throw 'Review generated model changes; the post-scaffold build failed.' }
} finally { Pop-Location }
