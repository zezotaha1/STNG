using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace STNG.Missions;

// UTC earning windows are supplied by the family's rollover schedule. Missing or overlapping
// windows leave the durable request pending so a retry can use corrected schedule data.
public class RewardExpiryOptions
{
    public List<STNG.Wallet.ChildUsageWindow> UsageWindows { get; set; } = [];
    public List<STNG.Wallet.FamilyTimePolicy> Policies { get; set; } = [];
    public List<RewardEarningWindow> Windows { get; set; } = [];
}

public class RewardEarningWindow
{
    public Guid FamilyId { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public class FamilyRewardExpiry(IOptionsMonitor<RewardExpiryOptions> options) : IFamilyRewardExpiry, STNG.Wallet.IFamilyDaySchedule, ITransientDependency
{
    public STNG.Wallet.ChildUsageWindow? UsageWindow(Guid family, Guid child, DateTime instant) =>
        options.CurrentValue.UsageWindows.SingleOrDefault(w => w.FamilyId == family && w.ChildId == child &&
            w.Start <= DateTime.SpecifyKind(instant, DateTimeKind.Utc) && DateTime.SpecifyKind(instant, DateTimeKind.Utc) < w.End);

    public STNG.Wallet.FamilyDay? Current(Guid family, DateTime instant) => options.CurrentValue.Policies.Any(p => p.FamilyId == family && p.EffectiveFrom <= DateTime.SpecifyKind(instant,DateTimeKind.Utc))
        ? STNG.Wallet.FamilyDay.Resolve(options.CurrentValue.Policies,family,instant) : null;

    public Task<DateTime> OriginalExpiryAsync(Guid familyId, DateTime earnedAt)
    {
        var utc = DateTime.SpecifyKind(earnedAt, DateTimeKind.Utc);
        var window = options.CurrentValue.Windows.SingleOrDefault(w => w.FamilyId == familyId &&
            w.Start <= utc && utc < w.End);
        if (window == null) return Task.FromResult(STNG.Wallet.FamilyDay.Resolve(options.CurrentValue.Policies,familyId,utc).RewardExpiryUtc);
        if (window.ExpiresAt < window.End)
            throw new InvalidOperationException("The family reward expiry schedule is incomplete.");
        return Task.FromResult(window.ExpiresAt.UtcDateTime);
    }
}
