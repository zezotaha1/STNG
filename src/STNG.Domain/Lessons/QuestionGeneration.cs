using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Lessons;

public interface IQuestionSuggestionProvider
{
    Task<IReadOnlyList<QuizQuestion>> GenerateAsync(string approvedDraftContent, QuestionKind kind, int count, CancellationToken token);
}

// An adult reviews a generation independently of edits or publication of the lesson.
public class QuestionGeneration : AuditedAggregateRoot<Guid>
{
    public Guid LessonId { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid ParentId { get; private set; }
    public Guid RequestId { get; private set; }
    public string DraftStamp { get; private set; } = null!;
    public string SourceContent { get; private set; } = null!;
    public QuestionKind Kind { get; private set; }
    public int Count { get; private set; }
    public IReadOnlyList<QuizQuestion>? Suggestions { get; private set; }
    public Guid? AcceptedByParentId { get; private set; }
    public DateTime? AcceptedAt { get; private set; }
    private QuestionGeneration() { }

    public QuestionGeneration(Guid id, Lesson lesson, Guid actor, Guid requestId, QuestionKind kind, int count) : base(id)
    {
        if (actor == Guid.Empty || requestId == Guid.Empty || !Enum.IsDefined(kind) || count < 1 ||
            lesson.ArchivedAt.HasValue || string.IsNullOrWhiteSpace(lesson.Draft.Content))
            throw new BusinessException("STNG:InvalidQuestionGeneration");
        LessonId = lesson.Id;
        FamilyId = lesson.FamilyId;
        ParentId = actor;
        RequestId = requestId;
        DraftStamp = lesson.ConcurrencyStamp;
        SourceContent = lesson.Draft.Content;
        Kind = kind;
        Count = count;
    }

    public void Receive(IReadOnlyList<QuizQuestion> questions)
    {
        if (Suggestions != null) return;
        if (questions == null || questions.Count != Count || questions.Any(q => q == null || q.Kind != Kind) ||
            questions.Select(q => q.Id).Distinct().Count() != Count)
            throw new BusinessException("STNG:InvalidQuestionGeneration");
        Suggestions = Array.AsReadOnly(questions.ToArray());
    }

    public void Accept(Lesson lesson, Guid actor, IReadOnlyList<Guid> selected, decimal passingPercentage, DateTime now)
    {
        if (lesson.Id != LessonId || lesson.FamilyId != FamilyId || actor == Guid.Empty || AcceptedAt.HasValue ||
            Suggestions == null || selected.Count == 0 || selected.Distinct().Count() != selected.Count)
            throw new BusinessException("STNG:InvalidQuestionGeneration");
        if (lesson.ConcurrencyStamp != DraftStamp) throw new BusinessException("STNG:StaleQuestionGeneration");
        var approved = Suggestions.Where(q => selected.Contains(q.Id)).ToList();
        if (approved.Count != selected.Count) throw new BusinessException("STNG:InvalidQuestionGeneration");
        var existing = lesson.Draft.Quiz;
        var questions = (existing?.Questions ?? []).Concat(approved).ToArray();
        lesson.SaveQuiz(new QuizDefinition(existing?.PassingPercentage ?? passingPercentage, questions));
        AcceptedAt = now;
        AcceptedByParentId = actor;
    }
}
