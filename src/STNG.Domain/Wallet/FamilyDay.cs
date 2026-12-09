using System;
using System.Collections.Generic;
using System.Linq;

namespace STNG.Wallet;

public sealed class FamilyTimePolicy
{
    public Guid FamilyId { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public string TimeZoneId { get; set; } = "";
    public int? RewardRolloverDays { get; set; }
    public int? DailyBaseMinutes { get; set; }
}

public interface IFamilyDaySchedule
{
    ChildUsageWindow? UsageWindow(Guid family, Guid child, DateTime instant);
    FamilyDay? Current(Guid family, DateTime instant);
}

public sealed record FamilyDay(DateTime StartUtc, DateTime EndUtc, DateTime RewardExpiryUtc, int? DailyBaseMinutes)
{
    public static FamilyDay Resolve(IEnumerable<FamilyTimePolicy> policies, Guid family, DateTime instant)
    {
        var utc = DateTime.SpecifyKind(instant,DateTimeKind.Utc);
        var history = policies.Where(p => p.FamilyId == family && p.EffectiveFrom <= utc).OrderBy(p => p.EffectiveFrom).ToList();
        if (history.Count == 0) throw new InvalidOperationException("No effective family day policy.");
        TimeZoneInfo? prior = null;
        foreach (var item in history)
        {
            if (prior != null && TimeZoneInfo.ConvertTime(item.EffectiveFrom,prior).TimeOfDay != TimeSpan.Zero)
                throw new InvalidOperationException("Family policy changes require the previous family day to end.");
            prior = TimeZoneInfo.FindSystemTimeZoneById(item.TimeZoneId);
        }
        var policy = history.Last();
        if (policy.RewardRolloverDays is null or < 0 || policy.DailyBaseMinutes < 0)
            throw new InvalidOperationException("Incomplete family rollover policy.");
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc,prior!).Date;
        DateTime Midnight(DateTime day)
        {
            var time = DateTime.SpecifyKind(day,DateTimeKind.Unspecified);
            if (prior!.IsInvalidTime(time) || prior.IsAmbiguousTime(time))
                throw new InvalidOperationException("Unresolved local midnight.");
            return TimeZoneInfo.ConvertTimeToUtc(time,prior);
        }
        var start = Midnight(local);
        return new FamilyDay(start < policy.EffectiveFrom.UtcDateTime ? policy.EffectiveFrom.UtcDateTime : start,
            Midnight(local.AddDays(1)), Midnight(local.AddDays(1d + policy.RewardRolloverDays.Value)),policy.DailyBaseMinutes);
    }
}
