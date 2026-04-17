using ProcessingSystem.Models;

namespace ProcessingSystem.Service;

public static class JobExecutor
{
    public static async Task<int> ExecuteWithRetryAsync(Job job)
    {
        var maxAttempts = 3;
        var currentAttempt = 0;

        while (currentAttempt < maxAttempts)
        {
            currentAttempt++;

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

            try
            {
                return await Task.Run(() => ExecuteJobInternal(job, cts.Token), cts.Token);
            }
            catch (OperationCanceledException)
            {
                if (currentAttempt >= maxAttempts)
                    throw new TimeoutException($"Job {job.Id} timed out after {maxAttempts} attempts.");
            }
            catch (Exception)
            {
                if (currentAttempt >= maxAttempts)
                    throw;
            }
        }

        throw new Exception("Unexpected execution failure.");
    }

    private static int ExecuteJobInternal(Job job, CancellationToken token)
    {
        return job.Type switch
        {
            JobType.Prime => ProcessPrimeJob(job.Payload, token),
            JobType.IO => ProcessIOJob(job.Payload, token),
            _ => throw new NotSupportedException($"JobType {job.Type} is not supported.")
        };
    }


    private static int ProcessPrimeJob(string payload, CancellationToken token)
    {
        try
        {
            var cleanPayload = payload.Replace("_", "");

            var parts = cleanPayload.Split(',');

            var maxValue = int.Parse(parts[0].Split(':')[1]);
            var requestedThreads = int.Parse(parts[1].Split(':')[1]);

            var threadCount = Math.Clamp(requestedThreads, 1, 8);
            var primeCount = 0;

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = threadCount,
                CancellationToken = token
            };

            Parallel.For(2, maxValue + 1, parallelOptions, number =>
            {
                if (IsPrime(number)) Interlocked.Increment(ref primeCount);
            });

            return primeCount;
        }
        catch (Exception ex)
        {
            throw new ArgumentException($"Invalid Prime payload format: {payload}", ex);
        }
    }

    private static int ProcessIOJob(string payload, CancellationToken token)
    {
        try
        {
            var cleanPayload = payload.Replace("_", "");

            var delayMs = int.Parse(cleanPayload.Split(':')[1]);

            Thread.Sleep(delayMs);
            token.ThrowIfCancellationRequested();

            return Random.Shared.Next(0, 101);
        }
        catch (Exception ex)
        {
            throw new ArgumentException($"Invalid IO payload format: {payload}", ex);
        }
    }

    private static bool IsPrime(int number)
    {
        if (number < 2) return false;
        if (number == 2 || number == 3) return true;
        if (number % 2 == 0 || number % 3 == 0) return false;

        for (var i = 5; i * i <= number; i += 6)
            if (number % i == 0 || number % (i + 2) == 0)
                return false;

        return true;
    }
}