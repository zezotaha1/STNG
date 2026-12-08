using System;
using Volo.Abp;
using Xunit;

namespace STNG.Wallet;

public class WalletAllocationTests
{
    [Fact]
    public void Earliest_expiry_then_base_time_precedence_preserves_reserved_minutes()
    {
        var child = Guid.NewGuid();
        var family = Guid.NewGuid();
        var now = DateTime.UtcNow;
        TimeLot Lot(TimeSource source,int days,int reserved) =>
            new(Guid.NewGuid(),family,child,source,now.AddDays(days),10,reserved);
        var early = Lot(TimeSource.MissionReward,1,7);
        var daily = Lot(TimeSource.DailyBase,2,4);
        var gift = Lot(TimeSource.Gift,2,1);
        var wallet = new WalletAllocation(family,child,[gift,daily,early,Lot(TimeSource.Gift,0,0)],now);
        Assert.Equal(18,wallet.AvailableMinutes);
        Assert.Equal(new[] { new LotDebit(early.Id,3),new LotDebit(daily.Id,6),new LotDebit(gift.Id,3) },wallet.Allocate(12));
        Assert.Throws<BusinessException>(() => wallet.Allocate(19));
        Assert.Throws<BusinessException>(() => new WalletAllocation(Guid.NewGuid(),child,[gift],now));
        Assert.Throws<BusinessException>(() => new WalletAllocation(family,Guid.NewGuid(),[gift],now));
    }
}
