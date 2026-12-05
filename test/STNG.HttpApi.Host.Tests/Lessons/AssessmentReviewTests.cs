using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using STNG.Assessments;
using STNG.Lessons;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace STNG;

[Collection("Authentication host")]
public class AssessmentReviewTests(AuthenticationHostFixture host)
{
    [Fact]
    public async Task Owner_correction_preserves_original_evaluation_and_requires_current_result_in_same_family()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var member = await api.ParentAsync();
        await api.AddApprovedAsync(family.Id, owner, member);
        var second = await api.CreateAsync(member);
        var question = new QuizQuestion(Guid.NewGuid(), QuestionKind.Essay, "Explain halves.", 4m, [], null,
            "Two equal parts.", new System.Collections.Generic.Dictionary<string,string> { ["parts"] = "Equal parts." });
        var attemptId = Guid.NewGuid();
        await host.InUnitAsync(async sp =>
        {
            var lesson = new Lesson(Guid.NewGuid(), family.Id, owner.ParentId, Guid.NewGuid(), "Halves");
            lesson.SaveDraft("Halves", "Divide equally.");
            lesson.SaveQuiz(new QuizDefinition(75m, [question]));
            var revision = lesson.Publish(Guid.NewGuid(), owner.ParentId, Guid.NewGuid(), DateTime.UtcNow);
            await sp.GetRequiredService<IRepository<Lesson, Guid>>().InsertAsync(lesson);
            await sp.GetRequiredService<IRepository<LessonRevision, Guid>>().InsertAsync(revision);
            var attempt = new LessonAttempt(attemptId, family.Id, Guid.NewGuid(), revision.Id);
            attempt.Submit(Guid.NewGuid(), revision, [new SubmittedAnswer(question.Id, null, "Two parts.")]);
            attempt.ApplyEssayEvaluation(revision, new EssayEvaluation(Guid.NewGuid(), attempt.Id, revision.Id, question.Id,
                50m, new System.Collections.Generic.Dictionary<string,string> { ["parts"] = "Partly correct." }));
            await sp.GetRequiredService<IRepository<LessonAttempt, Guid>>().InsertAsync(attempt);
        });
        string Route(Guid id) => $"/api/families/{id}/assessment/attempts/{attemptId}";
        var correction = new GradeCorrectionDto { ExpectedResultVersion = 1, Reason = "Accepted the explanation.", AnswerPoints = new() { [question.Id] = 4m } };
        Assert.Equal(HttpStatusCode.Forbidden, (await api.SendAsync(member, HttpMethod.Post, Route(family.Id) + "/corrections", correction)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(member, HttpMethod.Get, Route(second.Id))).StatusCode);
        (await api.SendAsync(owner, HttpMethod.Post, Route(family.Id) + "/corrections", correction)).EnsureSuccessStatusCode();
        var response = await api.SendAsync(owner, HttpMethod.Get, Route(family.Id));
        response.EnsureSuccessStatusCode();
        var reviewed = (await response.Content.ReadFromJsonAsync<AssessmentReview>())!;
        Assert.Equal(50m, reviewed.Answers.Single().OriginalAiPercentage);
        Assert.Collection(reviewed.Results, original => Assert.False(original.Passed), changed =>
        {
            Assert.True(changed.Passed);
            Assert.Equal(owner.ParentId, changed.CorrectedByParentId);
            Assert.Equal(correction.Reason, changed.Reason);
        });
        Assert.Equal(HttpStatusCode.Conflict, (await api.SendAsync(owner, HttpMethod.Post, Route(family.Id) + "/corrections", correction)).StatusCode);
    }
}
