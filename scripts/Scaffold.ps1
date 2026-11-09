param(
    [Parameter(Mandatory=$true)][ValidateSet('Client','Admin')][string]$App,
    [string]$ConnectionString = $env:GENPOWER_SCAFFOLD_CONNECTION
)
$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($ConnectionString)) { throw 'Set GENPOWER_SCAFFOLD_CONNECTION to the database connection string for this application.' }
$solutionRoot = Split-Path $PSScriptRoot -Parent
$projectPath = Join-Path $solutionRoot "src\GenPower.$App\GenPower.$App.csproj"
$contextPath = Join-Path $solutionRoot "src\GenPower.$App\Data\Generated\$($App)DbContext.cs"
$tableMap = Get-Content (Join-Path $solutionRoot 'database\tables.json') -Raw | ConvertFrom-Json
Push-Location $solutionRoot
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'EF Core tool restore failed.' }
    dotnet build $projectPath /m:1
    if ($LASTEXITCODE -ne 0) { throw 'Build failed before scaffolding.' }
    $scaffoldArgs = @('ef','dbcontext','scaffold',$ConnectionString,'MySql.EntityFrameworkCore',
      '--project',$projectPath,'--startup-project',$projectPath,'--context',"$($App)DbContext",
      '--context-dir','Data/Generated','--output-dir','Models/Entities',
      '--namespace',"GenPower.$App.Models.Entities",'--context-namespace',"GenPower.$App.Data",
      '--no-onconfiguring','--force','--no-build')
    foreach ($tableName in $tableMap.$App) { $scaffoldArgs += @('--table',$tableName) }
    dotnet @scaffoldArgs
    if ($LASTEXITCODE -ne 0) { throw 'EF Core scaffolding failed.' }
    # Identity owns its seven tables. Custom mappings remain in a separate partial file.
    $generated = Get-Content $contextPath -Raw
    $generated = $generated.Replace(": DbContext", ": Microsoft.AspNetCore.Identity.EntityFrameworkCore.IdentityDbContext<GenPower.$App.Models.ApplicationUser>")
    if ($App -eq 'Admin') {
        $generated = $generated.Replace('DbContextOptions<AdminDbContext> options)', 'DbContextOptions<AdminDbContext> options, GenPower.Admin.Security.ManagerScope? managerScope = null)')
        $generated = $generated.Replace(': base(options)' + [Environment]::NewLine + '    {', ': base(options)' + [Environment]::NewLine + '    {' + [Environment]::NewLine + '        _managerScope = managerScope;')
        if (-not $generated.Contains('_managerScope = managerScope;')) { throw 'Review the scaffolded constructor: manager scoping must be retained.' }
    }
    [IO.File]::WriteAllText($contextPath,$generated,[Text.UTF8Encoding]::new($false))
    dotnet build $projectPath /m:1
    if ($LASTEXITCODE -ne 0) { throw 'Review generated model changes; the post-scaffold build failed.' }
} finally { Pop-Location }
