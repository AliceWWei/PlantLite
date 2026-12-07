#include "plantcore/plantcore_c.h"

#include <algorithm>
#include <exception>
#include <initializer_list>
#include <string>
#include <vector>

#include "plantcore/clash_scene.h"

#ifndef PLANTCORE_VERSION
#define PLANTCORE_VERSION "0.0.0"
#endif

struct plc_scene {
    plantcore::ClashScene scene;
    std::vector<plantcore::ClashPair> last_result;
};

namespace {

thread_local std::string g_last_error;

void set_error(const char* message) { g_last_error = message; }

plantcore::Vec3 to_vec(const double* p) { return {p[0], p[1], p[2]}; }

// C++ exceptions must never cross the C boundary: convert them to -1 plus a
// message the caller can fetch with plc_last_error().
template <class Body>
int32_t guarded(Body&& body) noexcept {
    try {
        g_last_error.clear();
        return body();
    } catch (const std::exception& e) {
        set_error(e.what());
    } catch (...) {
        set_error("unknown error");
    }
    return -1;
}

bool check_args(const plc_scene* scene, std::initializer_list<const double*> points) {
    if (scene == nullptr) {
        set_error("scene is null");
        return false;
    }
    for (const double* p : points) {
        if (p == nullptr) {
            set_error("point pointer is null");
            return false;
        }
    }
    return true;
}

}  // namespace

extern "C" {

const char* plc_version(void) { return PLANTCORE_VERSION; }

const char* plc_last_error(void) { return g_last_error.c_str(); }

plc_scene* plc_scene_create(void) {
    try {
        return new plc_scene();
    } catch (...) {
        set_error("out of memory");
        return nullptr;
    }
}

void plc_scene_destroy(plc_scene* scene) { delete scene; }

int32_t plc_scene_add_box(plc_scene* scene, int32_t owner, const double* min, const double* max) {
    if (!check_args(scene, {min, max})) return -1;
    return guarded([&] { return static_cast<int32_t>(scene->scene.add_box(owner, to_vec(min), to_vec(max))); });
}

int32_t plc_scene_add_cylinder(plc_scene* scene, int32_t owner, const double* p0, const double* p1, double radius) {
    if (!check_args(scene, {p0, p1})) return -1;
    return guarded(
        [&] { return static_cast<int32_t>(scene->scene.add_cylinder(owner, to_vec(p0), to_vec(p1), radius)); });
}

int32_t plc_scene_add_capsule(plc_scene* scene, int32_t owner, const double* p0, const double* p1, double radius) {
    if (!check_args(scene, {p0, p1})) return -1;
    return guarded(
        [&] { return static_cast<int32_t>(scene->scene.add_capsule(owner, to_vec(p0), to_vec(p1), radius)); });
}

int32_t plc_scene_ignore_pair(plc_scene* scene, int32_t owner_a, int32_t owner_b) {
    if (!check_args(scene, {})) return -1;
    return guarded([&] {
        scene->scene.ignore_owner_pair(owner_a, owner_b);
        return int32_t{0};
    });
}

int32_t plc_scene_detect(plc_scene* scene, double clearance) {
    if (!check_args(scene, {})) return -1;
    return guarded([&] {
        scene->last_result = scene->scene.detect(clearance);
        return static_cast<int32_t>(scene->last_result.size());
    });
}

int32_t plc_scene_copy_clashes(const plc_scene* scene, plc_clash* out, int32_t capacity) {
    if (!check_args(scene, {})) return -1;
    if (capacity < 0 || (capacity > 0 && out == nullptr)) {
        set_error("output buffer is null or capacity is negative");
        return -1;
    }
    const auto count = std::min(static_cast<std::size_t>(capacity), scene->last_result.size());
    for (std::size_t i = 0; i < count; ++i) {
        const auto& c = scene->last_result[i];
        out[i] = plc_clash{c.a, c.b, c.distance};
    }
    return static_cast<int32_t>(count);
}

}  // extern "C"
