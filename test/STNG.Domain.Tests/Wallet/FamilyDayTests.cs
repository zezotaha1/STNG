using System;
using Xunit;

namespace STNG.Wallet;

public class FamilyDayTests
{
    [Fact]
    public void Timezone_change_waits_for_old_midnight_and_preserves_earned_expiry()
    {
        var family = Guid.NewGuid();
        var transition = new DateTime(2026,12,7,0,0,0,DateTimeKind.Utc);
        FamilyTimePolicy Policy(DateTime start,string zone,int rollover) => new()
        { FamilyId = family,EffectiveFrom = start,TimeZoneId = zone,DailyBaseMinutes = 15,RewardRolloverDays = rollover };
        var first = Policy(transition.AddDays(-10),"UTC",1);
        var next = Policy(transition,"Tokyo Standard Time",0);
        var before = FamilyDay.Resolve([first,next],family,transition.AddMinutes(-1));
        var after = FamilyDay.Resolve([first,next],family,transition);
        Assert.Equal(transition,before.EndUtc);
        Assert.Equal(transition.AddDays(1),before.RewardExpiryUtc);
        Assert.Equal(transition,after.StartUtc);
        Assert.Equal(transition.AddHours(15),after.EndUtc);
        Assert.Throws<InvalidOperationException>(() => FamilyDay.Resolve([first,Policy(transition.AddHours(-1),"UTC",0)],family,transition));
    }
}
