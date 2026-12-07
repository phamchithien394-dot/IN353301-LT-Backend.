using System.Text.Json;
using Confluent.Kafka;

namespace EduHub.MiniApi.Messaging;

/// <summary>Event published after a registration has been saved (topic registration-created).</summary>
public record RegistrationCreated(
    int RegistrationId, int MemberId, string MemberEmail, int CourseId, string CourseTitle, DateTimeOffset OccurredAt);

public interface IRegistrationEventPublisher
{
    Task PublishAsync(RegistrationCreated evt, CancellationToken ct = default);
}

/// <summary>Kafka producer wrapper; register it as a singleton (one producer per process).</summary>
public sealed class KafkaRegistrationEventPublisher : IRegistrationEventPublisher, IDisposable
{
    private readonly string _topic;
    private readonly ILogger<KafkaRegistrationEventPublisher> _log;
    private readonly IProducer<string, string> _producer;

    public KafkaRegistrationEventPublisher(IConfiguration config, ILogger<KafkaRegistrationEventPublisher> log)
    {
        _log = log;
        _topic = config["Kafka:Topic"] ?? "registration-created";

        var cfg = new ProducerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            // Wait until every in-sync replica has the message (no loss once acknowledged).
            Acks = Acks.All,
            // Fail after 5 s instead of hanging when Kafka is down.
            MessageTimeoutMs = 5000,
        };
        _producer = new ProducerBuilder<string, string>(cfg)
            .SetErrorHandler((_, e) => _log.LogWarning("Kafka producer error: {Reason}", e.Reason))
            .Build();
    }

    public async Task PublishAsync(RegistrationCreated evt, CancellationToken ct = default)
    {
        var message = new Message<string, string>
        {
            // Same member -> same partition -> events of one member keep their order.
            Key = evt.MemberId.ToString(),
            // camelCase JSON, the shape the worker expects.
            Value = JsonSerializer.Serialize(evt, JsonSerializerOptions.Web),
        };

        var result = await _producer.ProduceAsync(_topic, message, ct);
        _log.LogInformation("Published RegistrationCreated {Id} to {TopicPartitionOffset}",
            evt.RegistrationId, result.TopicPartitionOffset);
    }

    public void Dispose()
    {
        // Deliver whatever is still buffered before the process exits, then release the client.
        _producer.Flush(TimeSpan.FromSeconds(5));
        _producer.Dispose();
    }
}
