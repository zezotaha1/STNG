using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Missions;

public enum MissionCondition { ChildDeclaration, PassingAssessment }
public enum AssignmentState { Available, Completed, Reopened }

public sealed class ChildMissionAssignment : CreationAuditedAggregateRoot<Guid>
{
    public Guid FamilyId { get; private set; }
    public Guid ChildId { get; private set; }
    public Guid MissionRevisionId { get; private set; }
    public MissionCondition Condition { get; private set; }
    public Guid? LessonRevisionId { get; private set; }
    public AssignmentState State { get; private set; }
    public int CompletionVersion { get; private set; }

    private ChildMissionAssignment() { }

    public ChildMissionAssignment(Guid id, Guid familyId, Guid childId, Guid missionRevisionId,
        MissionCondition condition, Guid? lessonRevisionId) : base(id)
    {
        if (familyId == Guid.Empty || childId == Guid.Empty || missionRevisionId == Guid.Empty ||
            !Enum.IsDefined(condition) || lessonRevisionId == Guid.Empty ||
            (condition == MissionCondition.PassingAssessment) != lessonRevisionId.HasValue)
            throw new BusinessException("STNG.Missions:InvalidAssignment");
        FamilyId = familyId;
        ChildId = childId;
        MissionRevisionId = missionRevisionId;
        Condition = condition;
        LessonRevisionId = lessonRevisionId;
    }

    public void DeclareDone(int expectedCompletionVersion)
    {
        if (Condition != MissionCondition.ChildDeclaration)
            throw new BusinessException("STNG.Missions:AssessmentRequired");
        EnsureVersion(expectedCompletionVersion);
        if (State == AssignmentState.Completed)
            throw new BusinessException("STNG.Missions:AlreadyCompleted");
        CompletionVersion++;
        State = AssignmentState.Completed;
    }

    public void Reopen(int expectedCompletionVersion)
    {
        EnsureVersion(expectedCompletionVersion);
        if (State != AssignmentState.Completed)
            throw new BusinessException("STNG.Missions:CompletionRequired");
        State = AssignmentState.Reopened;
    }

    private void EnsureVersion(int expected)
    {
        if (CompletionVersion != expected)
            throw new BusinessException("STNG.Missions:StaleCompletion");
    }
}
