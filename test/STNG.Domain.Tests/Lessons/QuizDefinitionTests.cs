using System;
using System.Collections.Generic;
using STNG.Lessons;
using Volo.Abp;
using Xunit;

namespace STNG.Lessons.Tests;

public class QuizDefinitionTests
{
    [Fact]
    public void Objective_scoring_is_deterministic_and_incomplete_grades_cannot_pass()
    {
        var yes = new QuizOption(Guid.NewGuid(), "True");
        var no = new QuizOption(Guid.NewGuid(), "False");
        var objective = new QuizQuestion(Guid.NewGuid(), QuestionKind.TrueFalse, "Two halves equal one.", 1m,
            [yes, no], yes.Id, null, new Dictionary<string, string>());
        var essay = new QuizQuestion(Guid.NewGuid(), QuestionKind.Essay, "Explain.", 2m, [], null,
            "Both parts have equal size.", new Dictionary<string, string> { ["equal"] = "Mentions equal size." });
        var quiz = new QuizDefinition(66.67m, [objective, essay]);
        Assert.Equal(1m, objective.GradeSelection(yes.Id));
        Assert.Equal(0m, objective.GradeSelection(no.Id));
        Assert.Throws<BusinessException>(() => objective.GradeSelection(Guid.NewGuid()));
        Assert.Throws<BusinessException>(() => quiz.HasPassed(new Dictionary<Guid, decimal> { [objective.Id] = 1m }));
        Assert.False(quiz.HasPassed(new Dictionary<Guid, decimal> { [objective.Id] = 1m, [essay.Id] = 1m }));
        Assert.True(quiz.HasPassed(new Dictionary<Guid, decimal> { [objective.Id] = 1m, [essay.Id] = 2m }));
    }
}
