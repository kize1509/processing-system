using System.Collections.Concurrent;
using System.Xml.Serialization;
using ProcessingSystem.Models;

namespace ProcessingSystem.Service;

// Classes to hold data for our LINQ queries and XML serialization
public class JobRecord
{
    public Guid Id { get; set; }
    public JobType Type { get; set; }
    public double DurationMs { get; set; }
    public bool IsSuccess { get; set; }
}

[XmlRoot("SystemReport")]
public class SystemReport
{
    public DateTime GeneratedAt { get; set; }
    public List<JobTypeStats> ExecutedStats { get; set; } = new();
    public List<JobTypeFailureStats> FailureStats { get; set; } = new();
}

public class JobTypeStats
{
    public JobType Type { get; set; }
    public int Count { get; set; }
    public double AverageDurationMs { get; set; }
}

public class JobTypeFailureStats
{
    public JobType Type { get; set; }
    public int FailureCount { get; set; }
}

public class ReportingService
{
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentBag<JobRecord> _jobHistory = new();
    private readonly string _reportDirectory = "Reports";
    private readonly ProcessingSystem _system;

    public ReportingService(ProcessingSystem system)
    {
        _system = system;
        Directory.CreateDirectory(_reportDirectory);
    }

    public void RecordJob(Guid id, JobType type, double durationMs, bool isSuccess)
    {
        _jobHistory.Add(new JobRecord
        {
            Id = id,
            Type = type,
            DurationMs = durationMs,
            IsSuccess = isSuccess
        });
    }

    public void StartReporting()
    {
        Task.Run(async () =>
        {
            while (!_cts.Token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(1), _cts.Token);
                GenerateAndSaveReport();
            }
        }, _cts.Token);
    }

    public void StopReporting()
    {
        _cts.Cancel();
    }

    private void GenerateAndSaveReport()
    {
        var historySnapshot = _jobHistory.ToList();

        if (!historySnapshot.Any()) return;

        var report = new SystemReport { GeneratedAt = DateTime.Now };

        report.ExecutedStats = historySnapshot
            .Where(j => j.IsSuccess)
            .GroupBy(j => j.Type)
            .Select(g => new JobTypeStats
            {
                Type = g.Key,
                Count = g.Count(),
                AverageDurationMs = g.Average(j => j.DurationMs)
            }).ToList();

        report.FailureStats = historySnapshot
            .Where(j => !j.IsSuccess)
            .GroupBy(j => j.Type)
            .OrderBy(g => g.Key)
            .Select(g => new JobTypeFailureStats
            {
                Type = g.Key,
                FailureCount = g.Count()
            }).ToList();

        SaveReportToXml(report);
        RotateLogFiles();
    }

    private void SaveReportToXml(SystemReport report)
    {
        var filename = Path.Combine(_reportDirectory, $"Report_{DateTime.Now:yyyyMMdd_HHmmss}.xml");

        var serializer = new XmlSerializer(typeof(SystemReport));
        using var writer = new StreamWriter(filename);
        serializer.Serialize(writer, report);
    }

    private void RotateLogFiles()
    {
        var files = new DirectoryInfo(_reportDirectory)
            .GetFiles("Report_*.xml")
            .OrderBy(f => f.CreationTime)
            .ToList();

        while (files.Count > 10)
        {
            var oldestFile = files.First();
            oldestFile.Delete();
            files.RemoveAt(0);
        }
    }
}