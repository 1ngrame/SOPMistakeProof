#define YOLONATIVE_EXPORTS
#include "YoloNative.h"

#include <algorithm>
#include <array>
#include <chrono>
#include <cstring>
#include <memory>
#include <mutex>
#include <onnxruntime_cxx_api.h>
#include <string>
#include <vector>
#include <Windows.h>

namespace
{
    constexpr int InputChannels = 3;
    constexpr int InputHeight = 640;
    constexpr int InputWidth = 640;
    thread_local std::wstring last_error;

    struct YoloContext
    {
        Ort::Env environment{ORT_LOGGING_LEVEL_WARNING, "YoloNative"};
        Ort::SessionOptions options;
        std::unique_ptr<Ort::Session> session;
        std::string input_name;
        std::string output_name;
        std::mutex lifecycle_mutex;
        bool closing = false;
    };

    /// Stores a thread-local diagnostic message and returns the supplied native error code.
    int Fail(int code, const std::wstring& message)
    {
        last_error = message;
        return code;
    }

    /// Converts a UTF-8 ONNX Runtime exception message to a Windows wide string for the C ABI.
    std::wstring ToWide(const char* text)
    {
        if (text == nullptr)
        {
            return L"Unknown native inference error.";
        }

        int length = MultiByteToWideChar(CP_UTF8, 0, text, -1, nullptr, 0);
        if (length <= 0)
        {
            return L"Unable to convert the native error message.";
        }

        std::wstring converted(static_cast<std::size_t>(length - 1), L'\0');
        MultiByteToWideChar(CP_UTF8, 0, text, -1, converted.data(), length);
        return converted;
    }
}

/// Creates one CUDA ONNX Runtime session and caches the model input and output names.
int __cdecl YoloCreate(const wchar_t* model_path, int device_id, void** handle)
{
    if (model_path == nullptr || handle == nullptr)
    {
        return Fail(1, L"model_path and handle are required.");
    }

    try
    {
        std::unique_ptr<YoloContext> context = std::make_unique<YoloContext>();
        OrtCUDAProviderOptions cuda_options{};
        cuda_options.device_id = device_id;
        context->options.AppendExecutionProvider_CUDA(cuda_options);
        context->options.SetGraphOptimizationLevel(GraphOptimizationLevel::ORT_ENABLE_ALL);
        context->options.SetExecutionMode(ExecutionMode::ORT_SEQUENTIAL);
        context->session = std::make_unique<Ort::Session>(
            context->environment,
            model_path,
            context->options);

        Ort::AllocatorWithDefaultOptions allocator;
        auto input_name = context->session->GetInputNameAllocated(0, allocator);
        auto output_name = context->session->GetOutputNameAllocated(0, allocator);
        context->input_name = input_name.get();
        context->output_name = output_name.get();
        *handle = context.release();
        last_error.clear();
        return 0;
    }
    catch (const Ort::Exception& error)
    {
        return Fail(2, ToWide(error.what()));
    }
    catch (const std::exception& error)
    {
        return Fail(3, ToWide(error.what()));
    }
}

/// Executes a thread-safe ONNX Runtime Run call with caller-owned input and output buffers.
int __cdecl YoloRun(
    void* handle,
    const float* input,
    int batch,
    float* output,
    std::size_t output_capacity,
    std::size_t* output_count,
    double* elapsed_ms)
{
    if (handle == nullptr || input == nullptr || output_count == nullptr || elapsed_ms == nullptr || batch <= 0)
    {
        return Fail(10, L"Invalid inference arguments.");
    }

    YoloContext* context = static_cast<YoloContext*>(handle);
    {
        std::lock_guard<std::mutex> guard(context->lifecycle_mutex);
        if (context->closing)
        {
            return Fail(11, L"The native YOLO context is closing.");
        }
    }

    try
    {
        std::array<int64_t, 4> input_shape{
            static_cast<int64_t>(batch),
            InputChannels,
            InputHeight,
            InputWidth};
        std::size_t input_count =
            static_cast<std::size_t>(batch) * InputChannels * InputHeight * InputWidth;
        Ort::MemoryInfo memory_info = Ort::MemoryInfo::CreateCpu(
            OrtAllocatorType::OrtArenaAllocator,
            OrtMemType::OrtMemTypeDefault);
        Ort::Value input_tensor = Ort::Value::CreateTensor<float>(
            memory_info,
            const_cast<float*>(input),
            input_count,
            input_shape.data(),
            input_shape.size());

        const char* input_names[] = {context->input_name.c_str()};
        const char* output_names[] = {context->output_name.c_str()};
        auto started = std::chrono::steady_clock::now();
        std::vector<Ort::Value> outputs = context->session->Run(
            Ort::RunOptions{nullptr},
            input_names,
            &input_tensor,
            1,
            output_names,
            1);
        auto completed = std::chrono::steady_clock::now();

        Ort::TensorTypeAndShapeInfo shape_info = outputs[0].GetTensorTypeAndShapeInfo();
        std::size_t required_count = shape_info.GetElementCount();
        *output_count = required_count;
        *elapsed_ms = std::chrono::duration<double, std::milli>(completed - started).count();
        if (output == nullptr || output_capacity < required_count)
        {
            return Fail(12, L"The output buffer is smaller than the model output tensor.");
        }

        const float* output_data = outputs[0].GetTensorData<float>();
        std::memcpy(output, output_data, required_count * sizeof(float));
        last_error.clear();
        return 0;
    }
    catch (const Ort::Exception& error)
    {
        return Fail(13, ToWide(error.what()));
    }
    catch (const std::exception& error)
    {
        return Fail(14, ToWide(error.what()));
    }
}

/// Marks the context as closing and destroys it after the caller has joined all inference tasks.
void __cdecl YoloDestroy(void* handle)
{
    if (handle == nullptr)
    {
        return;
    }

    YoloContext* context = static_cast<YoloContext*>(handle);
    {
        std::lock_guard<std::mutex> guard(context->lifecycle_mutex);
        context->closing = true;
    }
    delete context;
}

/// Returns the current native thread's last diagnostic without transferring ownership to C#.
const wchar_t* __cdecl YoloGetLastError()
{
    return last_error.c_str();
}
