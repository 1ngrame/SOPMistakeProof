using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

internal static class Program
{
    /// <summary>
    /// Loads the exported YOLO ONNX model and compares serial calls with two synchronized asynchronous callers.
    /// </summary>
    private static int Main(string[] args)
    {
        string modelPath = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(AppContext.BaseDirectory, "best.onnx");
        int rounds = args.Length > 1 ? int.Parse(args[1]) : 50;
        if (!File.Exists(modelPath))
        {
            Console.Error.WriteLine($"Model not found: {modelPath}");
            return 2;
        }

        using SessionOptions options = CreateCudaOptions();
        using InferenceSession session = new InferenceSession(modelPath, options);
        string inputName = session.InputMetadata.Keys.Single();
        Console.WriteLine($"MODEL={modelPath}");
        Console.WriteLine($"INPUT={inputName}");

        WarmUp(session, inputName, 5);
        ProbeResult serial = RunSerialProbe(session, inputName, rounds * 2);
        ProbeResult concurrent = RunConcurrentProbe(session, inputName, rounds);
        PrintResult("SERIAL", serial);
        PrintResult("CONCURRENT_2", concurrent);

        bool passed = concurrent.Failures == 0 && concurrent.MaxActiveCalls >= 2;
        Console.WriteLine($"VERDICT={(passed ? "PASS" : "FAIL")} actual_overlap={concurrent.MaxActiveCalls >= 2}");
        return passed ? 0 : 1;
    }

    /// <summary>
    /// Configures one CUDA-backed ONNX Runtime session so the probe exercises the native GPU execution provider.
    /// </summary>
    private static SessionOptions CreateCudaOptions()
    {
        SessionOptions options = SessionOptions.MakeSessionOptionWithCudaProvider(0);
        options.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL;
        options.ExecutionMode = ExecutionMode.ORT_SEQUENTIAL;
        return options;
    }

    /// <summary>
    /// Runs several unmeasured calls to finish CUDA initialization, graph optimization, and memory allocation.
    /// </summary>
    private static void WarmUp(InferenceSession session, string inputName, int count)
    {
        for (int index = 0; index < count; index++)
        {
            RunOnce(session, inputName, index);
        }
    }

    /// <summary>
    /// Measures the baseline throughput when all native inference calls are executed one after another.
    /// </summary>
    private static ProbeResult RunSerialProbe(InferenceSession session, string inputName, int calls)
    {
        Stopwatch clock = Stopwatch.StartNew();
        for (int index = 0; index < calls; index++)
        {
            RunOnce(session, inputName, index);
        }

        return new ProbeResult(calls, 0, clock.Elapsed.TotalMilliseconds, 1, Array.Empty<string>());
    }

    /// <summary>
    /// Releases two workers from a barrier on every round and records whether native inference calls really overlap.
    /// </summary>
    private static ProbeResult RunConcurrentProbe(InferenceSession session, string inputName, int rounds)
    {
        int activeCalls = 0;
        int maxActiveCalls = 0;
        ConcurrentQueue<string> errors = new ConcurrentQueue<string>();
        Stopwatch totalClock = Stopwatch.StartNew();

        for (int round = 0; round < rounds; round++)
        {
            using Barrier barrier = new Barrier(2);
            Task[] workers = Enumerable.Range(0, 2).Select(worker => Task.Run(() =>
            {
                barrier.SignalAndWait();
                int active = Interlocked.Increment(ref activeCalls);
                UpdateMaximum(ref maxActiveCalls, active);
                try
                {
                    RunOnce(session, inputName, round * 2 + worker);
                }
                catch (Exception error)
                {
                    errors.Enqueue(error.ToString());
                }
                finally
                {
                    Interlocked.Decrement(ref activeCalls);
                }
            })).ToArray();
            Task.WaitAll(workers);
        }

        return new ProbeResult(rounds * 2, errors.Count, totalClock.Elapsed.TotalMilliseconds, maxActiveCalls, errors.ToArray());
    }

    /// <summary>
    /// Executes one YOLO forward pass with a deterministic 640x640 tensor and validates the output tensor shape.
    /// </summary>
    private static void RunOnce(InferenceSession session, string inputName, int seed)
    {
        DenseTensor<float> input = CreateInputTensor(seed);
        using IDisposableReadOnlyCollection<DisposableNamedOnnxValue> outputs =
            session.Run(new[] { NamedOnnxValue.CreateFromTensor(inputName, input) });
        Tensor<float> output = outputs.First().AsTensor<float>();
        if (output.Dimensions.Length != 3 || output.Dimensions[0] != 1)
        {
            throw new InvalidOperationException($"Unexpected output shape: {string.Join('x', output.Dimensions.ToArray())}");
        }
    }

    /// <summary>
    /// Creates a reusable-shape synthetic image tensor so the test isolates native inference thread safety from image decoding.
    /// </summary>
    private static DenseTensor<float> CreateInputTensor(int seed)
    {
        DenseTensor<float> tensor = new DenseTensor<float>(new[] { 1, 3, 640, 640 });
        float value = (seed % 255) / 255.0f;
        tensor.Buffer.Span.Fill(value);
        return tensor;
    }

    /// <summary>
    /// Atomically records the highest number of callers observed inside the inference section.
    /// </summary>
    private static void UpdateMaximum(ref int target, int candidate)
    {
        int current;
        do
        {
            current = Volatile.Read(ref target);
            if (candidate <= current)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref target, candidate, current) != current);
    }

    /// <summary>
    /// Prints a compact throughput and error summary for direct comparison between serial and concurrent execution.
    /// </summary>
    private static void PrintResult(string name, ProbeResult result)
    {
        double fps = result.TotalMilliseconds <= 0 ? 0 : result.Calls * 1000.0 / result.TotalMilliseconds;
        Console.WriteLine(
            $"{name} calls={result.Calls} failures={result.Failures} wall_ms={result.TotalMilliseconds:F2} " +
            $"throughput_fps={fps:F2} max_active={result.MaxActiveCalls}");
        foreach (string error in result.Errors.Take(3))
        {
            Console.WriteLine($"ERROR {error}");
        }
    }

    private sealed record ProbeResult(
        int Calls,
        int Failures,
        double TotalMilliseconds,
        int MaxActiveCalls,
        IReadOnlyList<string> Errors);
}
