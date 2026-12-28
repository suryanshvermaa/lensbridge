set(OBS_SOURCE "${PROJECT_SOURCE_DIR}/.deps/obs" CACHE PATH "OBS 33.0.3 checkout")
if(NOT EXISTS "${OBS_SOURCE}/libobs/obs.h")
 message(FATAL_ERROR "Obtain OBS headers using scripts/build.ps1")
endif()
set(OBS_RELEASE_CANDIDATE 0)
set(OBS_BETA 0)
configure_file("${OBS_SOURCE}/libobs/obsconfig.h.in" obsconfig.h)
add_custom_command(OUTPUT "${CMAKE_CURRENT_BINARY_DIR}/obs.lib"
 COMMAND "${CMAKE_AR}" /machine:x64 "/def:${CMAKE_CURRENT_SOURCE_DIR}/obs.def" "/out:${CMAKE_CURRENT_BINARY_DIR}/obs.lib"
 DEPENDS obs.def VERBATIM)
add_library(lensbridge-obs MODULE src/plugin.cpp "${CMAKE_CURRENT_BINARY_DIR}/obs.lib")
target_include_directories(lensbridge-obs PRIVATE "${OBS_SOURCE}/libobs" "${CMAKE_CURRENT_BINARY_DIR}")
target_link_libraries(lensbridge-obs PRIVATE "${CMAKE_CURRENT_BINARY_DIR}/obs.lib")
set_target_properties(lensbridge-obs PROPERTIES RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}")
