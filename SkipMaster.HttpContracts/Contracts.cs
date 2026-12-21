using System.Text.Json.Serialization;
using SkipMaster.Contracts;

namespace SkipMaster.HttpContracts;

public sealed record TeacherAskRequest(Guid SessionId, int Day, bool Attended);

public sealed record TeacherAskResponse(
    Guid SessionId,
    int Day,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Subject>))] Subject Subject,
    bool Attended,
    bool WasAsked,
    bool Expelled);

public sealed record HistoryWriteRequest(
    Guid SessionId,
    int Day,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Subject>))] Subject Subject,
    bool Attended,
    bool WasAsked);

public sealed record HistoryEntryResponse(
    Guid SessionId,
    int Day,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Subject>))] Subject Subject,
    bool Attended,
    bool WasAsked);

public static class HistoryQueue
{
    public const string Name = "skipmaster.history";
}

public sealed record ApiError(string Message);
