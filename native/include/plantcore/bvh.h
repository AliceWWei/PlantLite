#pragma once

#include <cstdint>
#include <span>
#include <vector>

#include "plantcore/aabb.h"

namespace plantcore {

// Bounding volume hierarchy over a fixed set of boxes, built top-down with a
// binned surface-area heuristic (SAH). Queries return the indices of all
// boxes that overlap a region, in O(log n + k) for typical plant layouts.
class Bvh {
public:
    explicit Bvh(std::span<const Aabb> boxes);

    // Calls visit(index) for every input box that overlaps `region`.
    template <class Visit>
    void query(const Aabb& region, Visit&& visit) const;

    std::size_t node_count() const { return nodes_.size(); }
    int depth() const;

private:
    struct Node {
        Aabb bounds;
        std::uint32_t first = 0;  // leaf: first entry in indices_; inner: left child
        std::uint32_t count = 0;  // leaf: number of boxes; inner: 0
        bool leaf() const { return count > 0; }
    };

    void build(std::uint32_t node, std::uint32_t first, std::uint32_t count, int depth,
               std::span<const Aabb> boxes, const std::vector<Vec3>& centres);
    int depth_of(std::uint32_t node) const;

    std::vector<Node> nodes_;
    std::vector<std::uint32_t> indices_;
    std::vector<Aabb> leaf_boxes_;  // copy of the input boxes, indexed like the input
};

template <class Visit>
void Bvh::query(const Aabb& region, Visit&& visit) const {
    if (nodes_.empty()) return;
    std::uint32_t stack[64];
    int top = 0;
    stack[top++] = 0;
    while (top > 0) {
        const Node& node = nodes_[stack[--top]];
        if (!node.bounds.overlaps(region)) continue;
        if (node.leaf()) {
            for (std::uint32_t i = 0; i < node.count; ++i) {
                const std::uint32_t index = indices_[node.first + i];
                if (leaf_boxes_[index].overlaps(region)) visit(index);
            }
        } else {
            stack[top++] = node.first;
            stack[top++] = node.first + 1;
        }
    }
}

}  // namespace plantcore
