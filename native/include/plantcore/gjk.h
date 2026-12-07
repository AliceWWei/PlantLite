#pragma once

#include <algorithm>
#include <cmath>
#include <limits>
#include <span>

#include "plantcore/vec3.h"

// Gilbert-Johnson-Keerthi distance between two convex shapes, each given only
// by its support mapping: support(d) returns the point of the shape that lies
// furthest in direction d. This lets one algorithm handle every pairing of
// boxes, flat-ended cylinders and segments.
namespace plantcore {

struct GjkResult {
    double distance = 0.0;      // 0 when the shapes intersect
    bool intersecting = false;
    int iterations = 0;
};

namespace detail {

struct Simplex {
    Vec3 points[4];
    int size = 0;
};

// Replaces the simplex by the smallest sub-simplex that still contains the
// point of its convex hull closest to the origin, and returns that point.
// If the origin lies inside a tetrahedron the simplex keeps four points and
// the zero vector is returned.
Vec3 reduce_simplex(Simplex& simplex);

}  // namespace detail

template <class SupportA, class SupportB>
GjkResult gjk_distance(const SupportA& support_a, const SupportB& support_b) {
    constexpr int kMaxIterations = 128;
    constexpr double kRelativeTolerance = 1e-12;
    constexpr double kIntersectTolerance = 1e-18;  // squared mm

    // Support mapping of the Minkowski difference A - B.
    const auto support = [&](const Vec3& d) { return support_a(d) - support_b(d * -1.0); };

    detail::Simplex simplex;
    Vec3 v = support(Vec3{1.0, 0.0, 0.0});
    simplex.points[0] = v;
    simplex.size = 1;

    GjkResult result;
    for (int i = 0; i < kMaxIterations; ++i) {
        result.iterations = i + 1;
        const double dist2 = length_squared(v);
        if (dist2 <= kIntersectTolerance) {
            result.intersecting = true;
            result.distance = 0.0;
            return result;
        }

        const Vec3 w = support(v * -1.0);
        // v.w is a lower bound on the squared distance; stop once the bound
        // and the current estimate agree.
        if (dist2 - dot(v, w) <= kRelativeTolerance * dist2) break;

        bool duplicate = false;
        for (int k = 0; k < simplex.size; ++k) {
            if (length_squared(simplex.points[k] - w) <= kIntersectTolerance) duplicate = true;
        }
        if (duplicate) break;

        simplex.points[simplex.size++] = w;
        const Vec3 next = detail::reduce_simplex(simplex);
        if (simplex.size == 4) {
            result.intersecting = true;
            result.distance = 0.0;
            return result;
        }
        // No progress means we have converged as far as precision allows.
        if (length_squared(next) >= dist2) break;
        v = next;
    }
    result.distance = length(v);
    return result;
}

// Estimates how deeply two overlapping convex shapes interpenetrate by
// projecting both onto each candidate axis and taking the smallest overlap
// (the separating-axis idea). The true depth is the minimum over all
// directions, so this is an upper bound that is exact when the minimising
// direction is among the candidates (always the case for two boxes).
template <class SupportA, class SupportB>
double penetration_estimate(const SupportA& support_a, const SupportB& support_b,
                            std::span<const Vec3> axes) {
    double best = std::numeric_limits<double>::infinity();
    for (const Vec3& axis : axes) {
        const double len = length(axis);
        if (len < 1e-9) continue;
        const Vec3 n = axis / len;
        const double max_a = dot(support_a(n), n);
        const double min_a = dot(support_a(n * -1.0), n);
        const double max_b = dot(support_b(n), n);
        const double min_b = dot(support_b(n * -1.0), n);
        best = std::min(best, std::min(max_a - min_b, max_b - min_a));
    }
    return std::isfinite(best) ? std::max(best, 0.0) : 0.0;
}

}  // namespace plantcore
