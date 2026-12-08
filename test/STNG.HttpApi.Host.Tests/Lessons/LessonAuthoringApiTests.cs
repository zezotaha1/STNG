using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using STNG.Lessons;
using Xunit;

namespace STNG;

[Collection("Authentication host")]
public class LessonAuthoringApiTests(AuthenticationHostFixture host)
{
    [Fact]
    public async Task Family_can_publish_once_and_read_original_revision_after_edit()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var outsider = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var route = $"/api/families/{family.Id}/lessons";
        var created = await api.SendAsync(owner, HttpMethod.Post, route,
            new CreateLessonDto { RequestId = Guid.NewGuid(), Title = "Fractions" });
        created.EnsureSuccessStatusCode();
        var lesson = (await created.Content.ReadFromJsonAsync<LessonAuthoringDto>())!;
        var item = $"{route}/{lesson.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(outsider, HttpMethod.Get, item)).StatusCode);
        var saved = await api.SendAsync(owner, HttpMethod.Put, item + "/draft",
            new SaveLessonDraftDto { Title = "Fractions", Content = "One half", ConcurrencyStamp = lesson.ConcurrencyStamp });
        saved.EnsureSuccessStatusCode();
        var draft = (await saved.Content.ReadFromJsonAsync<LessonAuthoringDto>())!;
        Assert.NotEqual(lesson.ConcurrencyStamp, draft.ConcurrencyStamp);
        var stale = await api.SendAsync(owner, HttpMethod.Put, item + "/draft",
            new SaveLessonDraftDto { Title = "Fractions", Content = "Stale", ConcurrencyStamp = lesson.ConcurrencyStamp });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var publish = new PublishLessonDto { RequestId = Guid.NewGuid(), ConcurrencyStamp = draft.ConcurrencyStamp };
        var response = await api.SendAsync(owner, HttpMethod.Post, item + "/publish", publish);
        response.EnsureSuccessStatusCode();
        var first = (await response.Content.ReadFromJsonAsync<PublishedLessonDto>())!;
        var replay = await api.SendAsync(owner, HttpMethod.Post, item + "/publish", publish);
        replay.EnsureSuccessStatusCode();
        Assert.Equal(first.Id, (await replay.Content.ReadFromJsonAsync<PublishedLessonDto>())!.Id);
        var current = await api.SendAsync(owner, HttpMethod.Get, item);
        current.EnsureSuccessStatusCode();
        var stamp = (await current.Content.ReadFromJsonAsync<LessonAuthoringDto>())!.ConcurrencyStamp;
        var modified = await api.SendAsync(owner, HttpMethod.Put, item + "/draft",
            new SaveLessonDraftDto { Title = "Fractions", Content = "Two thirds", ConcurrencyStamp = stamp });
        modified.EnsureSuccessStatusCode();
        var revisionPath = $"{item}/revisions/{first.Id}";
        var revision = await api.SendAsync(owner, HttpMethod.Get, revisionPath);
        revision.EnsureSuccessStatusCode();
        Assert.Equal("One half", (await revision.Content.ReadFromJsonAsync<PublishedLessonDto>())!.Content);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(outsider, HttpMethod.Get, revisionPath)).StatusCode);
    }
}
