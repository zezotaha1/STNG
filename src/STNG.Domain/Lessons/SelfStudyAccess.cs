using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Lessons;

// Each grant makes one published revision available to one child.
public class SelfStudyAccess : CreationAuditedAggregateRoot<Guid>
{
    public Guid ChildId { get; private set; }
    public Guid RevisionId { get; private set; }

    private SelfStudyAccess() { }
    public SelfStudyAccess(Guid id, Guid childId, Guid revisionId) : base(id)
    {
        if (childId == Guid.Empty || revisionId == Guid.Empty) throw new ArgumentException("A child and revision are required.");
        ChildId = childId;
        RevisionId = revisionId;
    }
}
