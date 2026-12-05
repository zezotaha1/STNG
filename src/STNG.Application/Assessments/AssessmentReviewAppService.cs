using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using STNG.Families;
using STNG.Lessons;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Data;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace STNG.Assessments;

[Authorize, RemoteService(false), UnitOfWork(true)]
public class AssessmentReviewAppService(IRepository<LessonAttempt, Guid> attempts, IRepository<LessonRevision, Guid> revisions,
    FamilyManager parents, IRepository<Family, Guid> families) : STNGAppService, IAssessmentReviewAppService
{
    private async Task<(LessonAttempt Attempt, Guid ParentId)> LoadAsync(Guid familyId, Guid attemptId, CancellationToken token)
    {
        var parent = await parents.GetParentByUserIdAsync(CurrentUser.GetId(), token);
        var query = await families.WithDetailsAsync(f => f.Members);
        var family = await AsyncExecuter.SingleOrDefaultAsync(query.Where(f => f.Id == familyId &&
            f.Members.Any(m => m.ParentId == parent.Id && m.Status == FamilyMemberStatus.Active)), token)
            ?? throw new BusinessException(FamilyErrorCodes.NotFound);
        family.EnsureActive();
        if (family.RequireMember(parent.Id).Role is not (FamilyMemberRole.Owner or FamilyMemberRole.Admin))
            throw new AbpAuthorizationException();
        var attempt = await attempts.FindAsync(a => a.Id == attemptId && a.FamilyId == familyId, cancellationToken: token)
            ?? throw new EntityNotFoundException(typeof(LessonAttempt), attemptId);
        return (attempt, parent.Id);
    }

    public virtual async Task<AssessmentReview> GetAsync(Guid familyId, Guid attemptId, CancellationToken token)
        => Map((await LoadAsync(familyId, attemptId, token)).Attempt);

    public virtual async Task<AssessmentReview> CorrectAsync(Guid familyId, Guid attemptId, GradeCorrectionDto input, CancellationToken token)
    {
        var (attempt, parentId) = await LoadAsync(familyId, attemptId, token);
        if (attempt.Results.Count != input.ExpectedResultVersion) throw new AbpDbConcurrencyException();
        var revision = await revisions.GetAsync(attempt.RevisionId, cancellationToken: token);
        attempt.Correct(revision, input.ExpectedResultVersion, parentId, input.Reason, input.AnswerPoints);
        await attempts.UpdateAsync(attempt, autoSave: true, cancellationToken: token);
        return Map(attempt);
    }

    private static AssessmentReview Map(LessonAttempt attempt) => new(attempt.Id, attempt.ChildId, attempt.RevisionId,
        attempt.Answers.Select(a => new ReviewedAnswer(a.QuestionId, a.WrittenAnswer, a.AiPercentage, a.EarnedPoints)).ToList(),
        attempt.Results.OrderBy(r => r.Version).Select(r => new ReviewedResult(r.Version, r.TotalPoints, r.Passed,
            r.CorrectedByParentId, r.CorrectionReason, JsonSerializer.Deserialize<Dictionary<Guid,decimal>>(r.AnswerPointsJson)!)).ToList());
}
