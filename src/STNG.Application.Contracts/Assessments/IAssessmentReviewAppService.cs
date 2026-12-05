using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace STNG.Assessments;

public sealed class GradeCorrectionDto
{
    [Range(1, int.MaxValue)] public int ExpectedResultVersion { get; set; }
    [Required] public string Reason { get; set; } = null!;
    [Required] public Dictionary<Guid, decimal> AnswerPoints { get; set; } = null!;
}

public sealed record ReviewedAnswer(Guid QuestionId, string? WrittenAnswer, decimal? OriginalAiPercentage, decimal? CurrentPoints);
public sealed record ReviewedResult(int Version, decimal TotalPoints, bool Passed, Guid? CorrectedByParentId, string? Reason,
    IReadOnlyDictionary<Guid, decimal> AnswerPoints);
public sealed record AssessmentReview(Guid AttemptId, Guid ChildId, Guid RevisionId, IReadOnlyList<ReviewedAnswer> Answers,
    IReadOnlyList<ReviewedResult> Results);

public interface IAssessmentReviewAppService : IApplicationService
{
    Task<AssessmentReview> GetAsync(Guid familyId, Guid attemptId, CancellationToken token);
    Task<AssessmentReview> CorrectAsync(Guid familyId, Guid attemptId, GradeCorrectionDto input, CancellationToken token);
}
