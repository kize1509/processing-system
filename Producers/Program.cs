using ProcessingSystem;
using ProcessingSystem.Models;
using ProcessingSystem.Service;

internal class Program
{
    private static async Task Main(string[] args)
    {
        Console.WriteLine("Starting Industrial Processing System...");

        SystemConfig config;
        try
        {
            config = ConfigLoader.LoadConfig("SystemConfig.xml");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to load configuration: {ex.Message}");
            return;
        }

        var processingSystem = new ProcessingSystem.ProcessingSystem(config.MaxQueueSize);
        var eventLogger = new EventLogger(processingSystem);
        var reportingService = new ReportingService(processingSystem);
        var workerPool = new WorkerPool(config.WorkerCount, processingSystem, reportingService);

        foreach (var jobConfig in config.Jobs)
            try
            {
                var job = new Job
                {
                    Id = Guid.NewGuid(),
                    Type = jobConfig.Type,
                    Payload = jobConfig.Payload,
                    Priority = jobConfig.Priority
                };
                processingSystem.Submit(job);
                Console.WriteLine($"Loaded initial {job.Type} job: {job.Id}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Skipped initial job: {ex.Message}");
            }

        reportingService.StartReporting();
        workerPool.Start();


        var producerCount = 3;
        var producers = new Task[producerCount];

        for (var i = 0; i < producerCount; i++)
        {
            var producerId = i;
            producers[i] = Task.Run(() => ProducerLoop(producerId, processingSystem));
        }

        Console.WriteLine("\nSystem is running. Press ENTER to shut down.\n");
        Console.ReadLine();

        Console.WriteLine("Shutting down...");
        workerPool.Stop();
        reportingService.StopReporting();
    }


    private static async Task ProducerLoop(int producerId, ProcessingSystem.ProcessingSystem system)
    {
        var random = new Random();

        while (true)
        {
            // await Task.Delay(random.Next(500, 2000));  - ovaj delay je iskljucivo za estetiku ispisa - na ovom cpu se prime jobovi izvrsavaju brzo i stoga u ovom intervalu se uvek oslobodi mesto, pa je delay tu kako ne bi bilo odbijenih jobova

            var type = random.Next(0, 2) == 0 ? JobType.Prime : JobType.IO;
            var payload = type == JobType.Prime
                ? $"numbers:{random.Next(100, 10000)},threads:{random.Next(1, 9)}"
                : $"delay:{random.Next(100, 2500)}";

            var job = new Job
            {
                Id = Guid.NewGuid(),
                Type = type,
                Payload = payload,
                Priority = random.Next(1, 10)
            };

            try
            {
                var handle = system.Submit(job);
                Console.WriteLine($"[Producer {producerId}] Submitted {type} Job {job.Id} (Priority: {job.Priority})");
                
                _ = handle.Result.ContinueWith(t =>
                {
                    if (t.IsCompletedSuccessfully)
                        Console.WriteLine($"Job {handle.Id} result: {t.Result}");
                    else
                        Console.WriteLine($"Job {handle.Id} failed: {t.Exception?.GetBaseException().Message}");
                });
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"[Producer {producerId}] Warning: {ex.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Producer {producerId}] Unexpected Error: {ex.Message}");
            }
        }
    }
}