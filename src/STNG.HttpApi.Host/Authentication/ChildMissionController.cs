using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Validation.AspNetCore;
using STNG.Assessments;
using STNG.ChildDevices;
using STNG.Lessons;
using STNG.Missions;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace STNG.Authentication;

public record SubmitUsageReport(Guid ReportId, [property: System.Text.Json.Serialization.JsonRequired] int UsedMinutes);
public record RequestUsagePermit(Guid RequestId, int Minutes);
public record CompleteMission(Guid RequestId, int ExpectedVersion, Guid? AttemptId);

[ApiController, DisableAuditing, UnitOfWork(true), ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[Authorize(AuthenticationSchemes=OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)]
[Route("api/child/missions")]
public class ChildMissionController(ChildSessionManager manager, IRepository<ChildMissionAssignment, Guid> assignments,
    IRepository<MissionRewardRequest, Guid> requests, IRepository<LessonRevision, Guid> revisions,
    IRepository<Lesson, Guid> lessons, IRepository<LessonAttempt, Guid> attempts, Volo.Abp.BackgroundJobs.IBackgroundJobManager jobs) : DeviceAuthenticatedController(manager)
{
    private async Task<ChildMissionAssignment?> Find(Guid id, Guid child, Guid family, CancellationToken token) =>
        await assignments.FindAsync(a => a.Id == id && a.ChildId == child && a.FamilyId == family,cancellationToken:token);

    [ChildDeviceAccess,HttpGet("~/api/child/usage/settings")]
    public async Task<IActionResult> UsageSettings([FromServices] STNG.Wallet.IFamilyDaySchedule schedule, CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var now = Clock.Now;
        var day = schedule.Current(child.FamilyId,now);
        var window = schedule.UsageWindow(child.FamilyId,child.Id,now);
        return Ok(new
        {
            day = day == null ? null : new { day.StartUtc, day.EndUtc, day.DailyBaseMinutes },
            window = window == null ? null : new { startUtc = window.Start.UtcDateTime, endUtc = window.End.UtcDateTime, window.MaximumPermitMinutes }
        });
    }

    [ChildDeviceAccess,HttpGet("~/api/child/usage/permits/{permitId:guid}")]
    public async Task<IActionResult> GetPermit(Guid permitId,[FromServices] IRepository<STNG.Wallet.UsagePermit,Guid> permits,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var (child,session) = current.Value;
        var permit = await permits.FindAsync(p => p.Id == permitId && p.FamilyId == child.FamilyId &&
            p.ChildId == child.Id && p.DeviceId == session.DeviceId,cancellationToken:token);
        return permit == null ? NotFound() : Ok(STNG.EntityFrameworkCore.WalletStore.Status(permit,Clock.Now));
    }

    [ChildDeviceAccess,HttpPost("~/api/child/usage/permits/{permitId:guid}/end")]
    public async Task<IActionResult> EndPermit(Guid permitId,[FromServices] STNG.EntityFrameworkCore.WalletStore wallet,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var (child,session) = current.Value;
        var result = await wallet.EndByDeviceAsync(child.FamilyId,child.Id,session.DeviceId,permitId,token);
        return result == null ? NotFound() : Ok(result);
    }

    [ChildDeviceAccess,HttpPost("~/api/child/usage/permits/{permitId:guid}/reports")]
    public async Task<IActionResult> Report(Guid permitId,SubmitUsageReport input,[FromServices] STNG.EntityFrameworkCore.WalletStore wallet,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var context = current.Value;
        if (!await wallet.ReceiveAsync(context.Child.FamilyId,context.Child.Id,context.Session.DeviceId,permitId,input.ReportId,input.UsedMinutes,token))
            return Conflict();
        return Accepted(new { input.ReportId });
    }

    [ChildDeviceAccess,HttpPost("~/api/child/usage/permits")]
    public async Task<IActionResult> IssuePermit(RequestUsagePermit input,[FromServices] STNG.EntityFrameworkCore.WalletStore wallet,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var context = current.Value;
        var permit = await wallet.IssueAsync(context.Child.FamilyId,context.Child.Id,context.Session.DeviceId,input.RequestId,input.Minutes,token);
        return permit == null ? Conflict() : Ok(new { permit.Id,permit.StartedAt,permit.EndsAt });
    }

    [ChildDeviceAccess,HttpGet("~/api/child/wallet")]
    public async Task<IActionResult> Balance([FromServices] STNG.EntityFrameworkCore.WalletStore wallet,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        return Ok(new { availableMinutes = await wallet.BalanceAsync(child.FamilyId,child.Id,token) });
    }

    [ChildDeviceAccess, HttpGet]
    public async Task<IActionResult> List([FromQuery] Volo.Abp.Application.Dtos.PagedResultRequestDto page, CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var query = await assignments.GetQueryableAsync();
        return Ok(await query.Where(a => a.ChildId == child.Id && a.FamilyId == child.FamilyId).OrderBy(a => a.Id)
            .Skip(page.SkipCount).Take(page.MaxResultCount).Select(a => new { a.Id,a.Title,a.Instructions,a.Condition,a.LessonRevisionId,
                a.PassingPercentage,a.State,a.CompletionVersion }).ToListAsync(token));
    }

    [ChildDeviceAccess, HttpPost("{id:guid}/attempts")]
    public async Task<IActionResult> Begin(Guid id,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var assignment = await Find(id,child.Id,child.FamilyId,token);
        if (assignment == null) return NotFound();
        if (assignment.LessonRevisionId == null || assignment.State == AssignmentState.Completed) return Conflict();
        var revision = await revisions.GetAsync(assignment.LessonRevisionId.Value,cancellationToken:token);
        if (!await lessons.AnyAsync(l => l.Id == revision.LessonId && l.FamilyId == child.FamilyId && l.ArchivedAt == null,token)) return NotFound();
        var attempt = LessonAttempt.ForAssignment(GuidGenerator.Create(),assignment);
        await attempts.InsertAsync(attempt,autoSave:true,cancellationToken:token);
        return Ok(new { attempt.Id, attempt.RevisionId, questions = revision.Quiz!.Questions.Select(q => new { q.Id,q.Kind,q.Prompt,q.Options,q.Points }) });
    }

    [ChildDeviceAccess, HttpPost("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id,CompleteMission input,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var assignment = await Find(id,child.Id,child.FamilyId,token);
        if (assignment == null) return NotFound();
        var prior = await requests.FindAsync(r => r.AssignmentId == id && r.RequestId == input.RequestId,cancellationToken:token);
        if (prior != null) return prior.IsCurrent(assignment) && prior.AttemptId == input.AttemptId &&
            input.ExpectedVersion == prior.CompletionVersion - 1 ? Ok(new { prior.CompletionVersion }) : Conflict();
        LessonAttempt? attempt = null;
        LessonRevision? revision = null;
        if (input.AttemptId.HasValue)
        {
            attempt = await attempts.FindAsync(a => a.Id == input.AttemptId && a.AssignmentId == id &&
                a.ChildId == child.Id && a.FamilyId == child.FamilyId,cancellationToken:token);
            if (attempt == null) return NotFound();
            revision = await revisions.GetAsync(attempt.RevisionId,cancellationToken:token);
            if (!await lessons.AnyAsync(l => l.Id == revision.LessonId && l.FamilyId == child.FamilyId && l.ArchivedAt == null,token)) return NotFound();
        }
        MissionRewardRequest reward;
        try { reward = assignment.Complete(GuidGenerator.Create(),input.RequestId,input.ExpectedVersion,attempt,revision); }
        catch (BusinessException ex) when (ex.Code?.StartsWith("STNG.Missions:",StringComparison.Ordinal) == true) { return Conflict(); }
        await requests.InsertAsync(reward,cancellationToken:token);
        await assignments.UpdateAsync(assignment,autoSave:true,cancellationToken:token);
        if (assignment.FixedRewardMinutes > 0) await jobs.EnqueueAsync(new ProcessMissionRewardArgs(reward.Id));
        return Ok(new { reward.CompletionVersion });
    }
}
