using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;

namespace STNG.Wallet;

public enum TimeSource { DailyBase, MissionReward, Gift }
public sealed record TimeLot(Guid Id, Guid FamilyId, Guid ChildId, TimeSource Source,
    DateTime ExpiresAt, int RemainingMinutes, int ReservedMinutes);
public sealed record LotDebit(Guid LotId, int Minutes);

public sealed class WalletAllocation
{
    private readonly TimeLot[] available;
    public long AvailableMinutes => available.Sum(lot => (long)lot.RemainingMinutes - lot.ReservedMinutes);

    public WalletAllocation(Guid familyId, Guid childId, IEnumerable<TimeLot> lots, DateTime now)
    {
        var source = lots.ToArray();
        if (familyId == Guid.Empty || childId == Guid.Empty || source.Select(lot => lot.Id).Distinct().Count() != source.Length ||
            source.Any(lot => lot.Id == Guid.Empty || lot.FamilyId != familyId || lot.ChildId != childId ||
                !Enum.IsDefined(lot.Source) || lot.ReservedMinutes < 0 || lot.RemainingMinutes < lot.ReservedMinutes))
            throw new BusinessException("STNG.Wallet:InvalidLot");
        available = source.Where(lot => lot.ExpiresAt > now && lot.RemainingMinutes > lot.ReservedMinutes)
            .OrderBy(lot => lot.ExpiresAt).ThenBy(lot => lot.Source != TimeSource.DailyBase).ThenBy(lot => lot.Id).ToArray();
    }

    public IReadOnlyList<LotDebit> Allocate(int minutes)
    {
        if (minutes <= 0 || minutes > AvailableMinutes) throw new BusinessException("STNG.Wallet:InsufficientAvailableTime");
        var debits = new List<LotDebit>();
        foreach (var lot in available)
        {
            var debit = Math.Min(minutes, lot.RemainingMinutes - lot.ReservedMinutes);
            debits.Add(new LotDebit(lot.Id, debit));
            minutes -= debit;
            if (minutes == 0) break;
        }
        return debits;
    }
}
