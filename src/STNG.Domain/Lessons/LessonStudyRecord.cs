using System;
using Volo.Abp.Domain.Entities;

namespace STNG.Lessons;

public class LessonStudyRecord : AggregateRoot<Guid>
{
    public Guid ChildId { get; private set; }
    public Guid RevisionId { get; private set; }
    public DateTime CompletedAt { get; private set; }

    private LessonStudyRecord() { }
    public LessonStudyRecord(Guid id, Guid childId, Guid revisionId, DateTime completedAt) : base(id)
    {
        ChildId = childId;
        RevisionId = revisionId;
        CompletedAt = completedAt;
    }
}
