using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using STNG.Lessons;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace STNG.Assessments;

// Internal application operation. The HTTP adapter supplies the authenticated device's child and family.
public class AssessmentSubmissionService(IRepository<LessonAttempt, Guid> attempts, IRepository<LessonRevision, Guid> revisions,
    IBackgroundJobManager jobs) : ITransientDependency
{
    [UnitOfWork(true)]
    public virtual async Task<LessonAttempt> SubmitAsync(Guid familyId, Guid childId, Guid attemptId, Guid requestId,
        IReadOnlyList<SubmittedAnswer> answers, CancellationToken token)
    {
        var attempt = await attempts.FindAsync(a => a.Id == attemptId && a.ChildId == childId && a.FamilyId == familyId,
            cancellationToken: token) ?? throw new EntityNotFoundException(typeof(LessonAttempt), attemptId);
        if (attempt.SubmissionId == requestId && requestId != Guid.Empty) return attempt;
        var revision = await revisions.GetAsync(attempt.RevisionId, cancellationToken: token);
        attempt.Submit(requestId, revision, answers);
        await attempts.UpdateAsync(attempt, autoSave: true, cancellationToken: token);
        foreach (var answer in attempt.Answers.Where(a => a.WrittenAnswer != null))
            await jobs.EnqueueAsync(new GradeEssayArgs(attempt.Id, answer.QuestionId));
        return attempt;
    }
}
