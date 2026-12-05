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

[Collection("Assessment grading host")]
public class AssessmentReviewTests(AssessmentGradingFixture host)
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
            await sp.GetRequiredService<IRepository<LessonAttempt, Guid>>().InsertAsync(attempt, autoSave: true);
            var submission = sp.GetRequiredService<AssessmentSubmissionService>();
            var request = Guid.NewGuid();
            await submission.SubmitAsync(family.Id, attempt.ChildId, attemptId, request, [new SubmittedAnswer(question.Id, null, "Two parts.")], default);
            await submission.SubmitAsync(family.Id, attempt.ChildId, attemptId, request, [new SubmittedAnswer(question.Id, null, "Two parts.")], default);
        });
        var args = new GradeEssayArgs(attemptId, question.Id);
        async Task RunJob() => await host.InUnitAsync(sp => sp.GetRequiredService<GradeEssayJob>().ExecuteAsync(args));
        await Assert.ThrowsAsync<TimeoutException>(RunJob);
        await host.InUnitAsync(async sp =>
        {
            var attempt = await sp.GetRequiredService<IRepository<LessonAttempt, Guid>>().GetAsync(attemptId);
            Assert.Empty(attempt.Results);
            Assert.Null(attempt.Answers.Single().EarnedPoints);
            var db = await sp.GetRequiredService<Volo.Abp.EntityFrameworkCore.IDbContextProvider<STNG.EntityFrameworkCore.STNGDbContext>>().GetDbContextAsync();
            Assert.Equal(1, await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
                db.Set<Volo.Abp.BackgroundJobs.BackgroundJobRecord>().Where(j => j.JobName == "stng.assessment.grade-essay")));
        });
        host.Grader.Available = true;
        await RunJob();
        await RunJob();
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
