#include <gtest/gtest.h>

#include <algorithm>
#include <vector>

#include "plantcore/bvh.h"
#include "test_helpers.h"

using namespace plantcore;

namespace {

std::vector<std::uint32_t> query_sorted(const Bvh& bvh, const Aabb& region) {
    std::vector<std::uint32_t> hits;
    bvh.query(region, [&](std::uint32_t i) { hits.push_back(i); });
    std::sort(hits.begin(), hits.end());
    return hits;
}

}  // namespace

TEST(Bvh, EmptyInputHasNoNodes) {
    const Bvh bvh(std::vector<Aabb>{});
    EXPECT_EQ(bvh.node_count(), 0u);
    EXPECT_TRUE(query_sorted(bvh, {{-1, -1, -1}, {1, 1, 1}}).empty());
}

TEST(Bvh, SingleBox) {
    const std::vector<Aabb> boxes = {{{0, 0, 0}, {1, 1, 1}}};
    const Bvh bvh(boxes);
    EXPECT_EQ(query_sorted(bvh, {{0.5, 0.5, 0.5}, {2, 2, 2}}), std::vector<std::uint32_t>{0});
    EXPECT_TRUE(query_sorted(bvh, {{5, 5, 5}, {6, 6, 6}}).empty());
}

TEST(Bvh, IdenticalBoxesDoNotRecurseForever) {
    const std::vector<Aabb> boxes(1000, Aabb{{0, 0, 0}, {1, 1, 1}});
    const Bvh bvh(boxes);
    EXPECT_EQ(query_sorted(bvh, {{0, 0, 0}, {1, 1, 1}}).size(), 1000u);
}

TEST(Bvh, QueriesMatchBruteForce) {
    test_support::Random rng(42);
    std::vector<Aabb> boxes;
    for (int i = 0; i < 2000; ++i) boxes.push_back(rng.box(10000, 800));
    const Bvh bvh(boxes);
    EXPECT_LT(bvh.depth(), 40);

    for (int q = 0; q < 300; ++q) {
        const Aabb region = rng.box(10000, 3000);
        std::vector<std::uint32_t> expected;
        for (std::uint32_t i = 0; i < boxes.size(); ++i) {
            if (boxes[i].overlaps(region)) expected.push_back(i);
        }
        EXPECT_EQ(query_sorted(bvh, region), expected) << "query " << q;
    }
}
