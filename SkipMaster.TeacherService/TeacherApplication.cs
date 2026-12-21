using SkipMaster.Contracts;
using SkipMaster.Core;
using SkipMaster.HttpContracts;

namespace SkipMaster.TeacherService;

public sealed class TeacherApplication(TeacherOptions options, IHistoryApiClient history, IHistoryWriter writer)
{
    public async Task<TeacherAskResponse> AskAsync(TeacherAskRequest request, CancellationToken cancellationToken)
    {
        if (request.SessionId == Guid.Empty || request.Day < 1)
            throw new ArgumentException("Session ID and day must be valid.");

        var existing = await history.FindAsync(request.SessionId, request.Day, options.Subject, cancellationToken);
        if (existing is not null)
        {
            if (existing.Attended != request.Attended)
                throw new InvalidOperationException("This subject already has a different attendance decision for that day.");
            return CreateResponse(request, existing.WasAsked);
        }

        var rule = TeacherRuleSelector.ForSession(options, request.SessionId);
        var yesterday = request.Day == 1
            ? new bool[Enum.GetValues<Subject>().Length]
            : await history.ReadCompleteDayAsync(request.SessionId, request.Day - 1, cancellationToken);

        var wasAsked = rule.Kind switch
        {
            RuleKind.Random => TeacherRuleSelector.RandomAsk(options, request.SessionId, request.Day),
            RuleKind.FollowSubject => yesterday[(int)rule.A!.Value],
            RuleKind.ExclusiveOr => yesterday[(int)rule.A!.Value] != yesterday[(int)rule.B!.Value],
            _ => throw new InvalidOperationException("Unknown teacher rule kind.")
        };

        await writer.RecordAsync(new HistoryWriteRequest(
            request.SessionId,
            request.Day,
            options.Subject,
            request.Attended,
            wasAsked), cancellationToken);

        return CreateResponse(request, wasAsked);
    }

    private TeacherAskResponse CreateResponse(TeacherAskRequest request, bool wasAsked) =>
        new(request.SessionId, request.Day, options.Subject, request.Attended, wasAsked,
            !request.Attended && wasAsked);
}
