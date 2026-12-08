using System;
using System.Linq;
using System.Text.Json;
using STNG.Lessons;
using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace STNG.Assessments;

public class AttemptAnswer : Entity
{
    public Guid AttemptId { get; private set; }
    public Guid QuestionId { get; private set; }
    public Guid? SelectedOptionId { get; private set; }
    public string? WrittenAnswer { get; private set; }
    public decimal? EarnedPoints { get; private set; }
    public Guid? EvaluationId { get; private set; }
    public decimal? AiPercentage { get; private set; }
    public string? CriterionFeedbackJson { get; private set; }

    private AttemptAnswer() { }
    internal AttemptAnswer(Guid attemptId, QuizQuestion question, SubmittedAnswer input)
    {
        AttemptId = attemptId;
        QuestionId = question.Id;
        if (question.Kind == QuestionKind.Essay)
        {
            if (input.SelectedOptionId != null || string.IsNullOrWhiteSpace(input.WrittenAnswer))
                throw new BusinessException("STNG:InvalidQuizAnswer");
            WrittenAnswer = input.WrittenAnswer;
        }
        else
        {
            if (!input.SelectedOptionId.HasValue || input.WrittenAnswer != null)
                throw new BusinessException("STNG:InvalidQuizAnswer");
            SelectedOptionId = input.SelectedOptionId;
            EarnedPoints = question.GradeSelection(SelectedOptionId.Value);
        }
    }

    internal void ApplyEvaluation(QuizQuestion question, EssayEvaluation evaluation)
    {
        if (EvaluationId.HasValue || evaluation.Percentage is < 0 or > 100 ||
            evaluation.CriterionFeedback == null || evaluation.CriterionFeedback.Count != question.Rubric.Count ||
            evaluation.CriterionFeedback.Any(p => !question.Rubric.ContainsKey(p.Key) || string.IsNullOrWhiteSpace(p.Value)))
            throw new BusinessException("STNG:InvalidEssayEvaluation");
        EvaluationId = evaluation.EvaluationId;
        AiPercentage = evaluation.Percentage;
        CriterionFeedbackJson = JsonSerializer.Serialize(evaluation.CriterionFeedback);
        EarnedPoints = question.Points * evaluation.Percentage / 100m;
    }

    internal void Correct(decimal points) => EarnedPoints = points;
    public override object[] GetKeys() => [AttemptId, QuestionId];
}
