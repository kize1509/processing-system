namespace ProcessingSystem;

public class EventLogger
{
    private readonly object _fileLock = new();
    private readonly string _logFilePath = "system_events.log";

    public EventLogger(ProcessingSystem system)
    {
        system.JobCompleted += async (jobId, result) =>
            await LogEventAsync(jobId, "SUCCESS", result.ToString());

        system.JobFailed += async (jobId, reason) =>
            await LogEventAsync(jobId, "FAILED", reason);
    }

    private async Task LogEventAsync(Guid jobId, string status, string resultOrReason)
    {
        var logEntry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{status}] {jobId}, {resultOrReason}\n";


        await Task.Run(async () =>
        {
            lock (_fileLock)
            {
                File.AppendAllText(_logFilePath, logEntry);
            }
        });
    }
}