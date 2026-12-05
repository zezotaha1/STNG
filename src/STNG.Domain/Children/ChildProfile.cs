using System;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Children;

public class ChildProfile : AuditedAggregateRoot<Guid>
{
    public Guid CreationRequestId { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid IdentityUserId { get; private set; }
    public Guid CreatedByParentId { get; private set; }
    public string DisplayName { get; private set; } = null!;
    [Audited]
    public DateOnly DateOfBirth { get; private set; }
    public ChildStatus Status { get; private set; }
    public DateTime? SuspendedAt { get; private set; }
    public DateTime? ArchivedAt { get; private set; }

    private ChildProfile() { }

    public ChildProfile(Guid id, Guid familyId, Guid identityUserId, Guid createdByParentId,
        string displayName, DateOnly dateOfBirth, DateOnly today, Guid requestId) : base(id)
    {
        if (requestId == Guid.Empty || id == Guid.Empty || familyId == Guid.Empty || identityUserId == Guid.Empty || createdByParentId == Guid.Empty)
            throw new ArgumentException("A child, family, identity and creating parent are required.");

        CreationRequestId = requestId;
        FamilyId = familyId;
        IdentityUserId = identityUserId;
        CreatedByParentId = createdByParentId;
        DisplayName = Check.NotNullOrWhiteSpace(displayName, nameof(displayName)).Trim();
        ChangeDateOfBirth(dateOfBirth, today);
        Status = ChildStatus.Active;
    }

    public void ChangeDateOfBirth(DateOnly dateOfBirth, DateOnly today)
    {
        if (Status == ChildStatus.Archived)
            throw new BusinessException("STNG:ChildInvalidTransition");
        if (dateOfBirth == default || dateOfBirth > today)
            throw new BusinessException("STNG:ChildInvalidDateOfBirth");
        DateOfBirth = dateOfBirth;
    }

    public void Suspend(DateTime now)
    {
        RequireStatus(ChildStatus.Active);
        SuspendedAt = now;
        Status = ChildStatus.Suspended;
    }

    public void Reactivate()
    {
        RequireStatus(ChildStatus.Suspended);
        SuspendedAt = null;
        Status = ChildStatus.Active;
    }

    public void Archive(DateTime now)
    {
        if (Status == ChildStatus.Archived)
            throw new BusinessException("STNG:ChildInvalidTransition");
        ArchivedAt = now;
        Status = ChildStatus.Archived;
    }

    private void RequireStatus(ChildStatus expected)
    {
        if (Status != expected)
            throw new BusinessException("STNG:ChildInvalidTransition");
    }
}
