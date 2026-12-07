# Architecture

## Goals

1. Keep the plant-design rules (what a valid plant is, how pipes connect, what goes into an MTO) in plain C#
   that can be read and tested without a UI or native code.
2. Put the numerically heavy part, clash detection, in C++ where it can be fast and tested on its own.
3. Make the boundary between them small, explicit and safe.

## Projects

```
native/                    C++20, CMake
  include/plantcore/       vec3, aabb, distance, gjk, shape, bvh, clash_scene, plantcore_c.h
  src/                     implementation; c_api.cpp is the only file that knows about the C API
  tests/                   GoogleTest
src/PlantLite.Core/        net10.0 class library
  Geometry/                Vec3, primitives
  Model/                   Site, Zone, Equipment, Structure, Nozzle, Pipe, pipe sizes
  IO/                      JSON document types and the validating loader
  Mto/                     material take-off and CSV
  Clash/                   ClashModel (plant → shapes), IClashEngine, ClashChecker (shapes → results)
src/PlantLite.Native/      net10.0, P/Invoke to plantcore.dll
src/PlantLite.App/         net10.0-windows, WPF
tests/PlantLite.Tests/     xUnit v3
```

Dependencies point one way: App → Native → Core, and App → Core. Core has no dependencies at all.

## Data flow of a clash check

1. `ClashModel.FromSite` flattens the plant into a list of shapes, each tagged with its owning element:
   boxes and cylinders from equipment and steel, one capsule per straight pipe run. It also lists the pairs that
   may touch: each pipe and the equipment it connects to.
2. `NativeClashEngine` copies the shapes into a native scene, numbering owners as integers, and calls
   `plc_scene_detect`.
3. The C++ core finds every pair of shapes closer than the clearance (BVH broad phase, exact distance narrow
   phase) and returns shape indices with a signed distance.
4. `ClashChecker` maps indices back to elements and merges them, so a pipe that crosses both columns of a frame is
   one clash with two contacts, not two clashes. Results are sorted worst first.

The engine is an interface (`IClashEngine`), so step 4 is unit-tested with a scripted engine and the C++ engine is
tested through its own suite; a few end-to-end tests run the whole chain on the sample plant.

## The C++/.NET boundary

**Why a flat C API rather than C++/CLI.** C++/CLI would let C# call C++ classes directly, but it ties the native
code to Windows and to MSVC's managed extensions, needs an extra Visual Studio component, and blurs who owns what.
A C API (`plantcore_c.h`) is the most portable ABI there is: the same DLL could be used from Python (`ctypes`),
from another C++ program, or rebuilt for Linux. The cost is a little marshalling code, kept in one file
(`NativeMethods.cs`).

**Rules the API follows.**

- Only C types cross: `int32_t`, `double`, pointers to `double[3]`, an opaque `plc_scene*`, and the POD
  `plc_clash` struct (two `uint32_t` and a `double`, 16 bytes, no padding, mirrored by `NativeClash` in C#).
- **No C++ exception crosses the boundary.** Every entry point catches everything and returns `-1`; the message
  is kept per thread and read with `plc_last_error()`. C# turns `-1` into a `PlantCoreException` with that message.
- **Ownership is explicit.** The scene is created and destroyed by the DLL. On the C# side it is wrapped in a
  `SafeHandle`, so it is freed exactly once, even if an exception is thrown halfway through.
- **Strings returned by the DLL are borrowed.** `plc_version` and `plc_last_error` return pointers the DLL keeps
  ownership of. They are declared as returning `nint` and read with `Marshal.PtrToStringUTF8`; declaring them as
  `string` would make the marshaller try to free memory it does not own.
- **Two-step result transfer.** `plc_scene_detect` returns a count and keeps the results; `plc_scene_copy_clashes`
  copies them into a buffer the caller allocated. No memory allocated on one side is freed on the other.

`LibraryImport` (source-generated P/Invoke) produces the marshalling code at compile time instead of at run time,
which is faster and makes the marshalling visible and debuggable.

**Deployment.** CMake writes `plantcore.dll` to `native/build/bin/Release/`. `PlantLite.Native.csproj` includes
it as content, so it is copied next to every app or test that references the binding, and the build fails with a
clear message if the C++ core has not been built yet. The app and tests are built for x64 to match.

## The WPF app

MVVM without a framework: `MainViewModel` holds state and commands and never touches WPF controls; dialogs go
through an `IUserDialogs` interface that the window implements. The view model raises events (`SiteChanged`,
`HighlightRequested`) that the window turns into 3D updates via `PlantScene`.

`PlantScene` builds one mesh per element and keeps a map from mesh to element for picking. Highlighting recolours
meshes; faded elements are drawn after opaque ones because WPF 3D has no order-independent transparency.
