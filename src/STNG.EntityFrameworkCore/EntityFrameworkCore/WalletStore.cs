using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using STNG.Missions;
using STNG.Wallet;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.Guids;
using Volo.Abp.Timing;

namespace STNG.EntityFrameworkCore;

public class WalletStore(IDbContextProvider<STNGDbContext> contexts, IClock clock, IGuidGenerator ids, IFamilyDaySchedule schedule) : ITransientDependency
{
    public async Task<long> BalanceAsync(Guid family, Guid child, CancellationToken token)
    {
        var lots = await LotsAsync(await contexts.GetDbContextAsync(),family,child,clock.Now,token);
        return new WalletAllocation(family,child,lots,clock.Now).AvailableMinutes;
    }

    public async Task<bool> AdjustAsync(Guid family, Guid child, Guid actor, Guid request, int minutes,
        string reason, Func<DateTime,Task<DateTime>> giftExpiry, CancellationToken token)
    {
        var db = await contexts.GetDbContextAsync();
        var key = "stng.wallet." + child.ToString("N");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource={key}, @LockMode='Exclusive', @LockOwner='Transaction'; IF @result < 0 THROW 51000, 'Wallet lock failed', 1;",token);
        var prior = await db.WalletEntries.Where(e => e.ChildId == child && e.FamilyId == family &&
            e.RequestId == request).ToListAsync(token);
        if (prior.Count > 0) return prior.Sum(e => (long)e.Minutes) == minutes &&
            prior.All(e => e.Reason == reason && e.ActorParentId == actor);
        var now = clock.Now;
        if (minutes > 0)
        {
            var expiry = await giftExpiry(now);
            db.WalletEntries.Add(new WalletEntry(ids.Create(),family,child,actor,request,ids.Create(),
                TimeSource.Gift,minutes,reason,expiry));
        }
        else
        {
            var lots = await LotsAsync(db,family,child,now,token);
            var wallet = new WalletAllocation(family,child,lots,now);
            if (wallet.AvailableMinutes < -(long)minutes) return false;
            foreach (var debit in wallet.Allocate(-minutes))
            {
                var lot = lots.Single(l => l.Id == debit.LotId);
                if (lot.Source == TimeSource.MissionReward)
                {
                    var assignment = await db.MissionAssignments.SingleAsync(a => a.Id == lot.Id && a.FamilyId == family && a.ChildId == child,token);
                    assignment.SpendRewardMinutes(debit.Minutes,now);
                }
                db.WalletEntries.Add(new WalletEntry(ids.Create(),family,child,actor,request,lot.Id,lot.Source,
                    -debit.Minutes,reason,lot.ExpiresAt));
            }
        }
        await db.SaveChangesAsync(token);
        return true;
    }

    private async Task<List<TimeLot>> LotsAsync(STNGDbContext db, Guid family, Guid child, DateTime now, CancellationToken token)
    {
        var rows = await db.WalletEntries.Where(e => e.FamilyId == family && e.ChildId == child &&
            e.ExpiresAt > now && e.Source != TimeSource.MissionReward).GroupBy(e => new { e.LotId,e.Source,e.ExpiresAt })
            .Select(g => new { g.Key,gross = g.Sum(e => e.Minutes) }).ToListAsync(token);
        var lots = rows.Where(r => r.Key.Source == TimeSource.Gift).Select(r => new TimeLot(r.Key.LotId,family,child,r.Key.Source,r.Key.ExpiresAt,r.gross,0)).ToList();
        var day = schedule.Current(family,now);
        if (day?.DailyBaseMinutes is int daily)
        {
            // The same child and family-day boundary identify the daily allowance on every device.
            var key = System.Text.Encoding.UTF8.GetBytes(child.ToString("N") + "/" + day.StartUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var lotId = new Guid(System.Security.Cryptography.SHA256.HashData(key).AsSpan(0,16));
            var debits = rows.Where(r => r.Key.Source == TimeSource.DailyBase && r.Key.LotId == lotId).Sum(r => r.gross);
            lots.Add(new TimeLot(lotId,family,child,TimeSource.DailyBase,day.EndUtc,daily + debits,0));
        }
        var rewards = await db.MissionAssignments.Where(a => a.FamilyId == family && a.ChildId == child &&
            a.State == AssignmentState.Completed && a.RewardVersion == a.CompletionVersion && a.RewardExpiresAt > now &&
            (!a.RequiresParentRewardApproval || a.RewardApprovedBy != null)).Select(a => new TimeLot(a.Id,family,child,
                TimeSource.MissionReward,a.RewardExpiresAt!.Value,a.FixedRewardMinutes-a.UsedRewardMinutes,0)).ToListAsync(token);
        lots.AddRange(rewards);
        return lots;
    }
}
