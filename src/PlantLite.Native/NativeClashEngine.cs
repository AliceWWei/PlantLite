using System.Runtime.InteropServices;
using PlantLite.Core.Clash;
using PlantLite.Core.Geometry;
using PlantLite.Core.Model;

namespace PlantLite.Native;

/// <summary>Thrown when the native core rejects a call; carries its error message.</summary>
public sealed class PlantCoreException(string message) : Exception(message);

/// <summary>Clash detection implemented by the C++ core (BVH broad phase, exact/GJK narrow phase).</summary>
public sealed class NativeClashEngine : IClashEngine
{
    /// <summary>Version string reported by plantcore.dll.</summary>
    public static string NativeVersion => Marshal.PtrToStringUTF8(NativeMethods.Version()) ?? "unknown";

    public unsafe IReadOnlyList<ShapeClash> Detect(ClashModel model, double clearanceMm)
    {
        ArgumentNullException.ThrowIfNull(model);

        using var scene = NativeMethods.SceneCreate();
        if (scene.IsInvalid)
        {
            throw new PlantCoreException(LastError("plc_scene_create failed"));
        }

        // The C API identifies owners by integer; number them in order of appearance.
        var owners = new Dictionary<PlantElement, int>(ReferenceEqualityComparer.Instance);
        int OwnerId(PlantElement e) => owners.TryGetValue(e, out var id) ? id : owners[e] = owners.Count;

        var a = stackalloc double[3];
        var b = stackalloc double[3];
        for (var i = 0; i < model.Shapes.Count; i++)
        {
            var shape = model.Shapes[i];
            Store(shape.A, a);
            Store(shape.B, b);
            var owner = OwnerId(shape.Owner);
            var index = shape.Kind switch
            {
                ClashShapeKind.Box => NativeMethods.AddBox(scene, owner, a, b),
                ClashShapeKind.Cylinder => NativeMethods.AddCylinder(scene, owner, a, b, shape.Radius),
                ClashShapeKind.Capsule => NativeMethods.AddCapsule(scene, owner, a, b, shape.Radius),
                _ => throw new NotSupportedException(shape.Kind.ToString()),
            };
            if (index != i)
            {
                throw new PlantCoreException($"Shape {i} of {shape.Owner}: {LastError("rejected by the native core")}");
            }
        }

        foreach (var (first, second) in model.IgnoredPairs)
        {
            Check(NativeMethods.IgnorePair(scene, OwnerId(first), OwnerId(second)));
        }

        var count = Check(NativeMethods.Detect(scene, clearanceMm));
        var buffer = new NativeClash[count];
        fixed (NativeClash* output = buffer)
        {
            Check(NativeMethods.CopyClashes(scene, output, count));
        }

        return buffer.Select(c => new ShapeClash((int)c.ShapeA, (int)c.ShapeB, c.Distance)).ToList();
    }

    private static unsafe void Store(Vec3 v, double* target)
    {
        target[0] = v.X;
        target[1] = v.Y;
        target[2] = v.Z;
    }

    private static int Check(int result) =>
        result >= 0 ? result : throw new PlantCoreException(LastError("native call failed"));

    private static string LastError(string fallback)
    {
        var message = Marshal.PtrToStringUTF8(NativeMethods.LastError());
        return string.IsNullOrEmpty(message) ? fallback : message;
    }
}
