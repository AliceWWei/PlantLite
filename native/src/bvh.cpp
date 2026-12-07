#include "plantcore/bvh.h"

#include <algorithm>
#include <array>
#include <limits>
#include <numeric>

namespace plantcore {

namespace {

constexpr int kBinCount = 12;
constexpr std::uint32_t kMaxLeafSize = 4;
// The query stack holds at most one pending sibling per level, so the tree
// must stay shallower than that stack (64 entries). Beyond this depth the
// remaining boxes go into one larger leaf, which is slower but still correct.
constexpr int kMaxDepth = 48;

struct Bin {
    Aabb bounds;
    std::uint32_t count = 0;
};

}  // namespace

Bvh::Bvh(std::span<const Aabb> boxes) : leaf_boxes_(boxes.begin(), boxes.end()) {
    const auto n = static_cast<std::uint32_t>(boxes.size());
    if (n == 0) return;

    indices_.resize(n);
    std::iota(indices_.begin(), indices_.end(), 0u);

    std::vector<Vec3> centres(n);
    for (std::uint32_t i = 0; i < n; ++i) centres[i] = boxes[i].centre();

    nodes_.reserve(2 * static_cast<std::size_t>(n));
    nodes_.emplace_back();
    build(0, 0, n, 1, boxes, centres);
}

void Bvh::build(std::uint32_t node_index, std::uint32_t first, std::uint32_t count, int depth,
                std::span<const Aabb> boxes, const std::vector<Vec3>& centres) {
    Aabb bounds;
    Aabb centre_bounds;
    for (std::uint32_t i = first; i < first + count; ++i) {
        bounds.expand(boxes[indices_[i]]);
        centre_bounds.expand(centres[indices_[i]]);
    }
    nodes_[node_index].bounds = bounds;

    const auto make_leaf = [&] {
        nodes_[node_index].first = first;
        nodes_[node_index].count = count;
    };
    if (count <= kMaxLeafSize || depth >= kMaxDepth) {
        make_leaf();
        return;
    }

    // Split along the axis where the box centres are most spread out.
    const Vec3 extent = centre_bounds.hi - centre_bounds.lo;
    int axis = 0;
    if (extent.y > extent[axis]) axis = 1;
    if (extent.z > extent[axis]) axis = 2;
    const double axis_min = centre_bounds.lo[axis];
    const double axis_extent = extent[axis];
    if (axis_extent <= 0.0) {
        make_leaf();  // all centres coincide; nothing can separate them
        return;
    }

    const auto bin_of = [&](std::uint32_t box_index) {
        const double t = (centres[box_index][axis] - axis_min) / axis_extent;
        return std::min(static_cast<int>(t * kBinCount), kBinCount - 1);
    };

    std::array<Bin, kBinCount> bins{};
    for (std::uint32_t i = first; i < first + count; ++i) {
        Bin& bin = bins[static_cast<std::size_t>(bin_of(indices_[i]))];
        bin.bounds.expand(boxes[indices_[i]]);
        ++bin.count;
    }

    // Sweep from both ends to get the cost of every split plane in O(bins).
    std::array<double, kBinCount - 1> left_cost{};
    Aabb running;
    std::uint32_t running_count = 0;
    for (int i = 0; i < kBinCount - 1; ++i) {
        running.expand(bins[static_cast<std::size_t>(i)].bounds);
        running_count += bins[static_cast<std::size_t>(i)].count;
        left_cost[static_cast<std::size_t>(i)] = running.surface_area() * running_count;
    }
    double best_cost = std::numeric_limits<double>::infinity();
    int best_split = -1;
    running = Aabb{};
    running_count = 0;
    for (int i = kBinCount - 1; i > 0; --i) {
        running.expand(bins[static_cast<std::size_t>(i)].bounds);
        running_count += bins[static_cast<std::size_t>(i)].count;
        const double cost = left_cost[static_cast<std::size_t>(i - 1)] + running.surface_area() * running_count;
        if (cost < best_cost) {
            best_cost = cost;
            best_split = i - 1;
        }
    }

    const auto begin = indices_.begin() + first;
    const auto end = begin + count;
    auto middle = std::partition(begin, end, [&](std::uint32_t idx) { return bin_of(idx) <= best_split; });
    auto left_count = static_cast<std::uint32_t>(middle - begin);

    // Fall back to a median split if SAH put everything on one side.
    if (left_count == 0 || left_count == count) {
        left_count = count / 2;
        middle = begin + left_count;
        std::nth_element(begin, middle, end, [&](std::uint32_t l, std::uint32_t r) {
            return centres[l][axis] < centres[r][axis];
        });
    }

    const auto left = static_cast<std::uint32_t>(nodes_.size());
    nodes_.emplace_back();
    nodes_.emplace_back();
    nodes_[node_index].first = left;
    nodes_[node_index].count = 0;

    build(left, first, left_count, depth + 1, boxes, centres);
    build(left + 1, first + left_count, count - left_count, depth + 1, boxes, centres);
}

int Bvh::depth() const { return nodes_.empty() ? 0 : depth_of(0); }

int Bvh::depth_of(std::uint32_t node) const {
    const Node& n = nodes_[node];
    if (n.leaf()) return 1;
    return 1 + std::max(depth_of(n.first), depth_of(n.first + 1));
}

}  // namespace plantcore
