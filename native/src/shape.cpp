#include "plantcore/shape.h"

#include <array>
#include <cmath>
#include <stdexcept>
#include <vector>

#include "plantcore/distance.h"
#include "plantcore/gjk.h"

namespace plantcore {

namespace {

void require(bool condition, const char* message) {
    if (!condition) throw std::invalid_argument(message);
}

void validate_axis(const Vec3& p0, const Vec3& p1, double radius) {
    require(is_finite(p0) && is_finite(p1), "axis end points must be finite");
    require(std::isfinite(radius) && radius > 0.0, "radius must be positive");
}

Vec3 axis_direction(const Shape& s) {
    const Vec3 d = s.p1 - s.p0;
    const double len = length(d);
    return len > 0.0 ? d / len : Vec3{0.0, 0.0, 1.0};
}

// Candidate axes for the separating-axis penetration estimate.
std::vector<Vec3> candidate_axes(const Shape& a, const Shape& b) {
    std::vector<Vec3> axes = {{1, 0, 0}, {0, 1, 0}, {0, 0, 1}};
    std::vector<Vec3> shape_axes;
    for (const Shape* s : {&a, &b}) {
        if (s->kind != ShapeKind::Box) shape_axes.push_back(axis_direction(*s));
    }
    for (const Vec3& u : shape_axes) {
        axes.push_back(u);
        for (const Vec3& world : {Vec3{1, 0, 0}, Vec3{0, 1, 0}, Vec3{0, 0, 1}}) {
            axes.push_back(cross(u, world));
        }
    }
    if (shape_axes.size() == 2) axes.push_back(cross(shape_axes[0], shape_axes[1]));
    axes.push_back(a.bounds().centre() - b.bounds().centre());
    return axes;
}

}  // namespace

Aabb Shape::bounds() const {
    switch (kind) {
        case ShapeKind::Box:
            return box;
        case ShapeKind::Capsule: {
            const Vec3 r{radius, radius, radius};
            return {min(p0, p1) - r, max(p0, p1) + r};
        }
        case ShapeKind::Cylinder: {
            // The end discs reach r * sqrt(1 - u_i^2) along each world axis i.
            const Vec3 u = axis_direction(*this);
            const Vec3 e{radius * std::sqrt(std::max(0.0, 1.0 - u.x * u.x)),
                         radius * std::sqrt(std::max(0.0, 1.0 - u.y * u.y)),
                         radius * std::sqrt(std::max(0.0, 1.0 - u.z * u.z))};
            return {min(p0, p1) - e, max(p0, p1) + e};
        }
    }
    return {};
}

Shape make_box(std::int32_t owner, const Vec3& lo, const Vec3& hi) {
    require(is_finite(lo) && is_finite(hi), "box corners must be finite");
    require(lo.x <= hi.x && lo.y <= hi.y && lo.z <= hi.z, "box min corner must not exceed max corner");
    Shape s;
    s.kind = ShapeKind::Box;
    s.owner = owner;
    s.box = {lo, hi};
    return s;
}

Shape make_cylinder(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius) {
    validate_axis(p0, p1, radius);
    require(length_squared(p1 - p0) > 0.0, "cylinder must have a non-zero length");
    Shape s;
    s.kind = ShapeKind::Cylinder;
    s.owner = owner;
    s.p0 = p0;
    s.p1 = p1;
    s.radius = radius;
    return s;
}

Shape make_capsule(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius) {
    validate_axis(p0, p1, radius);
    Shape s;
    s.kind = ShapeKind::Capsule;
    s.owner = owner;
    s.p0 = p0;
    s.p1 = p1;
    s.radius = radius;
    return s;
}

Vec3 core_support(const Shape& s, const Vec3& d) {
    switch (s.kind) {
        case ShapeKind::Box:
            return {d.x >= 0.0 ? s.box.hi.x : s.box.lo.x, d.y >= 0.0 ? s.box.hi.y : s.box.lo.y,
                    d.z >= 0.0 ? s.box.hi.z : s.box.lo.z};
        case ShapeKind::Capsule:
            return dot(d, s.p1) >= dot(d, s.p0) ? s.p1 : s.p0;
        case ShapeKind::Cylinder: {
            const Vec3 u = axis_direction(s);
            const double along = dot(d, u);
            const Vec3 end = along >= 0.0 ? s.p1 : s.p0;
            const Vec3 radial = d - u * along;
            const double radial_len = length(radial);
            if (radial_len <= 1e-12 * std::max(1.0, length(d))) return end;
            return end + radial * (s.radius / radial_len);
        }
    }
    return {};
}

double core_margin(const Shape& s) { return s.kind == ShapeKind::Capsule ? s.radius : 0.0; }

double signed_distance(const Shape& a, const Shape& b) {
    // Exact closed forms for the most common pairings.
    if (a.kind == ShapeKind::Box && b.kind == ShapeKind::Box) {
        const double gap = distance_aabb_aabb(a.box, b.box);
        return gap > 0.0 ? gap : -penetration_aabb_aabb(a.box, b.box);
    }
    if (a.kind == ShapeKind::Capsule && b.kind == ShapeKind::Capsule) {
        return distance_segment_segment(a.p0, a.p1, b.p0, b.p1) - a.radius - b.radius;
    }

    const auto support_a = [&](const Vec3& d) { return core_support(a, d); };
    const auto support_b = [&](const Vec3& d) { return core_support(b, d); };
    const double margins = core_margin(a) + core_margin(b);

    double core_distance = 0.0;
    if (a.kind == ShapeKind::Capsule && b.kind == ShapeKind::Box) {
        core_distance = distance_segment_aabb(a.p0, a.p1, b.box);
    } else if (a.kind == ShapeKind::Box && b.kind == ShapeKind::Capsule) {
        core_distance = distance_segment_aabb(b.p0, b.p1, a.box);
    } else {
        core_distance = gjk_distance(support_a, support_b).distance;
    }

    if (core_distance > 0.0) return core_distance - margins;

    const std::vector<Vec3> axes = candidate_axes(a, b);
    return -(penetration_estimate(support_a, support_b, axes) + margins);
}

}  // namespace plantcore
