using System.Text.Json;
using RabbitMQ.Client;
using SkipMaster.HttpContracts;

namespace SkipMaster.TeacherService;

public sealed class HistoryPublisher(IConfiguration configuration) : IHostedService, IHistoryWriter
{
    private IConnection _connection = null!;
    private IChannel _channel = null!;
    private readonly SemaphoreSlim _gate = new(1);

    public async Task StartAsync(CancellationToken token)
    {
        var factory = new ConnectionFactory { Uri = new Uri(configuration["RabbitMq:Uri"]!) };
        _connection = await factory.CreateConnectionAsync(token);
        _channel = await _connection.CreateChannelAsync(new CreateChannelOptions(true, true), token);
        await _channel.QueueDeclareAsync(HistoryQueue.Name, true, false, false, cancellationToken: token);
    }

    public async Task RecordAsync(HistoryWriteRequest request, CancellationToken token)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(request);
        await _gate.WaitAsync(token);
        try
        {
            await _channel.BasicPublishAsync("", HistoryQueue.Name, true,
                new BasicProperties { Persistent = true }, body, token);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync(CancellationToken token)
    {
        await _channel.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
