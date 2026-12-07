#include "plantcore/distance.h"

#include <algorithm>
#include <cmath>

namespace plantcore {

namespace {

constexpr double kEpsilon = 1e-12;

double clamp01(double t) { return std::clamp(t, 0.0, 1.0); }

}  // namespace

double distance_point_aabb(const Vec3& p, const Aabb& box) {
    const double dx = std::max({box.lo.x - p.x, 0.0, p.x - box.hi.x});
    const double dy = std::max({box.lo.y - p.y, 0.0, p.y - box.hi.y});
    const double dz = std::max({box.lo.z - p.z, 0.0, p.z - box.hi.z});
    return std::sqrt(dx * dx + dy * dy + dz * dz);
}

// After Ericson, "Real-Time Collision Detection", section 5.1.9.
double distance_segment_segment(const Vec3& p0, const Vec3& p1, const Vec3& q0, const Vec3& q1) {
    const Vec3 d1 = p1 - p0;
    const Vec3 d2 = q1 - q0;
    const Vec3 r = p0 - q0;
    const double a = length_squared(d1);
    const double e = length_squared(d2);
    const double f = dot(d2, r);

    double s = 0.0;
    double t = 0.0;

    if (a <= kEpsilon && e <= kEpsilon) {
        return length(p0 - q0);  // both segments are points
    }
    if (a <= kEpsilon) {
        t = clamp01(f / e);  // first segment is a point
    } else {
        const double c = dot(d1, r);
        if (e <= kEpsilon) {
            s = clamp01(-c / a);  // second segment is a point
        } else {
            const double b = dot(d1, d2);
            const double denom = a * e - b * b;  // zero when parallel
            s = denom > kEpsilon * a * e ? clamp01((b * f - c * e) / denom) : 0.0;
            t = (b * s + f) / e;
            if (t < 0.0) {
                t = 0.0;
                s = clamp01(-c / a);
            } else if (t > 1.0) {
                t = 1.0;
                s = clamp01((b - c) / a);
            }
        }
    }

    const Vec3 c1 = p0 + d1 * s;
    const Vec3 c2 = q0 + d2 * t;
    return length(c1 - c2);
}

double distance_segment_aabb(const Vec3& p0, const Vec3& p1, const Aabb& box) {
    const Vec3 d = p1 - p0;
    const auto f = [&](double t) { return distance_point_aabb(p0 + d * t, box); };

    // Golden-section search on [0, 1]. 80 iterations shrink the bracket to
    // about 1e-17 of the segment length, well below double precision.
    constexpr double kInvPhi = 0.6180339887498949;
    double lo = 0.0;
    double hi = 1.0;
    double x1 = hi - kInvPhi * (hi - lo);
    double x2 = lo + kInvPhi * (hi - lo);
    double f1 = f(x1);
    double f2 = f(x2);
    for (int i = 0; i < 80; ++i) {
        if (f1 == 0.0 || f2 == 0.0) return 0.0;
        if (f1 < f2) {
            hi = x2;
            x2 = x1;
            f2 = f1;
            x1 = hi - kInvPhi * (hi - lo);
            f1 = f(x1);
        } else {
            lo = x1;
            x1 = x2;
            f1 = f2;
            x2 = lo + kInvPhi * (hi - lo);
            f2 = f(x2);
        }
    }
    // The minimum may sit exactly on an end point, which the interior search
    // only approaches; include both ends explicitly.
    return std::min({f1, f2, f(0.0), f(1.0)});
}

double distance_aabb_aabb(const Aabb& a, const Aabb& b) {
    const double dx = std::max({a.lo.x - b.hi.x, 0.0, b.lo.x - a.hi.x});
    const double dy = std::max({a.lo.y - b.hi.y, 0.0, b.lo.y - a.hi.y});
    const double dz = std::max({a.lo.z - b.hi.z, 0.0, b.lo.z - a.hi.z});
    return std::sqrt(dx * dx + dy * dy + dz * dz);
}

double penetration_aabb_aabb(const Aabb& a, const Aabb& b) {
    if (!a.overlaps(b)) return 0.0;
    const double ox = std::min(a.hi.x, b.hi.x) - std::max(a.lo.x, b.lo.x);
    const double oy = std::min(a.hi.y, b.hi.y) - std::max(a.lo.y, b.lo.y);
    const double oz = std::min(a.hi.z, b.hi.z) - std::max(a.lo.z, b.lo.z);
    return std::min({ox, oy, oz});
}

}  // namespace plantcore
