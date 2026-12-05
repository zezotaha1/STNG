using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using STNG.Assessments;
using STNG.Lessons;
using Xunit;

namespace STNG.Assessments.Tests;

public class EssayGradingTests
{
    private class TestGrader : IEssayGrader
    {
        public bool Available { get; set; }
        public Task<EssayEvaluation> EvaluateAsync(EssayGradingInput input, CancellationToken token)
        {
            if (!Available) throw new TimeoutException();
            return Task.FromResult(new EssayEvaluation(Guid.NewGuid(), input.AttemptId, input.RevisionId, input.QuestionId,
                50m, new Dictionary<string, string> { ["equal"] = "Partial explanation." }));
        }
    }

    [Fact]
    public async Task Provider_timeout_preserves_submission_retry_finalizes_and_correction_retains_prior_result()
    {
        var parent = Guid.NewGuid();
        var family = Guid.NewGuid();
        var lesson = new Lesson(Guid.NewGuid(), family, parent, Guid.NewGuid(), "Fractions");
        lesson.SaveDraft("Fractions", "A half divides the whole into two equal parts.");
        var item = new QuizQuestion(Guid.NewGuid(), QuestionKind.Essay, "Explain a half.", 4m, [], null,
            "One of two equal parts.", new Dictionary<string, string> { ["equal"] = "Describes equal parts." });
        lesson.SaveQuiz(new QuizDefinition(75m, [item]));
        var revision = lesson.Publish(Guid.NewGuid(), parent, Guid.NewGuid(), DateTime.UtcNow);
        var attempt = new LessonAttempt(Guid.NewGuid(), family, Guid.NewGuid(), revision.Id);
        var request = Guid.NewGuid();
        var answers = new[] { new SubmittedAnswer(item.Id, null, "One of two parts.") };
        attempt.Submit(request, revision, answers);
        attempt.Submit(request, revision, answers);
        var provider = new TestGrader();
        var service = new EssayGradingService(provider);
        await Assert.ThrowsAsync<TimeoutException>(() => service.GradeAsync(attempt, revision, item.Id, default));
        Assert.Empty(attempt.Results);
        Assert.Null(attempt.Answers.Single().EarnedPoints);
        Assert.Equal(answers[0].WrittenAnswer, attempt.Answers.Single().WrittenAnswer);
        provider.Available = true;
        await service.GradeAsync(attempt, revision, item.Id, default);
        await service.GradeAsync(attempt, revision, item.Id, default);
        Assert.False(attempt.Results.Single().Passed);
        attempt.Correct(revision, 1, parent, "Accepted the explanation.", new Dictionary<Guid, decimal> { [item.Id] = 4m });
        Assert.Equal(2m, attempt.Results.First().TotalPoints);
        Assert.True(attempt.Results.Last().Passed);
        Assert.Equal(parent, attempt.Results.Last().CorrectedByParentId);
        Assert.Equal(50m, attempt.Answers.Single().AiPercentage);
    }
}
