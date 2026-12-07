using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Lessons;

public class Lesson : AuditedAggregateRoot<Guid>
{
    public Guid FamilyId { get; private set; }
    public Guid? ClassId { get; private set; }
    public Guid? SubjectId { get; private set; }
    public Guid AuthorParentId { get; private set; }
    public Guid CreationRequestId { get; private set; }
    public LessonDraft Draft { get; private set; } = null!;
    public int CurrentRevisionNumber { get; private set; }
    public Guid? CurrentRevisionId { get; private set; }
    public DateTime? ArchivedAt { get; private set; }

    private Lesson() { }

    public Lesson(Guid id, Guid familyId, Guid authorParentId, Guid requestId, string title) : base(id)
    {
        if (id == Guid.Empty || familyId == Guid.Empty || authorParentId == Guid.Empty || requestId == Guid.Empty)
            throw new ArgumentException("Lesson, family, author and request identities are required.");
        FamilyId = familyId;
        AuthorParentId = authorParentId;
        CreationRequestId = requestId;
        Draft = new LessonDraft(title);
    }

    public void Classify(LibraryClass? grade, LibrarySubject? subject)
    {
        EnsureEditable();
        if ((grade != null && grade.FamilyId != FamilyId) || (subject != null && subject.ClassId != grade?.Id))
            throw new BusinessException("STNG.Library:1003");
        ClassId = grade?.Id;
        SubjectId = subject?.Id;
    }

    public void SaveDraft(string title, string content)
    {
        EnsureEditable();
        Draft = new LessonDraft(title, content, Draft.Quiz);
    }

    public void SaveQuiz(QuizDefinition quiz)
    {
        EnsureEditable();
        Draft = new LessonDraft(Draft.Title, Draft.Content, Check.NotNull(quiz, nameof(quiz)));
    }

    public LessonRevision Publish(Guid revisionId, Guid parentId, Guid requestId, DateTime now)
    {
        EnsureEditable();
        if (string.IsNullOrWhiteSpace(Draft.Content))
            throw new BusinessException("STNG:LessonContentRequired");
        var revision = new LessonRevision(revisionId, Id, checked(CurrentRevisionNumber + 1), Draft.Title,
            Draft.Content, parentId, requestId, now, Draft.Quiz);
        CurrentRevisionNumber = revision.Number;
        CurrentRevisionId = revision.Id;
        return revision;
    }

    public void Archive(DateTime now)
    {
        ArchivedAt ??= now;
    }

    private void EnsureEditable()
    {
        if (ArchivedAt.HasValue) throw new BusinessException("STNG:LessonArchived");
    }
}

public class LessonDraft
{
    public string Title { get; private set; } = null!;
    public string Content { get; private set; } = "";

    public QuizDefinition? Quiz { get; private set; }
    private LessonDraft() { }
    internal LessonDraft(string title, string content = "", QuizDefinition? quiz = null)
    {
        Title = Check.NotNullOrWhiteSpace(title, nameof(title)).Trim();
        Content = Check.NotNull(content, nameof(content));
        Quiz = quiz;
    }
}
