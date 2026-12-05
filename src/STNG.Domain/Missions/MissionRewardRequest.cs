using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace STNG.Missions;

public class MissionRewardRequest : CreationAuditedAggregateRoot<Guid>
{
    public Guid AssignmentId { get; private set; }
    public int CompletionVersion { get; private set; }
    public Guid RequestId { get; private set; }
    public Guid? AttemptId { get; private set; }
    public int? ResultVersion { get; private set; }
    private MissionRewardRequest() { }
    internal MissionRewardRequest(Guid id, ChildMissionAssignment assignment, Guid requestId,
        Guid? attemptId, int? resultVersion) : base(id)
    {
        AssignmentId = assignment.Id;
        CompletionVersion = assignment.CompletionVersion;
        RequestId = requestId;
        AttemptId = attemptId;
        ResultVersion = resultVersion;
    }
    public bool IsCurrent(ChildMissionAssignment assignment) => assignment.Id == AssignmentId &&
        assignment.State == AssignmentState.Completed && assignment.CompletionVersion == CompletionVersion;
}
