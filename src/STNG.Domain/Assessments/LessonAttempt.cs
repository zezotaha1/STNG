using System;
using System.Collections.Generic;
using System.Linq;
using STNG.Lessons;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Assessments;

public sealed record SubmittedAnswer(Guid QuestionId, Guid? SelectedOptionId, string? WrittenAnswer);
public sealed record EssayEvaluation(Guid EvaluationId, Guid AttemptId, Guid RevisionId, Guid QuestionId,
    decimal Percentage, IReadOnlyDictionary<string, string> CriterionFeedback);

public class LessonAttempt : AuditedAggregateRoot<Guid>
{
    private readonly List<AttemptAnswer> _answers = [];
    private readonly List<AttemptResult> _results = [];
    public long Version { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid ChildId { get; private set; }
    public Guid RevisionId { get; private set; }
    public Guid? AssignmentId { get; private set; }
    public int? AssignmentVersion { get; private set; }
    public Guid? SubmissionId { get; private set; }
    public IReadOnlyCollection<AttemptAnswer> Answers => _answers.AsReadOnly();
    public IReadOnlyCollection<AttemptResult> Results => _results.AsReadOnly();

    private LessonAttempt() { }
    public LessonAttempt(Guid id, Guid familyId, Guid childId, Guid revisionId) : base(id)
    {
        if (id == Guid.Empty || familyId == Guid.Empty || childId == Guid.Empty || revisionId == Guid.Empty)
            throw new ArgumentException("Attempt, family, child and published revision are required.");
        FamilyId = familyId;
        ChildId = childId;
        RevisionId = revisionId;
    }

    public static LessonAttempt ForAssignment(Guid id, STNG.Missions.ChildMissionAssignment assignment)
    {
        if (assignment.State == STNG.Missions.AssignmentState.Completed || !assignment.LessonRevisionId.HasValue)
            throw new BusinessException("STNG.Missions:InvalidAttempt");
        return new LessonAttempt(id, assignment.FamilyId, assignment.ChildId, assignment.LessonRevisionId.Value)
        { AssignmentId = assignment.Id, AssignmentVersion = assignment.CompletionVersion };
    }

    public void Submit(Guid requestId, LessonRevision revision, IReadOnlyList<SubmittedAnswer> submission)
    {
        var quiz = RequireQuiz(revision);
        if (requestId == Guid.Empty) throw new BusinessException("STNG:InvalidQuizAnswer");
        if (SubmissionId == requestId) return;
        if (SubmissionId.HasValue || submission.Count != quiz.Questions.Count ||
            submission.Select(a => a.QuestionId).Distinct().Count() != submission.Count)
            throw new BusinessException("STNG:InvalidQuizAnswer");
        var inputs = submission.ToDictionary(a => a.QuestionId);
        var prepared = new List<AttemptAnswer>();
        foreach (var question in quiz.Questions)
        {
            if (!inputs.TryGetValue(question.Id, out var input)) throw new BusinessException("STNG:InvalidQuizAnswer");
            prepared.Add(new AttemptAnswer(Id, question, input));
        }
        _answers.AddRange(prepared);
        SubmissionId = requestId;
        Version++;
        FinalizeIfComplete(quiz, null, null);
    }

    public void ApplyEssayEvaluation(LessonRevision revision, EssayEvaluation evaluation)
    {
        var quiz = RequireQuiz(revision);
        if (evaluation.AttemptId != Id || evaluation.RevisionId != RevisionId || evaluation.EvaluationId == Guid.Empty)
            throw new BusinessException("STNG:InvalidEssayEvaluation");
        var question = quiz.Questions.SingleOrDefault(q => q.Id == evaluation.QuestionId && q.Kind == QuestionKind.Essay);
        var answer = _answers.SingleOrDefault(a => a.QuestionId == evaluation.QuestionId);
        if (question == null || answer == null) throw new BusinessException("STNG:InvalidEssayEvaluation");
        if (answer.EvaluationId == evaluation.EvaluationId) return;
        answer.ApplyEvaluation(question, evaluation);
        Version++;
        FinalizeIfComplete(quiz, null, null);
    }

    public void Correct(LessonRevision revision, int expectedVersion, Guid actorParentId, string reason,
        IReadOnlyDictionary<Guid, decimal> correctedPoints)
    {
        var quiz = RequireQuiz(revision);
        if (expectedVersion == 0 || expectedVersion != _results.Count || actorParentId == Guid.Empty ||
            string.IsNullOrWhiteSpace(reason) || correctedPoints.Count == 0)
            throw new BusinessException("STNG:InvalidGradeCorrection");
        foreach (var (id, value) in correctedPoints)
        {
            var question = quiz.Questions.SingleOrDefault(q => q.Id == id);
            if (question == null || value < 0 || value > question.Points) throw new BusinessException("STNG:InvalidGradeCorrection");
        }
        foreach (var answer in _answers)
            if (correctedPoints.TryGetValue(answer.QuestionId, out var points)) answer.Correct(points);
        Version++;
        FinalizeIfComplete(quiz, actorParentId, reason.Trim());
    }

    private QuizDefinition RequireQuiz(LessonRevision revision) =>
        revision.Id == RevisionId && revision.Quiz != null ? revision.Quiz : throw new BusinessException("STNG:InvalidQuiz");

    private void FinalizeIfComplete(QuizDefinition quiz, Guid? actor, string? reason)
    {
        if (_answers.Count == 0 || _answers.Any(a => !a.EarnedPoints.HasValue)) return;
        var points = _answers.ToDictionary(a => a.QuestionId, a => a.EarnedPoints!.Value);
        _results.Add(new AttemptResult(Id, _results.Count + 1, points, quiz.HasPassed(points), actor, reason));
    }
}
