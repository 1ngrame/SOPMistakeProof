# Native YOLO asynchronous inference probe

This probe separates two questions:

1. Can the exported YOLO11n ONNX model run through a native CUDA runtime without Python.NET?
2. Can two C# tasks enter native inference at the same time without corrupting shared model state?

## Verified C# native-runtime probe

The project uses `Microsoft.ML.OnnxRuntime.Gpu.Windows` 1.22.1. Run:

```powershell
dotnet run -c Release -- best.onnx 50
```

`VERDICT=PASS actual_overlap=True` requires:

- two callers observed inside inference simultaneously;
- zero native inference failures;
- valid YOLO output shapes for every call.

This test uses deterministic `1x3x640x640` tensors to isolate runtime concurrency from camera decoding and image preprocessing.

## Optional C++ DLL

`cpp/YoloNative.cpp` exports a stable C ABI for C# P/Invoke. Build it after installing the Visual Studio C++ workload:

```powershell
cmake -S cpp -B cpp/build -A x64 `
  -DORT_ROOT="C:/Users/zhu/.nuget/packages/microsoft.ml.onnxruntime.gpu.windows/1.22.1"
cmake --build cpp/build --config Release
```

The caller must allocate independent input/output buffers for every outstanding `YoloRun` call and must join all calls before `YoloDestroy`.

The DLL accepts preprocessed BCHW float tensors. Camera BGR pointers still require resize, letterbox, BGR-to-RGB, normalization, and HWC-to-CHW conversion before inference.
