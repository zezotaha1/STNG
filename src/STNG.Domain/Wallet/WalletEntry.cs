using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Wallet;

public class WalletEntry : CreationAuditedEntity<Guid>
{
    public Guid FamilyId { get; private set; }
    public Guid ChildId { get; private set; }
    public Guid? UsagePermitId { get; private set; }
    public Guid ActorParentId { get; private set; }
    public Guid RequestId { get; private set; }
    public Guid LotId { get; private set; }
    public TimeSource Source { get; private set; }
    public int Minutes { get; private set; }
    public string Reason { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }

    private WalletEntry() { }
    public WalletEntry(Guid id, Guid family, Guid child, Guid actor, Guid request, Guid lot, TimeSource source,
        int minutes, string reason, DateTime expiresAt, Guid? usagePermitId = null) : base(id)
    {
        if (minutes == 0 || string.IsNullOrWhiteSpace(reason) || reason.Length > 512 || request == Guid.Empty)
            throw new ArgumentException("Valid adjustment terms are required.");
        UsagePermitId = usagePermitId;
        FamilyId = family;
        ChildId = child;
        ActorParentId = actor;
        RequestId = request;
        LotId = lot;
        Source = source;
        Minutes = minutes;
        Reason = reason.Trim();
        ExpiresAt = expiresAt;
    }
}
