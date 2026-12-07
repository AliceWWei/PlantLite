#pragma once

#include <cstdint>
#include <unordered_set>
#include <vector>

#include "plantcore/shape.h"

namespace plantcore {

struct ClashPair {
    std::uint32_t a = 0;  // shape indices, a < b
    std::uint32_t b = 0;
    double distance = 0.0;  // signed: negative = overlap, positive = inside clearance
    bool operator==(const ClashPair&) const = default;
};

// Shapes closer than this (mm) count as touching rather than clashing, so a
// pipe resting on a support or a vessel standing on a slab is not reported.
inline constexpr double kContactTolerance = 1e-6;

// A set of shapes to check against each other. Shapes are referred to by the
// index returned when they were added.
class ClashScene {
public:
    std::uint32_t add(const Shape& shape);
    std::uint32_t add_box(std::int32_t owner, const Vec3& lo, const Vec3& hi);
    std::uint32_t add_cylinder(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius);
    std::uint32_t add_capsule(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius);

    // Never report clashes between shapes of these two owners, e.g. a pipe and
    // the equipment whose nozzle it is connected to.
    void ignore_owner_pair(std::int32_t a, std::int32_t b);

    // Every pair of shapes whose signed distance is less than `clearance`
    // (mm, >= 0), sorted by (a, b). Uses a BVH broad phase.
    std::vector<ClashPair> detect(double clearance) const;

    // Same result by testing every pair; the reference for tests.
    std::vector<ClashPair> detect_brute_force(double clearance) const;

    std::size_t size() const { return shapes_.size(); }
    const Shape& shape(std::uint32_t index) const { return shapes_.at(index); }

private:
    bool should_test(const Shape& a, const Shape& b) const;
    static void validate_clearance(double clearance);

    std::vector<Shape> shapes_;
    std::unordered_set<std::uint64_t> ignored_pairs_;
};

}  // namespace plantcore
