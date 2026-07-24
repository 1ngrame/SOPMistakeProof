cmake_minimum_required(VERSION 3.24)
project(YoloNative LANGUAGES CXX)

if(NOT DEFINED ORT_ROOT)
    message(FATAL_ERROR "Set ORT_ROOT to the Microsoft.ML.OnnxRuntime.Gpu.Windows native package root.")
endif()

add_library(YoloNative SHARED YoloNative.cpp YoloNative.h)
target_compile_features(YoloNative PRIVATE cxx_std_17)
target_compile_definitions(YoloNative PRIVATE UNICODE _UNICODE WIN32_LEAN_AND_MEAN)
target_include_directories(
    YoloNative
    PRIVATE
    "${ORT_ROOT}/buildTransitive/native/include")
target_link_directories(
    YoloNative
    PRIVATE
    "${ORT_ROOT}/runtimes/win-x64/native")
target_link_libraries(YoloNative PRIVATE onnxruntime)

add_custom_command(
    TARGET YoloNative POST_BUILD
    COMMAND ${CMAKE_COMMAND} -E copy_if_different
        "${ORT_ROOT}/runtimes/win-x64/native/onnxruntime.dll"
        "$<TARGET_FILE_DIR:YoloNative>"
    COMMAND ${CMAKE_COMMAND} -E copy_if_different
        "${ORT_ROOT}/runtimes/win-x64/native/onnxruntime_providers_shared.dll"
        "$<TARGET_FILE_DIR:YoloNative>"
    COMMAND ${CMAKE_COMMAND} -E copy_if_different
        "${ORT_ROOT}/runtimes/win-x64/native/onnxruntime_providers_cuda.dll"
        "$<TARGET_FILE_DIR:YoloNative>")
