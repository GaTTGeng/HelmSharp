[CmdletBinding()]
param(
    [string] $Configuration = 'Release',
    [string] $SourceBaseUrl = '',
    [string] $Project = '',
    [switch] $NoBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$docsRoot = Split-Path -Parent $scriptDir
$repoRoot = Split-Path -Parent $docsRoot

$englishOut = Join-Path $docsRoot 'api/generated'
$chineseOut = Join-Path $docsRoot 'zh/api/generated'
$generatorProject = Join-Path $repoRoot 'tools/HelmSharp.ApiIndex/HelmSharp.ApiIndex.csproj'

if (-not (Test-Path -LiteralPath $generatorProject)) {
    throw "Roslyn API index generator project not found: $generatorProject"
}

$dotnetArgs = @(
    'run'
    '--project', $generatorProject
    '--configuration', $Configuration
)

if ($NoBuild) {
    $dotnetArgs += '--no-build'
}

$dotnetArgs += @(
    '--'
    '--repo-root', $repoRoot
    '--output-en', $englishOut
    '--output-zh', $chineseOut
    '--configuration', $Configuration
)

if (-not [string]::IsNullOrWhiteSpace($SourceBaseUrl)) {
    $dotnetArgs += @('--source-base-url', $SourceBaseUrl)
}

if (-not [string]::IsNullOrWhiteSpace($Project)) {
    $dotnetArgs += @('--project', $Project)
}

& dotnet @dotnetArgs
if ($LASTEXITCODE -ne 0) {
    throw "Roslyn API index generation failed with exit code $LASTEXITCODE."
}
