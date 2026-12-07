using System;
using Volo.Abp;
using Xunit;

namespace STNG.Missions;

public class ChildMissionAssignmentTests
{
    [Fact]
    public void Reopening_preserves_assignment_and_versions_each_completion()
    {
        var assignment = Create(MissionCondition.ChildDeclaration, null);
        var id = assignment.Id;
        assignment.DeclareDone(0);
        Assert.Equal(AssignmentState.Completed, assignment.State);
        assignment.Reopen(1);
        Assert.Throws<BusinessException>(() => assignment.DeclareDone(0));
        assignment.DeclareDone(1);
        Assert.Equal(id, assignment.Id);
        Assert.Equal(2, assignment.CompletionVersion);
        Assert.Throws<BusinessException>(() => assignment.Reopen(1));
    }

    [Fact]
    public void Quiz_requires_revision_and_rejects_child_declaration()
    {
        Assert.Throws<BusinessException>(() => Create(MissionCondition.PassingAssessment, null));
        var quiz = Create(MissionCondition.PassingAssessment, Guid.NewGuid());
        Assert.Throws<BusinessException>(() => quiz.DeclareDone(0));
        Assert.Equal(AssignmentState.Available, quiz.State);
    }

    [Fact]
    public void A_passing_assessment_must_also_meet_the_assignments_threshold()
    {
        var parent = Guid.NewGuid();
        var family = Guid.NewGuid();
        var lesson = new STNG.Lessons.Lesson(Guid.NewGuid(),family,parent,Guid.NewGuid(),"Fractions");
        lesson.SaveDraft("Fractions","Parts of a whole");
        var question = new STNG.Lessons.QuizQuestion(Guid.NewGuid(), STNG.Lessons.QuestionKind.Essay,
            "Explain halves.",4m,[],null,"Two equal parts.",new System.Collections.Generic.Dictionary<string,string> { ["parts"] = "Equal parts." });
        lesson.SaveQuiz(new STNG.Lessons.QuizDefinition(75m,[question]));
        var revision = lesson.Publish(Guid.NewGuid(),parent,Guid.NewGuid(),DateTime.UtcNow);
        var assignment = new ChildMissionAssignment(Guid.NewGuid(),family,Guid.NewGuid(),Guid.NewGuid(),
            MissionCondition.PassingAssessment,revision.Id,95m);
        var attempt = STNG.Assessments.LessonAttempt.ForAssignment(Guid.NewGuid(),assignment);
        attempt.Submit(Guid.NewGuid(),revision,[new STNG.Assessments.SubmittedAnswer(question.Id,null,"Two parts")]);
        attempt.ApplyEssayEvaluation(revision,new STNG.Assessments.EssayEvaluation(Guid.NewGuid(),attempt.Id,revision.Id,
            question.Id,75m,new System.Collections.Generic.Dictionary<string,string> { ["parts"] = "Partial" }));
        Assert.True(Assert.Single(attempt.Results).Passed);
        Assert.Throws<BusinessException>(() => assignment.Complete(Guid.NewGuid(),Guid.NewGuid(),0,attempt,revision));
        Assert.Equal(AssignmentState.Available,assignment.State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Recompletion_restores_only_the_unspent_unexpired_original_reward(bool approval)
    {
        var assignment = new ChildMissionAssignment(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), MissionCondition.ChildDeclaration, null, null, 12, approval, "Read", "Read a chapter.");
        var now = DateTime.UtcNow;
        var expiry = now.AddHours(1);
        var parent = Guid.NewGuid();
        var first = assignment.Complete(Guid.NewGuid(), Guid.NewGuid(), 0, null, null);
        assignment.ProcessReward(first, expiry);
        if (approval)
        {
            Assert.Equal(0,assignment.SpendableRewardMinutes(now));
            Assert.True(assignment.ApproveReward(1,parent));
        }
        assignment.SpendRewardMinutes(5,now);
        assignment.Reopen(1);
        Assert.Equal(0,assignment.SpendableRewardMinutes(now));
        var second = assignment.Complete(Guid.NewGuid(), Guid.NewGuid(), 1, null, null);
        assignment.ProcessReward(first,expiry);
        Assert.Equal(0,assignment.SpendableRewardMinutes(now));
        assignment.ProcessReward(second,expiry.AddDays(1));
        if (approval)
        {
            Assert.False(assignment.ApproveReward(1,parent));
            Assert.Equal(0,assignment.SpendableRewardMinutes(now));
            Assert.True(assignment.ApproveReward(2,parent));
        }
        assignment.ProcessReward(second,expiry.AddDays(2));
        Assert.Equal(7,assignment.SpendableRewardMinutes(now));
        Assert.Equal(5,assignment.UsedRewardMinutes);
        Assert.Equal(0,assignment.SpendableRewardMinutes(expiry));
    }

    private static ChildMissionAssignment Create(MissionCondition condition, Guid? revision) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), condition, revision, revision.HasValue ? 75m : null, title: "Read", instructions: "Read a chapter.");
}
