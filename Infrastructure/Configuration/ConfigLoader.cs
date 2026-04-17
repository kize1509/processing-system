using System.Xml.Serialization;
using ProcessingSystem.Models;

namespace ProcessingSystem;

[XmlRoot("SystemConfig")]
public class SystemConfig
{
    [XmlElement("WorkerCount")] public int WorkerCount { get; set; }

    [XmlElement("MaxQueueSize")] public int MaxQueueSize { get; set; }

    [XmlArray("Jobs")]
    [XmlArrayItem("Job")]
    public List<InitialJobConfig> Jobs { get; set; } = new();
}

public class InitialJobConfig
{
    [XmlAttribute("Type")] public JobType Type { get; set; }

    [XmlAttribute("Payload")] public string Payload { get; set; }

    [XmlAttribute("Priority")] public int Priority { get; set; }
}

public static class ConfigLoader
{
    public static SystemConfig LoadConfig(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Configuration file not found: {filePath}");

        var serializer = new XmlSerializer(typeof(SystemConfig));
        using var reader = new StreamReader(filePath);
        return (SystemConfig)serializer.Deserialize(reader);
    }
}