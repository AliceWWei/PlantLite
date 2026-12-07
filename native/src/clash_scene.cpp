#include "plantcore/clash_scene.h"

#include <algorithm>
#include <cmath>
#include <limits>
#include <stdexcept>

#include "plantcore/bvh.h"

namespace plantcore {

namespace {

std::uint64_t pair_key(std::int32_t a, std::int32_t b) {
    if (a > b) std::swap(a, b);
    return (static_cast<std::uint64_t>(static_cast<std::uint32_t>(a)) << 32) |
           static_cast<std::uint32_t>(b);
}

bool is_clash(double distance, double clearance) { return distance < clearance - kContactTolerance; }

}  // namespace

std::uint32_t ClashScene::add(const Shape& shape) {
    if (shapes_.size() >= std::numeric_limits<std::int32_t>::max()) {
        throw std::length_error("too many shapes");
    }
    shapes_.push_back(shape);
    return static_cast<std::uint32_t>(shapes_.size() - 1);
}

std::uint32_t ClashScene::add_box(std::int32_t owner, const Vec3& lo, const Vec3& hi) {
    return add(make_box(owner, lo, hi));
}

std::uint32_t ClashScene::add_cylinder(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius) {
    return add(make_cylinder(owner, p0, p1, radius));
}

std::uint32_t ClashScene::add_capsule(std::int32_t owner, const Vec3& p0, const Vec3& p1, double radius) {
    return add(make_capsule(owner, p0, p1, radius));
}

void ClashScene::ignore_owner_pair(std::int32_t a, std::int32_t b) { ignored_pairs_.insert(pair_key(a, b)); }

bool ClashScene::should_test(const Shape& a, const Shape& b) const {
    if (a.owner == b.owner) return false;
    return !ignored_pairs_.contains(pair_key(a.owner, b.owner));
}

void ClashScene::validate_clearance(double clearance) {
    if (!std::isfinite(clearance) || clearance < 0.0) {
        throw std::invalid_argument("clearance must be a finite, non-negative distance");
    }
}

std::vector<ClashPair> ClashScene::detect(double clearance) const {
    validate_clearance(clearance);

    std::vector<Aabb> bounds;
    bounds.reserve(shapes_.size());
    for (const Shape& s : shapes_) bounds.push_back(s.bounds());
    const Bvh bvh(bounds);

    std::vector<ClashPair> clashes;
    for (std::uint32_t i = 0; i < shapes_.size(); ++i) {
        // Anything within `clearance` of shape i overlaps its inflated bounds.
        bvh.query(bounds[i].inflated(clearance), [&](std::uint32_t j) {
            if (j <= i || !should_test(shapes_[i], shapes_[j])) return;
            const double d = signed_distance(shapes_[i], shapes_[j]);
            if (is_clash(d, clearance)) clashes.push_back({i, j, d});
        });
    }
    std::sort(clashes.begin(), clashes.end(),
              [](const ClashPair& l, const ClashPair& r) { return l.a != r.a ? l.a < r.a : l.b < r.b; });
    return clashes;
}

std::vector<ClashPair> ClashScene::detect_brute_force(double clearance) const {
    validate_clearance(clearance);
    std::vector<ClashPair> clashes;
    for (std::uint32_t i = 0; i < shapes_.size(); ++i) {
        for (std::uint32_t j = i + 1; j < shapes_.size(); ++j) {
            if (!should_test(shapes_[i], shapes_[j])) continue;
            const double d = signed_distance(shapes_[i], shapes_[j]);
            if (is_clash(d, clearance)) clashes.push_back({i, j, d});
        }
    }
    return clashes;
}

}  // namespace plantcore
