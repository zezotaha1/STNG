using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Auditing;

namespace STNG.Lessons;

public class RequestQuestionsDto : LessonMutationDto
{
    public Guid RequestId { get; set; }
    [Required] public QuizItemType? Type { get; set; }
    [Range(1, int.MaxValue)] public int Count { get; set; }
}

public class AcceptQuestionsDto
{
    [Required] public List<Guid> Selected { get; set; } = null!;
    [Required, Range(0, 100)] public decimal? PassingPercentage { get; set; }
}

[DisableAuditing]
public sealed record QuestionGenerationDto(Guid Id, string DraftStamp, IReadOnlyList<QuizItemDto>? Suggestions, DateTime? AcceptedAt);
