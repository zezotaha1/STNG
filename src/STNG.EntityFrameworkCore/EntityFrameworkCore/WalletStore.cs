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

public class WalletStore(IDbContextProvider<STNGDbContext> contexts, IClock clock, IGuidGenerator ids, IFamilyDaySchedule schedule,
    Microsoft.Extensions.Options.IOptionsMonitor<ReconciliationExperiment> experiments, Volo.Abp.BackgroundJobs.IBackgroundJobManager jobs) : ITransientDependency
{
    public async Task<long> BalanceAsync(Guid family, Guid child, CancellationToken token)
    {
        var lots = await LotsAsync(await contexts.GetDbContextAsync(),family,child,clock.Now,token);
        return new WalletAllocation(family,child,lots,clock.Now).AvailableMinutes;
    }

    private static Task LockAsync(STNGDbContext db, Guid child, CancellationToken token)
    {
        var key = "stng.wallet." + child.ToString("N");
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource={key}, @LockMode='Exclusive', @LockOwner='Transaction'; IF @result < 0 THROW 51000, 'Wallet lock failed', 1;",token);
    }

    public sealed record PermitStatus(Guid PermitId, DateTime EndsAt, string State,
        DateTime? TerminationRequestedAt, DateTime? EndedByDeviceAt);

    public static PermitStatus Status(UsagePermit permit, DateTime now) =>
        new(permit.Id, permit.EndsAt, permit.EndedByDeviceAt.HasValue ? "endedByDevice" :
            now >= permit.EndsAt ? "expired" : !permit.Active ? "closed" :
            permit.TerminationRequestedAt.HasValue ? "terminationRequested" : "active",
            permit.TerminationRequestedAt, permit.EndedByDeviceAt);

    public async Task<PermitStatus?> RequestTerminationAsync(Guid family, Guid child, Guid permitId, Guid parent, CancellationToken token)
    {
        var db = await contexts.GetDbContextAsync();
        await LockAsync(db,child,token);
        var permit = await db.UsagePermits.SingleOrDefaultAsync(p => p.Id == permitId && p.ChildId == child && p.FamilyId == family,token);
        if (permit == null) return null;
        var now = clock.Now;
        permit.RequestTermination(parent,now);
        await db.SaveChangesAsync(token);
        return Status(permit,now);
    }

    public async Task<PermitStatus?> EndByDeviceAsync(Guid family, Guid child, Guid device, Guid permitId, CancellationToken token)
    {
        var db = await contexts.GetDbContextAsync();
        await LockAsync(db,child,token);
        var permit = await db.UsagePermits.SingleOrDefaultAsync(p => p.Id == permitId && p.ChildId == child &&
            p.FamilyId == family && p.DeviceId == device,token);
        if (permit == null) return null;
        var now = clock.Now;
        permit.EndByDevice(now);
        await db.SaveChangesAsync(token);
        return Status(permit,now);
    }

    public async Task<UsagePermit?> IssueAsync(Guid family, Guid child, Guid device, Guid request, int requested, CancellationToken token)
    {
        if (requested <= 0 || request == Guid.Empty || device == Guid.Empty) return null;
        var db = await contexts.GetDbContextAsync();
        await LockAsync(db,child,token);
        var now = clock.Now;
        var previous = await db.UsagePermits.SingleOrDefaultAsync(p => p.ChildId == child && p.RequestId == request,token);
        if (previous != null) return previous.DeviceId == device && previous.FamilyId == family &&
            previous.RequestedMinutes == requested && previous.Active && previous.EndsAt > now ? previous : null;
        var permits = db.UsagePermits.Where(p => p.ChildId == child && p.Active);
        await permits.Where(p => p.EndsAt <= now).ExecuteUpdateAsync(set => set.SetProperty(p => p.Active,false),token);
        if (await permits.AnyAsync(token)) return null;
        var day = schedule.Current(family,now);
        var window = schedule.UsageWindow(family,child,now);
        if (day == null || window == null || window.MaximumPermitMinutes <= 0) return null;
        var boundary = day.EndUtc < window.End.UtcDateTime ? day.EndUtc : window.End.UtcDateTime;
        var lots = await LotsAsync(db,family,child,now,token);
        var wallet = new WalletAllocation(family,child,lots,now);
        var minutes = (int)Math.Min(Math.Min(requested,window.MaximumPermitMinutes),
            Math.Min(wallet.AvailableMinutes,Math.Floor((boundary - now).TotalMinutes)));
        if (minutes <= 0) return null;
        var allocation = wallet.Allocate(minutes);
        var firstExpiry = lots.Where(l => allocation.Any(a => a.LotId == l.Id)).Min(l => l.ExpiresAt);
        minutes = (int)Math.Min(minutes,Math.Floor((firstExpiry - now).TotalMinutes));
        if (minutes <= 0) return null;
        var permit = new UsagePermit(ids.Create(),family,child,device,request,requested,now,now.AddMinutes(minutes));
        var experiment = experiments.CurrentValue;
        if (experiment.ChargeFullReservationProvisionally && experiment.Grace is TimeSpan grace)
        {
            permit.ScheduleReconciliation(grace);
            await jobs.EnqueueAsync(new ReconcilePermitArgs(child,permit.Id),delay:permit.ReconcileAfter!.Value-now);
        }
        db.UsagePermits.Add(permit);
        int order = 0;
        foreach (var debit in wallet.Allocate(minutes))
            db.PermitReservations.Add(new PermitReservation(ids.Create(),permit.Id,lots.Single(l => l.Id == debit.LotId),debit.Minutes,order++));
        await db.SaveChangesAsync(token);
        return permit;
    }

    public async Task<bool> ReceiveAsync(Guid family, Guid child, Guid device, Guid permitId, Guid report, int minutes, CancellationToken token)
    {
        var db = await contexts.GetDbContextAsync();
        await LockAsync(db,child,token);
        var permit = await db.UsagePermits.SingleOrDefaultAsync(p => p.Id == permitId && p.FamilyId == family &&
            p.ChildId == child && p.DeviceId == device,token);
        if (permit == null || !permit.Receive(report,minutes,clock.Now)) return false;
        await db.SaveChangesAsync(token);
        return true;
    }

    public async Task ProvisionalAsync(Guid child, Guid permitId, CancellationToken token)
    {
        var db = await contexts.GetDbContextAsync();
        await LockAsync(db,child,token);
        var permit = await db.UsagePermits.SingleOrDefaultAsync(p => p.Id == permitId && p.ChildId == child,token);
        if (permit == null || permit.ProvisionalAt.HasValue || permit.SettledMinutes.HasValue ||
            !permit.ReconcileAfter.HasValue || permit.ReconcileAfter > clock.Now) return;
        var holds = await db.PermitReservations.Where(h => h.PermitId == permitId).ToListAsync(token);
        if (holds.Count == 0) throw new InvalidOperationException("Reservation missing.");
        permit.MarkProvisional(clock.Now);
        var operationId = ids.Create();
        foreach (var hold in holds)
        {
            if (hold.Source == TimeSource.MissionReward)
            {
                var reward = await db.MissionAssignments.SingleAsync(a => a.Id == hold.LotId && a.ChildId == child && a.FamilyId == permit.FamilyId,token);
                reward.SettleReservedReward(hold.Minutes);
            }
            db.WalletEntries.Add(new WalletEntry(ids.Create(),permit.FamilyId,child,Guid.Empty,operationId,hold.LotId,
                hold.Source,-hold.Minutes,"Provisional usage",hold.ExpiresAt,permitId));
        }
        await db.SaveChangesAsync(token);
    }

    // This internal operation takes a report whose authenticity has already been verified.
    public async Task<bool> SettleVerifiedAsync(Guid family, Guid child, Guid device, Guid permitId, Guid reportId, int used, CancellationToken token)
    {
        var db = await contexts.GetDbContextAsync();
        await LockAsync(db,child,token);
        var permit = await db.UsagePermits.SingleOrDefaultAsync(p => p.Id == permitId && p.ChildId == child &&
            p.FamilyId == family && p.DeviceId == device,token);
        if (permit == null || reportId == Guid.Empty || used < 0) return false;
        if (permit.SubmittedReportId.HasValue && (permit.SubmittedReportId != reportId || permit.SubmittedMinutes != used)) return false;
        if (permit.SettledMinutes.HasValue) return permit.ReportId == reportId && permit.SettledMinutes == used;
        var holds = await db.PermitReservations.Where(h => h.PermitId == permitId).OrderBy(h => h.AllocationOrder).ToListAsync(token);
        if (holds.Count == 0 || used > holds.Sum(h => h.Minutes) || used > (clock.Now - permit.StartedAt).TotalMinutes) return false;
        permit.Settle(reportId,used);
        var remaining = used;
        var operationId = ids.Create();
        foreach (var hold in holds)
        {
            if (remaining == 0 && !permit.ProvisionalAt.HasValue) break;
            var charged = Math.Min(remaining,hold.Minutes);
            if (hold.Source == TimeSource.MissionReward)
            {
                var reward = await db.MissionAssignments.SingleAsync(a => a.Id == hold.LotId && a.ChildId == child && a.FamilyId == family,token);
                if (!permit.ProvisionalAt.HasValue) reward.SettleReservedReward(charged);
                else if (hold.Minutes > charged) reward.CorrectProvisionalReward(hold.Minutes - charged);
            }
            var adjustment = permit.ProvisionalAt.HasValue ? hold.Minutes - charged : -charged;
            if (adjustment != 0)
                db.WalletEntries.Add(new WalletEntry(ids.Create(),family,child,Guid.Empty,operationId,hold.LotId,hold.Source,
                    adjustment,permit.ProvisionalAt.HasValue ? "Verified usage correction" : "Confirmed usage",hold.ExpiresAt,permitId));
            remaining -= charged;
        }
        await db.SaveChangesAsync(token);
        return true;
    }

    public async Task<bool> AdjustAsync(Guid family, Guid child, Guid actor, Guid request, int minutes,
        string reason, Func<DateTime,Task<DateTime>> giftExpiry, CancellationToken token)
    {
        var db = await contexts.GetDbContextAsync();
        await LockAsync(db,child,token);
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
        var reserved = await (from hold in db.PermitReservations
            join permit in db.UsagePermits on hold.PermitId equals permit.Id
            where permit.ChildId == child && permit.FamilyId == family && permit.SettledMinutes == null && permit.ProvisionalAt == null
            group hold by hold.LotId into holds select new { Lot = holds.Key, Minutes = holds.Sum(h => h.Minutes) })
            .ToDictionaryAsync(h => h.Lot,h => h.Minutes,token);
        return lots.Select(l => l with { ReservedMinutes = reserved.GetValueOrDefault(l.Id) }).ToList();
    }
}
