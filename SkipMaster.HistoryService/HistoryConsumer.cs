using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SkipMaster.HttpContracts;
using SkipMaster.Persistence;

public sealed class HistoryConsumer(IConfiguration configuration, HistoryRepository history,
    ILogger<HistoryConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { Uri = new Uri(configuration["RabbitMq:Uri"]!) };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(HistoryQueue.Name, true, false, false, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(0, 12, false, stoppingToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                var item = JsonSerializer.Deserialize<HistoryWriteRequest>(delivery.Body.Span);
                if (item is null || item.SessionId == Guid.Empty || item.Day < 1 || !Enum.IsDefined(item.Subject))
                    throw new JsonException("Invalid history message.");

                await history.RecordAsync(item.SessionId, item.Day, item.Subject,
                    item.Attended, item.WasAsked, stoppingToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
            }
            catch (Exception ex) when (ex is JsonException or HistoryConflictException)
            {
                logger.LogError(ex, "Rejected history message {Tag}", delivery.DeliveryTag);
                await channel.BasicRejectAsync(delivery.DeliveryTag, false, stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Retrying history message {Tag}", delivery.DeliveryTag);
                await Task.Delay(500, stoppingToken);
                await channel.BasicNackAsync(delivery.DeliveryTag, false, true, stoppingToken);
            }
        };
        await channel.BasicConsumeAsync(HistoryQueue.Name, false, consumer, stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
