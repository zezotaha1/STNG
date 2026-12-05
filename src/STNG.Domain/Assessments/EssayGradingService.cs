using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using STNG.Lessons;
using Volo.Abp;

namespace STNG.Assessments;

public record EssayGradingInput(Guid AttemptId, Guid RevisionId, Guid QuestionId, string Question,
    string ApprovedContent, string ModelAnswer, IReadOnlyDictionary<string, string> Rubric, decimal MaximumPoints, string Answer);

public interface IEssayGrader
{
    Task<EssayEvaluation> EvaluateAsync(EssayGradingInput input, CancellationToken cancellationToken);
}

public class EssayGradingService(IEssayGrader grader)
{
    public async Task GradeAsync(LessonAttempt attempt, LessonRevision revision, Guid questionId, CancellationToken token)
    {
        var question = revision.Quiz?.Questions.SingleOrDefault(q => q.Id == questionId && q.Kind == QuestionKind.Essay);
        var answer = attempt.Answers.SingleOrDefault(a => a.QuestionId == questionId);
        if (attempt.RevisionId != revision.Id || question == null || answer?.WrittenAnswer == null)
            throw new BusinessException("STNG:InvalidEssayEvaluation");
        if (answer.EvaluationId.HasValue) return;
        var input = new EssayGradingInput(attempt.Id, revision.Id, question.Id, question.Prompt,
            revision.Content, question.ModelAnswer!, question.Rubric, question.Points, answer.WrittenAnswer);
        var evaluation = await grader.EvaluateAsync(input, token);
        if (evaluation == null || evaluation.QuestionId != questionId)
            throw new BusinessException("STNG:InvalidEssayEvaluation");
        attempt.ApplyEssayEvaluation(revision, evaluation);
    }
}
