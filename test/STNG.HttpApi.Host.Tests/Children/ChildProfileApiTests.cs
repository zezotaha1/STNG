using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using STNG.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;
using Shouldly;
using STNG.Children;
using Volo.Abp.Application.Dtos;
using Volo.Abp.AuditLogging;
using Xunit;

namespace STNG;

[Collection("Authentication host")]
public class ChildProfileApiTests(AuthenticationHostFixture host)
{
    [Fact]
    public async Task Family_roles_control_child_creation_listing_and_archival()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var member = await api.ParentAsync();
        var outsider = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        await api.AddApprovedAsync(family.Id, owner, member);
        var route = $"/api/families/{family.Id}/children";
        var input = new CreateChildDto { RequestId = Guid.NewGuid(), DisplayName = "Sample", DateOfBirth = new DateOnly(2014, 6, 1) };
        (await host.Client.GetAsync(route)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await api.SendAsync(member, HttpMethod.Get, route)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await api.SendAsync(outsider, HttpMethod.Get, route)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await api.SendAsync(member, HttpMethod.Post, route, input)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var created = await api.SendAsync(owner, HttpMethod.Post, route, input);
        created.EnsureSuccessStatusCode();
        var child = (await created.Content.ReadFromJsonAsync<ChildProfileDto>())!;
        var replay = await api.SendAsync(owner, HttpMethod.Post, route, input);
        replay.EnsureSuccessStatusCode();
        (await replay.Content.ReadFromJsonAsync<ChildProfileDto>())!.Id.ShouldBe(child.Id);
        var list = await api.SendAsync(owner, HttpMethod.Get, route);
        list.EnsureSuccessStatusCode();
        (await list.Content.ReadFromJsonAsync<PagedResultDto<ChildListItemDto>>())!.Items.Single().Id.ShouldBe(child.Id);
        var stamp = new ChildMutationDto { ConcurrencyStamp = child.ConcurrencyStamp };
        var current = await api.GetAsync(owner, family.Id);
        (await api.SendAsync(owner, HttpMethod.Post, $"/api/families/{family.Id}/members/{member.ParentId}/promote",
            FamilyTestClient.Stamp(current))).EnsureSuccessStatusCode();
        (await api.SendAsync(member, HttpMethod.Get, route)).EnsureSuccessStatusCode();
        (await api.SendAsync(member, HttpMethod.Post, $"{route}/{child.Id}/archive", stamp)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var archived = await api.SendAsync(owner, HttpMethod.Post, $"{route}/{child.Id}/archive", stamp);
        archived.EnsureSuccessStatusCode();
        (await archived.Content.ReadFromJsonAsync<ChildProfileDto>())!.Status.ShouldBe(ChildStatus.Archived);
    }
    [Fact]
    public async Task Birth_date_updates_validate_membership_date_and_expected_stamp()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var other = await api.CreateAsync(owner);
        var route = $"/api/families/{family.Id}/children";
        var create = new CreateChildDto { RequestId = Guid.NewGuid(), DisplayName = "Sample" };
        (await api.SendAsync(owner, HttpMethod.Post, route, create)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        create.DateOfBirth = DateOnly.MaxValue;
        (await api.SendAsync(owner, HttpMethod.Post, route, create)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        create.DateOfBirth = new DateOnly(2014, 6, 1);
        var response = await api.SendAsync(owner, HttpMethod.Post, route, create);
        response.EnsureSuccessStatusCode();
        var child = (await response.Content.ReadFromJsonAsync<ChildProfileDto>())!;
        var update = new UpdateChildBirthDateDto { ConcurrencyStamp = child.ConcurrencyStamp, DateOfBirth = new DateOnly(2013, 6, 1) };
        var detail = await api.SendAsync(owner, HttpMethod.Get, $"{route}/{child.Id}");
        detail.EnsureSuccessStatusCode();
        (await detail.Content.ReadFromJsonAsync<ChildProfileDto>())!.ConcurrencyStamp.ShouldBe(child.ConcurrencyStamp);
        var action = $"{route}/{child.Id}/date-of-birth";
        (await api.SendAsync(owner, HttpMethod.Put, $"/api/families/{other.Id}/children/{child.Id}/date-of-birth", update))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var updated = await api.SendAsync(owner, HttpMethod.Put, action, update);
        updated.EnsureSuccessStatusCode();
        (await updated.Content.ReadFromJsonAsync<ChildProfileDto>())!.DateOfBirth.ShouldBe(update.DateOfBirth.Value);
        (await api.SendAsync(owner, HttpMethod.Put, action, update)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await host.InUnitAsync(async sp =>
        {
            var db = await sp.GetRequiredService<IDbContextProvider<STNGDbContext>>().GetDbContextAsync();
            var history = from change in db.Set<EntityChange>()
                          join property in db.Set<EntityPropertyChange>() on change.Id equals property.EntityChangeId
                          where change.EntityId == child.Id.ToString() && property.PropertyName == "DateOfBirth"
                          select property;
            (await history.AnyAsync()).ShouldBeTrue();
        });
    }
    [Fact]
    public async Task Retried_concurrent_creation_persists_one_identity_and_one_child()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var route = $"/api/families/{family.Id}/children";
        var create = new CreateChildDto { RequestId = Guid.NewGuid(), DisplayName = "Sample", DateOfBirth = new DateOnly(2012, 4, 1) };
        var responses = await Task.WhenAll(api.SendAsync(owner, HttpMethod.Post, route, create),
            api.SendAsync(owner, HttpMethod.Post, route, create));
        responses.Any(x => x.IsSuccessStatusCode).ShouldBeTrue();
        foreach (var response in responses)
            response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Conflict);
        var list = await api.SendAsync(owner, HttpMethod.Get, route);
        list.EnsureSuccessStatusCode();
        (await list.Content.ReadFromJsonAsync<PagedResultDto<ChildListItemDto>>())!.TotalCount.ShouldBe(1);
        await host.InUnitAsync(async sp =>
        {
            var db = await sp.GetRequiredService<IDbContextProvider<STNGDbContext>>().GetDbContextAsync();
            (await db.Users.Where(u => u.UserName!.StartsWith("child-") && !db.ChildProfiles.Any(c => c.IdentityUserId == u.Id))
                .AnyAsync()).ShouldBeFalse();
        });
    }
}
