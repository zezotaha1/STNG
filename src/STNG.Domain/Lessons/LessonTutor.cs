using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Lessons;

// The provider selects a published teaching passage. Its own text is never returned as a verified source.
public interface ILessonTutorProvider
{
    Task<int?> SelectPassageAsync(IReadOnlyList<string> passages, string question, CancellationToken token);
}

public class LessonTutorOptions
{
    public int? MaximumMessagesPerSession { get; set; }
    public TimeSpan? SessionLifetime { get; set; }
    public bool IsConfigured => MaximumMessagesPerSession > 0 && SessionLifetime > TimeSpan.Zero;
}

public class LessonTutorSession : CreationAuditedAggregateRoot<Guid>
{
    public Guid ChildId { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid LessonId { get; private set; }
    public Guid RevisionId { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public int MessageCount { get; private set; }
    private LessonTutorSession() { }
    public LessonTutorSession(Guid id, Guid child, Guid family, Guid lesson, Guid revision, DateTime expires) : base(id)
        => (ChildId, FamilyId, LessonId, RevisionId, ExpiresAt) = (child,family,lesson,revision,expires);
    public int NextMessage() => ++MessageCount;
}

public class LessonTutorMessage : Entity<Guid>
{
    public Guid SessionId { get; private set; }
    public Guid RequestId { get; private set; }
    public int Number { get; private set; }
    public int? Passage { get; private set; }
    private LessonTutorMessage() { }
    public LessonTutorMessage(Guid id, Guid session, Guid request, int number, int? passage) : base(id)
        => (SessionId,RequestId,Number,Passage) = (session,request,number,passage);
}
