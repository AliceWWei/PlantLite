include(FetchContent)

FetchContent_Declare(
  googletest
  URL https://github.com/google/googletest/archive/refs/tags/v1.17.0.zip
  DOWNLOAD_EXTRACT_TIMESTAMP TRUE
)
# Match the MSVC runtime used by the rest of the build.
set(gtest_force_shared_crt ON CACHE BOOL "" FORCE)
set(BUILD_GMOCK OFF CACHE BOOL "" FORCE)
set(INSTALL_GTEST OFF CACHE BOOL "" FORCE)
FetchContent_MakeAvailable(googletest)

add_executable(plantcore_tests
  test_helpers.h
  distance_test.cpp
  gjk_test.cpp
  shape_test.cpp
  bvh_test.cpp
  clash_scene_test.cpp
  c_api_test.cpp
)
target_link_libraries(plantcore_tests PRIVATE plantcore_static plantcore GTest::gtest_main)
if(MSVC)
  target_compile_options(plantcore_tests PRIVATE /W4 /utf-8)
endif()

include(GoogleTest)
gtest_discover_tests(plantcore_tests DISCOVERY_MODE PRE_TEST)
