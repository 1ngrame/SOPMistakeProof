#pragma once

#include <cstddef>

#ifdef YOLONATIVE_EXPORTS
#define YOLO_API extern "C" __declspec(dllexport)
#else
#define YOLO_API extern "C" __declspec(dllimport)
#endif

/// Creates one CUDA ONNX Runtime session and returns an opaque native handle.
YOLO_API int __cdecl YoloCreate(const wchar_t* model_path, int device_id, void** handle);

/// Runs a BCHW float tensor through YOLO and copies the raw output tensor to caller-owned memory.
YOLO_API int __cdecl YoloRun(
    void* handle,
    const float* input,
    int batch,
    float* output,
    std::size_t output_capacity,
    std::size_t* output_count,
    double* elapsed_ms);

/// Releases the native inference session after all outstanding calls have completed.
YOLO_API void __cdecl YoloDestroy(void* handle);

/// Returns the most recent error for the calling native thread.
YOLO_API const wchar_t* __cdecl YoloGetLastError();
