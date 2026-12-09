using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using STNG.Lessons;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace STNG;

public sealed class SuggestionHostFixture : AuthenticationHostFixture
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(s =>
        {
            s.Configure<AbpBackgroundJobWorkerOptions>(o => o.JobPollPeriod = 250);
            s.AddSingleton<IQuestionSuggestionProvider, SyntheticSuggestions>();
        });
    }
}

public sealed class SyntheticSuggestions : IQuestionSuggestionProvider
{
    public Task<IReadOnlyList<QuizQuestion>> GenerateAsync(string content, QuestionKind kind, int count, CancellationToken token)
    {
        var questions = Enumerable.Range(1,count).Select(i => new QuizQuestion(Guid.NewGuid(), kind, $"Explain part {i}.", 2m,
            [], null, "Two equal parts.", new Dictionary<string,string> { ["parts"] = "Equal parts" })).ToList();
        return Task.FromResult<IReadOnlyList<QuizQuestion>>(questions);
    }
}

[CollectionDefinition("Question suggestions", DisableParallelization = true)]
public class SuggestionCollection : ICollectionFixture<SuggestionHostFixture> { }

[Collection("Question suggestions")]
public class QuestionSuggestionTests(SuggestionHostFixture host)
{
    [Fact]
    public async Task Adult_selects_subset_from_matching_draft_while_published_revision_remains_immutable()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var member = await api.ParentAsync();
        await api.AddApprovedAsync(family.Id, owner, member);
        var outsider = await api.ParentAsync();
        var lessonId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();
        await host.InUnitAsync(async sp =>
        {
            var lesson = new Lesson(lessonId, family.Id, owner.ParentId, Guid.NewGuid(), "Fractions");
            lesson.SaveDraft("Fractions","Two halves form a whole.");
            var revision = lesson.Publish(revisionId, owner.ParentId, Guid.NewGuid(), DateTime.UtcNow);
            await sp.GetRequiredService<IRepository<Lesson,Guid>>().InsertAsync(lesson);
            await sp.GetRequiredService<IRepository<LessonRevision,Guid>>().InsertAsync(revision);
        });
        var route = $"/api/families/{family.Id}/lessons/{lessonId}";
        var requests = route + "/question-generations";
        var lessonView = await (await api.SendAsync(owner,HttpMethod.Get,route)).Content.ReadFromJsonAsync<LessonAuthoringDto>();
        var input = new RequestQuestionsDto { Type = QuizItemType.Essay, Count = 2, RequestId = Guid.NewGuid(), ConcurrencyStamp = lessonView!.ConcurrencyStamp };
        async Task<QuestionGenerationDto> Start()
        {
            var response = await api.SendAsync(owner,HttpMethod.Post,requests,input);
            Assert.Equal(HttpStatusCode.Accepted,response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<QuestionGenerationDto>())!;
        }
        async Task<QuestionGenerationDto> Ready(Guid id)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            while (true)
            {
                var response = await api.SendAsync(owner,HttpMethod.Get,$"{requests}/{id}");
                response.EnsureSuccessStatusCode();
                var dto = (await response.Content.ReadFromJsonAsync<QuestionGenerationDto>())!;
                if (dto.Suggestions != null) return dto;
                await Task.Delay(250,deadline.Token);
            }
        }
        var first = await Start();
        Assert.Equal(first.Id,(await Start()).Id);
        input.RequestId = Guid.NewGuid();
        var stale = await Ready((await Start()).Id);
        var reviewed = await Ready(first.Id);
        var selection = new AcceptQuestionsDto { Selected = [reviewed.Suggestions![1].Id], PassingPercentage = 75 };
        var apply = $"{requests}/{first.Id}/accept";
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(member,HttpMethod.Post,apply,selection)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(outsider,HttpMethod.Get,$"{requests}/{first.Id}")).StatusCode);
        (await api.SendAsync(owner,HttpMethod.Post,apply,selection)).EnsureSuccessStatusCode();
        selection.Selected = [stale.Suggestions![0].Id];
        Assert.Equal(HttpStatusCode.Conflict,(await api.SendAsync(owner,HttpMethod.Post,$"{requests}/{stale.Id}/accept",selection)).StatusCode);
        await host.InUnitAsync(async sp =>
        {
            var lesson = await sp.GetRequiredService<IRepository<Lesson,Guid>>().GetAsync(lessonId);
            Assert.Equal(reviewed.Suggestions[1].Id, Assert.Single(lesson.Draft.Quiz!.Questions).Id);
            Assert.Equal(revisionId,lesson.CurrentRevisionId);
            Assert.Null((await sp.GetRequiredService<IRepository<LessonRevision,Guid>>().GetAsync(revisionId)).Quiz);
        });
    }
}
