using System;
using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Validation.AspNetCore;
using STNG.Assessments;
using STNG.ChildDevices;
using STNG.Lessons;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace STNG.Authentication;

public record CompleteStudy(Guid RevisionId);

public class ChildQuizSubmission
{
    public Guid RequestId { get; set; }
    [Required] public List<SubmittedAnswer> Answers { get; set; } = null!;
}

[ApiController, DisableAuditing, UnitOfWork(true), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(AuthenticationSchemes = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)]
public class ChildStudyController(ChildSessionManager manager, IRepository<SelfStudyAccess, Guid> access,
    IRepository<Lesson, Guid> lessons, IRepository<LessonRevision, Guid> revisions,
    IRepository<LessonAttempt, Guid> attempts, AssessmentSubmissionService submissions,
    IRepository<STNG.Missions.ChildMissionAssignment, Guid> assignments) : DeviceAuthenticatedController(manager)
{
    [ChildDeviceAccess, HttpGet("~/api/child/families/{familyId:guid}/lessons")]
    public async Task<IActionResult> Catalog(Guid familyId, [FromQuery] Volo.Abp.Application.Dtos.PagedResultRequestDto page, CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        if (child.FamilyId != familyId) return NotFound();
        var grants = await access.GetQueryableAsync();
        var published = await revisions.GetQueryableAsync();
        var library = await lessons.GetQueryableAsync();
        var catalog = from grant in grants
                      join revision in published on grant.RevisionId equals revision.Id
                      join lesson in library on revision.LessonId equals lesson.Id
                      where grant.ChildId == child.Id && lesson.FamilyId == familyId &&
                          lesson.CurrentRevisionId == revision.Id && lesson.ArchivedAt == null
                      orderby revision.Title, lesson.Id
                      select new { lessonId = lesson.Id, revisionId = revision.Id, revision.Title, lesson.ClassId, lesson.SubjectId };
        var items = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            catalog.Skip(page.SkipCount).Take(page.MaxResultCount), token);
        return Ok(items);
    }
    [ChildDeviceAccess, HttpGet("~/api/child/families/{familyId:guid}/lessons/{lessonId:guid}/study")]
    public async Task<IActionResult> Study(Guid familyId, Guid lessonId, CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var revision = await AvailableAsync(current.Value.Child.Id, current.Value.Child.FamilyId, familyId, lessonId, token);
        if (revision == null) return NotFound();
        return Ok(new { revision.Id, revision.Title, revision.Content, revision.Number,
            questions = revision.Quiz?.Questions.Select(q => new { q.Id, q.Prompt, q.Kind, q.Options, q.Points }) });
    }

    [ChildDeviceAccess, HttpPost("~/api/child/families/{familyId:guid}/lessons/{lessonId:guid}/completions")]
    public async Task<IActionResult> CompleteContent(Guid familyId, Guid lessonId, CompleteStudy input,
        [FromServices] Volo.Abp.EntityFrameworkCore.IDbContextProvider<STNG.EntityFrameworkCore.STNGDbContext> contexts,
        CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        if (child.FamilyId != familyId) return NotFound();
        if (input.RevisionId == Guid.Empty) return BadRequest();
        var db = await contexts.GetDbContextAsync();
        var key = $"study:{child.Id:N}:{input.RevisionId:N}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource={key}, @LockMode='Exclusive', @LockOwner='Transaction'; IF @r < 0 THROW 51000, 'Study completion lock failed', 1;",token);
        var revision = await AvailableAsync(child.Id,child.FamilyId,familyId,lessonId,token);
        if (revision == null) return NotFound();
        if (revision.Id != input.RevisionId || revision.Quiz != null) return Conflict();
        var record = await db.LessonStudyRecords.SingleOrDefaultAsync(x => x.ChildId == child.Id && x.RevisionId == revision.Id,token);
        if (record == null)
        {
            record = new LessonStudyRecord(GuidGenerator.Create(),child.Id,revision.Id,Clock.Now);
            db.LessonStudyRecords.Add(record);
            await db.SaveChangesAsync(token);
        }
        return Ok(new { record.Id, record.RevisionId, record.CompletedAt });
    }

    [ChildDeviceAccess, HttpPost("~/api/child/families/{familyId:guid}/lessons/{lessonId:guid}/attempts")]
    public async Task<IActionResult> Begin(Guid familyId, Guid lessonId, CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var revision = await AvailableAsync(child.Id, child.FamilyId, familyId, lessonId, token);
        if (revision?.Quiz == null) return NotFound();
        var attempt = new LessonAttempt(GuidGenerator.Create(), child.FamilyId, child.Id, revision.Id);
        await attempts.InsertAsync(attempt, autoSave: true, cancellationToken: token);
        return Ok(ResultOf(attempt));
    }

    [ChildDeviceAccess, HttpPost("~/api/child/attempts/{attemptId:guid}/submit")]
    public async Task<IActionResult> Submit(Guid attemptId, ChildQuizSubmission input, CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var attempt = await attempts.FindAsync(a => a.Id == attemptId && a.ChildId == child.Id && a.FamilyId == child.FamilyId, cancellationToken: token);
        if (attempt == null) return NotFound();
        var permitted = attempt.AssignmentId.HasValue
            ? await assignments.AnyAsync(a => a.Id == attempt.AssignmentId && a.ChildId == child.Id && a.FamilyId == child.FamilyId &&
                a.LessonRevisionId == attempt.RevisionId && a.CompletionVersion == attempt.AssignmentVersion &&
                a.State != STNG.Missions.AssignmentState.Completed,token)
            : await access.AnyAsync(a => a.ChildId == child.Id && a.RevisionId == attempt.RevisionId,token);
        if (!permitted) return NotFound();
        var rev = await revisions.GetAsync(attempt.RevisionId, cancellationToken: token);
        if (!await lessons.AnyAsync(l => l.Id == rev.LessonId && l.FamilyId == child.FamilyId && l.ArchivedAt == null, token)) return NotFound();
        return Ok(ResultOf(await submissions.SubmitAsync(child.FamilyId, child.Id, attemptId, input.RequestId, input.Answers, token)));
    }

    [ChildDeviceAccess, HttpGet("~/api/child/attempts/{attemptId:guid}")]
    public async Task<IActionResult> GetResult(Guid attemptId, CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var attempt = await attempts.FindAsync(a => a.Id == attemptId && a.ChildId == child.Id && a.FamilyId == child.FamilyId, cancellationToken: token);
        return attempt == null ? NotFound() : Ok(ResultOf(attempt));
    }

    private async Task<LessonRevision?> AvailableAsync(Guid childId, Guid actualFamily, Guid requestedFamily, Guid lessonId, CancellationToken token)
    {
        if (actualFamily != requestedFamily) return null;
        var lesson = await lessons.FindAsync(l => l.Id == lessonId && l.FamilyId == actualFamily && l.ArchivedAt == null, cancellationToken: token);
        if (lesson?.CurrentRevisionId is not Guid id || !await access.AnyAsync(a => a.ChildId == childId && a.RevisionId == id, token)) return null;
        return await revisions.GetAsync(id, cancellationToken: token);
    }

    private static object ResultOf(LessonAttempt attempt) => new { attempt.Id, attempt.RevisionId,
        submitted = attempt.SubmissionId.HasValue, result = attempt.Results.OrderByDescending(r => r.Version)
            .Select(r => new { r.Version, r.TotalPoints, r.Passed }).FirstOrDefault() };
}
