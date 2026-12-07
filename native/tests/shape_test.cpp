#include <gtest/gtest.h>

#include <cmath>
#include <limits>
#include <numbers>
#include <stdexcept>

#include "plantcore/shape.h"
#include "test_helpers.h"

using namespace plantcore;

TEST(ShapeFactories, RejectInvalidInput) {
    const double nan = std::numeric_limits<double>::quiet_NaN();
    EXPECT_THROW(make_box(0, {1, 0, 0}, {0, 1, 1}), std::invalid_argument);
    EXPECT_THROW(make_box(0, {nan, 0, 0}, {1, 1, 1}), std::invalid_argument);
    EXPECT_THROW(make_cylinder(0, {0, 0, 0}, {0, 0, 1}, 0.0), std::invalid_argument);
    EXPECT_THROW(make_cylinder(0, {0, 0, 0}, {0, 0, 0}, 1.0), std::invalid_argument);
    EXPECT_THROW(make_capsule(0, {0, 0, 0}, {0, 0, 1}, -1.0), std::invalid_argument);
    EXPECT_NO_THROW(make_capsule(0, {0, 0, 0}, {0, 0, 0}, 1.0));  // a sphere is fine
}

TEST(ShapeBounds, TiltedCylinderBoundsContainItsSurface) {
    const Shape c = make_cylinder(0, {0, 0, 0}, {300, 400, 1200}, 50.0);
    const Aabb b = c.bounds();
    // Walk both end circles; every point must be inside the bounds.
    const Vec3 u = (c.p1 - c.p0) / length(c.p1 - c.p0);
    const Vec3 v = cross(u, Vec3{1, 0, 0}) / length(cross(u, Vec3{1, 0, 0}));
    const Vec3 w = cross(u, v);
    for (int i = 0; i < 360; ++i) {
        const double a = i * std::numbers::pi / 180.0;
        const Vec3 offset = (v * std::cos(a) + w * std::sin(a)) * c.radius;
        for (const Vec3& end : {c.p0, c.p1}) {
            const Vec3 p = end + offset;
            EXPECT_GE(p.x, b.lo.x - 1e-9);
            EXPECT_LE(p.x, b.hi.x + 1e-9);
            EXPECT_GE(p.y, b.lo.y - 1e-9);
            EXPECT_LE(p.y, b.hi.y + 1e-9);
            EXPECT_GE(p.z, b.lo.z - 1e-9);
            EXPECT_LE(p.z, b.hi.z + 1e-9);
        }
    }
}

TEST(SignedDistance, BoxesGapAndOverlap) {
    const Shape a = make_box(0, {0, 0, 0}, {1000, 1000, 1000});
    EXPECT_DOUBLE_EQ(signed_distance(a, make_box(1, {1100, 0, 0}, {1200, 100, 100})), 100.0);
    EXPECT_DOUBLE_EQ(signed_distance(a, make_box(1, {900, 0, 0}, {1200, 100, 100})), -100.0);
}

TEST(SignedDistance, CapsulesIncludeTheirRadii) {
    const Shape a = make_capsule(0, {0, 0, 0}, {1000, 0, 0}, 50);
    const Shape b = make_capsule(1, {500, -500, 200}, {500, 500, 200}, 50);
    EXPECT_NEAR(signed_distance(a, b), 100.0, 1e-9);
    const Shape c = make_capsule(1, {500, -500, 80}, {500, 500, 80}, 50);
    EXPECT_NEAR(signed_distance(a, c), -20.0, 1e-9);
}

// The reason vessels are cylinders and not capsules: a pipe passing 300 mm
// above a tank's flat roof must not be flagged, even though a capsule of the
// tank's radius would reach 1200 mm higher.
TEST(SignedDistance, CylinderHasFlatEnds) {
    const Shape tank = make_cylinder(0, {0, 0, 0}, {0, 0, 4000}, 1200);
    const Shape pipe = make_capsule(1, {-2000, 0, 4357.15}, {2000, 0, 4357.15}, 57.15);
    EXPECT_NEAR(signed_distance(tank, pipe), 300.0, 1e-3);
}

TEST(SignedDistance, PipeThroughColumnIsNegative) {
    const Shape column = make_box(0, {13850, 850, 0}, {14150, 1150, 5000});
    const Shape pipe = make_capsule(1, {14000, 3000, 3500}, {14000, 0, 3500}, 44.45);
    EXPECT_LT(signed_distance(column, pipe), -44.0);
    EXPECT_DOUBLE_EQ(signed_distance(column, pipe), signed_distance(pipe, column));
}

TEST(SignedDistance, CylinderAgainstBoxUsesGjk) {
    const Shape vessel = make_cylinder(0, {0, 0, 0}, {0, 0, 3000}, 1000);
    const Shape beam = make_box(1, {1500, -100, 1000}, {3000, 100, 1200});
    EXPECT_NEAR(signed_distance(vessel, beam), 500.0, 1e-3);
    const Shape clashing = make_box(1, {800, -100, 1000}, {3000, 100, 1200});
    EXPECT_LT(signed_distance(vessel, clashing), 0.0);
}
