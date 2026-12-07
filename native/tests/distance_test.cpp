#include <gtest/gtest.h>

#include <limits>

#include "plantcore/distance.h"
#include "test_helpers.h"

using namespace plantcore;

namespace {

const Aabb kUnitBox{{0, 0, 0}, {1, 1, 1}};

// Brute force: sample the segment densely. The true minimum lies within half
// a sample spacing of some sample, which bounds the expected error.
double sampled_segment_aabb(const Vec3& p0, const Vec3& p1, const Aabb& box, int samples) {
    double best = std::numeric_limits<double>::infinity();
    for (int i = 0; i <= samples; ++i) {
        const double t = static_cast<double>(i) / samples;
        best = std::min(best, distance_point_aabb(p0 + (p1 - p0) * t, box));
    }
    return best;
}

}  // namespace

TEST(PointAabb, InsideIsZero) { EXPECT_DOUBLE_EQ(distance_point_aabb({0.5, 0.5, 0.5}, kUnitBox), 0.0); }

TEST(PointAabb, FaceEdgeAndCorner) {
    EXPECT_DOUBLE_EQ(distance_point_aabb({0.5, 0.5, 3.0}, kUnitBox), 2.0);              // above a face
    EXPECT_DOUBLE_EQ(distance_point_aabb({4.0, 5.0, 0.5}, kUnitBox), 5.0);              // 3-4-5 from an edge
    EXPECT_DOUBLE_EQ(distance_point_aabb({-1.0, -1.0, -1.0}, kUnitBox), std::sqrt(3.0)); // corner
}

TEST(SegmentSegment, PerpendicularSkewLines) {
    EXPECT_NEAR(distance_segment_segment({-1, 0, 0}, {1, 0, 0}, {0, -1, 2}, {0, 1, 2}), 2.0, 1e-12);
}

TEST(SegmentSegment, ParallelOverlapping) {
    EXPECT_NEAR(distance_segment_segment({0, 0, 0}, {10, 0, 0}, {2, 3, 0}, {8, 3, 0}), 3.0, 1e-12);
}

TEST(SegmentSegment, CollinearWithGap) {
    EXPECT_NEAR(distance_segment_segment({0, 0, 0}, {1, 0, 0}, {3, 0, 0}, {5, 0, 0}), 2.0, 1e-12);
}

TEST(SegmentSegment, ClosestPointsAreEndPoints) {
    // The infinite lines cross, but the segments stop short of the crossing.
    EXPECT_NEAR(distance_segment_segment({0, 0, 0}, {1, 0, 0}, {3, -1, 0}, {3, 1, 0}), 2.0, 1e-12);
}

TEST(SegmentSegment, DegenerateSegmentsArePoints) {
    EXPECT_NEAR(distance_segment_segment({0, 0, 0}, {0, 0, 0}, {3, 4, 0}, {3, 4, 0}), 5.0, 1e-12);
    EXPECT_NEAR(distance_segment_segment({0, 0, 5}, {0, 0, 5}, {-1, 0, 0}, {1, 0, 0}), 5.0, 1e-12);
}

TEST(SegmentAabb, PassingAboveTheBox) {
    EXPECT_NEAR(distance_segment_aabb({-5, 0.5, 2}, {5, 0.5, 2}, kUnitBox), 1.0, 1e-9);
}

TEST(SegmentAabb, ThroughTheBoxIsZero) {
    EXPECT_DOUBLE_EQ(distance_segment_aabb({-5, 0.5, 0.5}, {5, 0.5, 0.5}, kUnitBox), 0.0);
}

TEST(SegmentAabb, NearestPointIsASegmentEnd) {
    EXPECT_NEAR(distance_segment_aabb({4, 0.5, 0.5}, {9, 0.5, 0.5}, kUnitBox), 3.0, 1e-9);
}

TEST(SegmentAabb, MatchesDenseSamplingOnRandomCases) {
    test_support::Random rng(1234);
    constexpr int kSamples = 20000;
    for (int i = 0; i < 500; ++i) {
        const Aabb box = rng.box(10.0, 6.0);
        const Vec3 p0 = rng.point(15.0);
        const Vec3 p1 = rng.point(15.0);
        const double exact = distance_segment_aabb(p0, p1, box);
        const double sampled = sampled_segment_aabb(p0, p1, box, kSamples);
        const double spacing = length(p1 - p0) / kSamples;
        EXPECT_LE(exact, sampled + 1e-9) << "case " << i;
        EXPECT_GE(exact, sampled - spacing) << "case " << i;
    }
}

TEST(AabbAabb, GapAndPenetration) {
    const Aabb a{{0, 0, 0}, {2, 2, 2}};
    EXPECT_DOUBLE_EQ(distance_aabb_aabb(a, {{5, 0, 0}, {6, 1, 1}}), 3.0);
    EXPECT_DOUBLE_EQ(distance_aabb_aabb(a, {{1, 1, 1}, {3, 3, 3}}), 0.0);
    EXPECT_DOUBLE_EQ(penetration_aabb_aabb(a, {{1.5, 0, 0}, {4, 2, 2}}), 0.5);
    EXPECT_DOUBLE_EQ(penetration_aabb_aabb(a, {{5, 0, 0}, {6, 1, 1}}), 0.0);
}
