cmake_minimum_required(VERSION 3.24)

project(PlantCore VERSION 0.1.0 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

option(PLANTCORE_BUILD_TESTS "Build the GoogleTest suite" ON)

# Every target writes to build/bin/<Config>, so the DLL sits next to the test
# executables and the .NET projects can pick it up from one known place.
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/lib)

function(plantcore_set_warnings target)
  if(MSVC)
    target_compile_options(${target} PRIVATE /W4 /WX /permissive- /utf-8)
  else()
    target_compile_options(${target} PRIVATE -Wall -Wextra -Wpedantic -Werror)
  endif()
endfunction()

# Geometry and clash detection as a plain C++ library. The tests link this
# directly so they can exercise internals the C API does not expose.
add_library(plantcore_static STATIC
  src/distance.cpp
  src/gjk.cpp
  src/shape.cpp
  src/bvh.cpp
  src/clash_scene.cpp
)
target_include_directories(plantcore_static PUBLIC ${CMAKE_CURRENT_SOURCE_DIR}/include)
set_target_properties(plantcore_static PROPERTIES POSITION_INDEPENDENT_CODE ON)
plantcore_set_warnings(plantcore_static)

# The DLL exports a flat C API only; it is the single surface .NET talks to.
add_library(plantcore SHARED src/c_api.cpp)
target_link_libraries(plantcore PRIVATE plantcore_static)
target_compile_definitions(plantcore PRIVATE
  PLANTCORE_BUILDING_DLL
  PLANTCORE_VERSION="${PROJECT_VERSION}"
)
target_include_directories(plantcore PUBLIC ${CMAKE_CURRENT_SOURCE_DIR}/include)
plantcore_set_warnings(plantcore)

if(PLANTCORE_BUILD_TESTS)
  enable_testing()
  add_subdirectory(tests)
endif()
