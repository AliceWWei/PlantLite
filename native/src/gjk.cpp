#include "plantcore/gjk.h"

namespace plantcore::detail {

namespace {

constexpr double kTiny = 1e-24;

Vec3 closest_on_segment(Simplex& s) {
    const Vec3 a = s.points[0];
    const Vec3 b = s.points[1];
    const Vec3 ab = b - a;
    const double len2 = length_squared(ab);
    const double t = len2 > kTiny ? -dot(a, ab) / len2 : 0.0;
    if (t <= 0.0) {
        s.size = 1;
        return a;
    }
    if (t >= 1.0) {
        s.points[0] = b;
        s.size = 1;
        return b;
    }
    return a + ab * t;
}

// Closest point of triangle abc to the origin, after Ericson, "Real-Time
// Collision Detection", section 5.1.5. Writes the vertices of the feature
// (vertex, edge or face) that contains the closest point into `out`.
Vec3 closest_on_triangle(const Vec3& a, const Vec3& b, const Vec3& c, Simplex& out) {
    const Vec3 ab = b - a;
    const Vec3 ac = c - a;
    const Vec3 ap = a * -1.0;
    const double d1 = dot(ab, ap);
    const double d2 = dot(ac, ap);
    if (d1 <= 0.0 && d2 <= 0.0) {
        out.points[0] = a;
        out.size = 1;
        return a;
    }

    const Vec3 bp = b * -1.0;
    const double d3 = dot(ab, bp);
    const double d4 = dot(ac, bp);
    if (d3 >= 0.0 && d4 <= d3) {
        out.points[0] = b;
        out.size = 1;
        return b;
    }

    const double vc = d1 * d4 - d3 * d2;
    if (vc <= 0.0 && d1 >= 0.0 && d3 <= 0.0) {
        const double v = d1 / (d1 - d3);
        out.points[0] = a;
        out.points[1] = b;
        out.size = 2;
        return a + ab * v;
    }

    const Vec3 cp = c * -1.0;
    const double d5 = dot(ab, cp);
    const double d6 = dot(ac, cp);
    if (d6 >= 0.0 && d5 <= d6) {
        out.points[0] = c;
        out.size = 1;
        return c;
    }

    const double vb = d5 * d2 - d1 * d6;
    if (vb <= 0.0 && d2 >= 0.0 && d6 <= 0.0) {
        const double w = d2 / (d2 - d6);
        out.points[0] = a;
        out.points[1] = c;
        out.size = 2;
        return a + ac * w;
    }

    const double va = d3 * d6 - d5 * d4;
    if (va <= 0.0 && (d4 - d3) >= 0.0 && (d5 - d6) >= 0.0) {
        const double w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
        out.points[0] = b;
        out.points[1] = c;
        out.size = 2;
        return b + (c - b) * w;
    }

    const double sum = va + vb + vc;
    if (std::abs(sum) <= kTiny) {
        // Degenerate (collinear) triangle: fall back to its longest edge.
        Simplex edge;
        const double lab = length_squared(ab);
        const double lac = length_squared(ac);
        const double lbc = length_squared(c - b);
        if (lab >= lac && lab >= lbc) {
            edge.points[0] = a;
            edge.points[1] = b;
        } else if (lac >= lbc) {
            edge.points[0] = a;
            edge.points[1] = c;
        } else {
            edge.points[0] = b;
            edge.points[1] = c;
        }
        edge.size = 2;
        const Vec3 p = closest_on_segment(edge);
        out = edge;
        return p;
    }

    const double denom = 1.0 / sum;
    const double v = vb * denom;
    const double w = vc * denom;
    out.points[0] = a;
    out.points[1] = b;
    out.points[2] = c;
    out.size = 3;
    return a + ab * v + ac * w;
}

// True if the origin and `opposite` lie on different sides of plane abc.
// A degenerate (flat) tetrahedron has no inside, so every face counts.
bool origin_outside_face(const Vec3& a, const Vec3& b, const Vec3& c, const Vec3& opposite) {
    const Vec3 n = cross(b - a, c - a);
    const double sign_origin = dot(a * -1.0, n);
    const double sign_opposite = dot(opposite - a, n);
    if (std::abs(sign_opposite) <= kTiny) return true;
    return sign_origin * sign_opposite < 0.0;
}

Vec3 closest_on_tetrahedron(Simplex& s) {
    const Vec3 a = s.points[0];
    const Vec3 b = s.points[1];
    const Vec3 c = s.points[2];
    const Vec3 d = s.points[3];

    struct Face {
        Vec3 p, q, r, opposite;
    };
    const Face faces[4] = {{a, b, c, d}, {a, c, d, b}, {a, d, b, c}, {b, d, c, a}};

    bool any_outside = false;
    double best = std::numeric_limits<double>::infinity();
    Vec3 best_point;
    Simplex best_simplex;
    for (const Face& f : faces) {
        if (!origin_outside_face(f.p, f.q, f.r, f.opposite)) continue;
        any_outside = true;
        Simplex candidate;
        const Vec3 p = closest_on_triangle(f.p, f.q, f.r, candidate);
        const double dist2 = length_squared(p);
        if (dist2 < best) {
            best = dist2;
            best_point = p;
            best_simplex = candidate;
        }
    }

    if (!any_outside) return Vec3{};  // origin inside: keep all four points
    s = best_simplex;
    return best_point;
}

}  // namespace

Vec3 reduce_simplex(Simplex& simplex) {
    switch (simplex.size) {
        case 1:
            return simplex.points[0];
        case 2:
            return closest_on_segment(simplex);
        case 3: {
            const Simplex copy = simplex;
            return closest_on_triangle(copy.points[0], copy.points[1], copy.points[2], simplex);
        }
        default:
            return closest_on_tetrahedron(simplex);
    }
}

}  // namespace plantcore::detail
