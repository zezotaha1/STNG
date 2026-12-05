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
    public List<RewardEarningWindow> Windows { get; set; } = [];
}

public class RewardEarningWindow
{
    public Guid FamilyId { get; set; }
    public DateTimeOffset Start { get; set; }
    public DateTimeOffset End { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

public class FamilyRewardExpiry(IOptionsMonitor<RewardExpiryOptions> options) : IFamilyRewardExpiry, ITransientDependency
{
    public Task<DateTime> OriginalExpiryAsync(Guid familyId, DateTime earnedAt)
    {
        var utc = DateTime.SpecifyKind(earnedAt, DateTimeKind.Utc);
        var window = options.CurrentValue.Windows.SingleOrDefault(w => w.FamilyId == familyId &&
            w.Start <= utc && utc < w.End);
        if (window == null || window.ExpiresAt < window.End)
            throw new InvalidOperationException("The family reward expiry schedule is incomplete.");
        return Task.FromResult(window.ExpiresAt.UtcDateTime);
    }
}
