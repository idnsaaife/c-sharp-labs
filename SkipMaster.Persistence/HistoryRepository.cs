using Microsoft.EntityFrameworkCore;
using SkipMaster.Contracts;

namespace SkipMaster.Persistence;

public sealed class HistoryConflictException(string message) : InvalidOperationException(message);

public sealed class HistoryRepository(IDbContextFactory<SkipMasterDbContext> contextFactory)
{
    public async Task<HistoryEntryEntity?> FindAsync(
        Guid sessionId,
        int day,
        Subject subject,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.HistoryEntries.AsNoTracking()
            .SingleOrDefaultAsync(x => x.SessionId == sessionId && x.Day == day && x.Subject == subject, cancellationToken);
    }

    public async Task<HistoryEntryEntity> RecordAsync(
        Guid sessionId,
        int day,
        Subject subject,
        bool attended,
        bool wasAsked,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await db.HistoryEntries.SingleOrDefaultAsync(
            x => x.SessionId == sessionId && x.Day == day && x.Subject == subject,
            cancellationToken);

        if (existing is not null)
        {
            if (existing.Attended != attended || existing.WasAsked != wasAsked)
                throw new HistoryConflictException("A different result is already recorded for this subject and day.");
            return existing;
        }

        var entry = new HistoryEntryEntity
        {
            SessionId = sessionId,
            Day = day,
            Subject = subject,
            Attended = attended,
            WasAsked = wasAsked,
            RecordedAtUtc = DateTimeOffset.UtcNow
        };

        db.HistoryEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
        return entry;
    }
}
