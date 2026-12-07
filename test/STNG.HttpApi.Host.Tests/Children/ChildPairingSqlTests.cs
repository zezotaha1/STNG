using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using STNG.ChildDevices;
using STNG.Children;
using STNG.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Xunit;

namespace STNG;

[Collection("Authentication host")]
public class ChildPairingSqlTests(AuthenticationHostFixture host)
{
    [Fact]
    public async Task Concurrent_approvals_cannot_reserve_a_fourth_slot_and_expired_reservations_can_be_reused()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var create = new CreateChildDto { RequestId = Guid.NewGuid(), DisplayName = "Sample", DateOfBirth = new DateOnly(2012, 6, 1) };
        var result = await api.SendAsync(owner, HttpMethod.Post, $"/api/families/{family.Id}/children", create);
        result.EnsureSuccessStatusCode();
        var child = (await result.Content.ReadFromJsonAsync<ChildProfileDto>())!;
        async Task<Guid> Start()
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
            Guid id = default;
            await host.InUnitAsync(async sp => id = (await sp.GetRequiredService<ChildEnrollmentManager>()
                .StartAsync(publicKey, CancellationToken.None)).Id);
            return id;
        }
        Task Approve(Guid requestId) => host.InUnitAsync(async sp =>
        {
            await sp.GetRequiredService<ChildEnrollmentManager>().ApproveAsync(requestId, family.Id, child.Id,
                owner.UserId, CancellationToken.None);
        });
        await Approve(await Start());
        await Approve(await Start());
        var a = await Start();
        var b = await Start();
        async Task<bool> TryApprove(Guid requestId)
        {
            try { await Approve(requestId); return true; }
            catch (BusinessException ex) when (ex.Code == "STNG:ChildDeviceLimit") { return false; }
            catch (AbpDbConcurrencyException) { return false; }
        }
        var results = await Task.WhenAll(TryApprove(a), TryApprove(b));
        results.Count(x => x).ShouldBe(1);
        var initialTime = host.Clock.Now;
        try
        {
            host.Clock.Advance(TimeSpan.FromMinutes(5));
            await Approve(await Start());
        }
        finally { host.Clock.Set(initialTime); }
        await host.InUnitAsync(async sp =>
        {
            var db = await sp.GetRequiredService<IDbContextProvider<STNGDbContext>>().GetDbContextAsync();
            (await db.ChildDevices.CountAsync(d => d.ChildId == child.Id && d.State != ChildDeviceState.Revoked)).ShouldBe(1);
        });
    }
}
