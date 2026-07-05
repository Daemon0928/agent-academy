using AgentAcademy.Core.Entities;
using AgentAcademy.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AgentAcademy.Infrastructure.Ai;

public enum AiUsageKind { TutorMessage, Grading }

/// <summary>
/// Per-profile daily AI budget for the public demo. Owner profiles are unmetered.
/// </summary>
public class AiUsageService(AppDbContext db, IOptions<AiOptions> options)
{
    public async Task<bool> TryConsumeAsync(Guid profileId, AiUsageKind kind, CancellationToken ct = default)
    {
        var profile = await db.Profiles.FindAsync([profileId], ct);
        if (profile is { IsOwner: true }) return true;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var usage = await db.AiUsage.FirstOrDefaultAsync(u => u.ProfileId == profileId && u.Day == today, ct);
        if (usage is null)
        {
            usage = new AiUsage { ProfileId = profileId, Day = today };
            db.AiUsage.Add(usage);
        }

        var budget = options.Value.Budget;
        switch (kind)
        {
            case AiUsageKind.TutorMessage when usage.TutorMessages >= budget.TutorMessagesPerDay:
            case AiUsageKind.Grading when usage.Gradings >= budget.GradingsPerDay:
                return false;
            case AiUsageKind.TutorMessage:
                usage.TutorMessages++;
                break;
            case AiUsageKind.Grading:
                usage.Gradings++;
                break;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<(int TutorRemaining, int GradingRemaining)> RemainingAsync(Guid profileId, CancellationToken ct = default)
    {
        var budget = options.Value.Budget;
        var profile = await db.Profiles.FindAsync([profileId], ct);
        if (profile is { IsOwner: true }) return (int.MaxValue, int.MaxValue);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var usage = await db.AiUsage.FirstOrDefaultAsync(u => u.ProfileId == profileId && u.Day == today, ct);
        return (
            Math.Max(0, budget.TutorMessagesPerDay - (usage?.TutorMessages ?? 0)),
            Math.Max(0, budget.GradingsPerDay - (usage?.Gradings ?? 0)));
    }
}
