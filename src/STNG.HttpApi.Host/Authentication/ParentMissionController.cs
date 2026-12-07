using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using STNG.Children;
using STNG.Families;
using STNG.Lessons;
using STNG.Missions;
using Volo.Abp.AspNetCore.Mvc;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace STNG.Authentication;

public record AssignMission(Guid RequestId, MissionCondition Condition, Guid? LessonRevisionId, decimal? PassingPercentage, int FixedRewardMinutes = 0, bool RequiresParentRewardApproval = false, string? Title = null, string? Instructions = null);
public record WalletAdjustment(Guid RequestId, int Minutes, string Reason);
public record MissionVersion(int ExpectedVersion);

[Authorize(Policy = "ParentBearer"), ApiController, UnitOfWork(true)]
[Route("api/families/{familyId:guid}/children/{childId:guid}/missions")]
public class ParentMissionController(FamilyManager parents, IRepository<Family, Guid> families,
    IRepository<ChildProfile, Guid> children, IRepository<LessonRevision, Guid> revisions, IRepository<Lesson, Guid> lessons,
    IRepository<ChildMissionAssignment, Guid> assignments) : AbpControllerBase
{
    private async Task<IActionResult?> Check(Guid familyId, Guid childId, CancellationToken token)
    {
        var parent = await parents.GetParentByUserIdAsync(CurrentUser.GetId(),token);
        var query = await families.WithDetailsAsync(f => f.Members);
        var family = await query.SingleOrDefaultAsync(f => f.Id == familyId &&
            f.Members.Any(m => m.ParentId == parent.Id && m.Status == FamilyMemberStatus.Active),token);
        if (family == null) return NotFound();
        family.EnsureActive();
        if (family.RequireMember(parent.Id).Role == FamilyMemberRole.Member) return Forbid();
        if (!await children.AnyAsync(c => c.Id == childId && c.FamilyId == familyId && c.Status == ChildStatus.Active,token)) return NotFound();
        return null;
    }

    [HttpGet("~/api/families/{familyId:guid}/children/{childId:guid}/usage/permits/current")]
    public async Task<IActionResult> CurrentPermit(Guid familyId, Guid childId,
        [FromServices] IRepository<STNG.Wallet.UsagePermit,Guid> permits, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        var now = Clock.Now;
        var permit = await permits.FindAsync(p => p.FamilyId == familyId && p.ChildId == childId && p.Active && p.EndsAt > now,cancellationToken:token);
        return permit == null ? NoContent() : Ok(STNG.EntityFrameworkCore.WalletStore.Status(permit,now));
    }

    [HttpPost("~/api/families/{familyId:guid}/children/{childId:guid}/usage/permits/{permitId:guid}/request-termination")]
    public async Task<IActionResult> RequestTermination(Guid familyId, Guid childId, Guid permitId,
        [FromServices] STNG.EntityFrameworkCore.WalletStore wallet, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        var parent = await parents.GetParentByUserIdAsync(CurrentUser.GetId(),token);
        var result = await wallet.RequestTerminationAsync(familyId,childId,permitId,parent.Id,token);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpGet("~/api/families/{familyId:guid}/children/{childId:guid}/usage/permits/{permitId:guid}/settlement")]
    public async Task<IActionResult> Settlement(Guid familyId, Guid childId, Guid permitId,
        [FromServices] IRepository<STNG.Wallet.UsagePermit,Guid> permits, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        var permit = await permits.FindAsync(p => p.Id == permitId && p.FamilyId == familyId && p.ChildId == childId,cancellationToken:token);
        if (permit == null) return NotFound();
        return Ok(new { usage = STNG.EntityFrameworkCore.WalletStore.Status(permit,Clock.Now), permit.ReceivedAt, permit.SubmittedMinutes, permit.ProvisionalAt,
            provisionalMinutes = permit.ProvisionalAt.HasValue ? (int?)(permit.EndsAt - permit.StartedAt).TotalMinutes : null,
            confirmedMinutes = permit.SettledMinutes });
    }

    [HttpGet("~/api/families/{familyId:guid}/children/{childId:guid}/wallet")]
    public async Task<IActionResult> Balance(Guid familyId, Guid childId, [FromServices] STNG.EntityFrameworkCore.WalletStore wallet, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        return Ok(new { availableMinutes = await wallet.BalanceAsync(familyId,childId,token) });
    }

    [HttpPost("~/api/families/{familyId:guid}/children/{childId:guid}/wallet/adjustments")]
    public async Task<IActionResult> Adjust(Guid familyId, Guid childId, WalletAdjustment input,
        [FromServices] STNG.EntityFrameworkCore.WalletStore wallet, [FromServices] IFamilyRewardExpiry expiry, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        if (input.RequestId == Guid.Empty || input.Minutes is 0 or int.MinValue ||
            string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Length > 512) return BadRequest();
        var actor = await parents.GetParentByUserIdAsync(CurrentUser.GetId(),token);
        var applied = await wallet.AdjustAsync(familyId,childId,actor.Id,input.RequestId,input.Minutes,
            input.Reason.Trim(),now => expiry.OriginalExpiryAsync(familyId,now),token);
        return applied ? Ok(new { input.RequestId }) : Conflict();
    }

    [HttpPost]
    public async Task<IActionResult> Create(Guid familyId, Guid childId, AssignMission input,
        [FromServices] Volo.Abp.EntityFrameworkCore.IDbContextProvider<STNG.EntityFrameworkCore.STNGDbContext> contexts, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        if (input.RequestId == Guid.Empty) return BadRequest();
        var title = input.Title?.Trim();
        var instructions = input.Instructions?.Trim();
        var db = await contexts.GetDbContextAsync();
        var key = $"mission-create:{familyId:N}:{childId:N}:{input.RequestId:N}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource={key}, @LockMode='Exclusive', @LockOwner='Transaction'; IF @r < 0 THROW 51000, 'Mission creation lock failed', 1;",token);
        var existing = await assignments.FindAsync(a => a.ChildId == childId && a.FamilyId == familyId &&
            a.CreationRequestId == input.RequestId,cancellationToken:token);
        if (existing != null) return existing.Title == title && existing.Instructions == instructions && existing.Condition == input.Condition && existing.LessonRevisionId == input.LessonRevisionId &&
            existing.PassingPercentage == input.PassingPercentage && existing.FixedRewardMinutes == input.FixedRewardMinutes &&
            existing.RequiresParentRewardApproval == input.RequiresParentRewardApproval ? Ok(new { existing.Id }) : Conflict();
        if (!ChildMissionAssignment.IsValidContent(input.Condition,title,instructions)) return BadRequest();
        if (input.LessonRevisionId.HasValue)
        {
            var revision = await revisions.FindAsync(input.LessonRevisionId.Value,cancellationToken:token);
            if (revision?.Quiz == null || !await lessons.AnyAsync(l => l.Id == revision.LessonId &&
                l.FamilyId == familyId && l.CurrentRevisionId == revision.Id && l.ArchivedAt == null,token)) return NotFound();
        }
        var assignment = new ChildMissionAssignment(GuidGenerator.Create(),familyId,childId,input.RequestId,
            input.Condition,input.LessonRevisionId,input.PassingPercentage,input.FixedRewardMinutes,input.RequiresParentRewardApproval,title,instructions);
        await assignments.InsertAsync(assignment,autoSave:true,cancellationToken:token);
        return Ok(new { assignment.Id });
    }

    [HttpPost("{id:guid}/reward/approve")]
    public async Task<IActionResult> Approve(Guid familyId, Guid childId, Guid id, MissionVersion input, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        var query = (await assignments.GetQueryableAsync()).Where(a => a.Id == id && a.FamilyId == familyId && a.ChildId == childId);
        if (!await query.AnyAsync(token)) return NotFound();
        if (input.ExpectedVersion <= 0) return Conflict();
        var actor = await parents.GetParentByUserIdAsync(CurrentUser.GetId(),token);
        var current = query.Where(a => a.RequiresParentRewardApproval && a.State == AssignmentState.Completed &&
            a.CompletionVersion == input.ExpectedVersion && a.RewardVersion == input.ExpectedVersion);
        var stamp = Guid.NewGuid().ToString("N");
        var changed = await current.Where(a => a.RewardApprovedBy == null).ExecuteUpdateAsync(setters => setters
            .SetProperty(a => a.RewardApprovedBy,actor.Id).SetProperty(a => a.ConcurrencyStamp,stamp),token);
        if (changed == 0 && !await current.AnyAsync(a => a.RewardApprovedBy != null,token)) return Conflict();
        return Ok(new { id, rewardVersion = input.ExpectedVersion });
    }

    [HttpPost("{id:guid}/reopen")]
    public async Task<IActionResult> Reopen(Guid familyId, Guid childId, Guid id, MissionVersion input, CancellationToken token)
    {
        var denied = await Check(familyId,childId,token);
        if (denied != null) return denied;
        var assignment = await assignments.FindAsync(a => a.Id == id && a.FamilyId == familyId && a.ChildId == childId,cancellationToken:token);
        if (assignment == null) return NotFound();
        if (assignment.State != AssignmentState.Completed || assignment.CompletionVersion != input.ExpectedVersion) return Conflict();
        assignment.Reopen(input.ExpectedVersion);
        await assignments.UpdateAsync(assignment,autoSave:true,cancellationToken:token);
        return Ok(new { assignment.Id, assignment.CompletionVersion });
    }
}
