#include <gtest/gtest.h>

#include "plantcore/distance.h"
#include "plantcore/gjk.h"
#include "plantcore/shape.h"
#include "test_helpers.h"

using namespace plantcore;

namespace {

auto support_of(const Shape& s) {
    return [&s](const Vec3& d) { return core_support(s, d); };
}

}  // namespace

// GJK only sees support mappings, so checking it against the closed-form
// distance functions on many random inputs is a strong correctness test.
TEST(Gjk, MatchesClosedFormSegmentSegment) {
    test_support::Random rng(7);
    for (int i = 0; i < 1000; ++i) {
        const Shape a = make_capsule(0, rng.point(50), rng.point(50), 1.0);
        const Shape b = make_capsule(1, rng.point(50), rng.point(50), 1.0);
        const double expected = distance_segment_segment(a.p0, a.p1, b.p0, b.p1);
        const GjkResult got = gjk_distance(support_of(a), support_of(b));
        EXPECT_NEAR(got.distance, expected, 1e-6) << "case " << i;
    }
}

TEST(Gjk, MatchesClosedFormSegmentBox) {
    test_support::Random rng(11);
    for (int i = 0; i < 1000; ++i) {
        const Aabb box = rng.box(20, 10);
        const Shape b = make_box(0, box.lo, box.hi);
        const Shape s = make_capsule(1, rng.point(30), rng.point(30), 1.0);
        const double expected = distance_segment_aabb(s.p0, s.p1, box);
        const GjkResult got = gjk_distance(support_of(s), support_of(b));
        EXPECT_NEAR(got.distance, expected, 1e-6) << "case " << i;
        EXPECT_EQ(got.intersecting, expected == 0.0) << "case " << i;
    }
}

TEST(Gjk, MatchesClosedFormPointCylinder) {
    test_support::Random rng(13);
    for (int i = 0; i < 1000; ++i) {
        const double r = rng.uniform(0.5, 5.0);
        const Shape cyl = make_cylinder(0, rng.point(20), rng.point(20), r);
        const Vec3 p = rng.point(40);
        const Shape point = make_capsule(1, p, p, 1.0);  // zero-length core = a point
        const double expected = test_support::distance_point_cylinder(p, cyl.p0, cyl.p1, r);
        const GjkResult got = gjk_distance(support_of(cyl), support_of(point));
        // Curved surfaces converge asymptotically; a micron is plenty for plant work in mm.
        EXPECT_NEAR(got.distance, expected, 1e-3) << "case " << i;
    }
}

TEST(Gjk, ReportsIntersectionForOverlappingShapes) {
    const Shape box = make_box(0, {0, 0, 0}, {10, 10, 10});
    const Shape cyl = make_cylinder(1, {5, 5, -5}, {5, 5, 5}, 2.0);
    const GjkResult got = gjk_distance(support_of(box), support_of(cyl));
    EXPECT_TRUE(got.intersecting);
    EXPECT_DOUBLE_EQ(got.distance, 0.0);
}

TEST(PenetrationEstimate, ExactForBoxes) {
    const Shape a = make_box(0, {0, 0, 0}, {10, 10, 10});
    const Shape b = make_box(1, {8, 2, 2}, {20, 4, 4});
    const Vec3 axes[] = {{1, 0, 0}, {0, 1, 0}, {0, 0, 1}};
    EXPECT_DOUBLE_EQ(penetration_estimate(support_of(a), support_of(b), axes), 2.0);
}
