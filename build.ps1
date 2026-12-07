<#
.SYNOPSIS
  Builds and tests PlantLite: the C++ core first, then the .NET solution.

.DESCRIPTION
  The same script runs on a developer machine and in CI, so "it works on my
  machine" and "it works in the pipeline" mean the same thing.
  Works in Windows PowerShell 5.1 and PowerShell 7.

.EXAMPLE
  ./build.ps1                    # build everything and run all tests
  ./build.ps1 -SkipTests         # build only
  ./build.ps1 -TestResults out   # also write JUnit/TRX test reports into ./out
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release',
    [switch] $SkipTests,
    [string] $TestResults
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

# Native tools do not throw on failure; check every exit code explicitly.
function Invoke-Step([string] $Name, [scriptblock] $Command) {
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$Name failed (exit code $LASTEXITCODE)." }
}

# Use cmake from PATH, or the copy that ships with Visual Studio.
function Find-Tool([string] $Name) {
    $onPath = Get-Command $Name -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
        $candidate = Join-Path $vs "Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\$Name.exe"
        if ($vs -and (Test-Path $candidate)) { return $candidate }
    }
    throw "$Name not found. Install CMake, or Visual Studio with 'Desktop development with C++'."
}

$cmake = Find-Tool 'cmake'
$ctest = Find-Tool 'ctest'
$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }
if (-not (Test-Path $dotnet)) { throw 'dotnet not found. Install the .NET 10 SDK (or later).' }
$nativeBuild = Join-Path $root 'native/build'
$solution = Join-Path $root 'PlantLite.slnx'

if ($TestResults) {
    if (-not [System.IO.Path]::IsPathRooted($TestResults)) {
        $TestResults = Join-Path (Get-Location) $TestResults
    }
    $TestResults = [System.IO.Path]::GetFullPath($TestResults)
    New-Item -ItemType Directory -Force $TestResults | Out-Null
}

# The DLL is always built in Release: the .NET projects look for it there.
Invoke-Step 'Configure C++ core' { & $cmake -S (Join-Path $root 'native') -B $nativeBuild -A x64 }
Invoke-Step 'Build C++ core' { & $cmake --build $nativeBuild --config Release --parallel }
if (-not $SkipTests) {
    $junit = if ($TestResults) { @('--output-junit', (Join-Path $TestResults 'native-tests.xml')) } else { @() }
    Invoke-Step 'Test C++ core (GoogleTest)' { & $ctest --test-dir $nativeBuild -C Release --output-on-failure @junit }
}

Invoke-Step 'Build .NET solution' { & $dotnet build $solution -c $Configuration -nologo }
if (-not $SkipTests) {
    $reports = if ($TestResults) { @('--results-directory', $TestResults, '--report-xunit-trx') } else { @() }
    Invoke-Step 'Test .NET (xUnit)' {
        & $dotnet test --project (Join-Path $root 'tests/PlantLite.Tests/PlantLite.Tests.csproj') -c $Configuration --no-build @reports
    }
}

Write-Host "Build succeeded. Run the app: src/PlantLite.App/bin/$Configuration/net10.0-windows/PlantLite.exe" -ForegroundColor Green
