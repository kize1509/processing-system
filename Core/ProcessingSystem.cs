using System.Collections.Concurrent;
using ProcessingSystem.Models;

namespace ProcessingSystem;

public class ProcessingSystem
{
    private readonly ConcurrentDictionary<Guid, Job> _jobRegistry;

    private readonly SemaphoreSlim _jobSignal;
    private readonly int _maxQueueSize;

    private readonly PriorityQueue<(Job Job, TaskCompletionSource<int> Tcs), int> _queue;
    private readonly object _queueLock = new();

    public ProcessingSystem(int maxQueueSize)
    {
        _maxQueueSize = maxQueueSize;
        _queue = new PriorityQueue<(Job, TaskCompletionSource<int>), int>();
        _jobRegistry = new ConcurrentDictionary<Guid, Job>();
        _jobSignal = new SemaphoreSlim(0);
    }

    public event Func<Guid, int, Task> JobCompleted;
    public event Func<Guid, string, Task> JobFailed;

    public JobHandle Submit(Job job)
    {
        if (!_jobRegistry.TryAdd(job.Id, job))
            throw new InvalidOperationException($"Job with ID {job.Id} has already been submitted.");

        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        var handle = new JobHandle
        {
            Id = job.Id,
            Result = tcs.Task
        };

        lock (_queueLock)
        {
            if (_queue.Count >= _maxQueueSize)
            {
                _jobRegistry.TryRemove(job.Id, out _);
                throw new InvalidOperationException($"System is at maximum capacity ({_maxQueueSize}). Job rejected.");
            }

            _queue.Enqueue((job, tcs), job.Priority);
        }

        _jobSignal.Release();

        return handle;
    }


    public Job GetJob(Guid id)
    {
        _jobRegistry.TryGetValue(id, out var job);
        return job;
    }

    public IEnumerable<Job> GetTopJobs(int n)
    {
        lock (_queueLock)
        {
            return _queue.UnorderedItems
                .OrderBy(item => item.Priority)
                .Select(item => item.Element.Job)
                .Take(n)
                .ToList();
        }
    }
    
    public async Task<(Job Job, TaskCompletionSource<int> Tcs)> DequeueAsync(CancellationToken token = default)
    {
        await _jobSignal.WaitAsync(token);

        lock (_queueLock)
        {
            return _queue.Dequeue();
        }
    }

    
    public async Task OnJobCompletedAsync(Guid jobId, int result)
    {
        if (JobCompleted != null)
            await JobCompleted.Invoke(jobId, result);
    }

    public async Task OnJobFailedAsync(Guid jobId, string reason)
    {
        if (JobFailed != null)
            await JobFailed.Invoke(jobId, reason);
    }
}