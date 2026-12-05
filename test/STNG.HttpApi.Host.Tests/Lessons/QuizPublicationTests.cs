using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using STNG.EntityFrameworkCore;
using STNG.Lessons;
using Volo.Abp.EntityFrameworkCore;
using Xunit;

namespace STNG;

[Collection("Authentication host")]
public class QuizPublicationTests(AuthenticationHostFixture host)
{
    [Fact]
    public async Task Published_quiz_keeps_the_approved_answer_after_the_next_draft_changes()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var collection = $"/api/families/{family.Id}/lessons";
        var created = await api.SendAsync(owner, HttpMethod.Post, collection,
            new CreateLessonDto { RequestId = Guid.NewGuid(), Title = "Fractions" });
        created.EnsureSuccessStatusCode();
        var lesson = (await created.Content.ReadFromJsonAsync<LessonAuthoringDto>())!;
        var route = $"{collection}/{lesson.Id}";
        var content = await api.SendAsync(owner, HttpMethod.Put, route + "/draft", new SaveLessonDraftDto
        { Title = "Fractions", Content = "Two halves form a whole.", ConcurrencyStamp = lesson.ConcurrencyStamp });
        content.EnsureSuccessStatusCode();
        var yes = new QuizOptionDto(Guid.NewGuid(), "True");
        var no = new QuizOptionDto(Guid.NewGuid(), "False");
        var draft = new SaveQuizDraftDto
        {
            PassingPercentage = 75m, ConcurrencyStamp = (await content.Content.ReadFromJsonAsync<LessonAuthoringDto>())!.ConcurrencyStamp,
            Questions = [new QuizItemDto { Id = Guid.NewGuid(), Type = QuizItemType.TrueFalse, Prompt = "Two halves form a whole.",
                Points = 2m, CorrectOptionId = yes.Id, Options = [yes, no] }]
        };
        var quiz = await api.SendAsync(owner, HttpMethod.Put, route + "/draft/quiz", draft);
        quiz.EnsureSuccessStatusCode();
        var publish = await api.SendAsync(owner, HttpMethod.Post, route + "/publish", new PublishLessonDto
        { RequestId = Guid.NewGuid(), ConcurrencyStamp = (await quiz.Content.ReadFromJsonAsync<LessonAuthoringDto>())!.ConcurrencyStamp });
        publish.EnsureSuccessStatusCode();
        var revision = (await publish.Content.ReadFromJsonAsync<PublishedLessonDto>())!;
        var latest = await api.SendAsync(owner, HttpMethod.Get, route);
        latest.EnsureSuccessStatusCode();
        draft.ConcurrencyStamp = (await latest.Content.ReadFromJsonAsync<LessonAuthoringDto>())!.ConcurrencyStamp;
        draft.Questions[0].CorrectOptionId = no.Id;
        var changed = await api.SendAsync(owner, HttpMethod.Put, route + "/draft/quiz", draft);
        changed.EnsureSuccessStatusCode();
        await host.InUnitAsync(async services =>
        {
            var db = await services.GetRequiredService<IDbContextProvider<STNGDbContext>>().GetDbContextAsync();
            var pinned = await db.LessonRevisions.SingleAsync(x => x.Id == revision.Id);
            Assert.Equal(2m, pinned.Quiz!.Questions[0].GradeSelection(yes.Id));
            var current = await db.Lessons.SingleAsync(x => x.Id == lesson.Id);
            Assert.Equal(0m, current.Draft.Quiz!.Questions[0].GradeSelection(yes.Id));
        });
    }
}
