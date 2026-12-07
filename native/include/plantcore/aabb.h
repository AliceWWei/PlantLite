#pragma once

#include <limits>

#include "plantcore/vec3.h"

namespace plantcore {

// Axis-aligned bounding box. A default-constructed box is empty (min > max),
// so expanding it by the first point or box gives exactly that point or box.
struct Aabb {
    Vec3 lo{std::numeric_limits<double>::infinity(), std::numeric_limits<double>::infinity(),
            std::numeric_limits<double>::infinity()};
    Vec3 hi{-std::numeric_limits<double>::infinity(), -std::numeric_limits<double>::infinity(),
            -std::numeric_limits<double>::infinity()};

    constexpr Aabb() = default;
    constexpr Aabb(const Vec3& lo_, const Vec3& hi_) : lo(lo_), hi(hi_) {}

    constexpr bool empty() const { return lo.x > hi.x || lo.y > hi.y || lo.z > hi.z; }

    constexpr void expand(const Vec3& p) {
        lo = min(lo, p);
        hi = max(hi, p);
    }

    constexpr void expand(const Aabb& b) {
        lo = min(lo, b.lo);
        hi = max(hi, b.hi);
    }

    constexpr Aabb inflated(double margin) const {
        return {lo - Vec3{margin, margin, margin}, hi + Vec3{margin, margin, margin}};
    }

    constexpr bool overlaps(const Aabb& b) const {
        return lo.x <= b.hi.x && hi.x >= b.lo.x && lo.y <= b.hi.y && hi.y >= b.lo.y &&
               lo.z <= b.hi.z && hi.z >= b.lo.z;
    }

    constexpr Vec3 centre() const { return (lo + hi) * 0.5; }

    // Used by the SAH cost model; an empty box has no area.
    constexpr double surface_area() const {
        if (empty()) return 0.0;
        const Vec3 d = hi - lo;
        return 2.0 * (d.x * d.y + d.y * d.z + d.z * d.x);
    }
};

}  // namespace plantcore
