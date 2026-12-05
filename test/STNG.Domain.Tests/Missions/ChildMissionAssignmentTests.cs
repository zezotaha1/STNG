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

    private static ChildMissionAssignment Create(MissionCondition condition, Guid? revision) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), condition, revision);
}
