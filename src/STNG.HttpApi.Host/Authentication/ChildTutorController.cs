using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Validation.AspNetCore;
using STNG.Assessments;
using STNG.ChildDevices;
using STNG.Lessons;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace STNG.Authentication;

public record TutorAskDto(Guid RequestId, [Required] string Message);

[ApiController,DisableAuditing,UnitOfWork(true),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[Authorize(AuthenticationSchemes=OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme)]
public class ChildTutorController(ChildSessionManager devices, PublishedChildLessons available,
    IRepository<LessonTutorSession,Guid> sessions, IRepository<LessonTutorMessage,Guid> messages,
    IRepository<LessonRevision,Guid> revisions, IRepository<LessonAttempt,Guid> attempts,
    IOptions<LessonTutorOptions> options) : DeviceAuthenticatedController(devices)
{
    private const string StudyHint = "Identify the concept being tested and describe it in your own words before choosing an answer.";

    [ChildDeviceAccess,HttpPost("~/api/child/families/{familyId:guid}/lessons/{lessonId:guid}/tutor/sessions")]
    public async Task<IActionResult> Start(Guid familyId,Guid lessonId,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        if (familyId != child.FamilyId) return NotFound();
        var revision = await available.CurrentRevisionAsync(child.Id,child.FamilyId,lessonId,token);
        if (!revision.HasValue) return NotFound();
        if (!options.Value.IsConfigured) return StatusCode(503);
        var session = new LessonTutorSession(GuidGenerator.Create(),child.Id,familyId,lessonId,revision.Value,
            Clock.Now.Add(options.Value.SessionLifetime!.Value));
        await sessions.InsertAsync(session,autoSave:true,cancellationToken:token);
        return Ok(new { session.Id, session.RevisionId, session.ExpiresAt });
    }

    [ChildDeviceAccess,HttpPost("~/api/child/tutor/sessions/{sessionId:guid}/messages")]
    public async Task<IActionResult> Ask(Guid sessionId,TutorAskDto input,CancellationToken token)
    {
        var current = await VerifyDeviceAsync(token);
        if (current == null) return Unauthorized();
        var child = current.Value.Child;
        var session = await sessions.FindAsync(s => s.Id == sessionId && s.ChildId == child.Id &&
            s.FamilyId == child.FamilyId && s.ExpiresAt > Clock.Now,cancellationToken:token);
        if (session == null || !await StillAvailable(session,token)) return NotFound();
        if (!options.Value.IsConfigured) return StatusCode(503);
        if (input.RequestId == Guid.Empty || string.IsNullOrWhiteSpace(input.Message)) return BadRequest();
        var old = await messages.FindAsync(m => m.SessionId == sessionId && m.RequestId == input.RequestId,cancellationToken:token);
        if (old == null && session.MessageCount >= options.Value.MaximumMessagesPerSession) return StatusCode(429);
        var active = await ActiveQuiz(session,token);
        int? passage = null;
        string[] paragraphs = [];
        if (!active)
        {
            // Project the learner-visible body in SQL. The Quiz column contains protected grading data.
            var query = await revisions.GetQueryableAsync();
            var content = await query.Where(r => r.Id == session.RevisionId && r.LessonId == session.LessonId)
                .Select(r => r.Content).SingleOrDefaultAsync(token);
            if (string.IsNullOrWhiteSpace(content)) return NotFound();
            paragraphs = content.Split('\n',StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (old != null) passage = old.Passage;
            else
            {
                var provider = HttpContext.RequestServices.GetService<ILessonTutorProvider>();
                if (provider == null) return StatusCode(503);
                passage = await provider.SelectPassageAsync(paragraphs,input.Message,token);
                if (passage == null || passage < 0 || passage >= paragraphs.Length) return UnprocessableEntity();
            }
        }
        if (!await StillAvailable(session,token)) return NotFound();
        if (await ActiveQuiz(session,token)) passage = null;
        if (old == null)
        {
            var message = new LessonTutorMessage(GuidGenerator.Create(),session.Id,input.RequestId,session.NextMessage(),passage);
            await messages.InsertAsync(message,cancellationToken:token);
            await sessions.UpdateAsync(session,autoSave:true,cancellationToken:token);
        }
        return Ok(new { explanation = passage.HasValue ? paragraphs[passage.Value] : StudyHint,
            revisionId = session.RevisionId, passage });
    }

    private async Task<bool> StillAvailable(LessonTutorSession s,CancellationToken token) =>
        await available.CurrentRevisionAsync(s.ChildId,s.FamilyId,s.LessonId,token) == s.RevisionId;
    private Task<bool> ActiveQuiz(LessonTutorSession s,CancellationToken token) =>
        attempts.AnyAsync(a => a.ChildId == s.ChildId && a.FamilyId == s.FamilyId && a.SubmissionId == null,token);
}
