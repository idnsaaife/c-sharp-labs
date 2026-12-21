using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.HttpContracts;
using SkipMaster.Strategy;

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json")
    .AddEnvironmentVariables()
    .Build();
var days = configuration.GetValue("Semester:Days", SemesterDefaults.Days);
if (days <= 0) throw new InvalidOperationException("Semester:Days must be positive.");

var teacherClients = Enum.GetValues<Subject>().ToDictionary(subject => subject, subject =>
{
    var url = configuration[$"Teachers:{subject}"]
        ?? throw new InvalidOperationException($"No URL configured for teacher {subject}.");
    return new HttpClient { BaseAddress = new Uri(url) };
});

var strategy = new BayesSkipStrategy(days);
var history = new StudentHistory();
var sessionId = Guid.NewGuid();
var totalPleasure = 0;
var expelled = false;

Console.WriteLine(SemesterText.Started);
if (args.Contains("--show-id"))
    Console.WriteLine($"Session: {sessionId}");
try
{
    for (var day = 1; day <= days; day++)
    {
        var attended = strategy.DecideDay(day, history);
        var calls = Enum.GetValues<Subject>().Select(subject =>
            AskTeacherAsync(teacherClients[subject], subject, new TeacherAskRequest(
                sessionId, day, attended[(int)subject])));
        var results = await Task.WhenAll(calls);
        var asked = new bool[Enum.GetValues<Subject>().Length];
        foreach (var result in results)
            asked[(int)result.Subject] = result.WasAsked;

        var skipped = attended.Count(value => !value);
        expelled = results.Any(result => result.Expelled);
        if (expelled)
            totalPleasure = 0;
        else
            totalPleasure += skipped + 1;

        history.Record(day, attended, asked);
        Console.WriteLine(SemesterText.Day(day, totalPleasure));

        if (expelled) break;
    }
}
catch (HttpRequestException error)
{
    Console.Error.WriteLine(error.Message);
    Environment.ExitCode = 1;
    return;
}
finally
{
    foreach (var client in teacherClients.Values)
        client.Dispose();
}

Console.WriteLine(expelled ? SemesterText.Expelled : SemesterText.Completed);

static async Task<TeacherAskResponse> AskTeacherAsync(HttpClient client, Subject subject, TeacherAskRequest request)
{
    using var response = await SendAsync(client, subject, request);
    if (!response.IsSuccessStatusCode)
    {
        var message = response.ReasonPhrase;
        if (response.Content.Headers.ContentType?.MediaType == "application/json")
            message = (await response.Content.ReadFromJsonAsync<ApiError>())?.Message ?? message;
        throw new HttpRequestException($"{subject} ({client.BaseAddress}): HTTP {(int)response.StatusCode} {message}");
    }

    var result = await response.Content.ReadFromJsonAsync<TeacherAskResponse>()
        ?? throw new InvalidOperationException("Teacher returned an empty response.");
    if (result.Subject != subject || result.Day != request.Day || result.SessionId != request.SessionId ||
        result.Attended != request.Attended)
        throw new InvalidOperationException($"Unexpected response from {subject}.");
    return result;
}

static async Task<HttpResponseMessage> SendAsync(HttpClient client, Subject subject, TeacherAskRequest request)
{
    try
    {
        return await client.PostAsJsonAsync("/api/teacher/ask", request);
    }
    catch (HttpRequestException error)
    {
        throw new HttpRequestException($"Cannot reach {subject} teacher at {client.BaseAddress}", error);
    }
    catch (TaskCanceledException error)
    {
        throw new HttpRequestException($"Request to {subject} teacher at {client.BaseAddress} timed out.", error);
    }
}
