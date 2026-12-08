using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Lessons;

// Published content is append-only. Historical assignments can continue to read the pinned revision.
public class LessonRevision : CreationAuditedAggregateRoot<Guid>
{
    public Guid LessonId { get; private set; }
    public QuizDefinition? Quiz { get; private set; }
    public int Number { get; private set; }
    public string Title { get; private set; } = null!;
    public string Content { get; private set; } = null!;
    public Guid PublishedByParentId { get; private set; }
    public Guid PublishRequestId { get; private set; }
    public DateTime PublishedAt { get; private set; }

    private LessonRevision() { }

    internal LessonRevision(Guid id, Guid lessonId, int number, string title, string content,
        Guid publishedByParentId, Guid requestId, DateTime publishedAt, QuizDefinition? quiz) : base(id)
    {
        if (id == Guid.Empty || publishedByParentId == Guid.Empty || requestId == Guid.Empty)
            throw new ArgumentException("Revision, publisher and request identities are required.");
        LessonId = lessonId;
        Number = number;
        Quiz = quiz;
        Title = title;
        Content = content;
        PublishedByParentId = publishedByParentId;
        PublishRequestId = requestId;
        PublishedAt = publishedAt;
    }
}
