using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ForgeVision.Deployment;

internal static class ConcurrencyProbe
{
    /// <summary>
    /// Initializes the embedded Python model, then runs synchronized concurrent inference through one or several service instances.
    /// </summary>
    private static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("Usage: ConcurrencyProbe.exe <deployment-dir> <image-path> [workers] [rounds] [shared|multi]");
            return 2;
        }

        int workers = args.Length > 2 ? int.Parse(args[2]) : 4;
        int rounds = args.Length > 3 ? int.Parse(args[3]) : 3;
        bool sharedInstance = args.Length <= 4 || args[4].Equals("shared", StringComparison.OrdinalIgnoreCase);
        var services = new YoloDetectorService[sharedInstance ? 1 : workers];
        try
        {
            for (int index = 0; index < services.Length; index++)
            {
                services[index] = new YoloDetectorService(args[0]);
            }

            Console.WriteLine("INITIALIZE " + services[0].InitializeModel());
            int failures = 0;
            for (int round = 1; round <= rounds; round++)
            {
                failures += RunRound(services, args[1], workers, round);
            }
            Console.WriteLine("SUMMARY mode={0} workers={1} rounds={2} failures={3}",
                sharedInstance ? "shared" : "multi", workers, rounds, failures);
            return failures == 0 ? 0 : 1;
        }
        finally
        {
            foreach (YoloDetectorService service in services.Where(item => item != null))
            {
                service.Dispose();
            }
            YoloDetectorService.ShutdownPython();
        }
    }

    /// <summary>
    /// Releases all workers from one barrier and records wall-clock intervals so actual overlap or lock serialization is observable.
    /// </summary>
    private static int RunRound(YoloDetectorService[] services, string imagePath, int workers, int round)
    {
        var ready = new CountdownEvent(workers);
        var start = new ManualResetEventSlim(false);
        var records = new ConcurrentBag<string>();
        var failures = new ConcurrentBag<Exception>();
        Stopwatch clock = Stopwatch.StartNew();
        Task[] tasks = Enumerable.Range(0, workers).Select(worker => Task.Run(() =>
        {
            ready.Signal();
            start.Wait();
            long entered = clock.ElapsedMilliseconds;
            try
            {
                string json = services[services.Length == 1 ? 0 : worker].DetectFile(imagePath);
                long exited = clock.ElapsedMilliseconds;
                records.Add(string.Format("ROUND={0} WORKER={1} START={2} END={3} DURATION={4} JSON={5}",
                    round, worker, entered, exited, exited - entered, json));
            }
            catch (Exception error)
            {
                long exited = clock.ElapsedMilliseconds;
                failures.Add(error);
                records.Add(string.Format("ROUND={0} WORKER={1} START={2} END={3} DURATION={4} EXCEPTION={5}",
                    round, worker, entered, exited, exited - entered, error));
            }
        })).ToArray();

        ready.Wait();
        start.Set();
        Task.WaitAll(tasks);
        foreach (string record in records.OrderBy(item => item))
        {
            Console.WriteLine(record);
        }
        Console.WriteLine("ROUND_SUMMARY round={0} wall_ms={1} failures={2}", round, clock.ElapsedMilliseconds, failures.Count);
        return failures.Count;
    }
}
