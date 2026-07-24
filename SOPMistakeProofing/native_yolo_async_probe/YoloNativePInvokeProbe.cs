using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class YoloNativePInvokeProbe
{
    private const string NativeLibrary = "YoloNative.dll";

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    private static extern int YoloCreate(string modelPath, int deviceId, out IntPtr handle);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern int YoloRun(
        IntPtr handle,
        [In] float[] input,
        int batch,
        [Out] float[] output,
        UIntPtr outputCapacity,
        out UIntPtr outputCount,
        out double elapsedMs);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl)]
    private static extern void YoloDestroy(IntPtr handle);

    [DllImport(NativeLibrary, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    private static extern IntPtr YoloGetLastError();

    /// <summary>
    /// Creates the C++ inference context and runs two synchronized P/Invoke callers for the requested number of rounds.
    /// </summary>
    public static async Task<NativeProbeResult> RunAsyncOverlapProbe(string modelPath, int rounds)
    {
        int createCode = YoloCreate(Path.GetFullPath(modelPath), 0, out IntPtr handle);
        if (createCode != 0)
        {
            throw new InvalidOperationException(ReadNativeError(createCode));
        }

        try
        {
            WarmUp(handle, 5);
            ConcurrentQueue<string> errors = new ConcurrentQueue<string>();
            int activeCalls = 0;
            int maxActiveCalls = 0;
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
                        RunNativeOnce(handle, round * 2 + worker);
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
                await Task.WhenAll(workers).ConfigureAwait(false);
            }

            return new NativeProbeResult(
                rounds * 2,
                errors.Count,
                totalClock.Elapsed.TotalMilliseconds,
                maxActiveCalls,
                errors.ToArray());
        }
        finally
        {
            YoloDestroy(handle);
        }
    }

    /// <summary>
    /// Executes several unmeasured native calls before concurrency testing to eliminate CUDA startup effects.
    /// </summary>
    private static void WarmUp(IntPtr handle, int count)
    {
        for (int index = 0; index < count; index++)
        {
            RunNativeOnce(handle, index);
        }
    }

    /// <summary>
    /// Allocates caller-owned buffers, invokes one native YOLO forward pass, and checks the returned tensor length.
    /// </summary>
    private static void RunNativeOnce(IntPtr handle, int seed)
    {
        float[] input = new float[3 * 640 * 640];
        Array.Fill(input, (seed % 255) / 255.0f);
        float[] output = new float[5 * 8400];
        int code = YoloRun(
            handle,
            input,
            1,
            output,
            new UIntPtr((uint)output.Length),
            out UIntPtr outputCount,
            out _);
        if (code != 0)
        {
            throw new InvalidOperationException(ReadNativeError(code));
        }
        if (outputCount.ToUInt64() != (ulong)output.Length)
        {
            throw new InvalidOperationException($"Unexpected native output length: {outputCount}.");
        }
    }

    /// <summary>
    /// Reads the current native thread's diagnostic message and combines it with the numeric return code.
    /// </summary>
    private static string ReadNativeError(int code)
    {
        IntPtr messagePointer = YoloGetLastError();
        string message = Marshal.PtrToStringUni(messagePointer) ?? "Unknown native error.";
        return $"YoloNative error {code}: {message}";
    }

    /// <summary>
    /// Atomically records the highest number of simultaneous P/Invoke callers observed by the probe.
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

    internal sealed record NativeProbeResult(
        int Calls,
        int Failures,
        double WallMilliseconds,
        int MaxActiveCalls,
        IReadOnlyList<string> Errors);
}
