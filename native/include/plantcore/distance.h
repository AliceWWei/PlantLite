#pragma once

#include "plantcore/aabb.h"
#include "plantcore/vec3.h"

// Exact minimum distances between the primitive types used for clash checking.
// All functions return 0 when the inputs touch or overlap.
namespace plantcore {

double distance_point_aabb(const Vec3& p, const Aabb& box);

// Closest distance between segments [p0, p1] and [q0, q1]. Handles degenerate
// (zero-length) segments and parallel segments.
double distance_segment_segment(const Vec3& p0, const Vec3& p1, const Vec3& q0, const Vec3& q1);

// Closest distance between segment [p0, p1] and a box. The distance from a
// point moving along a segment to a convex set is a convex function of the
// segment parameter, so a golden-section search finds the global minimum.
double distance_segment_aabb(const Vec3& p0, const Vec3& p1, const Aabb& box);

// Gap between two boxes, or 0 if they overlap.
double distance_aabb_aabb(const Aabb& a, const Aabb& b);

// How deep two overlapping boxes interpenetrate: the smallest overlap along
// any axis. Returns 0 if they do not overlap.
double penetration_aabb_aabb(const Aabb& a, const Aabb& b);

}  // namespace plantcore
