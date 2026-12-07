using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PlantLite.Native;

/// <summary>
/// P/Invoke declarations for plantcore_c.h. LibraryImport generates the marshalling code at
/// compile time. Points are passed as pointers to three doubles, so no struct layout has to
/// be shared between C# and C++.
/// </summary>
internal static unsafe partial class NativeMethods
{
    private const string Library = "plantcore";

    [LibraryImport(Library, EntryPoint = "plc_version")]
    internal static partial nint Version();

    // Returns a pointer owned by the DLL; read it with Marshal.PtrToStringUTF8, never free it.
    [LibraryImport(Library, EntryPoint = "plc_last_error")]
    internal static partial nint LastError();

    [LibraryImport(Library, EntryPoint = "plc_scene_create")]
    internal static partial SceneHandle SceneCreate();

    [LibraryImport(Library, EntryPoint = "plc_scene_destroy")]
    internal static partial void SceneDestroy(nint scene);

    [LibraryImport(Library, EntryPoint = "plc_scene_add_box")]
    internal static partial int AddBox(SceneHandle scene, int owner, double* min, double* max);

    [LibraryImport(Library, EntryPoint = "plc_scene_add_cylinder")]
    internal static partial int AddCylinder(SceneHandle scene, int owner, double* p0, double* p1, double radius);

    [LibraryImport(Library, EntryPoint = "plc_scene_add_capsule")]
    internal static partial int AddCapsule(SceneHandle scene, int owner, double* p0, double* p1, double radius);

    [LibraryImport(Library, EntryPoint = "plc_scene_ignore_pair")]
    internal static partial int IgnorePair(SceneHandle scene, int ownerA, int ownerB);

    [LibraryImport(Library, EntryPoint = "plc_scene_detect")]
    internal static partial int Detect(SceneHandle scene, double clearance);

    [LibraryImport(Library, EntryPoint = "plc_scene_copy_clashes")]
    internal static partial int CopyClashes(SceneHandle scene, NativeClash* output, int capacity);
}

/// <summary>Mirror of plc_clash: two uint32 then a double, 16 bytes with no padding.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeClash
{
    public uint ShapeA;
    public uint ShapeB;
    public double Distance;
}

/// <summary>Owns a plc_scene and destroys it exactly once, even if an exception is thrown.</summary>
internal sealed class SceneHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    public SceneHandle()
        : base(ownsHandle: true)
    {
    }

    protected override bool ReleaseHandle()
    {
        NativeMethods.SceneDestroy(handle);
        return true;
    }
}
