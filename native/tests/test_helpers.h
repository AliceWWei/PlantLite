#pragma once

#include <algorithm>
#include <cmath>
#include <random>

#include "plantcore/aabb.h"
#include "plantcore/vec3.h"

namespace plantcore::test_support {

// Deterministic random scenes: a fixed seed keeps failures reproducible.
class Random {
public:
    explicit Random(unsigned seed) : engine_(seed) {}

    double uniform(double lo, double hi) { return std::uniform_real_distribution<double>(lo, hi)(engine_); }

    Vec3 point(double extent) { return {uniform(-extent, extent), uniform(-extent, extent), uniform(-extent, extent)}; }

    Aabb box(double extent, double max_size) {
        const Vec3 c = point(extent);
        const Vec3 h{uniform(1.0, max_size), uniform(1.0, max_size), uniform(1.0, max_size)};
        return {c - h * 0.5, c + h * 0.5};
    }

private:
    std::mt19937 engine_;
};

// Exact distance from a point to a flat-ended cylinder, used as an oracle.
inline double distance_point_cylinder(const Vec3& p, const Vec3& p0, const Vec3& p1, double r) {
    const Vec3 axis = p1 - p0;
    const double len = length(axis);
    const Vec3 u = axis / len;
    const double t = dot(p - p0, u);
    const Vec3 radial = (p - p0) - u * t;
    const double rho = length(radial);
    const double along_gap = std::max({-t, 0.0, t - len});  // beyond either end cap
    const double radial_gap = std::max(rho - r, 0.0);
    return std::sqrt(along_gap * along_gap + radial_gap * radial_gap);
}

}  // namespace plantcore::test_support
