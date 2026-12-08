using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Auditing;

namespace STNG.Lessons;

public enum QuizItemType { MultipleChoice, TrueFalse, Essay }
public record QuizOptionDto(Guid Id, string Text);
[DisableAuditing]
public class QuizItemDto
{
    public Guid Id { get; set; }
    public QuizItemType Type { get; set; }
    [Required] public string Prompt { get; set; } = "";
    public decimal Points { get; set; }
    [Required] public List<QuizOptionDto> Options { get; set; } = [];
    public Guid? CorrectOptionId { get; set; }
    public string? ModelAnswer { get; set; }
    [Required] public Dictionary<string, string> Rubric { get; set; } = [];
}

[DisableAuditing]
public class SaveQuizDraftDto : LessonMutationDto
{
    [Required] public decimal? PassingPercentage { get; set; }
    [Required] public List<QuizItemDto> Questions { get; set; } = [];
}
