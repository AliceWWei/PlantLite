# Clash detection

Code: `native/include/plantcore/` and `native/src/`. Tests: `native/tests/`.

## 1. Shapes

Plant geometry is reduced to three convex solids:

| Shape | Used for | Why |
|---|---|---|
| Axis-aligned **box** | Equipment skids, steel members | Plant steel is overwhelmingly orthogonal; box–box distance is exact and cheap |
| Flat-ended **cylinder** | Vessels, columns, exchanger shells | A vessel's roof is flat to a pipe passing over it |
| **Capsule** (segment + radius) | Straight pipe runs | Consecutive runs of a pipe meet with rounded ends, which is close to the elbow between them |

Why not model vessels as capsules too? A capsule of a 2.4 m tank reaches 1.2 m above the roof, so a pipe passing
300 mm over the tank would be flagged. The test `SignedDistance.CylinderHasFlatEnds` pins this down.

Each shape carries an **owner** id (the plant element). Shapes with the same owner are never compared, because
the runs of one pipe touch at every bend by construction.

## 2. Signed distance

`signed_distance(a, b)` returns the gap between two shapes, zero when touching, and a negative penetration depth
when they overlap. Each pairing uses the most exact method available:

| Pair | Method |
|---|---|
| box–box | Closed form: per-axis gaps; overlap depth = smallest per-axis overlap |
| capsule–capsule | Closed-form segment–segment distance (Ericson, *Real-Time Collision Detection* §5.1.9) minus both radii |
| capsule–box | Segment–box distance minus the radius |
| anything with a cylinder | GJK on the two convex cores, minus capsule radii |

**Segment–box distance.** The distance from a point moving along a segment to a convex set is a convex function of
the segment parameter *t*. A golden-section search on [0, 1] therefore finds the global minimum; 80 iterations
narrow it beyond double precision, and both end points are checked explicitly.

**GJK** (Gilbert–Johnson–Keerthi) finds the distance between two convex shapes using only their *support
functions*: `support(d)` returns the point of the shape furthest along direction `d`. It iterates on a simplex
(point, segment, triangle, tetrahedron) inside the Minkowski difference A − B, moving towards the origin; the
closest point of that difference to the origin gives the distance, and an enclosing tetrahedron means the shapes
intersect. Here the support functions are three lines each (box, segment, cylinder), so one algorithm handles every
pairing. The simplex sub-routines follow Ericson §5.1.5. For curved shapes GJK converges asymptotically; it stops
when the lower bound `v·w` and the estimate `|v|²` agree to 1e-12 relative, or when it stops improving.

**Penetration depth.** GJK says *that* two shapes overlap, not by how much. The depth is estimated with the
separating-axis idea: project both shapes on a set of candidate axes (world axes, cylinder axes, their cross
products, the centre-to-centre direction) and take the smallest overlap. The true depth is the minimum over all
directions, so this is an upper bound; it is exact for box–box and good enough to rank clashes.

**Touching is not clashing.** A pair is reported only if `distance < clearance − 1e-6 mm`. A pipe resting on a beam
(distance exactly 0) is therefore not a hard clash.

## 3. Broad phase: BVH

Testing every pair is O(n²). A bounding volume hierarchy over the shapes' bounding boxes makes it about
O(n log n): for each shape, query the tree with its box inflated by the clearance, and test only what overlaps
(and only pairs with `j > i`).

The tree is built top-down with a **binned surface-area heuristic** (SAH): along the axis where the box centres are
most spread, put centres into 12 bins, sweep from both ends to cost every split plane as
`area(left) × count(left) + area(right) × count(right)`, and take the cheapest. Degenerate cases fall back to a
median split, leaves hold up to 4 boxes, and depth is capped so the fixed query stack cannot overflow.

## 4. Excluding connected items

A pipe connected to a nozzle starts on the vessel's surface, so its capsule end overlaps the vessel. `ClashModel`
lists each pipe and the equipment at both ends as an ignored owner pair, and the scene skips those pairs. (A
production tool would exclude only the shapes at the connection, so that a pipe passing back through its own
vessel is still caught.)

## 5. How it is tested

The narrow-phase code is checked against independent references rather than hand-picked expected values alone:

- segment–box distance against dense sampling of the segment (500 random cases, bounded by the sample spacing);
- GJK against the closed-form segment–segment and segment–box distances and a closed-form point–cylinder
  distance (1,000 random cases each);
- the BVH against brute-force overlap tests (2,000 boxes, 300 random queries);
- the whole scene against `detect_brute_force` on a random plant of 600 mixed shapes at three clearances,
  comparing pairs and distances exactly.

Random tests use fixed seeds, so a failure is reproducible.
