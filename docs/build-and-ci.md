# Build, tests and CI

## One script

`build.ps1` is the single definition of the build. Developers and CI run the same thing:

1. configure and build the C++ core with CMake (Release, x64);
2. run GoogleTest through CTest;
3. build the .NET solution;
4. run the xUnit tests.

With `-TestResults <dir>` it also writes a JUnit report for the C++ tests and a TRX report for the .NET tests.
It works in Windows PowerShell 5.1 and PowerShell 7, finds CMake on `PATH` or inside Visual Studio, and checks the
exit code of every native tool, since those do not throw on failure.

## Quality gates

- C++ is compiled with `/W4 /WX /permissive-`: warnings are errors.
- C# projects set `TreatWarningsAsErrors`, nullable reference types and `latest` language version
  (`Directory.Build.props`).
- `global.json` pins the minimum SDK and opts `dotnet test` into Microsoft.Testing.Platform, which xUnit v3 uses.
- GoogleTest is fetched at a fixed release by CMake `FetchContent`; NuGet packages are pinned to exact versions.

## CI

- **GitHub Actions** (`.github/workflows/ci.yml`) on `windows-2025`: set up .NET from `global.json`, run
  `build.ps1`, upload the test reports, publish the app for win-x64 and upload it as an artifact.
- **Azure Pipelines** (`azure-pipelines.yml`): the same steps, plus publishing both test reports to the
  pipeline's Tests tab.

Because both call `build.ps1`, moving between CI services means changing only the few lines of YAML that install
tools and publish results.
