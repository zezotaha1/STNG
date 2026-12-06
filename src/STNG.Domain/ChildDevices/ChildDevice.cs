using System;
using System.Security.Cryptography;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.ChildDevices;

public enum ChildDeviceState { Reserved, Active, Revoked }

public class ChildDevice : AuditedAggregateRoot<Guid>
{
    public Guid ChildId { get; private set; }
    public string KeyFingerprint { get; private set; } = null!;
    public Guid PairingRequestId { get; private set; }
    public int Slot { get; private set; }
    public ChildDeviceState State { get; private set; }
    public DateTime ReservationExpiresAt { get; private set; }
    public DateTime? ActivatedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public Guid? RevokedByParentId { get; private set; }

    public const int MaxLabelLength = 128;
    [System.ComponentModel.DataAnnotations.MaxLength(MaxLabelLength)]
    public string? DisplayName { get; private set; }
    [System.ComponentModel.DataAnnotations.MaxLength(MaxLabelLength)]
    public string? Platform { get; private set; }

    public static bool IsValidLabel(string? value) => !string.IsNullOrWhiteSpace(value) &&
        value.Length <= MaxLabelLength && !System.Linq.Enumerable.Any(value, char.IsControl);

    public void Rename(string name)
    {
        if (State != ChildDeviceState.Active || !IsValidLabel(name))
            throw new BusinessException("STNG:ChildPairingDenied");
        DisplayName = name.Trim();
    }

    private ChildDevice() { }

    public ChildDevice(Guid id, ChildPairingRequest approvedRequest, int slot) : base(id)
    {
        if (id == Guid.Empty || approvedRequest.State != PairingState.Approved || !approvedRequest.ChildId.HasValue ||
            slot < 1 || slot > ChildDeviceOptions.PairedDeviceLimit)
            throw new BusinessException("STNG:ChildPairingDenied");

        ChildId = approvedRequest.ChildId.Value;
        PairingRequestId = approvedRequest.Id;
        KeyFingerprint = Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(approvedRequest.PublicKey)));
        Slot = slot;
        State = ChildDeviceState.Reserved;
        ReservationExpiresAt = approvedRequest.ExpiresAt;
    }

    public void Activate(ChildPairingRequest consumedRequest, DateTime now, string? platform = null)
    {
        if (State != ChildDeviceState.Reserved || now >= ReservationExpiresAt ||
            consumedRequest.Id != PairingRequestId || consumedRequest.ChildId != ChildId ||
            consumedRequest.State != PairingState.Consumed)
            throw new BusinessException("STNG:ChildPairingDenied");
        if (platform != null && !IsValidLabel(platform)) throw new BusinessException("STNG:ChildPairingDenied");
        Platform = platform?.Trim();
        ActivatedAt = now;
        State = ChildDeviceState.Active;
    }

    public void Revoke(Guid parentId, DateTime now)
    {
        if (parentId == Guid.Empty) throw new ArgumentException("A revoking parent is required.", nameof(parentId));
        if (State == ChildDeviceState.Revoked) return;
        RevokedByParentId = parentId;
        RevokedAt = now;
        State = ChildDeviceState.Revoked;
    }

    public void ReleaseExpiredReservation(DateTime now)
    {
        if (State != ChildDeviceState.Reserved || now < ReservationExpiresAt)
            throw new BusinessException("STNG:ChildPairingDenied");
        RevokedAt = now;
        State = ChildDeviceState.Revoked;
    }
}
