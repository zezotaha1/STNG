using System;
using System.Security.Cryptography;
using System.Text;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.ChildDevices;

public class ChildDeviceSession : AuditedAggregateRoot<Guid>
{
    public Guid DeviceId { get; private set; }
    public string AuthorizationId { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }
    public DateTime InactivityExpiresAt { get; private set; }
    public string ProofChallenge { get; private set; } = null!;
    public DateTime? RevokedAt { get; private set; }

    public DateTime? LastAuthenticatedAt { get; private set; }
    public void RecordAuthenticatedActivity(DateTime now) => LastAuthenticatedAt = now;

    private ChildDeviceSession() { }

    public ChildDeviceSession(Guid id, ChildDevice device, string authorizationId, DateTime now, ChildDeviceOptions options)
        : base(id)
    {
        if (id == Guid.Empty || device.State != ChildDeviceState.Active)
            throw new BusinessException("STNG:ChildPairingDenied");
        RotateChallenge();
        DeviceId = device.Id;
        AuthorizationId = Check.NotNullOrWhiteSpace(authorizationId, nameof(authorizationId));
        ExpiresAt = now.Add(options.MaximumSessionLifetime);
        InactivityExpiresAt = now.Add(options.InactivityLifetime);
    }

    public bool IsActive(DateTime now) => RevokedAt == null && now < ExpiresAt && now < InactivityExpiresAt;

    public void Refresh(DateTime now, TimeSpan inactivityLifetime)
    {
        if (!IsActive(now)) throw new BusinessException("STNG:ChildPairingDenied");
        var idleExpiry = now.Add(inactivityLifetime);
        InactivityExpiresAt = idleExpiry <= ExpiresAt ? idleExpiry : ExpiresAt;
    }

    public void VerifyAndRotateProof(string publicKey, string operation, string presentedToken, string? proof)
    {
        if (proof == null || proof.Length != 88 || string.IsNullOrEmpty(presentedToken))
            throw new BusinessException("STNG:ChildPairingDenied");
        var tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(presentedToken)));
        var message = Encoding.UTF8.GetBytes($"STNG-child-v1\n{Id:D}\n{ProofChallenge}\n{operation}\n{tokenHash}");
        Span<byte> signature = stackalloc byte[64];
        if (!Convert.TryFromBase64String(proof, signature, out var count) || count != 64)
            throw new BusinessException("STNG:ChildPairingDenied");
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
        if (!key.VerifyData(message, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new BusinessException("STNG:ChildPairingDenied");
        RotateChallenge();
    }

    private void RotateChallenge() => ProofChallenge = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public void Revoke(DateTime now) => RevokedAt ??= now;
}
