#include <gtest/gtest.h>

#include <memory>
#include <string>
#include <vector>

#include "plantcore/plantcore_c.h"

namespace {

struct SceneDeleter {
    void operator()(plc_scene* s) const { plc_scene_destroy(s); }
};
using ScenePtr = std::unique_ptr<plc_scene, SceneDeleter>;

}  // namespace

TEST(CApi, ReportsVersion) { EXPECT_STRNE(plc_version(), ""); }

TEST(CApi, DetectsAndCopiesClashes) {
    ScenePtr scene(plc_scene_create());
    ASSERT_NE(scene, nullptr);

    const double col_min[] = {13850, 850, 0}, col_max[] = {14150, 1150, 5000};
    const double a[] = {14000, 3000, 3500}, b[] = {14000, 0, 3500};
    EXPECT_EQ(plc_scene_add_box(scene.get(), 1, col_min, col_max), 0);
    EXPECT_EQ(plc_scene_add_capsule(scene.get(), 2, a, b, 44.45), 1);

    ASSERT_EQ(plc_scene_detect(scene.get(), 0.0), 1);
    std::vector<plc_clash> out(4);
    ASSERT_EQ(plc_scene_copy_clashes(scene.get(), out.data(), static_cast<int32_t>(out.size())), 1);
    EXPECT_EQ(out[0].shape_a, 0u);
    EXPECT_EQ(out[0].shape_b, 1u);
    EXPECT_LT(out[0].distance, 0.0);
}

TEST(CApi, InvalidInputReturnsMinusOneWithMessage) {
    ScenePtr scene(plc_scene_create());
    const double p0[] = {0, 0, 0}, p1[] = {0, 0, 1000};
    EXPECT_EQ(plc_scene_add_cylinder(scene.get(), 1, p0, p1, -5.0), -1);
    EXPECT_NE(std::string(plc_last_error()).find("radius"), std::string::npos);

    EXPECT_EQ(plc_scene_detect(scene.get(), -1.0), -1);
    EXPECT_EQ(plc_scene_detect(nullptr, 0.0), -1);
    EXPECT_EQ(plc_scene_add_box(scene.get(), 1, nullptr, p1), -1);
    EXPECT_EQ(plc_scene_copy_clashes(scene.get(), nullptr, 3), -1);
}

TEST(CApi, SuccessClearsThePreviousError) {
    ScenePtr scene(plc_scene_create());
    EXPECT_EQ(plc_scene_detect(scene.get(), -1.0), -1);
    EXPECT_EQ(plc_scene_detect(scene.get(), 0.0), 0);
    EXPECT_STREQ(plc_last_error(), "");
}
