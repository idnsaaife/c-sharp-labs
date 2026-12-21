using System.Text.Json.Serialization;
using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.HttpContracts;
using SkipMaster.TeacherService;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<ConsoleLifetimeOptions>(options => options.SuppressStatusMessages = true);
var subjectValue = builder.Configuration["Teacher:Subject"]
    ?? throw new InvalidOperationException("Teacher:Subject must be configured.");
if (!Enum.TryParse<Subject>(subjectValue, true, out var subject) || !Enum.IsDefined(subject))
    throw new InvalidOperationException("Teacher:Subject is not a valid subject.");

var secret = builder.Configuration["Teacher:RuleSecret"]
    ?? throw new InvalidOperationException("Teacher:RuleSecret must be configured.");
var historyBaseUrl = builder.Configuration["HistoryService:BaseUrl"]
    ?? "http://localhost:5100";
var teacherOptions = new TeacherOptions(subject, secret, historyBaseUrl);

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton(teacherOptions);
builder.Services.AddHttpClient<HistoryApiClient>(client =>
    client.BaseAddress = new Uri(teacherOptions.HistoryBaseUrl));
builder.Services.AddScoped<IHistoryApiClient>(sp => sp.GetRequiredService<HistoryApiClient>());
if (builder.Configuration["RabbitMq:Uri"] is null)
    builder.Services.AddScoped<IHistoryWriter>(sp => sp.GetRequiredService<HistoryApiClient>());
else
{
    builder.Services.AddSingleton<HistoryPublisher>();
    builder.Services.AddSingleton<IHistoryWriter>(sp => sp.GetRequiredService<HistoryPublisher>());
    builder.Services.AddHostedService(sp => sp.GetRequiredService<HistoryPublisher>());
}
builder.Services.AddScoped<TeacherApplication>();

var app = builder.Build();
app.MapGet("/health", () => Results.Ok(new { status = "ok", subject = teacherOptions.Subject }));
app.MapPost("/api/teacher/ask", async (
    TeacherAskRequest request,
    TeacherApplication teacher,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await teacher.AskAsync(request, cancellationToken));
    }
    catch (HttpRequestException)
    {
        return Results.Json(new ApiError("History is unavailable or incomplete."), statusCode: 503);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new ApiError(exception.Message));
    }
    catch (InvalidOperationException exception)
    {
        return Results.Conflict(new ApiError(exception.Message));
    }
});

await app.RunAsync();
