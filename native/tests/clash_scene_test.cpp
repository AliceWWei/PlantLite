#include <gtest/gtest.h>

#include <limits>
#include <stdexcept>

#include "plantcore/clash_scene.h"
#include "test_helpers.h"

using namespace plantcore;

TEST(ClashScene, CrossingPipesClash) {
    ClashScene scene;
    scene.add_capsule(1, {0, 0, 0}, {2000, 0, 0}, 57.15);
    scene.add_capsule(2, {1000, -1000, 50}, {1000, 1000, 50}, 57.15);
    const auto clashes = scene.detect(0.0);
    ASSERT_EQ(clashes.size(), 1u);
    EXPECT_EQ(clashes[0].a, 0u);
    EXPECT_EQ(clashes[0].b, 1u);
    EXPECT_NEAR(clashes[0].distance, 50.0 - 2 * 57.15, 1e-9);
}

TEST(ClashScene, ClearanceTurnsNearMissesIntoClashes) {
    ClashScene scene;
    scene.add_capsule(1, {0, 0, 0}, {2000, 0, 0}, 50);
    scene.add_capsule(2, {0, 130, 0}, {2000, 130, 0}, 50);  // 30 mm gap
    EXPECT_TRUE(scene.detect(0.0).empty());
    EXPECT_TRUE(scene.detect(25.0).empty());
    const auto clashes = scene.detect(50.0);
    ASSERT_EQ(clashes.size(), 1u);
    EXPECT_NEAR(clashes[0].distance, 30.0, 1e-9);
}

TEST(ClashScene, TouchingIsNotAClash) {
    ClashScene scene;
    scene.add_box(1, {0, 0, 0}, {1000, 1000, 200});            // support beam
    scene.add_capsule(2, {0, 500, 250}, {1000, 500, 250}, 50);  // pipe resting on it
    EXPECT_TRUE(scene.detect(0.0).empty());
}

TEST(ClashScene, ShapesOfTheSameOwnerAreSkipped) {
    ClashScene scene;
    // Two runs of one pipe meeting at a bend overlap by construction.
    scene.add_capsule(1, {0, 0, 0}, {1000, 0, 0}, 50);
    scene.add_capsule(1, {1000, 0, 0}, {1000, 1000, 0}, 50);
    EXPECT_TRUE(scene.detect(0.0).empty());
}

TEST(ClashScene, IgnoredOwnerPairsAreSkipped) {
    ClashScene scene;
    scene.add_cylinder(10, {0, 0, 0}, {0, 0, 4000}, 1200);    // tank
    scene.add_capsule(20, {1200, 0, 500}, {2000, 0, 500}, 57);  // pipe from its nozzle
    EXPECT_EQ(scene.detect(0.0).size(), 1u);
    scene.ignore_owner_pair(20, 10);
    EXPECT_TRUE(scene.detect(0.0).empty());
}

TEST(ClashScene, RejectsInvalidClearance) {
    ClashScene scene;
    EXPECT_THROW(scene.detect(-1.0), std::invalid_argument);
    EXPECT_THROW(scene.detect(std::numeric_limits<double>::infinity()), std::invalid_argument);
}

// The BVH must find exactly what testing every pair finds.
TEST(ClashScene, BvhMatchesBruteForceOnRandomPlant) {
    test_support::Random rng(2024);
    ClashScene scene;
    for (int owner = 0; owner < 600; ++owner) {
        const Vec3 p = rng.point(20000);
        switch (owner % 3) {
            case 0: {
                const Aabb b = rng.box(20000, 1500);
                scene.add_box(owner, b.lo, b.hi);
                break;
            }
            case 1:
                scene.add_cylinder(owner, p, p + rng.point(2000), rng.uniform(100, 800));
                break;
            default:
                scene.add_capsule(owner, p, p + rng.point(3000), rng.uniform(15, 160));
                break;
        }
        if (owner % 50 == 0 && owner > 0) scene.ignore_owner_pair(owner, owner - 1);
    }

    for (double clearance : {0.0, 50.0, 250.0}) {
        const auto fast = scene.detect(clearance);
        const auto reference = scene.detect_brute_force(clearance);
        ASSERT_EQ(fast.size(), reference.size()) << "clearance " << clearance;
        for (std::size_t i = 0; i < fast.size(); ++i) {
            EXPECT_EQ(fast[i].a, reference[i].a);
            EXPECT_EQ(fast[i].b, reference[i].b);
            EXPECT_DOUBLE_EQ(fast[i].distance, reference[i].distance);
        }
        EXPECT_FALSE(fast.empty()) << "the random scene should contain some clashes";
    }
}
