using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;

namespace STNG.Lessons;

public enum QuestionKind { MultipleChoice, TrueFalse, Essay }
public sealed record QuizOption(Guid Id, string Text);

public sealed class QuizQuestion
{
    public Guid Id { get; }
    public QuestionKind Kind { get; }
    public string Prompt { get; }
    public decimal Points { get; }
    public IReadOnlyList<QuizOption> Options { get; }
    public Guid? CorrectOptionId { get; }
    public string? ModelAnswer { get; }
    public IReadOnlyDictionary<string, string> Rubric { get; }

    public QuizQuestion(Guid id, QuestionKind kind, string prompt, decimal points, IReadOnlyList<QuizOption> options,
        Guid? correctOptionId, string? modelAnswer, IReadOnlyDictionary<string, string> rubric)
    {
        if (id == Guid.Empty || !Enum.IsDefined(kind) || string.IsNullOrWhiteSpace(prompt) || points <= 0 || options == null || rubric == null)
            throw new BusinessException("STNG:InvalidQuiz");
        if (kind == QuestionKind.Essay)
        {
            if (options.Count != 0 || correctOptionId.HasValue || string.IsNullOrWhiteSpace(modelAnswer) || rubric.Count == 0 ||
                rubric.Any(x => string.IsNullOrWhiteSpace(x.Key) || string.IsNullOrWhiteSpace(x.Value)))
                throw new BusinessException("STNG:InvalidQuiz");
        }
        else if (options.Count < 2 || kind == QuestionKind.TrueFalse && options.Count != 2 ||
            options.Any(x => x == null || x.Id == Guid.Empty || string.IsNullOrWhiteSpace(x.Text)) ||
            options.Select(x => x.Id).Distinct().Count() != options.Count || !options.Any(x => x.Id == correctOptionId) ||
            modelAnswer != null || rubric.Count != 0)
            throw new BusinessException("STNG:InvalidQuiz");
        Id = id;
        Kind = kind;
        Prompt = prompt;
        Points = points;
        Options = Array.AsReadOnly(options.ToArray());
        CorrectOptionId = correctOptionId;
        ModelAnswer = modelAnswer;
        Rubric = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(new Dictionary<string, string>(rubric));
    }

    public decimal GradeSelection(Guid selected)
    {
        if (Kind == QuestionKind.Essay || !Options.Any(o => o.Id == selected))
            throw new BusinessException("STNG:InvalidQuizAnswer");
        return selected == CorrectOptionId ? Points : 0m;
    }
}

public sealed class QuizDefinition
{
    public decimal PassingPercentage { get; }
    public IReadOnlyList<QuizQuestion> Questions { get; }

    public QuizDefinition(decimal passingPercentage, IReadOnlyList<QuizQuestion> questions)
    {
        if (passingPercentage is < 0 or > 100 || questions == null || questions.Count == 0 ||
            questions.Any(q => q == null) || questions.Select(q => q.Id).Distinct().Count() != questions.Count)
            throw new BusinessException("STNG:InvalidQuiz");
        PassingPercentage = passingPercentage;
        Questions = Array.AsReadOnly(questions.ToArray());
    }

    public bool HasPassed(IReadOnlyDictionary<Guid, decimal> finalizedPoints)
    {
        if (finalizedPoints.Count != Questions.Count || Questions.Any(q =>
            !finalizedPoints.TryGetValue(q.Id, out var points) || points < 0 || points > q.Points))
            throw new BusinessException("STNG:IncompleteQuizGrade");
        return finalizedPoints.Values.Sum() * 100m >= Questions.Sum(q => q.Points) * PassingPercentage;
    }
}
