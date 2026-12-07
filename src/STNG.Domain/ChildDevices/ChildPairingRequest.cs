using System;
using System.Security.Cryptography;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.ChildDevices;

public enum PairingState { Pending, Approved, Consumed, Rejected }

[DisableAuditing]
public class ChildPairingRequest : AuditedAggregateRoot<Guid>
{
    public PairingState State { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public string PublicKey { get; private set; } = null!;
    public string Challenge { get; private set; } = null!;
    public Guid? FamilyId { get; private set; }
    public Guid? ChildId { get; private set; }
    public Guid? ApprovedByParentId { get; private set; }

    private ChildPairingRequest() { }

    public ChildPairingRequest(Guid id, string publicKey, DateTime now, TimeSpan lifetime) : base(id)
    {
        if (id == Guid.Empty || lifetime <= TimeSpan.Zero) throw new ArgumentException("Invalid pairing request.");
        using var key = ImportKey(publicKey);
        PublicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        Challenge = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        ExpiresAt = now.Add(lifetime);
        State = PairingState.Pending;
    }

    public void Approve(Guid familyId, Guid childId, Guid parentId, DateTime now)
    {
        EnsureState(PairingState.Pending, now);
        if (familyId == Guid.Empty || childId == Guid.Empty || parentId == Guid.Empty)
            throw new ArgumentException("Family, child and approving parent are required.");
        FamilyId = familyId;
        ChildId = childId;
        ApprovedByParentId = parentId;
        State = PairingState.Approved;
    }

    public void Reject(DateTime now)
    {
        EnsureState(PairingState.Pending, now);
        State = PairingState.Rejected;
    }

    public void Consume(byte[] signature, DateTime now)
    {
        EnsureState(PairingState.Approved, now);
        using var key = ImportKey(PublicKey);
        if (signature.Length != 64 || !key.VerifyData(Convert.FromBase64String(Challenge), signature, HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
            throw new BusinessException("STNG:ChildPairingDenied");
        State = PairingState.Consumed;
    }

    private void EnsureState(PairingState expected, DateTime now)
    {
        if (State != expected || now >= ExpiresAt)
            throw new BusinessException("STNG:ChildPairingDenied");
    }

    private static ECDsa ImportKey(string publicKey)
    {
        if (string.IsNullOrWhiteSpace(publicKey) || publicKey.Length > 256)
            throw new BusinessException("STNG:ChildPairingDenied");
        var key = ECDsa.Create();
        try
        {
            var bytes = Convert.FromBase64String(publicKey);
            key.ImportSubjectPublicKeyInfo(bytes, out var read);
            if (read != bytes.Length || key.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
                throw new CryptographicException();
            return key;
        }
        catch (Exception error) when (error is FormatException or CryptographicException or ArgumentException)
        {
            key.Dispose();
            throw new BusinessException("STNG:ChildPairingDenied");
        }
    }
}
