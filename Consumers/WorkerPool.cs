using System.Diagnostics;
using ProcessingSystem.Service;

namespace ProcessingSystem;

public class WorkerPool
{
    private readonly CancellationTokenSource _cts = new();
    private readonly ReportingService _reporter;
    private readonly ProcessingSystem _system;
    private readonly int _threadCount;

    public WorkerPool(int threadCount, ProcessingSystem system, ReportingService reportingService)
    {
        _threadCount = threadCount;
        _system = system;
        _reporter = reportingService;
    }

    public void Start()
    {
        for (var i = 0; i < _threadCount; i++)
        {
            var worker = new Thread(WorkLoop)
            {
                IsBackground = true,
                Name = $"WorkerThread-{i}"
            };
            worker.Start();
        }
    }

    public void Stop()
    {
        _cts.Cancel();
    }

    private async void WorkLoop()
    {
        while (!_cts.Token.IsCancellationRequested)
            try
            {
                var stopwatch = Stopwatch.StartNew();
                var (job, tcs) = await _system.DequeueAsync(_cts.Token);
                var isSuccess = false;
                try
                {
                    var result = await JobExecutor.ExecuteWithRetryAsync(job);

                    tcs.SetResult(result);

                    await _system.OnJobCompletedAsync(job.Id, result);
                    isSuccess = true;
                }
                catch (Exception)
                {
                    tcs.SetException(new Exception("Job aborted after maximum retries."));
                    await _system.OnJobFailedAsync(job.Id, "ABORT");
                    isSuccess = false;
                }
                finally
                {
                    stopwatch.Stop();
                    _reporter.RecordJob(job.Id, job.Type, stopwatch.ElapsedMilliseconds, isSuccess);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
    }
}