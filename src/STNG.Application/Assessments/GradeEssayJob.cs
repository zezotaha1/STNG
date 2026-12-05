using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using STNG.Lessons;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace STNG.Assessments;

// ABP persists job arguments in SQL. The learner's answer stays in the assessment aggregate.
[BackgroundJobName("stng.assessment.grade-essay")]
public sealed record GradeEssayArgs(Guid AttemptId, Guid QuestionId);

public class GradeEssayJob(IRepository<LessonAttempt, Guid> attempts, IRepository<LessonRevision, Guid> revisions,
    IServiceProvider services, ICancellationTokenProvider cancellation) : AsyncBackgroundJob<GradeEssayArgs>, ITransientDependency
{
    [UnitOfWork(true)]
    public override async Task ExecuteAsync(GradeEssayArgs args)
    {
        var token = cancellation.Token;
        var attempt = await attempts.GetAsync(args.AttemptId, cancellationToken: token);
        foreach (var answer in attempt.Answers)
            if (answer.QuestionId == args.QuestionId && answer.EvaluationId.HasValue) return;

        var revision = await revisions.GetAsync(attempt.RevisionId, cancellationToken: token);
        var grader = services.GetRequiredService<IEssayGrader>();
        await new EssayGradingService(grader).GradeAsync(attempt, revision, args.QuestionId, token);
        await attempts.UpdateAsync(attempt, autoSave: true, cancellationToken: token);
    }
}
