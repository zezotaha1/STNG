using System;
using System.Security.Cryptography;
using STNG.ChildDevices;
using Volo.Abp;
using Xunit;

namespace STNG.ChildDevices.Tests;

public class ChildPairingRequestTests
{
    [Fact]
    public void Only_initiator_can_consume_an_approved_request_once()
    {
        using var initiator = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var request = Start(initiator, now);
        var challenge = Convert.FromBase64String(request.Challenge);
        var proof = initiator.SignData(challenge, HashAlgorithmName.SHA256);
        Assert.Throws<BusinessException>(() => request.Consume(proof, now));
        request.Approve(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), now);
        Assert.Throws<BusinessException>(() => request.Consume(other.SignData(challenge, HashAlgorithmName.SHA256), now));
        request.Consume(proof, now);
        Assert.Equal(PairingState.Consumed, request.State);
        Assert.Throws<BusinessException>(() => request.Consume(proof, now));
    }

    [Fact]
    public void Expired_request_cannot_be_approved_or_consumed_and_renewal_issues_a_fresh_challenge()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var first = Start(key, now);
        Assert.Throws<BusinessException>(() => first.Approve(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), first.ExpiresAt));
        var renewed = Start(key, first.ExpiresAt);
        Assert.NotEqual(first.Challenge, renewed.Challenge);
        renewed.Approve(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), first.ExpiresAt);
        var proof = key.SignData(Convert.FromBase64String(renewed.Challenge), HashAlgorithmName.SHA256);
        Assert.Throws<BusinessException>(() => renewed.Consume(proof, renewed.ExpiresAt));
    }

    private static ChildPairingRequest Start(ECDsa key, DateTime now) =>
        new(Guid.NewGuid(), Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), now, TimeSpan.FromMinutes(1));
}
