using System.Text.Json;
using Confluent.Kafka;
using Npgsql;

namespace EduHub.EmailWorker;

/// <summary>
/// Consumes registration-created and "sends" the confirmation email (writes a log line).
/// Delivery is at-least-once, so the handler must be idempotent.
/// </summary>
public sealed class EmailWorker(IConfiguration config, NpgsqlDataSource db, ILogger<EmailWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Consume() blocks the thread; leave the host startup path first.
        await Task.Yield();

        var topic = config["Kafka:Topic"] ?? "registration-created";
        var cfg = new ConsumerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = config["Kafka:GroupId"] ?? "email-service",
            // Commit by hand, only after the event has been handled (at-least-once).
            EnableAutoCommit = false,
            // A new group starts from the oldest message, so nothing published before it started is lost.
            AutoOffsetReset = AutoOffsetReset.Earliest,
        };

        using var consumer = new ConsumerBuilder<string, string>(cfg)
            .SetErrorHandler((_, e) => log.LogWarning("Kafka consumer error: {Reason}", e.Reason))
            .Build();
        consumer.Subscribe(topic);
        log.LogInformation("Worker started: topic {Topic}, group {GroupId}", topic, cfg.GroupId);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, string>? r;
                try
                {
                    r = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException ex)
                {
                    log.LogWarning(ex, "Kafka consume error: {Reason}", ex.Error.Reason);
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                    continue;
                }
                if (r is null || r.IsPartitionEOF) continue;

                RegistrationCreated? evt;
                try
                {
                    evt = JsonSerializer.Deserialize<RegistrationCreated>(r.Message.Value, JsonSerializerOptions.Web);
                }
                catch (JsonException ex)
                {
                    evt = null;
                    log.LogError(ex, "Invalid message at {Offset}", r.TopicPartitionOffset);
                }

                if (evt is null)
                {
                    // Poison message: retrying would never succeed, skip it.
                    consumer.Commit(r);
                    continue;
                }

                try
                {
                    await HandleAsync(evt, stoppingToken);
                    // Commit AFTER processing: if we crash before this line, the event is delivered again
                    // and HandleAsync's idempotency check prevents a second email.
                    consumer.Commit(r);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // e.g. PostgreSQL unavailable: do not commit, rewind and retry the same message later.
                    log.LogError(ex, "Failed to handle registrationId={RegistrationId}, retrying in 5 s",
                        evt.RegistrationId);
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                    consumer.Seek(r.TopicPartitionOffset);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown (Ctrl+C / docker stop).
        }
        finally
        {
            // Leave the group cleanly so partitions are reassigned at once.
            consumer.Close();
            log.LogInformation("Worker stopped");
        }
    }

    /// <summary>
    /// Idempotent handler: email_log.registration_id is the primary key, so only the first delivery of an
    /// event can insert the row. The insert and the "send" share one transaction: if sending fails, the row
    /// is rolled back and the event will be retried; a duplicate finds the row and is skipped.
    /// </summary>
    private async Task HandleAsync(RegistrationCreated evt, CancellationToken ct)
    {
        await using var conn = await Database.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using var cmd = new NpgsqlCommand("""
            INSERT INTO email_log (registration_id, member_email)
            VALUES (@registrationId, @memberEmail)
            ON CONFLICT (registration_id) DO NOTHING
            """, conn, tx);
        cmd.Parameters.AddWithValue("registrationId", evt.RegistrationId);
        cmd.Parameters.AddWithValue("memberEmail", evt.MemberEmail);

        if (await cmd.ExecuteNonQueryAsync(ct) == 0)
        {
            await tx.RollbackAsync(ct);
            log.LogInformation("Bỏ qua sự kiện trùng: registrationId={RegistrationId} (email đã gửi trước đó)",
                evt.RegistrationId);
            return;
        }

        // "Send" the email (a real service would call SMTP / an email API here).
        log.LogInformation("Gửi email xác nhận: registrationId={RegistrationId} tới {Email}, khoá \"{CourseTitle}\"",
            evt.RegistrationId, evt.MemberEmail, evt.CourseTitle);

        await tx.CommitAsync(ct);
    }

    private NpgsqlDataSource Database => db;
}
