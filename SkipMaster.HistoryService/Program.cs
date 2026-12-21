using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SkipMaster.Contracts;
using SkipMaster.HttpContracts;
using SkipMaster.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<ConsoleLifetimeOptions>(options => options.SuppressStatusMessages = true);
var connectionString = GetConnectionString(builder.Configuration);
builder.Services.AddSkipMasterPersistence(connectionString);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

if (builder.Configuration["RabbitMq:Uri"] is not null)
    builder.Services.AddHostedService<HistoryConsumer>();

var app = builder.Build();
var contextFactory = app.Services.GetRequiredService<IDbContextFactory<SkipMasterDbContext>>();
await using (var db = await contextFactory.CreateDbContextAsync())
    await db.Database.MigrateAsync();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/api/history/{sessionId:guid}/{day:int}/complete", async (
    Guid sessionId, int day, SkipMasterDbContext db, CancellationToken token) =>
{
    if (sessionId == Guid.Empty || day < 1) return Results.BadRequest();
    var count = Enum.GetValues<Subject>().Length;
    var deadline = DateTime.UtcNow.AddSeconds(10);
    do
    {
        var entries = await db.HistoryEntries.AsNoTracking()
            .Where(x => x.SessionId == sessionId && x.Day == day)
            .OrderBy(x => x.Subject).Select(x => x.WasAsked).ToArrayAsync(token);
        if (entries.Length == count) return Results.Ok(entries);
        await Task.Delay(50, token);
    } while (DateTime.UtcNow < deadline);
    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
});

app.MapGet("/api/history/{sessionId:guid}/{day:int}/{subjectName}", async (
    Guid sessionId,
    int day,
    string subjectName,
    HistoryRepository history,
    CancellationToken cancellationToken) =>
{
    if (day < 1)
        return Results.BadRequest(new ApiError("Day must be positive."));
    if (!Enum.TryParse<Subject>(subjectName, true, out var subject) || !Enum.IsDefined(subject))
        return Results.BadRequest(new ApiError("Unknown subject."));

    var entry = await history.FindAsync(sessionId, day, subject, cancellationToken);
    return entry is null
        ? Results.NotFound(new ApiError("No history entry exists for this session, day and subject."))
        : Results.Ok(new HistoryEntryResponse(entry.SessionId, entry.Day, entry.Subject, entry.Attended, entry.WasAsked));
});

app.MapPost("/api/history", async (
    HistoryWriteRequest request,
    HistoryRepository history,
    CancellationToken cancellationToken) =>
{
    if (request.SessionId == Guid.Empty || request.Day < 1 || !Enum.IsDefined(request.Subject))
        return Results.BadRequest(new ApiError("Session, day and subject must be valid."));

    try
    {
        var entry = await history.RecordAsync(
            request.SessionId,
            request.Day,
            request.Subject,
            request.Attended,
            request.WasAsked,
            cancellationToken);
        var response = new HistoryEntryResponse(entry.SessionId, entry.Day, entry.Subject, entry.Attended, entry.WasAsked);
        return Results.Created($"/api/history/{entry.SessionId}/{entry.Day}/{entry.Subject}", response);
    }
    catch (HistoryConflictException exception)
    {
        return Results.Conflict(new ApiError(exception.Message));
    }
});

await app.RunAsync();

static string GetConnectionString(IConfiguration configuration) =>
    configuration.GetConnectionString("SkipMaster")
    ?? Environment.GetEnvironmentVariable("SKIPMASTER_CONNECTION_STRING")
    ?? "Host=127.0.0.1;Port=5433;Database=skipmaster;Username=skipmaster;Password=skipmaster";
