/*
 * Flat C interface to the PlantLite geometry core.
 *
 * Only plain C types cross this boundary, so it can be called from .NET
 * (P/Invoke), Python (ctypes) or any other language without knowing about
 * C++ classes, exceptions or the standard library.
 *
 * Conventions
 *  - Coordinates are millimetres in a right-handed frame with Z up; points are
 *    passed as pointers to three doubles (x, y, z).
 *  - Functions that can fail return -1 (or NULL) and record a message that
 *    plc_last_error() returns for the calling thread.
 *  - Shapes are numbered 0, 1, 2, ... in the order they are added.
 */
#ifndef PLANTCORE_C_H
#define PLANTCORE_C_H

#include <stdint.h>

#if defined(_WIN32)
#  if defined(PLANTCORE_BUILDING_DLL)
#    define PLC_API __declspec(dllexport)
#  else
#    define PLC_API __declspec(dllimport)
#  endif
#else
#  define PLC_API __attribute__((visibility("default")))
#endif

#ifdef __cplusplus
extern "C" {
#endif

typedef struct plc_scene plc_scene;

typedef struct plc_clash {
    uint32_t shape_a;
    uint32_t shape_b;
    double distance; /* negative = overlap depth, positive = clearance gap */
} plc_clash;

PLC_API const char* plc_version(void);
PLC_API const char* plc_last_error(void);

PLC_API plc_scene* plc_scene_create(void);
PLC_API void plc_scene_destroy(plc_scene* scene);

/* Each returns the new shape's index, or -1 on invalid input. */
PLC_API int32_t plc_scene_add_box(plc_scene* scene, int32_t owner, const double* min, const double* max);
PLC_API int32_t plc_scene_add_cylinder(plc_scene* scene, int32_t owner, const double* p0, const double* p1,
                                       double radius);
PLC_API int32_t plc_scene_add_capsule(plc_scene* scene, int32_t owner, const double* p0, const double* p1,
                                      double radius);

/* Returns 0, or -1 on error. */
PLC_API int32_t plc_scene_ignore_pair(plc_scene* scene, int32_t owner_a, int32_t owner_b);

/* Runs clash detection and keeps the result in the scene. Returns the number
 * of clashes found, or -1 on error. */
PLC_API int32_t plc_scene_detect(plc_scene* scene, double clearance);

/* Copies up to `capacity` clashes from the last plc_scene_detect call into
 * `out`. Returns the number copied, or -1 on error. */
PLC_API int32_t plc_scene_copy_clashes(const plc_scene* scene, plc_clash* out, int32_t capacity);

#ifdef __cplusplus
}
#endif

#endif /* PLANTCORE_C_H */
