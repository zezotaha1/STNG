using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using STNG.Children;
using Xunit;

namespace STNG;

[Collection("Authentication host")]
public class ChildDeviceGrantTests(AuthenticationHostFixture host)
{
    private const string ClientId = "STNG_Child_Mobile";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Child_grant_is_key_bound_and_revocation_denies_access_and_refresh(bool replayRefresh)
    {
        var familyApi = new FamilyTestClient(host);
        var parent = await familyApi.ParentAsync();
        var family = await familyApi.CreateAsync(parent);
        var created = await familyApi.SendAsync(parent, HttpMethod.Post, $"/api/families/{family.Id}/children",
            new CreateChildDto { RequestId = Guid.NewGuid(), DisplayName = "Sample", DateOfBirth = new DateOnly(2014, 6, 1) });
        created.EnsureSuccessStatusCode();
        var child = (await created.Content.ReadFromJsonAsync<ChildProfileDto>())!;

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var start = await FormAsync("/connect/child/device", new()
        {
            ["client_id"] = ClientId, ["scope"] = "stng.child offline_access",
            ["device_public_key"] = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo())
        });
        var grant = await SuccessAsync(start);
        var pairingId = grant.GetProperty("pairing_id").GetGuid();
        var outsider = await familyApi.ParentAsync();
        var denied = await FormAsync("/connect/child/verify", new()
        {
            ["user_code"] = grant.GetProperty("user_code").GetString()!,
            ["familyId"] = family.Id.ToString(), ["childId"] = child.Id.ToString(),
            ["pairingId"] = pairingId.ToString(), ["approved"] = "true"
        }, outsider.Token);
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        var approval = await FormAsync("/connect/child/verify", new()
        {
            ["user_code"] = grant.GetProperty("user_code").GetString()!,
            ["familyId"] = family.Id.ToString(), ["childId"] = child.Id.ToString(),
            ["pairingId"] = pairingId.ToString(), ["approved"] = "true"
        }, parent.Token);
        await EnsureSuccessAsync(approval);
        var challenge = Convert.FromBase64String(grant.GetProperty("device_challenge").GetString()!);
        var issued = await SuccessAsync(await FormAsync("/connect/token", new()
        {
            ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code", ["client_id"] = ClientId,
            ["device_code"] = grant.GetProperty("device_code").GetString()!,
            ["device_proof"] = Convert.ToBase64String(key.SignData(challenge, HashAlgorithmName.SHA256))
        }));
        var access = issued.GetProperty("access_token").GetString()!;
        var refresh = issued.GetProperty("refresh_token").GetString()!;
        async Task<string> Proof(string operation, string credential)
        {
            var response = await host.Client.GetAsync($"/api/child-device-enrollment/sessions/{pairingId}/challenge");
            var next = (await SuccessAsync(response)).GetProperty("challenge").GetString();
            var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(credential)));
            var data = Encoding.UTF8.GetBytes($"STNG-child-v1\n{pairingId:D}\n{next}\n{operation}\n{hash}");
            return Convert.ToBase64String(key.SignData(data, HashAlgorithmName.SHA256));
        }
        var me = await SuccessAsync(await MeAsync(access, await Proof("GET /api/child/me", access)));
        Assert.Equal(child.Id, me.GetProperty("childId").GetGuid());
        Assert.Equal(family.Id, me.GetProperty("familyId").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(access, "")).StatusCode);
        using var parentOnly = new HttpRequestMessage(HttpMethod.Get, "/api/families/mine");
        parentOnly.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.SendAsync(parentOnly)).StatusCode);
        var rotated = await SuccessAsync(await RefreshAsync(refresh, await Proof("refresh", refresh)));
        var newRefresh = rotated.GetProperty("refresh_token").GetString()!;
        var newAccess = rotated.GetProperty("access_token").GetString()!;
        Assert.True(newRefresh != refresh);
        var deviceId = me.GetProperty("deviceId").GetGuid();
        var accessProof = await Proof("GET /api/child/me", newAccess);
        var refreshProof = await Proof("refresh", newRefresh);
        if (replayRefresh)
        {
            var replay = await RefreshAsync(refresh, await Proof("refresh", refresh));
            Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
            var challengeAfterReplay = await host.Client.GetAsync($"/api/child-device-enrollment/sessions/{pairingId}/challenge");
            Assert.Equal(HttpStatusCode.NotFound, challengeAfterReplay.StatusCode);
        }
        else
        {
            var unlink = await familyApi.SendAsync(parent, HttpMethod.Post,
            $"/api/families/{family.Id}/children/{child.Id}/devices/{deviceId}/revoke");
            await EnsureSuccessAsync(unlink);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(newAccess, accessProof)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(newRefresh, refreshProof)).StatusCode);
    }

    private Task<HttpResponseMessage> RefreshAsync(string token, string proof) => FormAsync("/connect/token",
        new() { ["grant_type"] = "refresh_token", ["client_id"] = ClientId, ["refresh_token"] = token, ["device_proof"] = proof });

    private async Task<HttpResponseMessage> MeAsync(string access, string proof)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/child/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
        request.Headers.TryAddWithoutValidation("STNG-Device-Proof", proof);
        return await host.Client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> FormAsync(string path, Dictionary<string, string> values, string? bearer = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(values) };
        if (bearer != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return await host.Client.SendAsync(request);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var info = response.Content.Headers.ContentType?.MediaType == "application/json"
            ? await response.Content.ReadFromJsonAsync<JsonElement>() : default;
        string? error = info.ValueKind == JsonValueKind.Object && info.TryGetProperty("error", out var field) &&
            field.ValueKind == JsonValueKind.String ? field.GetString() : null;
        Assert.Fail($"{response.RequestMessage?.RequestUri?.AbsolutePath} returned {(int)response.StatusCode} {error}");
    }

    private static async Task<JsonElement> SuccessAsync(HttpResponseMessage response)
    {
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
