# PlantLite

[![CI](https://github.com/AliceWWei/PlantLite/actions/workflows/ci.yml/badge.svg)](https://github.com/AliceWWei/PlantLite/actions/workflows/ci.yml)

A small plant-layout and piping tool for Windows: a **C# / WPF** desktop app on top of a **C++20 geometry core**.
It loads a process plant (equipment, steelwork and pipes), shows it in 3D, checks it for clashes and produces a
material take-off.

![Clash check: pipe P-1003 runs through pipe-rack frame PR-F3](docs/images/clash-check.png)

## What it does

- **Plant hierarchy.** SITE → ZONE → EQUI / STRU / PIPE, with NOZZ under equipment. Pipes run from nozzle to
  nozzle, so every pipe is connected by construction.
- **3D view.** Equipment, steel and piping (elbows, flanges, nozzle stubs). Click an element or pick it in the tree.
- **Clash detection** in the C++ core:
  - *hard clashes* (solids overlap) and *clearance clashes* (closer than a required gap, e.g. 50 mm);
  - pipes resting on steel or connected to their own equipment are not reported;
  - one result per pair of elements, worst first; selecting it flies the camera to it.
- **Material take-off (MTO).** Pipe length, elbows, flanges, gaskets and valves per nominal bore, exportable to CSV.
- **Validated input.** A JSON plant file is checked on load: unknown nozzles, bore mismatches ("a reducer would be
  needed"), duplicate names and bad geometry are reported with the JSON path of the problem.

The bundled [sample](samples/feed-section.json) is the feed section of a small process unit: tank T-101 → pump P-101
→ preheater E-101 → column C-101, with a pipe rack. It contains one deliberate hard clash and one clearance problem.

## Architecture

```mermaid
flowchart LR
    subgraph NET[".NET 10"]
        App["PlantLite.App<br/>WPF · MVVM · HelixToolkit"]
        Core["PlantLite.Core<br/>plant model · JSON loader<br/>MTO · clash orchestration"]
        Native["PlantLite.Native<br/>P/Invoke binding"]
    end
    subgraph CPP["C++20"]
        CApi["plantcore.dll<br/>flat C API"]
        Geo["geometry core<br/>distances · GJK · BVH<br/>clash scene"]
    end
    App --> Core
    App --> Native
    Native --> Core
    Native -- "C ABI" --> CApi --> Geo
```

| Layer | Responsibility | Depends on |
|---|---|---|
| `native/` (C++20) | Exact distances, GJK, BVH, clash scene; a C API with no C++ types in it | nothing |
| `PlantLite.Core` | Domain model and rules, file format, MTO, turning a plant into clash shapes and back | nothing (no UI, no native code) |
| `PlantLite.Native` | `LibraryImport` declarations, `SafeHandle` ownership, error translation | Core, `plantcore.dll` |
| `PlantLite.App` | Windows, 3D rendering, dialogs | Core, Native |

Core never sees native code, so the domain logic is tested in isolation with a scripted engine, and the C++ engine
is tested separately against brute-force references. More in [docs/architecture.md](docs/architecture.md).

## Build and run

Requirements: Windows x64, Visual Studio 2022 or later with *Desktop development with C++*, and the .NET 10 SDK or
later. CMake comes with Visual Studio.

```powershell
./build.ps1          # C++ core + GoogleTest, then .NET + xUnit
src/PlantLite.App/bin/Release/net10.0-windows/PlantLite.exe
```

The C++ core can also be built on its own:

```powershell
cmake -S native -B native/build -A x64
cmake --build native/build --config Release
ctest --test-dir native/build -C Release
```

## Tests

| Suite | What it covers |
|---|---|
| GoogleTest (39 tests) | Closed-form distances against dense sampling; GJK against the closed forms on 3,000 random cases; flat-ended cylinders; the BVH against brute force (2,000 boxes, 300 queries); the whole clash scene against an all-pairs reference on a random 600-element plant; the C API's error handling |
| xUnit (31 tests) | Loader validation and its error messages, pipe geometry (bends, merged waypoints), MTO quantities, culture-independent CSV, result merging with a scripted engine, and end-to-end clash checks through P/Invoke |

CI runs both suites on every push ([GitHub Actions](.github/workflows/ci.yml)) and uploads the test reports and a
packaged build. [`azure-pipelines.yml`](azure-pipelines.yml) runs the same `build.ps1` on Azure Pipelines.

## Design notes

- [Architecture and the C++/.NET boundary](docs/architecture.md)
- [Clash detection: shapes, distances, GJK, BVH](docs/clash-detection.md)
- [Plant model, file format and material take-off](docs/plant-model.md)
- [Build, tests and CI](docs/build-and-ci.md)

## Roadmap

- **Wall-thickness check:** pressure-design thickness for each pipe (ASME B31.3 style), starting from a Fortran
  routine locked down by golden-master tests, then ported to C++ with the same tests proving equivalence.
- Automatic orthogonal routing between nozzles (A* on a grid, avoiding obstacles).
- A small command console for scripted modelling.
- glTF export for viewing a model in the browser.

## Disclaimer

PlantLite is a portfolio project. Calculations are simplified and must not be used for real engineering design.

## License

[MIT](LICENSE) © 2026 Alice Wei
