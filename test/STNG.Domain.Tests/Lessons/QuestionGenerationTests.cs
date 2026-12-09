using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Xunit;

namespace STNG.Lessons.Tests;

public class QuestionGenerationTests
{
    private sealed class MockProvider : IQuestionSuggestionProvider
    {
        public Task<IReadOnlyList<QuizQuestion>> GenerateAsync(string content, QuestionKind kind, int count, CancellationToken token)
        {
            Assert.Equal("Two halves form a whole.", content);
            return Task.FromResult<IReadOnlyList<QuizQuestion>>([new QuizQuestion(Guid.NewGuid(), QuestionKind.Essay,
                "Explain halves.", 2m, [], null, "Two equal parts.", new Dictionary<string,string> { ["parts"] = "Equal parts" })]);
        }
    }

    [Fact]
    public async Task Suggestions_require_explicit_selection_and_cannot_change_a_published_revision()
    {
        var parent = Guid.NewGuid();
        var lesson = new Lesson(Guid.NewGuid(), Guid.NewGuid(), parent, Guid.NewGuid(), "Halves");
        lesson.SaveDraft("Halves", "Two halves form a whole.");
        var published = lesson.Publish(Guid.NewGuid(), parent, Guid.NewGuid(), DateTime.UtcNow);
        var generation = new QuestionGeneration(Guid.NewGuid(), lesson, parent, Guid.NewGuid(), QuestionKind.Essay, 1);
        var suggestions = await new MockProvider().GenerateAsync(generation.SourceContent, generation.Kind, generation.Count, default);
        generation.Receive(suggestions);
        Assert.Null(lesson.Draft.Quiz);
        Assert.Throws<BusinessException>(() => generation.Accept(lesson, parent, [], 75m, DateTime.UtcNow));
        lesson.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        Assert.Throws<BusinessException>(() => generation.Accept(lesson, parent, [suggestions[0].Id], 75m, DateTime.UtcNow));
        var fresh = new QuestionGeneration(Guid.NewGuid(), lesson, parent, Guid.NewGuid(), QuestionKind.Essay, 1);
        fresh.Receive(suggestions);
        fresh.Accept(lesson, parent, [suggestions[0].Id], 75m, DateTime.UtcNow);
        Assert.Single(lesson.Draft.Quiz!.Questions);
        Assert.Null(published.Quiz);
        Assert.Equal(parent, fresh.AcceptedByParentId);
    }
}
