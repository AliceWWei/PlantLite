#pragma once

#include <cstdint>

#include "plantcore/aabb.h"
#include "plantcore/vec3.h"

namespace plantcore {

enum class ShapeKind : std::uint8_t {
    Box,       // axis-aligned box: equipment skids, steel members
    Cylinder,  // flat-ended cylinder: vessels, columns, exchanger shells
    Capsule,   // segment swept by a sphere: pipe runs (rounded ends meet cleanly at bends)
};

// One clash-checkable solid. `owner` identifies the plant element the shape
// belongs to; shapes with the same owner are never checked against each other.
struct Shape {
    ShapeKind kind = ShapeKind::Box;
    std::int32_t owner = 0;
    Aabb box;            // Box only
    Vec3 p0, p1;         // Cylinder / Capsule axis end points
    double radius = 0.0; // Cylinder / Capsule only

    Aabb bounds() const;
};

// Factory functions validate their input and throw std::invalid_argument for
// non-finite coordinates, inverted boxes, non-positive radii or zero-length
// cylinders.
Shape make_box(std::int32_t owner, const Vec3& lo, const Vec3& hi);
Shape make_cylinder(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius);
Shape make_capsule(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius);

// Support point of the shape's convex core in direction d. A capsule's core is
// its axis segment; its radius is treated as a margin around that core.
Vec3 core_support(const Shape& s, const Vec3& d);
double core_margin(const Shape& s);

// Signed separation between two shapes: positive is the gap, zero means
// touching, negative means overlap. For overlapping shapes the magnitude is a
// penetration depth that is exact for box/box and capsule/capsule pairs and a
// separating-axis estimate otherwise.
double signed_distance(const Shape& a, const Shape& b);

}  // namespace plantcore
