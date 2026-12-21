using System.Net;
using System.Net.Http.Json;
using SkipMaster.Contracts;
using SkipMaster.HttpContracts;

namespace SkipMaster.TeacherService;

public interface IHistoryApiClient
{
    Task<HistoryEntryResponse?> FindAsync(Guid sessionId, int day, Subject subject, CancellationToken cancellationToken);
    Task<bool[]> ReadCompleteDayAsync(Guid sessionId, int day, CancellationToken token);
}

public interface IHistoryWriter
{
    Task RecordAsync(HistoryWriteRequest request, CancellationToken cancellationToken);
}

public sealed class HistoryApiClient(HttpClient client) : IHistoryApiClient, IHistoryWriter
{
    public async Task<bool[]> ReadCompleteDayAsync(Guid sessionId, int day, CancellationToken token) =>
        await client.GetFromJsonAsync<bool[]>($"/api/history/{sessionId}/{day}/complete", token)
        ?? throw new InvalidOperationException("Empty history response.");

    public async Task<HistoryEntryResponse?> FindAsync(
        Guid sessionId,
        int day,
        Subject subject,
        CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(
            $"/api/history/{sessionId}/{day}/{subject}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<HistoryEntryResponse>(cancellationToken)
            ?? throw new InvalidOperationException("History service returned an empty response.");
    }

    public async Task RecordAsync(HistoryWriteRequest request, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("/api/history", request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
